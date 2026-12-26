using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public static class GardenPaper
{
    public static readonly Color Paper = new Color(.969f, .947f, .872f, .993f);
    public static readonly Color Ink = new Color(.102f, .196f, .163f);
    public static readonly Color Jade = new Color(.138f, .292f, .242f);
    public static readonly Color Gold = new Color(.695f, .51f, .268f);
    public static readonly Color Seal = new Color(.62f, .235f, .164f);
    public static readonly Color Mist = new Color(.036f, .080f, .065f, .76f);
    private static TMP_FontAsset font;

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
        var label = Rect(parent,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = Font;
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
        var image = Box(parent,name,x,y,w,h, quiet ? new Color(.865f,.861f,.781f) : Jade,true,true);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);
        var colors = button.colors;
        colors.highlightedColor = new Color(.93f,.90f,.76f);
        colors.pressedColor = new Color(.81f,.74f,.59f);
        colors.disabledColor = new Color(1,1,1,.36f);
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        Text(image.transform,"Label",value,0,0,w-4,h,21,quiet ? Ink : Paper);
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
        var box = Box(parent, "Hint", 0, 70, width, 52, new Color(.06f,.15f,.13f,.93f),false,true);
        box.rectTransform.anchorMin = box.rectTransform.anchorMax = new Vector2(.5f,0);
        Box(box.transform,"Gold rule",0,25,width-18,1.5f,Gold);
        return Text(box.transform,"Action",value,0,0,width-12,48,23,Paper);
    }
}
