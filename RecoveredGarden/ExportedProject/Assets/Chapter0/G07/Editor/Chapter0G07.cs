using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class Chapter0G07
{
    const string Folder="Assets/Chapter0/G07/";
    const string Root="C0_G07";

    static T Load<T>(string path) where T: UnityEngine.Object
    {
        var result=AssetDatabase.LoadAssetAtPath<T>(path);
        if (!result) throw new InvalidOperationException("G07 missing "+path);
        return result;
    }

    static MeshRenderer Add(Transform parent,Mesh mesh,Material mat,bool shadow)
    {
        var child=new GameObject(mesh.name);
        child.transform.SetParent(parent,false);
        child.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=child.AddComponent<MeshRenderer>();
        r.sharedMaterial=mat;
        r.shadowCastingMode=shadow?ShadowCastingMode.On:ShadowCastingMode.Off;
        r.receiveShadows=shadow;
        r.lightProbeUsage=LightProbeUsage.Off;
        r.reflectionProbeUsage=ReflectionProbeUsage.Off;
        r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        return r;
    }

    public static void Apply()
    {
        Scene scene=SceneManager.GetActiveScene();
        if (Application.isPlaying || scene.path!="Assets/Scenes/level0.unity")
            throw new InvalidOperationException("G07 requires the open level0 scene in edit mode.");
        var mountains=Load<Mesh>(Folder+"Ranges.g07shape");
        var groves=Load<Mesh>(Folder+"Groves.g07shape");
        var taihu=Load<Mesh>(Folder+"Taihu.g07shape");
        var landscape=Load<Material>(Folder+"Jiangnan.mat");
        var leaves=Load<Material>(Folder+"Underwood.mat");
        var stone=Load<Material>(Folder+"LakeLimestone.mat");
        GameObject old=null;
        Transform terrain=null, ascent=null;
        foreach (var item in scene.GetRootGameObjects())
        {
            if (item.name=="F→G衔接：自动爬山CG") ascent=item.transform.Find("mountain");
            if (item.name==Root) old=item;
            if (item.name=="新场景") terrain=item.transform.Find("地形/地形+石头+假山");
        }
        if (!terrain) throw new InvalidOperationException("G07 missing level0 landscape.");
        var outside=new List<MeshRenderer>(10);
        void Find(string path)
        {
            Transform t=terrain.Find(path);
            if(!t || !t.TryGetComponent<MeshRenderer>(out var r))
                throw new InvalidOperationException("G07 unmatched original: "+path);
            outside.Add(r);
        }
        Find("假山1/Mesh6902");
        for(int i=1;i<=7;i++) Find("假山1 ("+i+")/Mesh6902");
        Find("假山3/Mesh6896");
        Find("奇石4/Mesh6892");

        if (old) UnityEngine.Object.DestroyImmediate(old);
        var root=new GameObject(Root);
        var host=root.AddComponent<G07Backdrop>();
        host.outer=outside.ToArray();
        host.limestone=stone;
        host.footing=terrain.Find("石头/石头堆 (25)/Mesh6878")?.GetComponent<MeshRenderer>();
        if(ascent)
        {
            host.cliff=ascent.Find("e03fbafcb5e0bba0803268a46b9c:Mesh")?.GetComponent<MeshRenderer>();
            host.stairs=ascent.Find("pCube283")?.GetComponent<MeshRenderer>();
        }
        host.ranges=Add(root.transform,mountains,landscape,false);
        Add(root.transform,groves,leaves,false);
        Add(root.transform,taihu,stone,true);
        Debug.Log("G07 outer="+outside.Count+" tris="+
            (mountains.GetIndexCount(0)+groves.GetIndexCount(0)+taihu.GetIndexCount(0))/3);
    }
}
