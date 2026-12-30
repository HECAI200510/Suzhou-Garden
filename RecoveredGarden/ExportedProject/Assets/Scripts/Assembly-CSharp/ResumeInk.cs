using UnityEngine;
using UnityEngine.UI;

// Hand-set title brush strokes for the extra action when there is an old visit.
// The underlying text remains available to the button and reports invalid saves.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class ResumeInk : MaskableGraphic
{
    const float K=.492f;
    static readonly float[][] Strokes = {
        // 纟 (the second radical has its own rhythm)
        new float[]{38,7,6, 43,14,8, 39,22,8, 10,59,7, 16,61,6, 46,48,2},
        new float[]{47,34,6,50,39,8,42,49,7,17,86,7,25,87,5,48,75,1},
        new float[]{5,119,2,12,121,8,23,115,8,53,91,1},
        // 继
        new float[]{63,14,3,68,19,7,67,37,6,63,90,6,62,125,8,73,126,7,126,123,6,156,119,3},
        new float[]{79,31,2,87,37,6,94,47,7,94,52,3},
        new float[]{142,20,4,143,27,8,134,38,6,119,50,1},
        new float[]{72,65,1,82,66,6,103,62,6,129,58,5,146,57,7,152,60,2},
        new float[]{105,6,5,112,11,8,111,30,6,109,90,6,106,116,2},
        new float[]{105,63,6,98,78,6,87,95,5,71,106,1},
        new float[]{116,70,2,128,77,6,145,91,8,151,101,4},
        // 续
        new float[]{204,6,3,210,11,8,205,20,8,177,56,6,181,59,6,210,48,1},
        new float[]{214,34,5,216,40,7,208,52,7,182,85,7,189,87,5,211,77,2},
        new float[]{170,116,3,177,119,8,190,113,7,218,92,1},
        new float[]{226,27,2,236,31,6,259,26,5,284,22,6,294,23,2},
        new float[]{254,4,4,262,9,8,261,20,7,257,47,3},
        new float[]{218,50,3,227,54,6,269,48,6,299,44,6,310,48,8,302,54,5,289,65,1},
        new float[]{234,61,2,243,63,5,247,69,6,247,73,2},
        new float[]{222,70,1,234,75,5,238,82,4,236,84,1},
        new float[]{211,96,2,219,99,7,248,93,6,285,90,6,306,89,7,316,93,2},
        new float[]{266,56,4,271,61,8,267,86,7,257,107,7,240,123,5,212,136,1},
        new float[]{265,99,3,278,105,6,297,118,8,309,129,6,310,133,2}
    };
    static Vector2 P(float[] a,int p)=>new Vector2((a[p]-159)*K,(69-a[p+1])*K);
    static void Stroke(VertexHelper mesh,float[] a,float extra,Color32 color)
    {
        for(int p=0;p<a.Length-3;p+=3)
        {
            var x=P(a,p);var y=P(a,p+3);
            Vector2 d=(y-x).normalized;Vector2 right=new Vector2(-d.y,d.x);
            float u=(a[p+2]+extra)*K,v=(a[p+5]+extra)*K;
            x-=d*(p==0?extra*K*.7f:u*.53f);
            y+=d*(p+6==a.Length?extra*K*.7f:v*.52f);
            int n=mesh.currentVertCount;
            mesh.AddVert(x-right*u,color,Vector2.zero);mesh.AddVert(x+right*u,color,Vector2.zero);
            mesh.AddVert(y+right*v,color,Vector2.zero);mesh.AddVert(y-right*v,color,Vector2.zero);
            mesh.AddTriangle(n,n+1,n+2);mesh.AddTriangle(n+2,n+3,n);
        }
    }
    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        foreach(var line in Strokes)Stroke(mesh,line,4.7f,new Color32(253,249,234,255));
        foreach(var line in Strokes)Stroke(mesh,line,0,new Color32(9,19,14,255));
    }
}