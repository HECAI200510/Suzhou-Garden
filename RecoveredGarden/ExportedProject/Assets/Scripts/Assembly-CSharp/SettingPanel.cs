using UnityEngine;
using UnityEngine.UI;

public class SettingPanel : BasePanel
{
	public Button quit;

	public Slider music;

	public Slider sound;

	protected override void Init()
	{
        GardenApiSettingsPanel.AttachLauncher(transform);
        StyleSlider(music);
        StyleSlider(sound);
        if (music)
        {
            music.SetValueWithoutNotify(GardenAudio.Music);
            music.onValueChanged.AddListener(GardenAudio.SetMusic);
        }
        if (sound)
        {
            sound.SetValueWithoutNotify(GardenAudio.Effects);
            sound.onValueChanged.AddListener(GardenAudio.SetEffects);
        }
		quit.onClick.AddListener(() =>
		{
			if (isHide || GardenApiSettingsPanel.BlockGameplayInput) return;
            UnityEngine.PlayerPrefs.Save();
            PanelMgr.Instance.HidePanel<SettingPanel>();
			PanelMgr.Instance.ShowPanel<StartPanel>();
		});
	}

    private static void StyleSlider(Slider slider)
    {
        if (!slider) return;
        var back = slider.transform.Find("Background");
        if (back && back.TryGetComponent<Image>(out var rail))
            rail.color = new Color(.105f,.17f,.155f,.86f);
        if (slider.fillRect && slider.fillRect.TryGetComponent<Image>(out var fill))
            fill.color = new Color(.78f,.56f,.29f);
        if (slider.handleRect && slider.handleRect.TryGetComponent<Image>(out var handle))
        {
            handle.color = GardenPaper.Paper;
            var outline = handle.GetComponent<Outline>() ?? handle.gameObject.AddComponent<Outline>();
            outline.effectColor = GardenPaper.Ink;
            outline.effectDistance = new Vector2(2,-2);
            var colors = slider.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1,.9f,.69f);
            colors.pressedColor = new Color(.87f,.76f,.59f);
            colors.selectedColor = colors.highlightedColor;
            slider.colors = colors;
        }
    }
}
