using UnityEngine;
using UnityEngine.UI;

// The recovered animator contains five page-turn clips for six spreads.
// Scrub the same clips backwards when the reader asks for the previous page.
public class book : MonoBehaviour
{
    public Animator animator;
    private static readonly string[] States = { "New Animation","New State","book2","book3","book4","book5" };
    private static readonly int[] Hashes = System.Array.ConvertAll(States,s=>Animator.StringToHash("Base Layer."+s));
    private int openedFrame, from, target, clip;
    private float elapsed, length;
    private bool turning;
    public int Page { get; private set; }
    public int Count => States.Length;
    public bool IsTurning => turning;

    private GardenBookPaper08 lettering;
    private void Awake()
    {
        animator = GetComponent<Animator>();
        var image = GetComponent<Image>();
        if (!image) return;
        var font = Resources.Load<Font>("GardenFonts/GardenSong");
        if (!font || !font.dynamic) return;
        lettering = gameObject.AddComponent<GardenBookPaper08>();
        lettering.Bind(image, font);
    }

    private void OnEnable()
    {
        openedFrame = Time.frameCount;
        Page = target = 0;
        turning = false;
        if (!animator) return;
        animator.speed = 0;
        animator.ResetTrigger("Open");
        // The idle state has no page key. Reopening after the last spread
        // must show the same authored frame as wrapping from six to one.
        Pose(1,0);
    }

    public void PlayAnimation() => Turn(1);
    public void Previous() => Turn(-1);

    // 六幅跨页共用五段翻页动画。相邻页能正放或倒放，首尾循环没有独立过渡片段。
    private void Turn(int direction)
    {
        if (!animator || turning || !isActiveAndEnabled || Time.frameCount == openedFrame) return;
        from = Page;
        target = (Page + direction + Count) % Count;
        if (Mathf.Abs(target - from) != 1)
        {
            // There is no animated spread from the final page to the first.
            Page = target;
            Pose(Mathf.Max(1,Page),Page == 0 ? 0 : 1);
            return;
        }
        elapsed = 0;
        turning = true;
        clip = Mathf.Max(from,target);
        Pose(clip,from>target ? 1 : 0);
        length = Mathf.Clamp(animator.GetCurrentAnimatorStateInfo(0).length,.4f,1.2f);
        if (float.IsNaN(length)) length = .96f;
    }

    private void Pose(int state,float t)
    {
        animator.Play(Hashes[state],0,Mathf.Clamp01(t));
        animator.Update(0);
        if (lettering) lettering.Sync();
    }

    private void Update()
    {
        if (!animator || Time.frameCount == openedFrame || GardenApiSettingsPanel.BlockGameplayInput) return;
        if (turning)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / length);
            Pose(clip,from>target ? 1-t : t);
            if (t < 1) return;
            turning = false;
            Page = target;
            // Some imported clips begin with an intermediate frame of the preceding turn.
            if (from>target) Pose(Mathf.Max(1,Page),Page == 0 ? 0 : 1);
        }
        if (Input.GetKeyDown(KeyCode.LeftArrow)) Previous();
        else if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.RightArrow)) PlayAnimation();
    }
}


// UI only. The animator owns the sprite and all timing, including the reverse-end correction.
// Each visible leaf cuts ink at its moving edge. Replacement paper reuses a clean strip at
// the same horizontal coordinate, so the original spine and the curl shadow remain visible.
[AddComponentMenu("")]
public sealed class GardenBookPaper08 : BaseMeshEffect
{
    internal struct View
    {
        internal int page, left, right, percent, bend, mask;
        internal View(int page,int left=0,int right=1920,int percent=100,int bend=0,int mask=0)
        {
            this.page=page; this.left=left; this.right=right;
            this.percent=percent; this.bend=bend; this.mask=mask==0 ? page : mask;
        }
        internal float X(float x)
        {
            if (mask==62) return 1078f+(x-1788f)*.74f;
            if (mask==63) return 649f+(x-1788f)*.51f;
            return 860f+(x-860f)*(.01f*percent);
        }
        internal float Y(float x)
        {
            float t=Mathf.Clamp01((860f-x)/730f);
            return bend*t*t;
        }
    }
    private const string Glyphs = "墙往门里一立，看不见的那半个园子格外惹人惦记。廊两院各有风光和朋友分走边出几步隔着花窗恰巧又打了照面你倚亭栏对岸望过来正好凑成景本想拍垂柳倒叫只猫抢镜数草地上斑猜得开什么样吗？玉泉山远在塔尖落这页";
    private static readonly string[] Copy = {
        "墙往门里一立，看不见的那半个园子，格外惹人惦记。",
        "一廊两院各有风光和朋友分走廊的两边。走出几步，隔着花窗，恰巧又打了个照面。",
        "你倚着亭栏看对岸。对岸的人望过来，亭子和你正好凑成一景。",
        "本想拍门里的垂柳，倒叫一只猫抢了镜。",
        "数数草地上的光斑，猜得出墙上开了什么花样吗？",
        "玉泉山远在园外，塔尖恰好落在这一页。"
    };
    private readonly Sprite[] known = new Sprite[171];
    private readonly GardenBookType08[] labels = new GardenBookType08[7];
    private Image paper;
    private Sprite shown;
    private View first, second;

