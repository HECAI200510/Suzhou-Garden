using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Unity.AI.Navigation;

public static class GardenTerrainRepair
{
    private const string BankPath="新场景/地形/地形+石头+假山/地形（隆起） (4)/Mesh735";
    private const string AssetRoot="Assets/ArtPass/Terrain";
    [Serializable] public class Report {public string[] groundColliders,architectureColliders,walkableColliders;public int bankTriangles,decayTriangles,prosperityTriangles;public float agentRadius,agentHeight,agentClimb;}
    public static void Apply()
    {
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/level0.unity");
        Directory.CreateDirectory(GardenCollisionMesh.Folder);AssetDatabase.Refresh();
        var ground=UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true).Where(r=>r.sharedMaterials.Any(m=>m&&m.shader.name=="Garden/Grass Ground")).ToArray();
        var changed=new List<string>();
        foreach(var r in ground)
        {
            var mf=r.GetComponent<MeshFilter>();if(!mf||!mf.sharedMesh||r.GetComponentInParent<Rigidbody>()||r.name=="LakeWindow_Terrain")continue;
            foreach(var c in r.GetComponents<Collider>())if(!c.isTrigger)c.enabled=false;
            var mc=r.GetComponents<MeshCollider>().FirstOrDefault(c=>!c.isTrigger);if(!mc)mc=r.gameObject.AddComponent<MeshCollider>();
            mc.convex=false;mc.sharedMesh=GardenCollisionMesh.For(r);mc.isTrigger=false;mc.enabled=true;
            changed.Add(GardenWallSurvey.PathOf(r.transform));
        }
        var walkable=GardenTraversalColliderRepair.AddMissing();
        var bad=UnityEngine.Object.FindObjectsOfType<MeshCollider>(true).Where(c=>c.sharedMesh&&c.sharedMesh.name=="Mesh6878"&&!c.attachedRigidbody&&!c.isTrigger);
        foreach(var c in bad)c.convex=false;
        Physics.SyncTransforms();
        int tris=RebuildBank();
        var architecture=new List<string>();
        // Exact surfaces preserve the circular opening and stair gaps.
        foreach(var r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true))
        {
            string path=GardenWallSurvey.PathOf(r.transform);
            if(!r.gameObject.activeInHierarchy)continue;
            if(!(path.StartsWith("E区：湖心亭（框景）/圆形空窗/")||path.StartsWith("新场景/地形/围墙/")||path.StartsWith("新场景/地形/地形+石头+假山/石头/")))continue;
            if(r.GetComponentsInParent<Collider>(true).Any(c=>c.enabled&&!c.isTrigger)||r.GetComponentInParent<Rigidbody>())continue;
            var mf=r.GetComponent<MeshFilter>();if(!mf||!mf.sharedMesh)continue;
            var c=r.gameObject.AddComponent<MeshCollider>();c.sharedMesh=GardenCollisionMesh.For(r);c.convex=false;architecture.Add(path);
        }
        var camera=UnityEngine.Object.FindObjectOfType<UniversalCamera>();
        var lens=Camera.main;
        if(lens) lens.nearClipPlane=Mathf.Min(.055f,lens.nearClipPlane);
        camera.wallLayer=(1<<0)|(1<<3); // Environment + interactable geometry, excluding player, water, UI and triggers.
        var counts=RebuildNavigation(out var settings);
        GardenMenuTypography.Apply();
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        File.WriteAllText(GardenTerrainSurvey.Output("applied.json"),JsonUtility.ToJson(new Report{groundColliders=changed.ToArray(),architectureColliders=architecture.ToArray(),walkableColliders=walkable,bankTriangles=tris,decayTriangles=counts[0],prosperityTriangles=counts[1],agentRadius=settings.agentRadius,agentHeight=settings.agentHeight,agentClimb=settings.agentClimb},true));
        Debug.Log("TERRAIN_REPAIR_OK ground="+changed.Count+" walkable="+walkable.Length+" bank="+tris+" nav="+counts[0]+","+counts[1]);
    }
    internal static int[] RebuildNavigation(out NavMeshBuildSettings settings)
    {
        var surface=UnityEngine.Object.FindObjectOfType<NavMeshSurface>();if(!surface)throw new Exception("Existing NavMeshSurface not found");
        settings=NavMesh.GetSettingsByID(surface.agentTypeID);
        if(settings.agentRadius<.31f||settings.agentHeight<1.5f||settings.agentClimb>.31f)throw new Exception("Update the Humanoid bake settings before baking: radius .32, height 1.6, climb .3.");
        surface.collectObjects=CollectObjects.Volume;surface.center=surface.transform.InverseTransformPoint(new Vector3(-2,6,-68));surface.size=new Vector3(84,40,212);
        surface.useGeometry=NavMeshCollectGeometry.PhysicsColliders;surface.layerMask=(1<<0)|(1<<3);surface.overrideVoxelSize=true;surface.voxelSize=.08f;surface.overrideTileSize=true;surface.tileSize=256;surface.minRegionArea=4f;
        var dual=UnityEngine.Object.FindObjectsOfType<DualStateObject>(true).Where(d=>d.isActiveAndEnabled).ToArray();
        var active=dual.Select(d=>d.gameObject.activeSelf).ToArray();
        var state=surface.GetComponent<GardenNavigationState>();if(!state)state=surface.gameObject.AddComponent<GardenNavigationState>();state.surface=surface;
        int[] counts=new int[2];
        try
        {
            for(int era=0;era<2;era++)
            {
                foreach(var d in dual)d.gameObject.SetActive((int)d.objectEra==era);
                Physics.SyncTransforms();surface.BuildNavMesh();
                var data=surface.navMeshData;if(!data)throw new Exception("Navigation bake failed");
                data.name="Garden_"+(era==0?"Decay":"Prosperity")+"_NavMesh";
                string path=AssetRoot+"/Garden_"+(era==0?"Decay":"Prosperity")+"_NavMesh.asset";
                var existing=AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
                if(existing){EditorUtility.CopySerialized(data,existing);surface.RemoveData();surface.navMeshData=existing;surface.AddData();}
                else AssetDatabase.CreateAsset(data,path);
                if(era==0)state.decay=surface.navMeshData;else state.prosperity=surface.navMeshData;
                counts[era]=NavMesh.CalculateTriangulation().indices.Length/3;
            }
        }
        finally{for(int i=0;i<dual.Length;i++)if(dual[i])dual[i].gameObject.SetActive(active[i]);}
        surface.RemoveData();surface.navMeshData=state.decay;surface.AddData();
        EditorUtility.SetDirty(surface);
        EditorUtility.SetDirty(state);
        return counts;
    }

    private static int RebuildBank()
    {
        var original=UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true).FirstOrDefault(r=>GardenWallSurvey.PathOf(r.transform)==BankPath)?.gameObject;if(!original)throw new Exception("Lake window bank not found");
        original.SetActive(true);Physics.SyncTransforms();
        var old=GameObject.Find("LakeWindow_Terrain");if(old)UnityEngine.Object.DestroyImmediate(old);
        var source=original.GetComponent<MeshCollider>();var mat=original.GetComponent<MeshRenderer>().sharedMaterial;
        const int nx=55,nz=75;const float x0=-13.2f,z0=-85.5f,step=.36f,baseY=-.13f;
        var heights=new float[nx*nz];
        var present=new bool[nx*nz];
        for(int z=0;z<nz;z++)for(int x=0;x<nx;x++)
        {
            var ray=new Ray(new Vector3(x0+x*step,5,z0+z*step),Vector3.down);
            var found=source.Raycast(ray,out var hit,12);
            present[z*nx+x]=found;
            heights[z*nx+x]=found?Mathf.Max(baseY,hit.point.y):baseY;
        }
        for(int pass=0;pass<18;pass++)
        {
            var next=(float[])heights.Clone();
            for(int z=1;z<nz-1;z++)for(int x=1;x<nx-1;x++)
            {
                float wx=x0+x*step,wz=z0+z*step;
                // Keep the window plinth and the puzzle's flower pots at their existing level.
                if(wx>-6.3f&&wx<-.1f&&wz>-78.2f&&wz<-73.5f)continue;
                int i=z*nx+x;next[i]=(heights[i]*4+heights[i-1]+heights[i+1]+heights[i-nx]+heights[i+nx])/8;
            }
            heights=next;
        }
        var vertices=new List<Vector3>();var uv=new List<Vector2>();var indices=new List<int>();
        for(int z=0;z<nz;z++)for(int x=0;x<nx;x++)
        {
            float wx=x0+x*step,wz=z0+z*step,h=heights[z*nx+x];
            // Connect the narrow western bank with a broad, gently blended walking strip.
            float dx=Mathf.Max(Mathf.Abs(wx+7)-1.1f,0),dz=Mathf.Max(Mathf.Max(-79-wz,wz+65),0);
            float blend=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Sqrt(dx*dx+dz*dz)/1.8f));
            h=Mathf.Max(h,Mathf.Lerp(baseY,1.061217f,blend));
            if(wx>-5.8f&&wx<.3f&&wz<-78.5f)h=Mathf.Min(h,Mathf.Lerp(baseY,1.061217f,Mathf.Clamp01((wz+81)/2.5f)));
            // Keep only the original shore and its two footpaths. No rectangular floor under the lake.
            if (!present[z*nx+x])
            {
                float link = Mathf.Max(Mathf.Abs(wx-1.85f)-.62f,0) + Mathf.Max(Mathf.Max(-82.5f-wz,wz+73),0);
                float south = Mathf.Max(Mathf.Abs(wz+81.2f)-.66f,0) + Mathf.Max(Mathf.Max(-5.9f-wx,wx-2.1f),0);
                float road = 1-Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(link,south)/1.4f));
                float connection=Mathf.Max(road,blend);
                if(connection<=0) h=-.75f;
                else h=Mathf.Max(h,Mathf.Lerp(-.75f,.56f,connection));
                present[z*nx+x]=connection>0f;
            }
            vertices.Add(new Vector3(wx,h,wz));uv.Add(new Vector2(wx,wz));
        }
        for(int z=0;z<nz-1;z++)for(int x=0;x<nx-1;x++)
        {
            int i=z*nx+x;
            if (!present[i]&&!present[i+1]&&!present[i+nx]&&!present[i+nx+1]) continue;
            indices.AddRange(new[]{i,i+nx,i+1,i+1,i+nx,i+nx+1});
        }
        var mesh=new Mesh{name="LakeWindow_Bank"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        const string meshPath=AssetRoot+"/LakeWindow_Bank.asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);if(saved){EditorUtility.CopySerialized(mesh,saved);UnityEngine.Object.DestroyImmediate(mesh);mesh=saved;}else AssetDatabase.CreateAsset(mesh,meshPath);
        var root=new GameObject("LakeWindow_Terrain",typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider));root.GetComponent<MeshFilter>().sharedMesh=mesh;root.GetComponent<MeshRenderer>().sharedMaterial=mat;root.GetComponent<MeshCollider>().sharedMesh=mesh;
        original.SetActive(false);return indices.Count/3;
    }
}
