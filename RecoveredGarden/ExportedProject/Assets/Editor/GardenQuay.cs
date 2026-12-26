using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Short waterside flight to the pavilion. The rendered courses have a rounded
// arris; the single walk surface follows their midpoints, including the landing.
public static class GardenQuay
{
    public const string ObjectName="Garden_Lake_Stair";
    private const string Folder="Assets/ArtPass/Terrain/";
    private const float HalfWidth=.94f, Run=.38f, Top=.985f, Ground=-.085f, Base=-.19f;
    private const int Rises=7;
    private const float Rise=(Top-Ground)/Rises;
    private const float First=-3.01f, Last=-.23f;

    private sealed class Shape
    {
        private readonly List<Vector3> vertices=new List<Vector3>();
        private readonly List<int> indices=new List<int>();
        private readonly List<Vector2> uv=new List<Vector2>();

        public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,float shift=0)
        {
            int i=vertices.Count;
            vertices.AddRange(new[]{a,b,c,d});
            bool up=Mathf.Abs(normal.y)>.7f;
            foreach(var v in new[]{a,b,c,d})
                uv.Add(new Vector2((Mathf.Abs(normal.x)>.7f?v.z:v.x)*.64f+shift,
                    (up?v.z:v.y)*.64f+.35f*shift));
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)>0)
                indices.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
            else
                indices.AddRange(new[]{i,i+2,i+1,i,i+3,i+2});
        }
        public Mesh Save(string name)
        {
            var m=new Mesh{name=name};
            m.SetVertices(vertices);
            m.SetUVs(0,uv);
            m.SetTriangles(indices,0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            string path=Folder+name+".asset";
            var original=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!original){AssetDatabase.CreateAsset(m,path);return m;}
            EditorUtility.CopySerialized(m,original);
            UnityEngine.Object.DestroyImmediate(m);
            EditorUtility.SetDirty(original);
            return original;
        }
    }

    private static Vector3[] Ring(float y,float front,float back,float bevel=0f)
    {
        float w=HalfWidth-bevel;
        return new[]{new Vector3(-w,y,front+bevel),new Vector3(w,y,front+bevel),
            new Vector3(w,y,back-bevel),new Vector3(-w,y,back-bevel)};
    }

    private static Mesh Steps()
    {
        var s=new Shape();
        var sides=new[]{Vector3.back,Vector3.right,Vector3.forward,Vector3.left};
        for(int i=0;i<Rises;i++)
        {
            float z=First+i*Run;
            float back=i==Rises-1?Last:z+Run;
            float level=Ground+(i+1)*Rise;
            var foot=Ring(Base,z,back);
            var shoulder=Ring(level-.015f,z,back);
            var crown=Ring(level,z,back,.013f);
            float offset=i*.173f;
            s.Face(crown[0],crown[1],crown[2],crown[3],Vector3.up,offset);
            for(int j=0;j<4;j++)
            {
                int k=(j+1)%4;
                if(j!=2 || i==Rises-1)
                    s.Face(foot[j],foot[k],shoulder[k],shoulder[j],sides[j],offset);
                s.Face(shoulder[j],shoulder[k],crown[k],crown[j],sides[j]+Vector3.up,offset);
            }
        }
        return s.Save("PavilionStoneSteps");
    }

    private static Mesh WalkSurface()
    {
        var s=new Shape();
        float crest=First+(Rises-.5f)*Run;
        var floor=Ring(Base,First,Last);
        var slope=Ring(Ground+.5f*Rise,First,crest);
        var land=Ring(Top,crest,Last);
        s.Face(slope[0],slope[1],land[1],land[0],Vector3.up);
        s.Face(land[0],land[1],land[2],land[3],Vector3.up);
        s.Face(floor[0],floor[1],slope[1],slope[0],Vector3.back);
        s.Face(floor[2],floor[3],land[3],land[2],Vector3.forward);
        var baseFront=Ring(Base,First,crest);
        for(int i=0;i<2;i++)
        {
            Vector3 side=i==0?Vector3.left:Vector3.right;
            s.Face(floor[i],baseFront[3-i],land[i],slope[i],side);
            s.Face(baseFront[3-i],floor[3-i],land[3-i],land[i],side);
        }
        s.Face(floor[0],floor[1],floor[2],floor[3],Vector3.down);
        return s.Save("PavilionStoneFooting");
    }

    public static void ApplyAndVerify()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Use the maintenance batch command.");
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/level0.unity");
        var stone=AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/Stone_Vein_Gray.mat");
        if(!stone||!stone.GetTexture("_BaseMap"))throw new Exception("Missing local stone material.");
        var go=GameObject.Find(ObjectName);
        if(!go)go=new GameObject(ObjectName,typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider));
        go.transform.SetPositionAndRotation(new Vector3(2.402f,0,-20.715f),
            Quaternion.LookRotation(new Vector3(.69f,0,-.724f),Vector3.up));
        go.GetComponent<MeshFilter>().sharedMesh=Steps();
        go.GetComponent<MeshRenderer>().sharedMaterial=stone;
        go.GetComponent<MeshCollider>().sharedMesh=WalkSurface();
        Physics.SyncTransforms();
        var triangles=GardenTerrainRepair.RebuildNavigation(out _);
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene))throw new Exception("Unable to save the pavilion steps.");
        AssetDatabase.SaveAssets();
        Debug.Log("GARDEN_QUAY_OK nav="+string.Join(",",triangles));
        RecoveredGardenAudit.Run();
        GardenStudio.CheckTerrain();
    }
}