    internal void Bind(Image image,Font font)
    {
        paper=image;
        // A single size for the whole book, even for the two larger display lines.
        font.RequestCharactersInTexture(Glyphs, GardenBookType08.Em, FontStyle.Normal);
        for (int i=1;i<=6;i++)
        {
            var go=new GameObject("G08.Body"+i,typeof(RectTransform),typeof(CanvasRenderer));
            go.SetActive(false);
            var rect=(RectTransform)go.transform;
            rect.SetParent(transform,false);
            rect.anchorMin=Vector2.zero; rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            var label=go.AddComponent<GardenBookType08>();
            label.raycastTarget=false;
            label.supportRichText=false;
            label.font=font; label.fontSize=GardenBookType08.Em;
            label.text=Copy[i-1]; label.color=new Color32(40,34,25,255);
            labels[i]=label;
        }
        Sync();
    }

    private int Key(Sprite current)
    {
        if (!current) return 0;
        for (int i=29;i<known.Length;i++)
            if (ReferenceEquals(known[i],current)) return i;
        string name=current.name;
        if (name.Length!=10 || !name.StartsWith("合成 1_",System.StringComparison.Ordinal)) return 0;
        int n=0;
        for (int i=5;i<name.Length;i++)
        {
            int digit=name[i]-'0';
            if (digit<0 || digit>9) return 0;
            n=n*10+digit;
        }
        if (n>=known.Length) return 0;
        known[n]=current;
        return n;
    }

    private static void GetViews(int key, out View a, out View b)
    {
        a=default; b=default;
        switch(key)
        {
            case 29: a = new View(1); break;
            case 30: a = new View(1, 0, 581); b = new View(2); break;
            case 31: a = new View(1, 0, 373); b = new View(2); break;
            case 32: a = new View(2); break;
            case 33: a = new View(2); break;
            case 61: a = new View(2); break;
            case 62: a = new View(2, 722, 1125, 74, 8, 62); break;
            case 63: a = new View(2, 534, 715, 51, 10, 63); b = new View(3, 780); break;
            case 64: a = new View(3, 303, 915, 78, 38, 64); break;
            case 65: a = new View(3, 80, 915, 98, 9); break;
            case 66: a = new View(3); break;
            case 96: a = new View(3); break;
            case 97: a = new View(3); break;
            case 98: a = new View(3); break;
            case 99: a = new View(3, 0, 772); break;
            case 100: a = new View(3, 0, 650); break;
            case 101: a = new View(3, 0, 498); b = new View(4, 700); break;
            case 102: a = new View(3, 0, 256); b = new View(4, 257, 920, 81, 48, 102); break;
            case 103: a = new View(4); break;
            case 104: a = new View(4); break;
            case 129: a = new View(4); break;
            case 130: a = new View(4); break;
            case 131: a = new View(4); break;
            case 132: a = new View(4); break;
            case 133: a = new View(4, 0, 783); break;
            case 134: a = new View(4, 0, 622); break;
            case 135: a = new View(4, 0, 462); b = new View(5, 616); break;
            case 136: a = new View(4, 0, 178); b = new View(5, 179, 915, 90, 33, 136); break;
            case 137: a = new View(5, 90, 915, 100, 6); break;
            case 138: a = new View(5); break;
            case 162: a = new View(5); break;
            case 163: a = new View(5); break;
            case 164: a = new View(5); break;
            case 165: a = new View(5, 0, 846); break;
            case 166: a = new View(5, 0, 742); break;
            case 167: a = new View(5, 0, 550); b = new View(6, 817); break;
            case 168: a = new View(5, 0, 376); b = new View(6, 440, 915, 89, 22, 168); break;
            case 169: a = new View(6, 145, 915, 96, 20, 169); break;
            case 170: a = new View(6); break;
        }
    }

