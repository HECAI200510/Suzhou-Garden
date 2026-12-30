using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

[AddComponentMenu("")]
public sealed class GardenPaper : Image
{
    public static readonly Color Paper = new Color(.969f, .947f, .872f, .993f);
    public static readonly Color Ink = new Color(.102f, .196f, .163f);
    public static readonly Color Jade = new Color(.138f, .292f, .242f);
    public static readonly Color Gold = new Color(.695f, .51f, .268f);
    public static readonly Color Seal = new Color(.62f, .235f, .164f);
    public static readonly Color Mist = new Color(.036f, .080f, .065f, .76f);
    private static TMP_FontAsset font;

    // Keep all public factories static. Only the hand-painted Image instances use this state.
    // All marks share the start button texture and one thin-line variant of its material.
    private static Texture2D source;
    private static Material liner;
    private Texture2D paint;
    private bool fullStop, gateReturn;

    private static bool HasBrush()
    {
        if (source && liner) return true;
        var panelPrefab = Resources.Load<GameObject>("ui/StartPanel");
        var panel = panelPrefab ? panelPrefab.GetComponent<StartPanel>() : null;
        var image = panel && panel.start ? panel.start.image : null;
        var sprite = image ? image.sprite : null;
        if (!sprite || sprite.packed || sprite.name != "图层 3_1") return false;
        var tex = sprite.texture;
        var border = image.material;
        if (!tex || tex.name != "图层 3" || tex.width * 9 != tex.height * 16 ||
            !border || !border.shader || !border.shader.isSupported ||
            border.shader.name != "Garden/UI White Outline") return false;
        source = tex;
        // Adapt the original three-source-pixel line to smaller lettering, without touching the menu.
        if (!liner)
        {
            liner = new Material(border) { name="Garden paper outline", hideFlags=HideFlags.HideAndDontSave };
            liner.SetFloat("_OutlineWidth",1.38f*tex.width/1920f);
            liner.SetColor("_OutlineColor",new Color(1,.982f,.927f,.94f));
        }
        return true;
    }

    public override Texture mainTexture => paint ? paint : base.mainTexture;

    private static Image Wash(Transform parent,string name,float x,float y,float w,float h,
        Color tint,bool input,bool dot = false)
    {
        var result = Rect(parent,name,x,y,w,h).gameObject.AddComponent<GardenPaper>();
        result.paint = source;
        result.material = liner;
        result.color = tint;
        result.raycastTarget = input;
        result.fullStop = dot;
        result.gateReturn = name=="Resume visit";
        result.SetAllDirty();
        return result;
    }

    private static void Segment(VertexHelper mesh,float left,float bottom,float right,float top,
        float x0,float y0,float x1,float y1,Color32 tint,float riseLeft=0,float riseRight=0)
    {
        var i = mesh.currentVertCount;
        mesh.AddVert(new Vector3(left,bottom+riseLeft),tint,new Vector2(x0/1920,1-y1/1080));
        mesh.AddVert(new Vector3(left,top+riseLeft),tint,new Vector2(x0/1920,1-y0/1080));
        mesh.AddVert(new Vector3(right,top+riseRight),tint,new Vector2(x1/1920,1-y0/1080));
        mesh.AddVert(new Vector3(right,bottom+riseRight),tint,new Vector2(x1/1920,1-y1/1080));
        mesh.AddTriangle(i,i+1,i+2);
        mesh.AddTriangle(i,i+2,i+3);
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        if (!paint) { base.OnPopulateMesh(mesh); return; }
        mesh.Clear();
        var r = GetPixelAdjustedRect();
        if (r.width <= 0 || r.height <= 0) return;
        var original=r;
        if(gateReturn)r=new Rect(-66,-13,164,31);
        // Only the clean ends of the original mint stroke. The middle strip is also
        // clear of the calligraphy, including the outline's sampling radius.
        float edge = Mathf.Min(r.width*.15f,r.height*.43f);
        float left = r.xMin + edge, right = r.xMax - edge;
        Color32 tint = color;
        float lift = Mathf.Min(Mathf.Min(1.7f,r.height*.034f),r.width*.011f);
        float foot = r.yMin+lift, head = r.yMax-lift;
        float a = left+(right-left)*.28f, b = left+(right-left)*.67f;
        Segment(mesh,r.xMin,foot,left,head,1443,558,1460,592,tint,-lift,-lift*.61f);
        Segment(mesh,left,foot,a,head,1460,558,1461,592,tint,-lift*.61f,.23f*lift);
        Segment(mesh,a,foot,b,head,1461,558,1462,592,tint,.23f*lift,-.08f*lift);
        Segment(mesh,b,foot,right,head,1462,558,1463,592,tint,-.08f*lift,.96f*lift);
        Segment(mesh,right,foot,r.xMax,head,1604,558,1623,592,tint,.96f*lift,.6f*lift);
        if (fullStop)
        {
            float cx = r.xMin + Mathf.Min(27f,r.width*.144f), cy = r.center.y;
            float half = Mathf.Min(9f,r.height*.17f);
            if(gateReturn){cx=original.center.x-93f;cy=original.center.y+4;half=15f;}
            Segment(mesh,cx-half,cy-half,cx+half,cy+half,1399,547,1438,585,tint);
        }
    }

