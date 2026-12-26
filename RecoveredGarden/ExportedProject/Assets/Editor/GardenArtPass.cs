using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Formats.Alembic.Importer;

public static class GardenArtPass
{
    public static string PathOf(Transform t) { return t.parent ? PathOf(t.parent)+"/"+t.name : t.name; }
    [Serializable] public class MaterialRow { public string path, shader, texture; public Color color; public int users; public string[] objects; public Vector3 boundsCenter,boundsSize; }
    [Serializable] public class UiRow { public string path,type,sprite,texture; public Vector2 size; public Color color; }
    [Serializable] public class ObjectRow { public string path; public bool active,enabled; public Vector3 position,scale,center,size; public string[] materials; }
    [Serializable] public class AnimationRow { public string path, file,listener,completedTarget; public float time,start,end; public Vector3 position,scale; public ObjectRow[] renderers; }
    [Serializable] public class Report { public MaterialRow[] materials; public UiRow[] ui; public AnimationRow[] animations; public ObjectRow[] wallObjects; public int terrains; }
    public static ObjectRow Row(Renderer r) {return new ObjectRow{path=PathOf(r.transform),active=r.gameObject.activeInHierarchy,enabled=r.enabled,position=r.transform.position,scale=r.transform.lossyScale,center=r.bounds.center,size=r.bounds.size,materials=r.sharedMaterials.Select(m=>m?AssetDatabase.GetAssetPath(m):"MISSING").ToArray()};}
    public static void Inspect()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/level0.unity");
        var renderers=UnityEngine.Object.FindObjectsOfType<Renderer>(true);
        var materials=renderers.SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct().Select(m=>{
            var users=renderers.Where(r=>r.sharedMaterials.Contains(m)).ToArray();
            var bounds=users[0].bounds; foreach(var r in users.Skip(1)) bounds.Encapsulate(r.bounds);
            return new MaterialRow{path=AssetDatabase.GetAssetPath(m),shader=m.shader.name,texture=m.mainTexture?AssetDatabase.GetAssetPath(m.mainTexture):"",color=m.HasProperty("_BaseColor")?m.GetColor("_BaseColor"):m.HasProperty("_Color")?m.GetColor("_Color"):Color.white,users=users.Length,objects=users.Take(12).Select(r=>PathOf(r.transform)).ToArray(),boundsCenter=bounds.center,boundsSize=bounds.size};
        }).ToArray();
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/ui/StartPanel.prefab");
        var ui=prefab.GetComponentsInChildren<Graphic>(true).Select(g=>new UiRow{path=PathOf(g.transform),type=g.GetType().Name,sprite=g is Image && ((Image)g).sprite?AssetDatabase.GetAssetPath(((Image)g).sprite):"",texture=g.mainTexture?AssetDatabase.GetAssetPath(g.mainTexture):"",color=g.color,size=g.rectTransform.rect.size}).ToArray();
        var animations=UnityEngine.Object.FindObjectsOfType<AlembicStreamPlayer>(true).Select(a=>{
            var listener=UnityEngine.Object.FindObjectsOfType<AlembicPhotoEventListener>(true).FirstOrDefault(l=>l.abcPlayer==a);
            return new AnimationRow{path=PathOf(a.transform),file=a.PathToAbc,time=a.CurrentTime,start=a.StartTime,end=a.EndTime,position=a.transform.position,scale=a.transform.lossyScale,listener=listener?PathOf(listener.transform):"",completedTarget=listener&&listener.obj?PathOf(listener.obj.transform):"",renderers=a.GetComponentsInChildren<Renderer>(true).Select(Row).ToArray()};
        }).ToArray();
        var report=new Report {materials=materials,ui=ui,animations=animations,wallObjects=renderers.Where(r=>PathOf(r.transform).Contains("照壁") || PathOf(r.transform).Contains("zhaobi") || PathOf(r.transform).Contains("障景") || PathOf(r.transform).Contains("完好2")).Select(Row).ToArray(),terrains=UnityEngine.Object.FindObjectsOfType<Terrain>(true).Length};
        File.WriteAllText(GardenRepairTools.Evidence("garden-art-inspection.json"),JsonUtility.ToJson(report,true));
        Debug.Log("GARDEN_ART_INSPECT_OK");
    }
    public static void Apply()
    {
        var backup=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../Review2026/recovery-backups/art-pass-20260925"));
        Directory.CreateDirectory(backup);
        var grassShader=Shader.Find("Garden/Grass Ground"); var uiShader=Shader.Find("Garden/UI White Outline");
        if(!grassShader || !uiShader) throw new Exception("Art shaders did not import");
        foreach(var name in new[]{"Grass004_Color.jpg","Grass004_NormalGL.jpg"})
        {
            var path="Assets/ArtPass/Ground/"+name;
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=name.Contains("Normal")?TextureImporterType.NormalMap:TextureImporterType.Default;
            importer.sRGBTexture=!name.Contains("Normal"); importer.mipmapEnabled=true;importer.wrapMode=TextureWrapMode.Repeat;
            importer.maxTextureSize=2048; importer.anisoLevel=8; importer.textureCompression=TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
        var color=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ArtPass/Ground/Grass004_Color.jpg");
        var normal=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ArtPass/Ground/Grass004_NormalGL.jpg");
        foreach(var filename in new[]{"00000000E16A.mat","_00000000E16A.mat","00000000E61B.mat"})
        {
            var path="Assets/Material/"+filename;
            if(!File.Exists(Path.Combine(backup,filename))) File.Copy(path,Path.Combine(backup,filename));
            var material=AssetDatabase.LoadAssetAtPath<Material>(path); material.shader=grassShader;
            material.shaderKeywords=new string[0]; material.SetTexture("_BaseMap",color);material.SetTexture("_BumpMap",normal);
            material.SetColor("_BaseColor",Color.white);material.SetFloat("_TileMeters",1.4f);material.SetFloat("_Saturation",.7f);
            material.SetFloat("_DetailContrast",.82f);material.SetFloat("_NormalStrength",.18f);material.SetFloat("_Smoothness",.05f);
            material.enableInstancing=true; EditorUtility.SetDirty(material);
        }
        Directory.CreateDirectory("Assets/ArtPass/UI"); AssetDatabase.Refresh();
        const string outlinePath="Assets/ArtPass/UI/MenuWhiteOutline.mat";
        var outline=AssetDatabase.LoadAssetAtPath<Material>(outlinePath);
        if(!outline){outline=new Material(uiShader);AssetDatabase.CreateAsset(outline,outlinePath);}
        outline.SetColor("_OutlineColor",Color.white);outline.SetFloat("_OutlineWidth",3);EditorUtility.SetDirty(outline);
        const string prefabPath="Assets/Resources/ui/StartPanel.prefab";
        if(!File.Exists(Path.Combine(backup,"StartPanel.prefab"))) File.Copy(prefabPath,Path.Combine(backup,"StartPanel.prefab"));
        var prefab=PrefabUtility.LoadPrefabContents(prefabPath); int outlined=0;
        try {
            foreach(var image in prefab.GetComponentsInChildren<Image>(true))
                if(image.transform!=prefab.transform && image.sprite && image.color.a>.9f) {image.material=outline;outlined++;}
            if(outlined!=5) throw new Exception("Unexpected menu graphics count: "+outlined);
            PrefabUtility.SaveAsPrefabAsset(prefab,prefabPath);
        } finally {PrefabUtility.UnloadPrefabContents(prefab);}
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene("Assets/Scenes/level0.unity");
        var renderers=UnityEngine.Object.FindObjectsOfType<Renderer>(true);
        var changed=renderers.Where(r=>r.sharedMaterials.Any(m=>m && m.shader==grassShader)).Select(r=>PathOf(r.transform)).ToArray();
        File.WriteAllText(GardenRepairTools.Evidence("garden-art-applied.json"),JsonUtility.ToJson(new Applied{outlinedImages=outlined,grassRenderers=changed,source="https://ambientcg.com/view?id=Grass004",tileMeters=1.4f},true));

        Debug.Log("GARDEN_ART_APPLIED_OK grass="+changed.Length+" ui="+outlined);
    }
    [Serializable] public class Applied {public int outlinedImages;public string[] grassRenderers;public string source;public float tileMeters;}
}
