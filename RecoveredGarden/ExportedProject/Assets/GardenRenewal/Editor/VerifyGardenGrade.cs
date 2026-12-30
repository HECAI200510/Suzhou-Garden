using System;
using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering.Universal;

public static class VerifyGardenGrade
{
    public static void Verify()
    {
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/level0.unity");
        if(!scene.isLoaded || !Camera.main || Camera.main.GetComponent<UniversalAdditionalCameraData>()==null)
            throw new Exception("Main camera not ready");
        Debug.Log("GARDEN Scene loaded "+scene.name+", main "+Camera.main.name);
        string[] keys={"A_Gate","B_Gallery","C_East","D_West","E_Pavilion","F_Rock","G_Terrace","S_Return"};
        Vector3[] points={new Vector3(1.79f,.83f,9.64f),new Vector3(-4.69f,2.59f,-.09f),new Vector3(-11,1,-15),new Vector3(2,1,-27.7f),new Vector3(-4.07f,2.67f,-72.09f),new Vector3(-2.5f,1.76f,-99.86f),new Vector3(4.28f,15.66f,-123.71f),new Vector3(5.97f,1.87f,-133.71f)};
        for(int i=0;i<keys.Length;i++){
            GardenEraGrade.Locate(points[i],out int a,out int b,out int s);
            if((s>=16?b:a)!=i)throw new Exception("Wrong key "+i);
            foreach(int n in new[]{16,32}){
                var f=Resources.Load<TextAsset>("GardenGrade/"+keys[i]+"_"+n);
                if(!f || f.bytes.Length!=n*n*n*4)throw new Exception("Resource "+keys[i]+" "+n);
                var t=new Texture2D(n*n,n,TextureFormat.RGBA32,false,true);
                t.LoadRawTextureData(f.bytes); t.Apply(false,false);
                var top=t.GetPixel(n*n-1,n-1);
                if(top.r<.92f || top.g<.92f || top.b<.92f)throw new Exception("Whitepoint mismatch");
                UnityEngine.Object.DestroyImmediate(t);
            }
            Debug.Log("GARDEN LOAD "+keys[i]+" 16 + 32 OK");
        }
        Debug.Log("GARDEN PASS 8 points 16 resources");
    }
}