    public static TMP_FontAsset Font
    {
        get
        {
            if (font) return font;
            var npc = Object.FindObjectOfType<Maomao>(true);
            var original = npc && npc.npcText ? npc.npcText.font : TMP_Settings.defaultFontAsset;
            font = GardenDialoguePresentation.ResolveSongFont(original);
            return font;
        }
    }

    public static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
        r.anchoredPosition = new Vector2(x,y);
        r.sizeDelta = new Vector2(w,h);
        return r;
    }

    public static void Fill(RectTransform r, float padding = 0)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.one * padding;
        r.offsetMax = -Vector2.one * padding;
    }

    public static RectTransform Layer(Transform parent, string name, int order, bool shade)
    {
        var r = Rect(parent, name, 0, 0, 0, 0);
        var canvas = r.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = r.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        // Keep the whole card on screen in a 4:3 window and on a wide monitor.
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        r.gameObject.AddComponent<GraphicRaycaster>();
        if (shade) Fill(Box(r, "Shade", 0, 0, 0, 0, Mist, true).rectTransform);
        return r;
    }

    public static Image Box(Transform parent, string name, float x, float y, float w, float h, Color color,
        bool input = false, bool rounded = false)
    {
        var image = Rect(parent,name,x,y,w,h).gameObject.AddComponent<Image>();
        image.raycastTarget = input;
        image.color = color;
        if (rounded)
        {
            image.sprite = GardenDialoguePresentation.RoundedSprite();
            image.type = Image.Type.Sliced;
        }
        return image;
    }

    public static TMP_Text Text(Transform parent,string name,string value,float x,float y,float w,float h,
        float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        // Keep the two existing guides on paper. Only the instruction receives a light wash.
        if ((name == "Current tip" || name == "Instruction") && HasBrush())
            Wash(parent,"Guide wash",x,y-size*.21f,Mathf.Min(w*.84f,size*12.5f),size*.86f,
                new Color(1,1,1,.29f),false);
        var label = Rect(parent,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = Font;
        if (name == "Title" || name == "Label" || name == "Item name" || name == "Name" || name == "Action")
            GardenLettering.Heading(label);
        label.fontSize = size;
        label.alignment = alignment;
        label.color = color;
        label.raycastTarget = false;
        label.richText = false;
        label.text = value;
        label.enableWordWrapping = true;
        return label;
    }

    public static Button Action(Transform parent,string name,string value,float x,float y,float w,float h,
        UnityAction action, bool quiet = false)
    {
        bool brush = HasBrush();
        bool dot = !quiet && w >= 148 && w >= 21*(value?.Length ?? 0)+66;
        Image image = brush
            ? Wash(parent,name,x,y,w,h,new Color(1,1,1,quiet ? .35f : 1f),true,dot)
            : Box(parent,name,x,y,w,h,quiet ? new Color(.865f,.861f,.781f) : Jade,true,true);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);
        var colors = button.colors;
        colors.highlightedColor = new Color(.93f,.90f,.76f);
        colors.pressedColor = brush ? new Color(.88f,.86f,.72f) : new Color(.81f,.74f,.59f);
        colors.disabledColor = new Color(1,1,1,.36f);
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        Color foreground = brush ? new Color(.032f,.077f,.058f) : quiet ? Ink : Paper;
        Text(image.transform,"Label",value,0,0,w-4,h,21,foreground);
        GardenUiMotion.Attach(button.gameObject);
        return button;
    }

    public static ScrollRect Scroll(Transform parent,string name,float x,float y,float w,float h,out RectTransform viewport)
    {
        var box = Box(parent,name,x,y,w,h,Color.clear,true);
        var scroll = box.gameObject.AddComponent<ScrollRect>();
        viewport = Rect(box.transform,"Viewport",0,0,w,h);
        Fill(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 36;
        return scroll;
    }

    public static TMP_Text Hint(Transform parent, string value, float width = 360)
    {
        // Preserve the original height, bottom anchor and direct parent of the TMP label.
        bool brush = HasBrush();
        Image box = brush
            ? Wash(parent,"Hint",0,70,width,52,new Color(.12f,.19f,.23f,.99f),false)
            : Box(parent,"Hint",0,70,width,52,new Color(.06f,.15f,.13f,.93f),false,true);
        box.rectTransform.anchorMin = box.rectTransform.anchorMax = new Vector2(.5f,0);
        if (!brush) Box(box.transform,"Gold rule",0,25,width-18,1.5f,Gold);
        var text = Text(box.transform,"Action",value,0,0,width-(brush ? 36 : 12),48,23,Paper);
        if (brush)
        {
            text.enableAutoSizing = true;
            text.fontSizeMin = 19;
            text.fontSizeMax = 23;
        }
        return text;
    }
}
