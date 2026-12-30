using UnityEngine;
using UnityEngine.UI;

// Navigation only. The artwork, including all words, comes from the published sheets.
[RequireComponent(typeof(CanvasRenderer))]
[AddComponentMenu("")]
public sealed class GardenScrollMark : MaskableGraphic
{
    internal enum Kind { Left, Right, Grid, Back, Close, Steps }
    internal Kind shape;
    int ordinal, count;

    internal void SetPage(int value,int total)
    {
        if (ordinal==value && count==total) return;
        ordinal=value;count=total;SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Color32 ink=new Color32(31,70,59,255);
        Color32 seal=new Color32(158,55,36,255);
        Color32 quiet=new Color32(77,94,74,142);
        if (shape==Kind.Steps)
        {
            float spacing=Mathf.Min(32f,716f/Mathf.Max(1,count-1));
            for(int i=0;i<count;i++)
            {
                float x=(i-(count-1)*.5f)*spacing;
                if (i+1==ordinal)
                {
                    Disc(x,0,10,9,seal);
                    Disc(x,0,3.2f,3.2f,new Color32(252,241,218,255));
                }
                else Disc(x,0,4.6f,4.2f,i<ordinal ? ink : quiet);
            }
            return;
        }

        // A light brush-shaped field keeps the icon legible over coloured paper.
        Disc(0,0,43,39,new Color32(250,246,230,228));
        Disc(-1,1,41,36,new Color32(118,175,143,42));
        if (shape==Kind.Close)
        {
            Stroke(-15,16,15,-15,7,4,seal);
            Stroke(16,15,-15,-16,6,5,seal);
        }
        else if (shape==Kind.Grid)
        {
            for(int row=-1;row<=1;row++)
                for(int col=-1;col<=1;col++)
                    Stroke(col*14-4,row*14,col*14+4,row*14,8,7,row==0 && col==0 ? seal : ink);
        }
        else if (shape==Kind.Back)
        {
            Stroke(-23,7,18,7,6,5,ink);
            Stroke(18,9,19,-11,5,6,ink);
            Stroke(20,-11,1,-13,6,3,ink);
            Stroke(-24,6,-8,20,6,3,ink);
            Stroke(-24,9,-8,-6,6,4,ink);
        }
        else
        {
            float dir=shape==Kind.Left ? -1 : 1;
            Stroke(-24*dir,0,23*dir,0,4,7,ink);
            Stroke(5*dir,17,24*dir,-1,4,7,ink);
            Stroke(24*dir,1,4*dir,-17,6,4,ink);
        }

        void Stroke(float x,float y,float a,float b,float w0,float w1,Color32 tint)
        {
            var p=new Vector2(x,y);
            var q=new Vector2(a,b);
            var n=new Vector2(y-b,a-x).normalized*.5f;
            int j=mesh.currentVertCount;
            mesh.AddVert(p+n*w0,tint,Vector2.zero);
            mesh.AddVert(q+n*w1,tint,Vector2.zero);
            mesh.AddVert(q-n*w1,tint,Vector2.zero);
            mesh.AddVert(p-n*w0,tint,Vector2.zero);
            mesh.AddTriangle(j,j+1,j+2);mesh.AddTriangle(j,j+2,j+3);
        }

        void Disc(float x,float y,float w,float h,Color32 tint)
        {
            int segments=w>20 ? 36 : 16;
            int j=mesh.currentVertCount;
            mesh.AddVert(new Vector3(x,y),tint,Vector2.zero);
            for(int i=0;i<segments;i++)
            {
                float t=-2*Mathf.PI*i/segments;
                float edge=1+.023f*Mathf.Sin(5*t)+.018f*Mathf.Sin(3*t);
                mesh.AddVert(new Vector3(x+w*edge*Mathf.Cos(t),y+h*edge*Mathf.Sin(t)),tint,Vector2.zero);
                mesh.AddTriangle(j,j+1+i,j+1+(i+1)%segments);
            }
        }
    }
}
