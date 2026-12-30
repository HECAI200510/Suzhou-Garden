// Garden.Touch.v1
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class StartPanel : BasePanel
{
    public Button start;
    public Button setting;
    public Button extra;
    public Button quit;
    public Move3D playerScript;
    public UniversalCamera cameraControl;

    private Button tutorial, resume;
    private RectTransform title;
    private Rect lastArea, lastRect;
    private bool resuming;

    private bool Available => isActiveAndEnabled && !isHide && !resuming && group && group.interactable &&
        !GardenUiInput.Playing && !GardenApiSettingsPanel.BlockGameplayInput && !GardenScrollView.BlocksInput;

    // 无存档时只布置新游入口。有主档或备份才显示“继续”，直到点击后才验证内容是否仍然可读。
    protected override void Init()
    {
        speed=6.5f;
        GardenPortico.Show();
        // The recovered Extra panel has only a placeholder and a back button.
        // Preserve the authored asset without offering a dead end.
        if(extra)extra.gameObject.SetActive(false);
        title = transform.Find("Title") as RectTransform;
        if (title)
        {
            title.anchorMin = title.anchorMax = new Vector2(1,.5f);
            title.sizeDelta = new Vector2(700,560);
            title.anchoredPosition = new Vector2(-513,188);
            // Small vermilion book stamp. Never used to convey a button or action.
            var seal=GardenPaper.Box(title,"章印",219,96,43,126,new Color(.615f,.168f,.09f,.96f));
            var edge=GardenPaper.Box(seal.transform,"留白",0,0,38,121,GardenPaper.Paper);
            var baseInk=GardenPaper.Box(edge.transform,"朱墨",0,0,35,118,new Color(.644f,.19f,.109f));
            var stamp=GardenPaper.Text(baseInk.transform,"Seal","第\n零\n章",0,0,33,115,25,GardenPaper.Paper);
            stamp.lineSpacing=-6;
            var logo = title.Find("Image");
            if (logo && logo.TryGetComponent<Image>(out var art)) { art.raycastTarget=false; art.rectTransform.anchoredPosition=Vector2.zero; }
        }
        GardenUiInput.SetPlaying(false);
        var ink = Resources.Load<Texture2D>("GardenScroll/Teach");
        if (ink)
        {
            var label = GardenPaper.Rect(transform,"Tutorial",0,0,248,80);
            label.SetSiblingIndex(start.transform.GetSiblingIndex()+1);
            var brush = label.gameObject.AddComponent<RawImage>();
            brush.texture = ink;
            tutorial = label.gameObject.AddComponent<Button>();
            tutorial.targetGraphic = brush;
            tutorial.colors = start.colors;
            tutorial.onClick.AddListener(OpenGuide);
        }
        else Debug.LogError("GardenScroll/Teach is missing");
        if (GardenJournal.HasSave)
        {
            resume = GardenPaper.Action(transform,"Resume visit","继续",0,0,225,86,Continue);
            var resumeText=resume.GetComponentInChildren<TMPro.TMP_Text>(true);
            if(resumeText)
            {
                resumeText.fontSize=61;
                resumeText.color=new Color(.065f,.078f,.064f,1f);
                resumeText.rectTransform.anchoredPosition=new Vector2(16,1);
                resumeText.rectTransform.sizeDelta=new Vector2(175,98);
                resumeText.enableWordWrapping=false;
                resumeText.enabled=false;
                var words=GardenPaper.Rect(resume.transform,"续游手迹",17,0,166,76);
                words.gameObject.AddComponent<ResumeInk>().raycastTarget=false;
                var spring=resume.GetComponent<GardenJellyMotion>();if(spring)spring.SetCaption(words);
            }
            var rect = (RectTransform)resume.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(36,32);
        }
        Layout();
        start.onClick.AddListener(() =>
        {
            if (!Available) return;
            PanelMgr.Instance.HidePanel<StartPanel>();
            if (UniversalCamera.Instance) UniversalCamera.Instance.EnterGarden();
            GardenUiInput.SetPlaying(true);
        });
        setting.onClick.AddListener(() =>
        {
            if (!Available) return;
            group.alpha=0f;
            PanelMgr.Instance.HidePanel<StartPanel>();
            PanelMgr.Instance.ShowPanel<SettingPanel>();
        });
        extra.onClick.AddListener(() =>
        {
            if (!Available) return;
            PanelMgr.Instance.HidePanel<StartPanel>();
            PanelMgr.Instance.ShowPanel<ExtraPanel>();
        });
        quit.onClick.AddListener(() => { if (Available) Application.Quit(); });
    }

    private void LateUpdate()
    {
        if (isHide) return;
        if(GardenScrollView.PageCount>0){group.alpha=0;return;}
        Layout();
        if (!Available || GardenUiInput.IsTyping) return;
        if (GardenScrollView.HelpKey) OpenGuide();
        else if (EventSystem.current && !EventSystem.current.currentSelectedGameObject &&
            (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.UpArrow)))
            EventSystem.current.SetSelectedGameObject(Input.GetKeyDown(KeyCode.UpArrow) ? quit.gameObject : (resume?resume.gameObject:start.gameObject));
    }

    private void OpenGuide()
    {
        if (Available) GardenScrollView.Open(this);
    }

    private void Layout()
    {
        var panel = ((RectTransform)transform).rect;
        var safe = Screen.safeArea;
        if (!tutorial || panel.height <= 0 || panel.width <= 0 || Screen.height < 1 || Screen.width < 1) return;
        if (safe.width < 1 || safe.height < 1) safe = new Rect(0,0,Screen.width,Screen.height);
        if (safe == lastArea && panel == lastRect) return;
        lastArea = safe;
        lastRect = panel;
        float u = panel.width / Screen.width, v = panel.height / Screen.height;
        // Keep the original brushwork; centre its painted area in the quiet part
        // of the paper. Use independent hit rects for both 4:3 and long phones.
        float w=safe.width*u,h=safe.height*v;
        float k=Mathf.Min(h/1080f,w/1650f);
        float cx=(safe.center.x-Screen.width*.5f)*u + w*.298f;
        float cy=(safe.center.y-Screen.height*.5f)*v;
        Vector2 mark=new Vector2(cx,cy);
        if(title)
        {
            float scale=k*(resume ? .743f:.783f);
            title.anchorMin=title.anchorMax=title.pivot=new Vector2(.5f,.5f);
            title.localScale=Vector3.one*scale;
            title.anchoredPosition=mark+new Vector2(-6*k,(resume?270:244)*k);
        }
        if(resume)
        {
            var rr=(RectTransform)resume.transform;
            rr.anchorMin=rr.anchorMax=rr.pivot=new Vector2(.5f,.5f);
            rr.sizeDelta=new Vector2(225,86);
            rr.localScale=Vector3.one*k;
            rr.anchoredPosition=mark+new Vector2(0,25*k);
        }
        float gap=resume?110:120;
        float heading=resume?-85:-43;
        Place(start,0,248,73,0);
        Place(tutorial,1,248,80,0);
        Place(setting,2,248,86,0);
        Place(quit,3,248,87,0);
        void Place(Button btn,int i,float width,float height,float dx)
        {
            var r=(RectTransform)btn.transform;
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);
            r.sizeDelta = new Vector2(width,height)*((resume ? .87f:.925f)*k);
            r.anchoredPosition=mark+new Vector2(dx,heading-i*gap)*k;
            var nav=btn.navigation;
            nav.mode=Navigation.Mode.Explicit;
            nav.selectOnDown=i==0?tutorial:i==1?setting:i==2?quit:(resume?resume:start);
            nav.selectOnUp=i==3?setting:i==2?tutorial:i==1?start:(resume?resume:quit);
            btn.navigation=nav;
        }
        if(resume)
        {
            var nav=resume.navigation;
            nav.mode=Navigation.Mode.Explicit;nav.selectOnDown=start;nav.selectOnUp=quit;
            resume.navigation=nav;
        }
    }

    // 先锁住菜单再异步读取。连续点击两次应只触发一次恢复，失败时由回调重新放行。
    private void Continue()
    {
        if (!Available || !GardenJournal.Instance) return;
        resuming = true;
        group.interactable = false;
        StartCoroutine(GardenJournal.Instance.ResumeAsync(ContinueAfterRead));
    }

    // 入口上的“失效”只说明本次读取失败。这里保留开始新游的选择，不主动清除旧文件。
    private void ContinueAfterRead(bool ok, bool backup)
    {
        resuming = false;
        if (!ok)
        {
            group.interactable = true;
            var label = transform.Find("Resume visit/Label");
            var note=transform.Find("Resume visit/续游手迹");
            if(note)note.gameObject.SetActive(false);
            if (label){var text=label.GetComponent<TMPro.TMP_Text>();text.text="失效";text.enabled=true;}
            return;
        }
        PanelMgr.Instance.HidePanel<StartPanel>();
        GardenUiInput.SetPlaying(true);
        if (UIManager.Instance) UIManager.Instance.Notify(backup ? "已从备份恢复进度" : "已回到上次存档处");
    }
}
