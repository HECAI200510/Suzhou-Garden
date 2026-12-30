using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine.Rendering.Universal;
public static class RenewalSurvey{
 static string PathOf(Transform t) => !t.parent?t.name:PathOf(t.parent)+"/"+t.name;
 static string V(Vector3 v) => v.ToString("F3");
 static string P(Object o)=>AssetDatabase.GetAssetPath(o);
 public static void Run(){
  var sc=EditorSceneManager.OpenScene("Assets/Scenes/level0.unity");
  var row=new List<string>();var sys=new List<string>();
  foreach(var g in sc.GetRootGameObjects()){
    foreach(var r in g.GetComponentsInChildren<Renderer>(true)){
     var m=r.GetComponent<MeshFilter>();var mesh=m?m.sharedMesh:null;
     row.Add(string.Join("|", PathOf(r.transform),r.name,V(r.bounds.center),V(r.bounds.size), V(r.transform.position),V(r.transform.eulerAngles),V(r.transform.lossyScale),mesh?P(mesh):"-",mesh?V(mesh.bounds.size):"-",string.Join(";",r.sharedMaterials.Where(v=>v).Select(v=>v.name+"@"+v.shader.name)),r.gameObject.activeInHierarchy?"1":"0",r.enabled?"1":"0"));
    }
    foreach(var r in g.GetComponentsInChildren<MonoBehaviour>(true)){
     if(!r || !(r is ItemPickup || r is PhotoTarget || r is RubbleInteraction || r is FragmentCombineInteract || r is GardenLakeSurface || r is RotatePuzzleInteraction || r is PlaqueWipeInteraction))continue;
     var i=r as ItemPickup;
     sys.Add(string.Join("|",r.GetType().Name,i&&i.itemToAdd?i.itemToAdd.name:"-", PathOf(r.transform),V(r.transform.position),r.gameObject.activeInHierarchy.ToString()));
    }
    foreach(var r in g.GetComponentsInChildren<Light>(true))sys.Add("LIGHT|"+r.type+" "+r.name+"|"+V(r.transform.position)+"|"+V(r.transform.eulerAngles)+"|"+r.color+" "+r.intensity+" "+r.shadows+" "+r.gameObject.activeInHierarchy);
    foreach(var r in g.GetComponentsInChildren<Camera>(true))sys.Add("CAMERA|"+PathOf(r.transform)+"|"+V(r.transform.position)+"|"+r.tag+"|"+r.cullingMask+" "+r.enabled+" "+r.gameObject.activeInHierarchy);
  }
  File.WriteAllLines(@"D:/Tripo/Scratch/QA-Monitor/RenderList.txt",row);
  File.WriteAllLines(@"D:/Tripo/Scratch/QA-Monitor/LogicList.txt",sys);
  Debug.Log("RENEW SURVEY "+row.Count+" + "+sys.Count);
 }
}