    // 按当前真正显示的 Sprite 决定纸面文字。倒翻收尾会校正一次画面，仅按目标页码排字会短暂串页。
    internal void Sync()
    {
        if (!paper) return;
        var current=paper.sprite;
        if (ReferenceEquals(shown,current)) return;
        shown=current;
        GetViews(Key(current),out first,out second);
        for (int i=1;i<=6;i++)
        {
            var label=labels[i];
            if (i==first.page || i==second.page)
            {
                label.Place(i==first.page ? first : second);
                if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);
            }
            else if(label.gameObject.activeSelf) label.gameObject.SetActive(false);
        }
        paper.SetVerticesDirty();
    }

    private void LateUpdate() { Sync(); }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || !paper || !shown || !ReferenceEquals(paper.sprite,shown) || vh.currentVertCount!=4) return;
        // Untrimmed simple Image, full-range UV. Read back its pixel-adjusted geometry.
        var v=UIVertex.simpleVert;
        vh.PopulateUIVertex(ref v,0);
        Vector3 min=v.position;
        vh.PopulateUIVertex(ref v,2);
        Vector3 max=v.position;
        var rect=Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        if (rect.width<=0 || rect.height<=0) return;
        DrawPaper(vh,first,rect);
        DrawPaper(vh,second,rect);
    }

    private static void DrawPaper(VertexHelper vh,View view,Rect r)
    {
        switch(view.mask)
        {
            case 1: Paper(vh, view, r, 120, 724, 803, 976, 672, 710, 12); break;
            case 2: Paper(vh, view, r, 1098, 41, 1687, 353, 383, 415, 12); Paper(vh, view, r, 1040, 616, 1810, 955, 556, 588, 14); break;
            case 3: Paper(vh, view, r, 115, 700, 876, 936, 964, 993, 9); break;
            case 4: Paper(vh, view, r, 92, 761, 863, 947, 692, 729, 16); break;
            case 5: Paper(vh, view, r, 125, 765, 840, 1008, 749, 755, 8); break;
            case 6: Paper(vh, view, r, 776, 646, 863, 724, 633, 641, 2); Paper(vh, view, r, 99, 724, 878, 901, 927, 949, 3); break;
            case 62: Paper(vh, view, r, 702, -5, 945, 353, 382, 420, 12); Paper(vh, view, r, 704, 580, 1113, 954, 451, 504, 11); break;
            case 63: Paper(vh, view, r, 522, -5, 597, 346, 388, 421, 11); Paper(vh, view, r, 520, 556, 695, 961, 441, 484, 12); break;
            case 64: Paper(vh, view, r, 301, 709, 880, 969, 980, 992, 8); break;
            case 102: Paper(vh, view, r, 250, 755, 866, 990, 693, 720, 14); break;
            case 136: Paper(vh, view, r, 190, 776, 854, 1035, 768, 774, 7); break;
            case 168: Paper(vh, view, r, 776, 646, 863, 724, 633, 641, 2); Paper(vh, view, r, 431, 728, 878, 902, 927, 949, 2); break;
            case 169: Paper(vh, view, r, 776, 646, 863, 724, 633, 641, 2); Paper(vh, view, r, 167, 728, 878, 933, 948, 966, 2); break;
        }
    }

    // Opaque centre and a narrow feather outside the old ink. No feather across the fold.
    private static void Paper(VertexHelper vh,View view,Rect r,float l,float t,float x2,float y2,
        float sampleA,float sampleB,float edge)
    {
        if (x2<=view.left || l>=view.right) return;
        int start=vh.currentVertCount;
        float x0=Mathf.Max(l-edge,view.left), x3=Mathf.Min(x2+edge,view.right);
        float x1=Mathf.Max(l,view.left),xr=Mathf.Min(x2,view.right);
        for (int j=0;j<4;j++)
        {
            float y=j==0 ? Mathf.Max(0,t-edge) : j==1 ? Mathf.Max(0,t) : j==2 ? y2 : y2+edge;
            float sy=Mathf.Lerp(sampleA,sampleB,Mathf.InverseLerp(t,y2,y));
            for(int i=0;i<4;i++)
            {
                float x=i==0 ? x0 : i==1 ? x1 : i==2 ? xr : x3;
                bool transparent=(i==0 && x0<x1)||(i==3 && x3>xr)||(j==0 && t>0)||j==3;
                var uv=new Vector2(x/1920f,1f-sy/1080f);
                var pos=new Vector3(r.xMin+r.width*x/1920f,r.yMax-r.height*y/1080f,0);
                vh.AddVert(pos,new Color32(255,255,255,(byte)(transparent ? 0 : 255)),uv);
                if(i>0 && j>0)
                {
                    int k=start+j*4+i;
                    vh.AddTriangle(k-5,k-4,k);
                    vh.AddTriangle(k-5,k,k-1);
                }
            }
        }
    }
}

