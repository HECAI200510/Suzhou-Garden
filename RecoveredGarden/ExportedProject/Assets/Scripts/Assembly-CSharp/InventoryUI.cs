// Garden.Touch.v1
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
using Input=GardenTouchInput;
#endif
using UnityEngine;
using UnityEngine.UI;

public class InventoryUI : MonoBehaviour
{
	[Header("UI 引用")]
	public GameObject inventoryPanel;

	public Transform itemsParent;

    private const int PageSize = 8;
    private readonly Button[] cells = new Button[PageSize];
    private readonly Image[] icons = new Image[PageSize];
    private readonly TMPro.TMP_Text[] quantities = new TMPro.TMP_Text[PageSize];
    private readonly System.Collections.Generic.List<ItemData> groups = new System.Collections.Generic.List<ItemData>();
    private readonly System.Collections.Generic.List<int> counts = new System.Collections.Generic.List<int>();
    private RectTransform layer;
    private TMPro.TMP_Text selection, pages;
    private Button previous, next;
    private int page, selected;
    private bool open;

    private void Start()
    {
        // Keep the original authored slots intact, including their icons and references.
        if (inventoryPanel) inventoryPanel.SetActive(false);
        if (inventoryPanel && inventoryPanel.transform.parent && inventoryPanel.transform.parent.parent &&
            inventoryPanel.transform.parent.parent.name == "bagPanel")
            inventoryPanel.transform.parent.parent.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (GardenApiSettingsPanel.BlockGameplayInput) return;
        bool b = Input.GetKeyDown(KeyCode.B);
        bool alternate = Input.GetKeyDown(KeyCode.I);
        if (!open)
        {
            if ((!alternate && (!b || Maomao.IsPlayerNearAnyRobot)) || !GardenUiInput.CanExplore) return;
            Open();
            return;
        }
        if (b || alternate || Input.GetKeyDown(KeyCode.Escape)) Close();
        else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.mouseScrollDelta.y > 0) Page(-1);
        else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.mouseScrollDelta.y < 0) Page(1);
    }

    public void Open()
    {
        if (open || !GardenUiInput.CanExplore) return;
        if (!layer) Build();
        if (!GardenUiInput.Begin(this, true)) return;
        open = true;
        layer.gameObject.SetActive(true);
        page = selected = 0;
        UpdateUI();
    }

    public void Close()
    {
        if (!open) return;
        open = false;
        if (layer) layer.gameObject.SetActive(false);
        GardenUiInput.End(this);
    }

    private void OnEnable() => InventoryManager.OnInventoryChanged += UpdateUI;
    private void OnDisable()
    {
        InventoryManager.OnInventoryChanged -= UpdateUI;
        if (open) Close();
    }

    private void Page(int delta)
    {
        page = Mathf.Clamp(page + delta, 0, Mathf.Max(0, (groups.Count - 1) / PageSize));
        selected = page * PageSize;
        Render();
    }

    public void UpdateUI()
    {
        if (!open || !InventoryManager.Instance) return;
        groups.Clear();
        counts.Clear();
        foreach (var item in InventoryManager.Instance.inventory)
        {
            if (!item) continue;
            int match = groups.FindIndex(other => other.DisplayName == item.DisplayName);
            if (match < 0) { groups.Add(item); counts.Add(1); }
            else counts[match]++;
        }
        page = Mathf.Clamp(page,0,Mathf.Max(0,(groups.Count-1)/PageSize));
        selected = Mathf.Clamp(selected,page*PageSize,Mathf.Max(0,groups.Count-1));
        Render();
    }

    private void Render()
    {
        int total = Mathf.Max(1,Mathf.CeilToInt((float)groups.Count / PageSize));
        pages.text = total > 1 ? (page+1) + "/" + total : "";
        previous.gameObject.SetActive(total > 1);
        next.gameObject.SetActive(total > 1);
        previous.interactable = page > 0;
        next.interactable = page+1 < total;
        selection.text = groups.Count == 0 ? "行囊还是空的" : groups[selected].DisplayName;
        for (int i=0;i<PageSize;i++)
        {
            int index = page * PageSize + i;
            bool present = index < groups.Count;
            cells[i].interactable = present;
            cells[i].image.color = present && index == selected ?
                new Color(.84f,.775f,.594f) : new Color(.83f,.84f,.76f);
            icons[i].sprite = present ? groups[index].icon : null;
            icons[i].enabled = present && icons[i].sprite;
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
            quantities[i].text = present && index==selected && counts[index] > 1 ? "×" + counts[index] : "";
#else
            quantities[i].text = present && counts[index] > 1 ? "×" + counts[index] : "";
#endif
        }
    }

    private void Build()
    {
        layer = GardenPaper.Layer(transform,"Collected objects",130,true);
        layer.gameObject.SetActive(false);
        var card = GardenPaper.Box(layer,"Inventory",0,0,840,594,GardenPaper.Paper,true,true).rectTransform;
        GardenPaper.Text(card,"Title","行囊",-304,234,140,62,36,GardenPaper.Ink);
        GardenPaper.Box(card,"Seal",-374,235,9,32,GardenPaper.Seal);
        GardenPaper.Box(card,"Rule",0,187,750,2,GardenPaper.Gold);
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        GardenPaper.Action(card,"Close bag","返回",306,235,135,74,Close,true);
#else
        GardenPaper.Action(card,"Close bag","返回",306,235,135,48,Close,true);
#endif
        for (int i=0;i<PageSize;i++)
        {
            int index = i;
            var panel=GardenPaper.Box(card,"Slot " + (i+1), (i%4-1.5f)*190,80-(i/4)*174,168,154,
                GardenPaper.Jade,true,true);
            cells[i]=panel.gameObject.AddComponent<Button>();
            cells[i].targetGraphic=panel;
            cells[i].onClick.AddListener(()=>{selected = page * PageSize + index; Render();});
            GardenUiMotion.Attach(panel.gameObject);
            icons[i]=GardenPaper.Box(panel.transform,"Item",0,4,112,106,Color.white);
            icons[i].preserveAspect=true;
            quantities[i]=GardenPaper.Text(panel.transform,"Amount","",52,-53,56,38,21,GardenPaper.Ink);
        }
        selection=GardenPaper.Text(card,"Item name","",0,-226,360,59,29,GardenPaper.Jade);
        pages=GardenPaper.Text(card,"Page","",278,-226,75,42,21,GardenPaper.Ink);
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        previous=GardenPaper.Action(card,"Previous page","←",196,-226,72,70,()=>Page(-1),true);
#else
        previous=GardenPaper.Action(card,"Previous page","←",210,-226,54,42,()=>Page(-1),true);
#endif
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        next=GardenPaper.Action(card,"Next page","→",349,-226,72,70,()=>Page(1),true);
#else
        next=GardenPaper.Action(card,"Next page","→",349,-226,54,42,()=>Page(1),true);
#endif
        GardenUiMotion.Attach(card.gameObject);
    }
}
