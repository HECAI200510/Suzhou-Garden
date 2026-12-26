using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

public static class GardenPresentationRepair
{
    public static void ApplyAndPreview()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run with the editor closed.");
        GardenEnvironment.ApplyDetails();
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/level0.unity");
        var dusk=Object.FindObjectOfType<SkyboxManager>();
        RenderSettings.skybox=dusk.decaySkybox;
        LightGarden();
        SetScreenWall();
        PlaceLenses();
        Physics.SyncTransforms();
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save level0");
        AssetDatabase.SaveAssets();
        Debug.Log("GARDEN_PRESENTATION_OK");
        GardenArtPreview.Begin();
    }

    public static void CheckJourney()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Run with the editor closed.");
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/level0.unity");
        var exit=Object.FindObjectOfType<TeleportInteract>(true);
        var dock=Object.FindObjectOfType<BoatTimelineInteract>(true);
        var summit=Object.FindObjectsOfType<RotatePuzzleInteraction>(true).Single(r=>r.summit).summit;
        exit.destinationPoint.SetPositionAndRotation(new Vector3(5.04f,1.52f,-129.83f),Quaternion.Euler(0,167f,0));
        dock.disembarkPoint.SetPositionAndRotation(new Vector3(-3.72f,1.78f,-65.25f),Quaternion.Euler(0,176f,0));
        summit.rotation=Quaternion.Euler(0,-15,0);
        var items=Object.FindObjectsOfType<MeshRenderer>(true)
            .Where(r=>r.sharedMaterial && r.sharedMaterial.name=="Custom_WaterShader" &&
                r.transform.parent && (r.transform.parent.name=="旧湖" || r.transform.parent.name=="湖")).ToArray();
        if(items.Length!=4) throw new InvalidDataException("Expected four lake surfaces. Found "+items.Length);
        foreach(var r in items)
        {
            var sensor=r.GetComponent<GardenLakeSurface>() ?? r.gameObject.AddComponent<GardenLakeSurface>();
            sensor.riseToFull=r.transform.parent.name=="旧湖"?3f:0;
            EditorUtility.SetDirty(sensor);
        }
        EditorUtility.SetDirty(exit.destinationPoint);
        EditorUtility.SetDirty(dock.disembarkPoint);
        EditorUtility.SetDirty(summit);
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save updated markers");
        AssetDatabase.SaveAssets();
        Debug.Log("JOURNEY_MARKERS_OK");
        GardenStudio.GenerateAndPreview();
    }

    private static void LightGarden()
    {
        var sunlight=Object.FindObjectsOfType<Light>().FirstOrDefault(x=>x.type==LightType.Directional);
        if(!sunlight) sunlight=new GameObject("Garden sunlight").AddComponent<Light>();
        sunlight.type=LightType.Directional;
        sunlight.transform.rotation=Quaternion.Euler(47,147,0);
        sunlight.color=new Color(1f,.9f,.75f);
        sunlight.intensity=.82f;
        sunlight.shadows=LightShadows.Soft;
        sunlight.shadowStrength=.73f;
        sunlight.shadowBias=.14f;
        sunlight.shadowNormalBias=.28f;
        sunlight.shadowNearPlane=.18f;
        RenderSettings.sun=sunlight;
        EditorUtility.SetDirty(sunlight);
    }

    private static Material Masonry(string name, string original, Vector2 repeat, Color tint)
    {
        var path="Assets/ArtPass/Walls/ScreenWall_"+name+".mat";
        var source=AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/"+original+".mat");
        var shader=Shader.Find("Garden/Weathered Screen Wall");
        if(!source || !source.GetTexture("_BaseMap") || !shader) throw new InvalidOperationException("Missing "+original);
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!mat)
        {
            mat=new Material(shader);
            AssetDatabase.CreateAsset(mat,path);
        }
        mat.shader=shader;
        mat.SetTexture("_BaseMap",source.GetTexture("_BaseMap"));
        mat.SetVector("_Meters",new Vector4(repeat.x,repeat.y,0,0));
        mat.SetColor("_BaseColor",tint);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void SetScreenWall()
    {
        var ruin=Object.FindObjectOfType<AlembicPhotoEventListener>(true);
        var tile=Masonry("Tile","Lime._vray_Material12",new Vector2(.31f,.31f),new Color(.56f,.61f,.63f));
        var brick=Masonry("Brick","Lime._vray_Material7_001",new Vector2(1.15f,.6f),new Color(1.06f,1,.88f));
        var baseStone=Masonry("Foot","Lime._vray_Material12",new Vector2(.91f,.82f),new Color(.88f,.85f,.78f));
        foreach(var r in ruin.GetComponentsInChildren<MeshRenderer>(true))
        {
            if(r.name.EndsWith("Shape1") || r.name.EndsWith("Shape2")) r.sharedMaterial=tile;
            else if(r.name.EndsWith("Shape5")) r.sharedMaterial=baseStone;
            else r.sharedMaterial=brick;
            EditorUtility.SetDirty(r);
        }
    }

    private static void PlaceLenses()
    {
        var report=new List<string>();
        var photos=Object.FindObjectsOfType<PhotoTarget>(true);
        var summit=photos.Single(p=>p.id=="jiejing");
        // The original airborne volume was a solid wall across the view from the summit.
        summit.GetComponent<BoxCollider>().isTrigger=true;
        var frame=photos.Single(p=>p.id=="kuangjing" && p.gameObject.layer==6);
        var bounds=frame.GetComponent<BoxCollider>();
        // Original box has a 144 x 170 x 92 transform. Fit only the framed planting.
        bounds.center=frame.transform.InverseTransformPoint(new Vector3(-1.25f,3.10f,-89.48f));
        var scale=frame.transform.lossyScale;
        bounds.size=new Vector3(3.3f/Mathf.Abs(scale.x),3.7f/Mathf.Abs(scale.y),1.1f/Mathf.Abs(scale.z));
        bounds.isTrigger=true;
        EditorUtility.SetDirty(bounds);
        var bamboo=frame.GetComponentsInChildren<Renderer>(true).First(r=>r.name.StartsWith("凤尾竹盆栽"));
        // The small pot in the foreground and the restored bamboo in the aperture
        // share a technique. They occupy different places in the original art.
        AddSubject(bamboo.gameObject,frame,new Vector3(-2.52f,1.61f,-76.44f),new Vector3(.64f,.9f,.56f));
        var window=Object.FindObjectsOfType<FragmentCombineInteract>(true).Single(c=>c.name=="touchuangbg");
        var lens=photos.First(p=>p.id=="louchuang" && p.name.StartsWith("瓦"));
        var dest=window.repairedModelPrefab;
        // Bind a second lens to the repaired opening. Do not move the tiled wall collider.
        var parent=dest.transform;
        var marker=parent.Find("Window lens");
        if(!marker)
        {
            marker=new GameObject("Window lens").transform;
            marker.SetParent(parent,false);
            marker.rotation=window.transform.rotation;
        }
        AddSubject(marker.gameObject,lens,new Vector3(-5.97f,1.24f,-2.1f),new Vector3(3.55f,2.16f,.36f));
        foreach(var subject in Object.FindObjectsOfType<PhotoTarget>(true))
        {
            var b=subject.GetComponent<BoxCollider>();
            if(!b) continue;
            subject.col=b;
            EditorUtility.SetDirty(subject);
            EditorUtility.SetDirty(b);
            report.Add(subject.id+" "+subject.name+" "+b.transform.TransformPoint(b.center).ToString("F2")+
                " "+Vector3.Scale(b.size,b.transform.lossyScale).ToString("F2")+" trigger="+b.isTrigger);
        }
        File.WriteAllLines(GardenRepairTools.Evidence("photo-lenses.txt"),report);
    }

    private static void AddSubject(GameObject go,PhotoTarget template,Vector3 center,Vector3 extent)
    {
        var lens=go.GetComponent<PhotoTarget>() ?? go.AddComponent<PhotoTarget>();
        var box=go.GetComponents<BoxCollider>().FirstOrDefault(c=>c.isTrigger);
        if(!box) box=go.AddComponent<BoxCollider>();
        box.isTrigger=true;
        var scale=go.transform.lossyScale;
        box.center=go.transform.InverseTransformPoint(center);
        box.size=new Vector3(extent.x/Mathf.Abs(scale.x),extent.y/Mathf.Abs(scale.y),extent.z/Mathf.Abs(scale.z));
        lens.col=box;
        lens.displayName=template.displayName;
        lens.id=template.id;
        EditorUtility.SetDirty(box);
        EditorUtility.SetDirty(lens);
    }
}
