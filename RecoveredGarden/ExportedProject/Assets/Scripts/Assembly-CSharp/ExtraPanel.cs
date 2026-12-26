using UnityEngine.UI;

public class ExtraPanel : BasePanel
{
	public Button quit;

	protected override void Init()
	{
		quit.onClick.AddListener(() =>
		{
			if (isHide || GardenApiSettingsPanel.BlockGameplayInput) return;
            PanelMgr.Instance.HidePanel<ExtraPanel>();
			PanelMgr.Instance.ShowPanel<StartPanel>();
		});
	}
}
