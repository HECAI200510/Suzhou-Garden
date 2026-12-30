using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A scene-local sheet. It never starts a visit, creates a camera, or pauses the clock.
[DefaultExecutionOrder(-9500)]
public sealed class GardenScrollView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    const string Root = "GardenScroll/";
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
    const string Edition = "Touch";
#else
    const string Edition = "PC";
#endif
    static GardenScrollView current;
    static int closedFrame = -1;
    static int lastVisitPage = 1;
    static bool waitForArrows;
    static bool ArrowHeld => Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow) ||
        Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow);
    internal static bool UsingArrows
    {
        get
        {
            if (waitForArrows && !ArrowHeld) waitForArrows=false;
            return waitForArrows;
        }
    }
    public static bool IsOpen => current;
    public static bool WorldOpen => current && current.inGarden;
    public static bool BlocksInput => current || closedFrame == Time.frameCount;
    public static bool InIndex => current && current.index;
    public static int PageNumber => current ? current.ordinal : 0;
    public static int PageCount => current ? current.keys.Length : 0;
    public static string PageKey => current ? current.index ? "Index" : current.keys[current.ordinal-1] : "";
    public static bool HelpKey => Input.GetKeyDown(KeyCode.F1) || (Input.GetKeyDown(KeyCode.Slash) &&
        (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)));

    StartPanel menu;
    EventSystem events;
    GameObject selection;
    bool navigation, menuInteractable, menuRaycasts, inGarden, index, ready;
    int ordinal, lastAction = -1, focus, finger = int.MinValue;
    string[] keys;
    readonly int[] starts = new int[9];
    RectTransform sheet, chapters;
    RawImage picture;
    Texture2D texture;
    GardenScrollMark position;
    Button prev, next, contents, back;
    readonly Button[] choices = new Button[9];

    internal static void ResetVisit()
    {
        lastVisitPage = 1;
        if (current) Close();
        waitForArrows=false;
    }

    // 从标题页和园内问号打开的是同一卷书。关闭时应回到来处，打开教学本身不能改变游玩进度。
    public static bool Open(StartPanel panel = null)
    {
        if (BlocksInput || GardenApiSettingsPanel.BlockGameplayInput || GardenUiInput.IsTyping ||
            (GardenJournal.Instance && GardenJournal.Instance.IsResuming)) return false;
        if (panel)
        {
            if (GardenUiInput.Playing || !panel.isActiveAndEnabled || panel.isHide ||
                !panel.group || !panel.group.interactable) return false;
        }
        else if (!GardenUiInput.Exploring) return false;

        var layer = GardenPaper.Layer(null,"TutorialPanel",540,false);
        var view = layer.gameObject.AddComponent<GardenScrollView>();
        view.inGarden = !panel;
        view.menu = panel;
        if (!panel && !GardenUiInput.Begin(view,true))
        {
            Destroy(layer.gameObject);
            return false;
        }
        current = view;
        try
        {
            view.events = EventSystem.current;
            if (view.events)
            {
                view.selection = view.events.currentSelectedGameObject;
                view.navigation = view.events.sendNavigationEvents;
                view.events.sendNavigationEvents = false;
                view.events.SetSelectedGameObject(null);
            }
            if (panel)
            {
                view.menuInteractable = panel.group.interactable;
                view.menuRaycasts = panel.group.blocksRaycasts;
                panel.group.interactable = panel.group.blocksRaycasts = false;
                panel.group.alpha=0;
            }
            view.ReadTables();
            view.Build(layer);
            view.Show(panel ? 1 : Mathf.Clamp(lastVisitPage,1,view.keys.Length),false);
            view.ready = true;
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("GardenScroll open: " + ex.Message);
            Close();
            return false;
        }
    }

    static string[] Lines(string key)
    {
        var table = Resources.Load<TextAsset>(Root+key);
        if (!table) throw new InvalidOperationException(Root+key);
        try
        {
            var lines = table.text.TrimStart('\uFEFF').Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            for (int i=0;i<lines.Length;i++) lines[i] = lines[i].Trim();
            return lines;
        }
        finally { Resources.UnloadAsset(table); }
    }

    void ReadTables()
    {
        keys = Lines(Edition);
        var entries = Lines("IndexStarts");
        if (entries.Length != starts.Length) throw new InvalidOperationException("IndexStarts length");
        for (int i=0;i<entries.Length;i++)
        {
            if (!int.TryParse(entries[i],out starts[i]) || starts[i] > keys.Length ||
                (i==0 ? starts[i]!=1 : starts[i]<=starts[i-1]))
                throw new InvalidOperationException("IndexStarts row "+(i+1));
        }
    }

    // 一卷只复用一张解码纹理。读完便释放页图的 TextAsset，后续按需载入，避免手机同时保留整册像素。
    void Bind(string key)
    {
        var data = Resources.Load<TextAsset>(Root+key);
        if (!data) throw new InvalidOperationException(Root+key);
        try
        {
            if (!texture) texture = new Texture2D(2,2,TextureFormat.RGB24,false);
            if (!ImageConversion.LoadImage(texture,data.bytes,true) || 
                !((texture.width==1280 && texture.height==720) || (texture.width==1600 && texture.height==900)))
                throw new InvalidOperationException("Invalid sheet "+key);
            texture.name = Root+key;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            picture.texture = texture;
            picture.SetMaterialDirty();
        }
        finally { Resources.UnloadAsset(data); }
    }

    void Build(RectTransform layer)
    {
        // Opaque outside the page as well. The title, labels and pause button must never show through.
        GardenPaper.Fill(GardenPaper.Box(layer,"Matte",0,0,0,0,new Color(.095f,.195f,.176f,1),true).rectTransform);
        sheet = GardenPaper.Rect(layer,"Sheet",0,0,1600,900);
        picture = GardenPaper.Rect(sheet,"Page",0,0,1600,900).gameObject.AddComponent<RawImage>();
        picture.raycastTarget = true;
        prev = Mark("Previous",GardenScrollMark.Kind.Left,344,829,()=>GoTo(ordinal-1));
        next = Mark("Next",GardenScrollMark.Kind.Right,1256,829,()=>GoTo(ordinal+1));
        contents = Mark("Index",GardenScrollMark.Kind.Grid,131,829,Toggle);
        back = Mark("Back",GardenScrollMark.Kind.Back,131,829,Toggle);
        Mark("Close",GardenScrollMark.Kind.Close,1530,65,Close);
        position = GardenPaper.Rect(sheet,"Position",0,-379,752,56).gameObject.AddComponent<GardenScrollMark>();
        position.shape = GardenScrollMark.Kind.Steps;
        position.raycastTarget = false;
        chapters = GardenPaper.Rect(sheet,"Chapters",0,0,1600,900);
        for (int i=0;i<choices.Length;i++)
        {
            int slot = i;
            var tile = GardenPaper.Box(chapters,(i+1).ToString("00"),360+440*(i%3)-800,
                450-(227+204*(i/3)),440,204,Color.white,true);
            var button = choices[i] = tile.gameObject.AddComponent<Button>();
            button.targetGraphic = tile;
            GardenUiMotion.Attach(button.gameObject);
            button.navigation = new Navigation { mode=Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = Color.clear;
            colors.highlightedColor = new Color(.22f,.43f,.34f,.09f);
            colors.selectedColor = new Color(.13f,.33f,.26f,.17f);
            colors.pressedColor = new Color(.39f,.2f,.08f,.22f);
            colors.fadeDuration = 0;
            button.colors = colors;
            button.onClick.AddListener(()=>Choose(slot));
        }
        Fit();
        Canvas.preWillRenderCanvases+=Fit;
    }

    Button Mark(string id,GardenScrollMark.Kind shape,float x,float y,UnityEngine.Events.UnityAction onClick)
    {
        var rect = GardenPaper.Rect(sheet,id,x-800,450-y,120,112);
        var symbol = rect.gameObject.AddComponent<GardenScrollMark>();
        symbol.shape = shape;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = symbol;
        GardenUiMotion.Attach(button.gameObject);
        button.navigation = new Navigation { mode=Navigation.Mode.None };
        var colors = button.colors;
        colors.highlightedColor = new Color(.8f,.92f,.81f,1f);
        colors.pressedColor = new Color(.64f,.79f,.7f,1f);
        colors.disabledColor = new Color(1,1,1,.3f);
        button.colors = colors;
        button.onClick.AddListener(onClick);
        return button;
    }

    void Fit()
    {
        var rect = ((RectTransform)transform).rect;
        var safe = Screen.safeArea;
        if (Screen.width<=0 || Screen.height<=0 || rect.width<=0 || rect.height<=0) return;
        if (safe.width<1 || safe.height<1) safe = new Rect(0,0,Screen.width,Screen.height);
        float u = rect.width/Screen.width, v = rect.height/Screen.height;
        var centre = new Vector2(safe.center.x*u-rect.width*.5f,safe.center.y*v-rect.height*.5f);
        var scale = Vector3.one*Mathf.Min(safe.width*u/1600,safe.height*v/900);
        if (sheet.anchoredPosition!=centre) sheet.anchoredPosition=centre;
        if (sheet.localScale!=scale) sheet.localScale=scale;
    }

    // 传入的页码从 1 起算。目录使用独立图片键 Index，九个章节的跳转表另存为 IndexStarts。
    void Show(int page,bool directory)
    {
        Bind(directory ? "Index" : keys[page-1]);
        ordinal=page;
        index=directory;
        lastAction=Time.frameCount;
        finger=int.MinValue;
        if(events && events.currentSelectedGameObject) events.SetSelectedGameObject(null);
        prev.gameObject.SetActive(!index);
        next.gameObject.SetActive(!index);
        position.gameObject.SetActive(!index);
        contents.gameObject.SetActive(!index);
        back.gameObject.SetActive(index);
        chapters.gameObject.SetActive(index);
        prev.interactable=ordinal>1;
        next.interactable=ordinal<keys.Length;
        if (index)
        {
            focus=0;
            for(int i=1;i<starts.Length;i++) if(starts[i]<=ordinal)focus=i;
        }
        else
        {
            position.SetPage(ordinal,keys.Length);
            if (inGarden) lastVisitPage=ordinal;
        }
    }

    // 连按、点按和拖动可能在同一帧结束。统一在这个入口确认翻页，别再从触屏回调单独递增页码。
    void Navigate(int page,bool directory)
    {
        if (!ready || current!=this || lastAction==Time.frameCount || page<1 || page>keys.Length ||
            (page==ordinal && directory==index))return;
        try { Show(page,directory); }
        catch(Exception ex)
        {
            Debug.LogError("GardenScroll read: "+ex.Message);
            Close();
        }
    }

    public static void GoTo(int page)
    {
        if(current && !current.index)current.Navigate(page,false);
    }
    void Toggle() => Navigate(ordinal,!index);
    void Choose(int slot) { if(index)Navigate(starts[slot],false); }

    void Update()
    {
        if(!ready)return;
        if(inGarden ? !GardenUiInput.OwnedBy(this) : !menu || menu.isHide || !menu.isActiveAndEnabled)
        { Close(); return; }
        Fit();
        if(Time.frameCount==lastAction)return;
        if(HelpKey) { Close();return; }
        if(Input.GetKeyDown(KeyCode.Escape))
        {
            if(index) Toggle(); else Close();
            return;
        }
        if(Input.GetKeyDown(KeyCode.Tab))
        {
            Toggle();
            if(InIndex && events)events.SetSelectedGameObject(choices[focus].gameObject);
            return;
        }
        bool left=Input.GetKeyDown(KeyCode.LeftArrow),right=Input.GetKeyDown(KeyCode.RightArrow);
        bool enter=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)||Input.GetKeyDown(KeyCode.Space);
        if(index)
        {
            if(enter){Choose(focus);return;}
            int dx=left ? -1 : right ? 1 : 0;
            int dy=Input.GetKeyDown(KeyCode.UpArrow) ? -1 : Input.GetKeyDown(KeyCode.DownArrow) ? 1 : 0;
            if(dx!=0 || dy!=0)
            {
                focus=3*Mathf.Clamp(focus/3+dy,0,2)+Mathf.Clamp(focus%3+dx,0,2);
                if(events)events.SetSelectedGameObject(choices[focus].gameObject);
            }
            return;
        }
        if(Input.GetKeyDown(KeyCode.Home))GoTo(1);
        else if(Input.GetKeyDown(KeyCode.End))GoTo(keys.Length);
        else if(left || Input.GetKeyDown(KeyCode.PageUp))GoTo(ordinal-1);
        else if(right || enter || Input.GetKeyDown(KeyCode.PageDown))GoTo(ordinal+1);
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if(!index && e.pointerPressRaycast.gameObject==picture.gameObject && finger==int.MinValue)
            finger=e.pointerId;
    }
    public void OnDrag(PointerEventData e) { }
    public void OnEndDrag(PointerEventData e)
    {
        if(e.pointerId!=finger)return;
        finger=int.MinValue;
        var d=e.position-e.pressPosition;
        if(!index && Mathf.Abs(d.x)>Mathf.Max(Mathf.Abs(d.y),Mathf.Min(Screen.width,Screen.height)*.09f))
            GoTo(ordinal+(d.x<0 ? 1 : -1));
    }
    void OnApplicationFocus(bool focused){finger=int.MinValue;lastAction=Time.frameCount;}

    // 收卷后要解除图片绑定、清理本次阅读的资源，并让同帧的余下输入失效。
    public static void Close()
    {
        if(!current)return;
        var host=current.gameObject;
        host.SetActive(false);
        Destroy(host);
    }
    void OnDisable()
    {
        if(current!=this)return;
        ready=false;
        current=null;
        closedFrame=Time.frameCount;
        Canvas.preWillRenderCanvases-=Fit;
        if(inGarden)
        {
            // A held navigation arrow also drives the legacy locomotion axes.
            waitForArrows=ArrowHeld;
            GardenUiInput.End(this);
        }
        else if(menu && !menu.isHide && menu.group)
        {
            menu.group.alpha=1;
            menu.group.interactable=menuInteractable;
            menu.group.blocksRaycasts=menuRaycasts;
        }
        if(events)
        {
            events.sendNavigationEvents=navigation;
            if(selection && selection.activeInHierarchy && !events.alreadySelecting)
                events.SetSelectedGameObject(selection);
        }
        if(picture)picture.texture=null;
        if(texture)Destroy(texture);
    }
}