[AddComponentMenu("")]
public sealed class GardenBookType08 : Text
{
    internal const int Em=64;
    private struct Line
    {
        internal string words;
        internal int x,y,size;
        internal Line(string text,int x,int y,int size)
        { words=text; this.x=x; this.y=y; this.size=size; }
    }
    private static readonly Line[][] Layout={
        new[] { new Line("墙往门里一立，", 464, 772, 58), new Line("看不见的那半个园子，", 464, 849, 58), new Line("格外惹人惦记。", 464, 926, 58) },
        new[] { new Line("一廊两院", 1390, 124, 102), new Line("各有风光", 1390, 265, 102), new Line("和朋友分走廊的两边。", 1422, 682, 60), new Line("走出几步，隔着花窗，", 1422, 789, 60), new Line("恰巧又打了个照面。", 1422, 896, 60) },
        new[] { new Line("你倚着亭栏看对岸。", 474, 741, 55), new Line("对岸的人望过来，", 474, 811, 55), new Line("亭子和你正好凑成一景。", 474, 881, 55) },
        new[] { new Line("本想拍门里的垂柳，", 467, 811, 59), new Line("倒叫一只猫抢了镜。", 467, 898, 59) },
        new[] { new Line("数数草地上的光斑，", 480, 805, 57), new Line("猜得出墙上开了", 480, 882, 57), new Line("什么花样吗？", 480, 959, 57) },
        new[] { new Line("玉泉山远在园外，", 490, 761, 56), new Line("塔尖恰好落在这一页。", 490, 844, 56) }
    };
    private GardenBookPaper08.View view;
    internal void Place(GardenBookPaper08.View next)
    {
        if (next.page==view.page && next.left==view.left && next.right==view.right &&
            next.mask==view.mask && next.percent==view.percent && next.bend==view.bend) return;
        view=next;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if(!font || view.page==0) return;
        // Unity tracks rebuilds of this dynamic Font for all enabled Text objects.
        font.RequestCharactersInTexture(text,Em,FontStyle.Normal);
        Rect r=GetPixelAdjustedRect();
        Color32 ink=color;
        foreach (var row in Layout[view.page-1])
        {
            float scale=row.size/(float)Em;
            float pen=row.x-.5f*row.words.Length*row.size;
            // Optical centring of an end stop, without changing the stored text.
            char last=row.words[row.words.Length-1];
            if(last=='，'||last=='。')pen+=row.size*.25f;
            float baseY=row.y+row.size*.37f;
            for (int i=0;i<row.words.Length;i++,pen+=row.size)
            {
                if(!font.GetCharacterInfo(row.words[i],out var q,Em,FontStyle.Normal)) continue;
                float x0=pen+scale*q.minX, x1=pen+scale*q.maxX;
                float a=view.X(x0), b=view.X(x1);
                if(b<=view.left || a>=view.right || b<=a) continue;
                float u=Mathf.Clamp01((view.left-a)/(b-a)), v=Mathf.Clamp01((view.right-a)/(b-a));
                float xL=Mathf.Lerp(a,b,u),xR=Mathf.Lerp(a,b,v);
                float yL=baseY+view.Y(Mathf.Lerp(x0,x1,u)),yR=baseY+view.Y(Mathf.Lerp(x0,x1,v));
                float top=scale*q.maxY, bottom=scale*q.minY;
                int j=vh.currentVertCount;
                Add(vh,r,xL,yL-top,ink,Vector2.Lerp(q.uvTopLeft,q.uvTopRight,u));
                Add(vh,r,xR,yR-top,ink,Vector2.Lerp(q.uvTopLeft,q.uvTopRight,v));
                Add(vh,r,xR,yR-bottom,ink,Vector2.Lerp(q.uvBottomLeft,q.uvBottomRight,v));
                Add(vh,r,xL,yL-bottom,ink,Vector2.Lerp(q.uvBottomLeft,q.uvBottomRight,u));
                vh.AddTriangle(j,j+1,j+2);
                vh.AddTriangle(j,j+2,j+3);
            }
        }
    }
    private static void Add(VertexHelper vh, Rect r,float x,float y, Color32 tint,Vector2 uv)
    {
        vh.AddVert(new Vector3(r.xMin+x*(r.width/1920f),r.yMax-y*(r.height/1080f),0f),tint,uv);
    }
}
