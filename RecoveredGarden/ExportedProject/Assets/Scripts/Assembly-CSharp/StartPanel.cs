using UnityEngine;
using UnityEngine.UI;

public class StartPanel : BasePanel
{
	public Button start;

	public Button setting;

	public Button extra;

	public Button quit;

	public Move3D playerScript;

	public UniversalCamera cameraControl;

    protected override void Init()
    {
        // The title image uses the same right-hand column as the calligraphy buttons.
        // In the exported prefab this parent was centred and stretched with the screen.
        var title = transform.Find("Title") as RectTransform;
        if (title)
        {
            title.anchorMin = title.anchorMax = new Vector2(1,.5f);
            title.sizeDelta = new Vector2(700,560);
            title.anchoredPosition = new Vector2(-513,188);
            var logo = title.Find("Image");
            if (logo && logo.TryGetComponent<Image>(out var art)) art.raycastTarget = false;
        }
        GardenApiSettingsPanel.AttachLauncher(transform);
        GardenUiInput.SetPlaying(false);
        if (GardenJournal.HasSave)
        {
            var resume = GardenPaper.Action(transform,"Resume visit","继续游园",0,0,168,44,Continue);
            var rect = resume.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(222,32);
        }
        start.onClick.AddListener(() =>
        {
            if (isHide || GardenApiSettingsPanel.BlockGameplayInput) return;
            PanelMgr.Instance.HidePanel<StartPanel>();
            if (UniversalCamera.Instance) UniversalCamera.Instance.EnterGarden();
            GardenUiInput.SetPlaying(true);
        });
        setting.onClick.AddListener(() =>
        {
            if (isHide || GardenApiSettingsPanel.BlockGameplayInput) return;
            PanelMgr.Instance.HidePanel<StartPanel>();
            PanelMgr.Instance.ShowPanel<SettingPanel>();
        });
        extra.onClick.AddListener(() =>
        {
            if (isHide || GardenApiSettingsPanel.BlockGameplayInput) return;
            PanelMgr.Instance.HidePanel<StartPanel>();
            PanelMgr.Instance.ShowPanel<ExtraPanel>();
        });
        quit.onClick.AddListener(() => { if (!isHide && !GardenApiSettingsPanel.IsOpen) Application.Quit(); });
    }

    private void Continue()
    {
        if (isHide || GardenApiSettingsPanel.BlockGameplayInput || !GardenJournal.Instance) return;
        if (!GardenJournal.Instance.TryResume(out var backup))
        {
            var label = transform.Find("Resume visit/Label");
            if (label) label.GetComponent<TMPro.TMP_Text>().text = "存档不可用";
            return;
        }
        PanelMgr.Instance.HidePanel<StartPanel>();
        GardenUiInput.SetPlaying(true);
        if (UIManager.Instance) UIManager.Instance.Notify(backup ? "已恢复上次备份" : "已继续游园");
    }
}
