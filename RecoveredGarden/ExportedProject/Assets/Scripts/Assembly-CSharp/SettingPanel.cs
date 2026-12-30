using UnityEngine;
using UnityEngine.UI;

public class SettingPanel : BasePanel
{
	public Button quit;

	public Slider music;

	public Slider sound;

	protected override void Init()
	{
        speed=6.5f;
        // The original shortcut is still available from F8.
        StyleSlider(music);
        StyleSlider(sound);
        Compose();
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
            group.alpha=0f;
            PanelMgr.Instance.HidePanel<SettingPanel>();
			PanelMgr.Instance.ShowPanel<StartPanel>();
		});
	}


    private RectTransform body;
    private Rect oldSafe,oldSize;
    private void Compose()
    {
        body=GardenPaper.Rect(transform,"音色",0,0,488,755);
        var prefab=Resources.Load<GameObject>("UI/StartPanel");
        var asset=prefab?prefab.GetComponent<StartPanel>():null;
        if(asset && asset.setting && asset.setting.GetComponent<Image>())
        {
            var label=GardenPaper.Box(body,"画签",0,293,310,108,Color.white);
            label.sprite=asset.setting.GetComponent<Image>().sprite;
            label.preserveAspect=true;
        }
        else GardenPaper.Text(body,"Title","设置",0,292,300,96,54,GardenPaper.Ink);
        foreach(var line in GetComponentsInChildren<Text>(true))
            if(line)line.gameObject.SetActive(false);
        foreach(var old in GetComponentsInChildren<TMPro.TMP_Text>(true))
            if(old && old.transform.parent && old.transform.parent.name!="AI configuration" && !old.transform.IsChildOf(body))
                old.gameObject.SetActive(false);
        void Position(RectTransform r,float x,float y,float w,float h){
            r.SetParent(body,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.localScale=Vector3.one;
            r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);
        }
        void Row(Slider slider,string caption,float y)
        {
            if(!slider)return;
            var text=GardenPaper.Text(body,"Label",caption,0,y+49,160,61,36,GardenPaper.Ink);
            Position((RectTransform)slider.transform,0,y-19,392,77);
            var rail=slider.transform.Find("Background") as RectTransform;
            if(rail){rail.anchorMin=new Vector2(0,.41f);rail.anchorMax=new Vector2(1,.59f);rail.offsetMin=rail.offsetMax=Vector2.zero;}
            var fill=slider.fillRect?slider.fillRect.parent as RectTransform:null;
            if(fill){fill.anchorMin=new Vector2(0,.41f);fill.anchorMax=new Vector2(1,.59f);fill.offsetMin=Vector2.zero;fill.offsetMax=Vector2.zero;}
            if(slider.handleRect)
            {
                var point=slider.handleRect.GetComponent<Image>();
                if(point){point.preserveAspect=true;point.color=GardenPaper.Paper;}
                slider.handleRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,42);
            }
        }
        Row(music,"音乐",118); Row(sound,"音效",-54);
        if(quit)quit.gameObject.SetActive(false);
        var launcher=transform.Find("AI configuration");
        if(launcher)launcher.gameObject.SetActive(false);
        var help=GardenPaper.Action(body,"Configure garden","问答设置",0,-215,252,72,GardenApiSettingsPanel.Open,true);
        var back=GardenPaper.Action(body,"Back to gate","返回",0,-326,226,74,()=>quit.onClick.Invoke());
        foreach(var btn in new[]{help,back}){
            var txt=btn.GetComponentInChildren<TMPro.TMP_Text>();
            if(txt)txt.fontSize=35;
            var nav=btn.navigation;nav.mode=Navigation.Mode.Automatic;btn.navigation=nav;
        }
        Arrange();
    }
    private void LateUpdate(){if(!isHide)Arrange();}
    private void Arrange()
    {
        if(!body)return;
        var rect=((RectTransform)transform).rect;
        var safe=Screen.safeArea;
        if(safe==oldSafe && rect==oldSize)return;
        oldSafe=safe;oldSize=rect;
        float u=rect.width/Mathf.Max(1,Screen.width),v=rect.height/Mathf.Max(1,Screen.height);
        float k=Mathf.Min(safe.height*v/1080f,safe.width*u/1650f);
        body.localScale=Vector3.one*k;
        body.anchoredPosition=new Vector2((safe.center.x-Screen.width*.5f+safe.width*.298f)*u,(safe.center.y-Screen.height*.5f)*v);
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
