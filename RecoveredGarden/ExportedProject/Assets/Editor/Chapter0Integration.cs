using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Chapter0Integration {
    const string ScenePath="Assets/Scenes/level0.unity";
    const string Halt=@"D:\Tripo\第零章协作\全停.flag";
    public static void VerifyRun() {
        if(!Application.isBatchMode || EditorApplication.isPlaying || File.Exists(Halt)) throw new InvalidOperationException("C0 blocked or stopped");
    }
    static string[] Args(string name) => (Environment.GetEnvironmentVariable(name)??"").Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
    static void RunTool(string call) {
        VerifyRun();
        var i=call.LastIndexOf('.');
        if(i<1)throw new ArgumentException(call);
        var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(call.Substring(0,i))).First(t=>t!=null);
        var method=type.GetMethod(call.Substring(i+1),BindingFlags.Public|BindingFlags.Static,null,Type.EmptyTypes,null);
        if(method==null)throw new MissingMethodException(call);
        Debug.Log("C0_APPLY "+call);
        var ok=method.Invoke(null,null);
        if(ok is bool && !(bool)ok) throw new InvalidOperationException(call+" returned false");
    }
    static IEnumerable<GameObject> Objects(Scene s)=>s.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Select(t=>t.gameObject);
    static int Count<T>(Scene s) where T:Component=>s.GetRootGameObjects().Sum(r=>r.GetComponentsInChildren<T>(true).Length);
    static int[] Snapshot(Scene s) {
        int missing=0,bad=0;
        foreach(var go in Objects(s)){
            int n=GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            if(n>0){Debug.LogWarning("C0_ORPHAN "+go.name+" "+n);missing+=n;}
            var mr=go.GetComponent<Renderer>();
            if(mr && mr.sharedMaterials.Any(m=>m&&(!m.shader||m.shader.name=="Hidden/InternalErrorShader")))bad++;
        }
        var metrics=new[]{missing,bad,Count<PhotoTarget>(s),Count<TimeManager>(s),Count<Move3D>(s),Count<Agent>(s),Count<AudioListener>(s),Count<Camera>(s),Count<Collider>(s)};
        Debug.Log("C0_AUDIT missing,errorMat,photo,time,player,agent,listener,camera,collider="+string.Join(",",metrics)+" objects="+Objects(s).Count());
        var groups=s.GetRootGameObjects().Where(o=>o.name.StartsWith("C0_")).ToList();
        foreach(var r in groups){
            if(groups.Count(t=>t.name==r.name)!=1)throw new InvalidOperationException("Duplicate "+r.name);
            Debug.Log("C0_ROOT "+r.name+" transforms="+r.GetComponentsInChildren<Transform>(true).Length+" renderer="+r.GetComponentsInChildren<Renderer>(true).Length+" colliders="+r.GetComponentsInChildren<Collider>(true).Length);
        }
        return metrics;
    }
    public static void Run(){
        VerifyRun();
        var s=EditorSceneManager.OpenScene(ScenePath);
        var baseline=Snapshot(s);
        var tools=Args("C0_APPLY");
        foreach(var call in tools)RunTool(call);
        Physics.SyncTransforms();
        if(tools.Length>0){
            VerifyRun();
            if(s.path!=ScenePath||SceneManager.sceneCount!=1||SceneManager.GetActiveScene()!=s)throw new InvalidOperationException("Unexpected scene");
            var final=Snapshot(s);
            if(!baseline.Take(8).SequenceEqual(final.Take(8))||final[8]<baseline[8])throw new InvalidOperationException("Check changed gameplay inventory");
            EditorSceneManager.MarkSceneDirty(s);
            if(!EditorSceneManager.SaveScene(s))throw new IOException("Save failed");
            AssetDatabase.SaveAssets();
            s=EditorSceneManager.OpenScene(ScenePath);
            if(!final.SequenceEqual(Snapshot(s)))throw new InvalidOperationException("Reload changed inventory");
        }
        foreach(var call in Args("C0_POST"))RunTool(call);
        Debug.Log("C0_APPLIED_OK");
        if(Args("C0_TAKE").Length>0) Chapter0Capture.Begin();
        else EditorApplication.Exit(0);
    }
}
