// Garden.Touch.v1
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
using Input=GardenTouchInput;
#endif
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class AlbumManager : MonoBehaviour
{
	[Header("相册数据")]
	public List<PhotoData> savedPhotos = new List<PhotoData>();

	[Header("UI 引用")]
	public GameObject albumUIPanel;

	public Transform photoGridParent;

	public GameObject photoPrefab;

	public GameObject fullScreenPanel;

	public RawImage fullScreenImage;

	public Text fullScreenText;

    public static AlbumManager Instance { get; private set; }
    public bool IsOpen { get; private set; }
    private const int Capacity = 6;
    private readonly HashSet<string> collected = new HashSet<string>();
    private readonly Button[] entries = new Button[Capacity];
    private readonly RawImage[] pictures = new RawImage[Capacity];
    private readonly Image[] seals = new Image[Capacity];
    private readonly Texture2D[] loaded = new Texture2D[Capacity];
    private RectTransform layer, index, detail;
    private TMPro.TMP_Text progress, pageLabel, empty, heading, annotation, technique;
    private RawImage mainPhoto;
    private Button previous, next;
    private ScrollRect reading;
    private Scrollbar bar;
    private Texture2D large;
    private int page, selected = -1;

    private void Awake() => Instance = this;
    private void Start()
    {
        if (albumUIPanel) albumUIPanel.SetActive(false);
        if (fullScreenPanel) fullScreenPanel.SetActive(false);
    }

    private void Update()
    {
        if (GardenApiSettingsPanel.BlockGameplayInput) return;
        bool key = Input.GetKeyDown(KeyCode.Tab);
        bool legacy = Input.GetKeyDown(KeyCode.Q) && (!UniversalCamera.Instance ||
            UniversalCamera.Instance.currentMode == UniversalCamera.CameraMode.ThirdPerson);
        if (IsOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (selected >= 0) CloseFullScreen(); else CloseAlbum();
            }
            else if (key || legacy) CloseAlbum();
            else if (Input.GetKeyDown(KeyCode.LeftArrow)) Step(-1);
            else if (Input.GetKeyDown(KeyCode.RightArrow)) Step(1);
            else if (selected < 0 && Input.mouseScrollDelta.y != 0) Step(Input.mouseScrollDelta.y > 0 ? -1 : 1);
            else if (selected >= 0 && (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.UpArrow)))
                reading.verticalNormalizedPosition = Mathf.Clamp01(reading.verticalNormalizedPosition +
                    (Input.GetKey(KeyCode.DownArrow) ? -1 : 1) * Time.unscaledDeltaTime);
            return;
        }
        if (key || legacy) ToggleAlbum();
    }

    // 影册按拍摄顺序收照片，六景进度按题材计数。同一扇漏窗拍两遍，也只占六景中的一项。
    public void SavePhoto(PhotoData photo)
    {
        if (photo == null) return;
        savedPhotos.Add(photo);
        if (PhotoTarget.Technique(photo.photoID) != "园景") collected.Add(photo.photoID);
    }

    public void ToggleAlbum()
    {
        if (IsOpen) { CloseAlbum(); return; }
        if (!GardenUiInput.Playing || GardenUiInput.BlockWorldInput || (Move3D.Active && Move3D.Active.InAir)) return;
        if (!layer) Build();
        if (!GardenUiInput.Begin(this,true,true)) return;
        IsOpen = true;
        page = 0;
        selected = -1;
        layer.gameObject.SetActive(true);
        index.gameObject.SetActive(true);
        detail.gameObject.SetActive(false);
        RefreshPage();
    }

    private void CloseAlbum()
    {
        if (!IsOpen) return;
        IsOpen = false;
        selected = -1;
        layer.gameObject.SetActive(false);
        ReleaseLarge();
        ReleasePage();
        GardenUiInput.End(this);
    }

    private void ReleaseLarge()
    {
        if (mainPhoto) mainPhoto.texture = null;
        if (large) Destroy(large);
        large = null;
    }

    private void ReleasePage()
    {
        for (int i=0;i<Capacity;i++)
        {
            if (pictures[i]) pictures[i].texture = null;
            if (loaded[i]) Destroy(loaded[i]);
            loaded[i] = null;
        }
    }

    private void OnDisable()
    {
        if (IsOpen) CloseAlbum();
    }

    private void OnDestroy()
    {
        ReleasePage();
        ReleaseLarge();
        if (Instance == this) Instance = null;
    }

    private int At(int slot) => savedPhotos.Count - 1 - page*Capacity - slot;

    private void RefreshPage()
    {
        ReleasePage();
        progress.text = "六景 " + collected.Count + "/6";
        int n = Mathf.CeilToInt(savedPhotos.Count/(float)Capacity);
        previous.gameObject.SetActive(n > 1);
        next.gameObject.SetActive(n > 1);
        previous.interactable = page > 0;
        next.interactable = page + 1 < n;
        pageLabel.text = n > 1 ? (page+1) + "/" + n : "";
        empty.gameObject.SetActive(n == 0);
        for (int i=0;i<Capacity;i++)
        {
            int k = At(i);
            entries[i].gameObject.SetActive(k>=0);
            if (k<0) continue;
            var photo = savedPhotos[k];
            pictures[i].texture = loaded[i] = photo.Decode(false);
            Fit(pictures[i],photo.Aspect,386,222);
            seals[i].color = new Color(.61f,.19f,.105f,.95f);
            entries[i].gameObject.name = "查看" + photo.title;
        }
    }

    private static void Fit(RawImage image,float aspect,float width,float height)
    {
        aspect = Mathf.Max(.05f,aspect);
        image.rectTransform.sizeDelta = new Vector2(Mathf.Min(width,height*aspect),Mathf.Min(height,width/aspect));
    }

    private void Step(int delta)
    {
        if (selected >= 0)
        {
            int i = selected - delta;
            if (i>=0 && i<savedPhotos.Count) ShowFullScreen(savedPhotos[i]);
            return;
        }
        int target = page + delta;
        if (target < 0 || target * Capacity >= savedPhotos.Count) return;
        page = target;
        RefreshPage();
    }

    public void ShowFullScreen(PhotoData data)
    {
        if (!IsOpen || data == null) return;
        int i = savedPhotos.IndexOf(data);
        if (i < 0) return;
        selected = i;
        ReleaseLarge();
        index.gameObject.SetActive(false);
        detail.gameObject.SetActive(true);
        mainPhoto.texture = large = data.Decode(true);
        Fit(mainPhoto,data.Aspect,854,620);
        heading.text = data.title;
        technique.text = PhotoTarget.Technique(data.photoID);
        annotation.text = data.annotation;
        annotation.rectTransform.sizeDelta = new Vector2(0,Mathf.Max(492,annotation.GetPreferredValues(
            data.annotation,reading.viewport.rect.width > 0 ? reading.viewport.rect.width : 414,Mathf.Infinity).y + 18));
        Canvas.ForceUpdateCanvases();
        reading.StopMovement();
        reading.verticalNormalizedPosition = 1;
        bar.gameObject.SetActive(annotation.rectTransform.rect.height > reading.viewport.rect.height + 1);
    }

    public void CloseFullScreen()
    {
        if (!IsOpen || selected < 0) return;
        int targetPage = (savedPhotos.Count-1-selected)/Capacity;
        ReleaseLarge();
        selected = -1;
        detail.gameObject.SetActive(false);
        index.gameObject.SetActive(true);
        if (targetPage != page) { page = targetPage; RefreshPage(); }
    }

    private void Build()
    {
        layer = GardenPaper.Layer(transform,"Garden album",140,true);
        layer.gameObject.SetActive(false);
        index = GardenPaper.Box(layer,"Album",0,0,1430,800,GardenPaper.Paper,true,true).rectTransform;
        GardenPaper.Box(index,"Binding",-674,0,2,754,GardenPaper.Gold);
        GardenPaper.Text(index,"Title","影册",-572,333,158,62,39,GardenPaper.Ink);
        progress = GardenPaper.Text(index,"Collection","",-387,332,160,47,23,GardenPaper.Jade);
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        GardenPaper.Action(index,"Close album","返回",560,333,178,72,CloseAlbum,true);
#else
        GardenPaper.Action(index,"Close album","返回",560,333,178,51,CloseAlbum,true);
#endif
        GardenPaper.Box(index,"Rule",8,282,1290,1.5f,GardenPaper.Gold);
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        empty = GardenPaper.Text(index,"First photo","点相机取景，再点快门",0,0,680,80,30,GardenPaper.Jade);
#else
        empty = GardenPaper.Text(index,"First photo","R 取景，左键拍摄",0,0,680,80,30,GardenPaper.Jade);
#endif
        for (int i=0;i<Capacity;i++)
        {
            int slot = i;
            var panel = GardenPaper.Box(index,"Photo " + (i+1), (i%3-1)*434+8,132-(i/3)*280,402,239,
                new Color(.82f,.81f,.73f),true);
            entries[i] = panel.gameObject.AddComponent<Button>();
            entries[i].targetGraphic = panel;
            entries[i].onClick.AddListener(()=>{int k=At(slot); if(k>=0)ShowFullScreen(savedPhotos[k]);});
            pictures[i] = GardenPaper.Rect(panel.transform,"Print",0,0,386,222).gameObject.AddComponent<RawImage>();
            pictures[i].raycastTarget = false;
            seals[i] = GardenPaper.Box(panel.transform,"Paper corner",174,-95,18,18,GardenPaper.Seal);
            GardenUiMotion.Attach(panel.gameObject);
        }
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        previous = GardenPaper.Action(index,"Previous page","←",-114,-331,102,75,()=>Step(-1),true);
#else
        previous = GardenPaper.Action(index,"Previous page","←",-98,-331,66,43,()=>Step(-1),true);
#endif
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        next = GardenPaper.Action(index,"Next page","→",114,-331,102,75,()=>Step(1),true);
#else
        next = GardenPaper.Action(index,"Next page","→",98,-331,66,43,()=>Step(1),true);
#endif
        pageLabel = GardenPaper.Text(index,"Page","",0,-331,118,44,21,GardenPaper.Ink);

        detail = GardenPaper.Box(layer,"Reading",0,0,1470,795,GardenPaper.Paper,true,true).rectTransform;
        GardenPaper.Box(detail,"Photo mount",-264,0,882,656,new Color(.121f,.166f,.143f));
        mainPhoto = GardenPaper.Rect(detail,"Photograph",-264,0,844,590).gameObject.AddComponent<RawImage>();
        mainPhoto.raycastTarget = false;
        heading = GardenPaper.Text(detail,"Name","",427,293,315,68,38,GardenPaper.Ink,TMPro.TextAlignmentOptions.MidlineLeft);
        technique = GardenPaper.Text(GardenPaper.Box(detail,"Seal",246,291,44,73,GardenPaper.Seal).transform,
            "Composition","",0,0,29,68,22,GardenPaper.Paper);
        GardenPaper.Box(detail,"Rule",454,235,466,2,GardenPaper.Gold);
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        GardenPaper.Action(detail,"Back to album","返回",621,296,120,70,CloseFullScreen,true);
#else
        GardenPaper.Action(detail,"Back to album","返回",621,296,120,50,CloseFullScreen,true);
#endif
        reading = GardenPaper.Scroll(detail,"Annotation",441,-33,431,492,out var viewport);
        annotation = GardenPaper.Text(viewport,"Garden essay","",0,0,0,492,24,GardenPaper.Ink,TMPro.TextAlignmentOptions.TopLeft);
        annotation.lineSpacing = 18;
        var rect = annotation.rectTransform;
        rect.anchorMin = new Vector2(0,1);
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(.5f,1);
        reading.content = rect;
        var rail = GardenPaper.Box(detail,"Scroll track",678,-33,8,492,new Color(.83f,.82f,.74f),true);
        bar = rail.gameObject.AddComponent<Scrollbar>();
        var grip = GardenPaper.Box(rail.transform,"Scroll thumb",0,0,8,0,GardenPaper.Gold,true);
        GardenPaper.Fill(grip.rectTransform);
        bar.handleRect = grip.rectTransform;
        bar.targetGraphic = grip;
        bar.direction = Scrollbar.Direction.BottomToTop;
        reading.verticalScrollbar = bar;
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        GardenPaper.Action(detail,"Previous photo","←",285,-321,103,72,()=>Step(-1),true);
#else
        GardenPaper.Action(detail,"Previous photo","←",285,-321,103,51,()=>Step(-1),true);
#endif
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        GardenPaper.Action(detail,"Next photo","→",618,-321,103,72,()=>Step(1),true);
#else
        GardenPaper.Action(detail,"Next photo","→",618,-321,103,51,()=>Step(1),true);
#endif
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        GardenPaper.Action(detail,"Leave album","关闭",450,-321,175,51,CloseAlbum);
#else
        GardenPaper.Action(detail,"Leave album","Tab 关闭",450,-321,175,51,CloseAlbum);
#endif
        GardenUiMotion.Attach(index.gameObject);
        GardenUiMotion.Attach(detail.gameObject);
    }
}
