using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using Chapter0.G03;

// Called by the integration pass with level0 already open. No scene I/O.
public static class Chapter0G03
{
    public const string Path="Assets/Chapter0/G03/G03_BambooCourt.prefab";
    public static void Apply()
    {
        var scene=SceneManager.GetActiveScene();
        if(EditorApplication.isPlayingOrWillChangePlaymode || scene.path!="Assets/Scenes/level0.unity")
            throw new InvalidOperationException("G03 expects level0 in Edit Mode.");
        var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Path);
        if(!asset || !asset.TryGetComponent<BambooCourt>(out var grove)||!grove.sharedFoliage||
            !grove.sharedFoliage.shader||!grove.sharedFoliage.enableInstancing)
            throw new InvalidOperationException("G03 prefab, material or instancing missing.");
        var found=scene.GetRootGameObjects().Where(r=>r.name=="C0_G03").ToArray();
        if(found.Any(r=>!r.GetComponent<BambooCourt>()))
            throw new InvalidOperationException("C0_G03 already belongs to another object.");
        if(found.Length==1&&PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(found[0])==Path&&
            found[0].transform.localToWorldMatrix==Matrix4x4.identity&&found[0].activeSelf&&
            found[0].GetComponent<BambooCourt>().enabled)return;
        var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset,scene);
        if(!instance)throw new InvalidOperationException("G03 instantiation failed.");
        instance.name="C0_G03";
        instance.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        instance.transform.localScale=Vector3.one;
        foreach(var prior in found)UnityEngine.Object.DestroyImmediate(prior);
        EditorSceneManager.MarkSceneDirty(scene);
    }
}
