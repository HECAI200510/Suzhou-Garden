using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class Chapter0G08
{
    const string Folder = "Assets/Chapter0/G08/";
    public static void Apply()
    {
        var scene = SceneManager.GetActiveScene();
        if (Application.isPlaying || scene.path != "Assets/Scenes/level0.unity")
            throw new InvalidOperationException("G08 requires the active level0 in edit mode.");
        var roots = scene.GetRootGameObjects();
        var house = roots.Single(x => x.name == "shuzhai(wanzheng) (1)").transform;
        var door = house.Find("pppppppp/ppppppppp").GetComponent<MeshRenderer>();
        var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "WangYuan.mat");
        var pieces = AssetDatabase.LoadAllAssetsAtPath(Folder + "WangYuan.g08mesh").OfType<Mesh>()
            .ToDictionary(m => m.name, StringComparer.Ordinal);
        var parts = new[]{"Facade","Interior","Objects","Court","Slider","Silk","Print"};
        if (!door || !material || !material.shader || parts.Any(x => !pieces.ContainsKey(x)) ||
            Vector3.Distance(house.position,new Vector3(5.25f,.92f,-133.69f)) > .025f)
            throw new InvalidOperationException("G08 anchor, geometry or shader mismatch. Check import before applying.");
        foreach (var item in roots.Where(x => x.name == "C0_G08")) Object.DestroyImmediate(item);
        var root = new GameObject("C0_G08");
        root.transform.SetPositionAndRotation(new Vector3(5.25f,0,-133.69f),Quaternion.Euler(0,-8.878301f,0));
        MeshRenderer Add(string key, Transform parent)
        {
            var go = new GameObject(key,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);
            go.GetComponent<MeshFilter>().sharedMesh = pieces[key];
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }
        foreach (var part in parts.Take(4)) Add(part,root.transform);
        var display = root.AddComponent<G08Study>();
        display.leaf = door;
        display.restPosition = door.transform.position;
        display.restRotation = door.transform.rotation;
        display.restScale = door.transform.lossyScale;
        display.screen = Add("Slider",root.transform);
        display.mount = Add("Silk",root.transform).gameObject;
        display.prints = new MeshRenderer[6];
        for (int i = 0; i < 6; ++i)
        {
            var print = Add("Print",display.mount.transform);
            print.name = "Garden " + (i+1);
            print.transform.localPosition = new Vector3(.61f + (2.5f-i)*.531f,3.003f,-1.695f);
            display.prints[i] = print;
        }
        display.mount.SetActive(false);
        Debug.Log("G08_STUDY ready. Vertices=" + pieces.Values.Sum(x=>x.vertexCount));
    }
}
