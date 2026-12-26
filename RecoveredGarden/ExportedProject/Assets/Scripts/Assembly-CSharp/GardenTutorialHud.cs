using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(500)]
public sealed class GardenTutorialHud : MonoBehaviour
{
    public const string CollapsedPreference = "Garden.Tutorial.Collapsed", PagePreference = "Garden.Tutorial.Page";
    private static GardenTutorialHud instance;
    private GameObject canvasRoot, body, compact;
    private RectTransform card;
    private TMP_Text tip, count;
    private bool gameActive, collapsed, pointerOwned, oldVisible;
    private CursorLockMode oldCursor;
    private int page;
    private float manualUntil, firstLookUntil;

    private static readonly string[] Pages =
    {
        "WASD 行走", "鼠标 转向", "滚轮 拉近拉远", "Shift 快跑", "Z 蹲行", "空格 跳跃",
        "E 靠近互动", "T 切换盛衰", "R 取景", "Q 降低  E 升高", "左键 拍照", "Tab 相册",
        "I 背包", "靠近伙伴 B 交谈", "收集材料再修缮", "拍下照壁来修复", "按住 Alt 点选", "F5 保存进度", "Esc 暂停"
    };

    public static GardenTutorialHud Instance => instance;
    public bool IsCollapsed => collapsed;
    public bool IsVisible => gameActive && canvasRoot && canvasRoot.activeInHierarchy;
    public bool HasPriority => !collapsed && (!UIManager.Instance || !UIManager.Instance.HasNotice) && (PointerRequested || Time.unscaledTime < manualUntil ||
        (Time.unscaledTime < firstLookUntil && (!UIManager.Instance || !UIManager.Instance.HasAction)));
    public int CurrentPage => page;
    public RectTransform Card => card;
    public static bool PointerRequested => instance && instance.IsVisible && GardenUiInput.Exploring &&
        (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));

    public static void SetGameActive(bool active)
    {
        if (!instance && !active) return;
        if (!instance)
        {
            instance = new GameObject("Garden tutorial HUD").AddComponent<GardenTutorialHud>();
            instance.Build();
        }
        if (active && !instance.gameActive && !instance.collapsed)
            instance.firstLookUntil = Time.unscaledTime + 6;
        instance.gameActive = active;
        instance.canvasRoot.SetActive(active);
        if (!active) ReleasePointer();
    }

    private void LateUpdate()
    {
        if (!gameActive) return;
        bool show = GardenUiInput.Exploring;
        if (canvasRoot.activeSelf != show) canvasRoot.SetActive(show);
        if (PointerRequested) CapturePointer(); else ReleasePointer();
        if (!show || GardenUiInput.IsTyping || GardenApiSettingsPanel.BlockGameplayInput) return;
        if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.F1)) SetCollapsed(body.activeSelf);
        else if (!collapsed && body.activeSelf)
        {
            if (Input.GetKeyDown(KeyCode.LeftArrow)) SetPage(page - 1);
            if (Input.GetKeyDown(KeyCode.RightArrow)) SetPage(page + 1);
        }
        // When there is an object to act on, only its prompt and the small F key remain.
        bool expanded = !collapsed && (!UIManager.Instance || !UIManager.Instance.HasMessage || HasPriority);
        if (body.activeSelf != expanded) ShowBody(expanded);
    }

    private void ShowBody(bool expanded)
    {
        body.SetActive(expanded);
        compact.SetActive(!expanded);
        card.sizeDelta = expanded ? new Vector2(310,105) : new Vector2(114,44);
    }

    public void CapturePointer()
    {
        if (pointerOwned) return;
        oldCursor = Cursor.lockState;
        oldVisible = Cursor.visible;
        pointerOwned = true;
        GardenUiInput.SetPointer(true);
    }

    public static void ReleasePointer()
    {
        if (!instance || !instance.pointerOwned) return;
        instance.pointerOwned = false;
        if (GardenApiSettingsPanel.IsOpen || GardenUiInput.HasOwner || !GardenUiInput.Playing) return;
        Cursor.lockState = instance.oldCursor;
        Cursor.visible = instance.oldVisible;
    }

    private void OnDisable() => ReleasePointer();

    public void SetCollapsed(bool value)
    {
        collapsed = value;
        if (!value) manualUntil = Time.unscaledTime + 4;
        PlayerPrefs.SetInt(CollapsedPreference, value ? 1 : 0);
        ShowBody(!value);
        if (card.TryGetComponent<GardenJellyMotion>(out var motion)) motion.Pulse();
    }

    public void SetPage(int value)
    {
        if (gameActive) manualUntil = Time.unscaledTime + 6;
        page = (value + Pages.Length) % Pages.Length;
        PlayerPrefs.SetInt(PagePreference, page);
        tip.text = Pages[page];
        count.text = (page + 1) + "/" + Pages.Length;
    }

    private void Build()
    {
        collapsed = PlayerPrefs.GetInt(CollapsedPreference, 0) == 1;
        page = Mathf.Clamp(PlayerPrefs.GetInt(PagePreference,0),0,Pages.Length-1);
        canvasRoot = GardenPaper.Layer(transform, "Tutorial canvas", 80, false).gameObject;
        card = GardenPaper.Rect(canvasRoot.transform, "Guide", 28, -28, 310, 105);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0,1);
        body = GardenPaper.Box(card, "Open guide", 0, 0, 310, 105, GardenPaper.Paper,false,true).gameObject;
        GardenPaper.Fill(body.GetComponent<RectTransform>());
        GardenPaper.Box(body.transform, "Binding", -151,0,4,84,GardenPaper.Seal);
        tip = GardenPaper.Text(body.transform,"Current tip","",0,20,260,48,25,GardenPaper.Ink);
        GardenPaper.Action(body.transform,"Previous tip","←",-113,-24,45,32,()=>SetPage(page-1),true);
        count = GardenPaper.Text(body.transform,"Page","", -54,-24,69,32,17,GardenPaper.Jade);
        GardenPaper.Action(body.transform,"Next tip","→",6,-24,45,32,()=>SetPage(page+1),true);
        GardenPaper.Action(body.transform,"Hide instructions","F 收起",88,-24,93,32,()=>SetCollapsed(true));
        compact = GardenPaper.Action(card,"Open instructions","F 指南",0,0,114,44,()=>SetCollapsed(false)).gameObject;
        GardenPaper.Fill(compact.GetComponent<RectTransform>());
        ShowBody(!collapsed);
        SetPage(page);
        GardenUiMotion.Attach(card.gameObject);
    }
}
