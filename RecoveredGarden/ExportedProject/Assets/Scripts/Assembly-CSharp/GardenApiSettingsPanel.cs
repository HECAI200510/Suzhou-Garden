// Garden.Touch.v1
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GardenApiSettingsPanel : MonoBehaviour
{
    private static GardenApiSettingsPanel instance;
    private static int closedFrame=-1;
    public static bool IsOpen => instance && instance.panel && instance.panel.activeSelf;
    public static bool BlockGameplayInput => IsOpen || closedFrame==Time.frameCount;
    private GameObject panel;
    private TMP_InputField endpoint,model,key;
    private TMP_Text status;
    private TMP_Text visibilityLabel;
    private Toggle remember;
    private TMP_FontAsset font;
    private Move3D movement;
    private UniversalCamera cameraControl;
    private bool oldMoveLock,oldCameraLock,oldCursorVisible;
    private CursorLockMode oldCursorLock;
    private static readonly Color Ink=new Color(.14f,.23f,.2f);
    private static readonly Color Paper=new Color(.96f,.95f,.9f);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap() { Ensure(); }
    private static GardenApiSettingsPanel Ensure()
    {
        if(!instance) { var go=new GameObject("AI connection settings"); instance=go.AddComponent<GardenApiSettingsPanel>(); DontDestroyOnLoad(go); }
        return instance;
    }
    public static void Open() { Ensure().Show(); }
    public static void Explain(string message)
    {
        var ui = Ensure();
        ui.Show();
        if (IsOpen) ui.ShowResult(message);
    }
    public static void Close() { if(instance) instance.Hide(); }
    public static void AttachLauncher(Transform parent,bool chat=false)
    {
        if(!parent || parent.Find("AI configuration")) return;
        var ui=Ensure(); ui.ResolveFont();
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        var button=ui.ButtonAt(parent,"AI configuration","问答设置",Vector2.zero,new Vector2(168,44),Open);
#else
        var button=ui.ButtonAt(parent,"AI configuration","问答设置",Vector2.zero,new Vector2(168,44),Open);
#endif
        var rect=button.GetComponent<RectTransform>();
        rect.anchorMin=rect.anchorMax=chat?new Vector2(1,1):Vector2.zero;
        rect.pivot=chat?new Vector2(1,1):Vector2.zero;
        rect.anchoredPosition=chat?new Vector2(-28,-24):new Vector2(36,32);
        GardenUiMotion.RegisterTree(button.gameObject);
    }
    private void ResolveFont()
    {
        if(font) return;
        font=GardenPaper.Font;
    }
    private void Update()
    {
        if(Input.GetKeyDown(KeyCode.F8)) { if(IsOpen) Hide(); else Show(); }
        else if(IsOpen && Input.GetKeyDown(KeyCode.Escape)) Hide();
        if(IsOpen) { Cursor.lockState=CursorLockMode.None; Cursor.visible=true; }
    }
    private void Show()
    {
        if(IsOpen || !GardenUiInput.CanConfigure) return;
        GardenTutorialHud.ReleasePointer();
        ResolveFont();
        var npc=FindObjectOfType<Maomao>(true);
        if(npc) GardenApiSettings.SeedDefaults(npc.apiUrl,npc.aiModel); else GardenApiSettings.EnsureLoaded();
        if(!panel) Build();
        editorCard.SetActive(true);notice.SetActive(false);
        endpoint.text=GardenApiSettings.Endpoint; model.text=GardenApiSettings.Model; key.text=GardenApiSettings.ApiKey;
        key.contentType=TMP_InputField.ContentType.Password; key.ForceLabelUpdate();
        visibilityLabel.text="显示";
        remember.isOn=GardenApiSettings.RememberKey; remember.interactable=GardenApiSettings.CanRemember;
        status.text="";
        if (!string.IsNullOrEmpty(GardenApiSettings.LoadNotice)) ShowResult("请检查本机配置");
        movement=FindObjectOfType<Move3D>(); cameraControl=FindObjectOfType<UniversalCamera>();
        if(movement) {oldMoveLock=movement.isInputLocked; movement.isInputLocked=true;}
        if(cameraControl) {oldCameraLock=cameraControl.isInputLocked; cameraControl.isInputLocked=true;}
        oldCursorLock=Cursor.lockState; oldCursorVisible=Cursor.visible;
        Cursor.lockState=CursorLockMode.None; Cursor.visible=true; ShowLayers(false); panel.SetActive(true);
    }
    private CanvasGroup underlay;
    private float oldAlpha;
    private void ShowLayers(bool visible)
    {
        if(visible){ if(underlay)underlay.alpha=oldAlpha;underlay=null; return; }
        BasePanel child=PanelMgr.Instance.GetPanel<SettingPanel>();
        if(!child)child=PanelMgr.Instance.GetPanel<StartPanel>();
        if(child && !child.isHide && child.group){
            underlay=child.group;oldAlpha=1;underlay.alpha=0;
        }
    }
    private void LateUpdate(){ if(IsOpen && underlay)underlay.alpha=0; }
    private void Hide()
    {
        if(!IsOpen) return;
        panel.SetActive(false); ShowLayers(true); key.text=""; closedFrame=Time.frameCount;
        if(movement) movement.isInputLocked=oldMoveLock;
        if(cameraControl) cameraControl.isInputLocked=oldCameraLock;
        Cursor.lockState=oldCursorLock; Cursor.visible=oldCursorVisible;
    }
    private RectTransform Rect(Transform parent,string name,Vector2 pos,Vector2 size)
    {
        var go=new GameObject(name,typeof(RectTransform)); var r=go.GetComponent<RectTransform>(); r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f); r.sizeDelta=size; r.anchoredPosition=pos; return r;
    }
    private TMP_Text TextAt(Transform parent,string name,string text,Vector2 pos,Vector2 size,int fontSize)
    {
        var label=Rect(parent,name,pos,size).gameObject.AddComponent<TextMeshProUGUI>(); label.font=font;
        if (name=="Label" || name=="Title") GardenLettering.Heading(label);
        label.text=text; label.fontSize=fontSize; label.color=Ink; label.raycastTarget=false; label.richText=false;
        label.alignment=TextAlignmentOptions.MidlineLeft; return label;
    }
    private Button ButtonAt(Transform parent,string name,string text,Vector2 pos,Vector2 size,UnityEngine.Events.UnityAction action)
    {
        var r=Rect(parent,name,pos,size); var img=r.gameObject.AddComponent<Image>(); img.color=new Color(.15f,.25f,.21f,.97f);
        img.sprite=GardenDialoguePresentation.RoundedSprite();img.type=Image.Type.Sliced;
        var button=r.gameObject.AddComponent<Button>(); button.targetGraphic=img; GardenUiMotion.Attach(r.gameObject); button.onClick.AddListener(action);
        var label=TextAt(r,"Label",text,Vector2.zero,size-Vector2.one*8,22); label.alignment=TextAlignmentOptions.Center; label.color=Color.white;
        return button;
    }
    private TMP_InputField InputAt(Transform parent,string name,string placeholder,float y,float width=800,float x=0)
    {
        var r=Rect(parent,name,new Vector2(x,y),new Vector2(width,50)); var image=r.gameObject.AddComponent<Image>(); image.color=Color.white;
        var field=r.gameObject.AddComponent<TMP_InputField>(); field.targetGraphic=image;
        var viewport=Rect(r,"Viewport",Vector2.zero,new Vector2(width-24,46)); viewport.gameObject.AddComponent<RectMask2D>();
        var text=TextAt(viewport,"Value","",Vector2.zero,new Vector2(width-24,46),23);
        var hint=TextAt(viewport,"Placeholder",placeholder,Vector2.zero,new Vector2(width-24,46),21); hint.color=new Color(.42f,.48f,.44f);
        field.textViewport=viewport; field.textComponent=(TextMeshProUGUI)text; field.placeholder=hint;
        field.lineType=TMP_InputField.LineType.SingleLine; field.characterLimit=2048; field.richText=false;
        return field;
    }
    private GameObject notice, editorCard;
    private TMP_Text noticeText;

    private void ShowResult(string text)
    {
        if (!notice || !editorCard) return;
        editorCard.SetActive(false);
        notice.SetActive(true);
        noticeText.text = text;
    }

    private void Build()
    {
        panel=new GameObject("AI configuration overlay",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster)); panel.transform.SetParent(transform,false);
        var canvas=panel.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=1000;
        var scaler=panel.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution=new Vector2(1920,1080); scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        var shade=Rect(panel.transform,"Dim",Vector2.zero,Vector2.zero); shade.anchorMin=Vector2.zero; shade.anchorMax=Vector2.one;
        shade.gameObject.AddComponent<Image>().color=new Color(.064f,.126f,.104f,1f);
        var card=Rect(panel.transform,"Connection card",Vector2.zero,new Vector2(940,710)); card.gameObject.AddComponent<Image>().color=Paper;
        // Only display the three field labels and their actions.
        TextAt(card,"Endpoint label","地址",new Vector2(0,196),new Vector2(800,34),22);
        endpoint=InputAt(card,"Endpoint","",151);
        TextAt(card,"Model label","模型",new Vector2(0,98),new Vector2(800,34),22);
        model=InputAt(card,"Model","",55);
        TextAt(card,"Key label","密钥",new Vector2(0,0),new Vector2(800,34),22);
        key=InputAt(card,"API Key","",-43,672,-64); key.contentType=TMP_InputField.ContentType.Password;
        var show=ButtonAt(card,"Show key","显示",new Vector2(346,-43),new Vector2(108,50),()=>{key.contentType=key.contentType==TMP_InputField.ContentType.Password?TMP_InputField.ContentType.Standard:TMP_InputField.ContentType.Password; key.ForceLabelUpdate();});
        visibilityLabel=show.GetComponentInChildren<TMP_Text>();
        show.onClick.AddListener(()=>show.GetComponentInChildren<TMP_Text>().text=key.contentType==TMP_InputField.ContentType.Password?"显示":"隐藏");
        var toggleRect=Rect(card,"Remember key",new Vector2(0,-100),new Vector2(800,40)); remember=toggleRect.gameObject.AddComponent<Toggle>();
        var box=Rect(toggleRect,"Box",new Vector2(-381,0),new Vector2(28,28)).gameObject.AddComponent<Image>(); box.color=Color.white;
        var check=Rect(box.transform,"Check",Vector2.zero,new Vector2(18,18)).gameObject.AddComponent<Image>(); check.color=new Color(.18f,.34f,.28f);
        remember.targetGraphic=box; remember.graphic=check;
        TextAt(toggleRect,"Label","本机记住",new Vector2(22,0),new Vector2(744,40),21);
        status=TextAt(card,"Status","",new Vector2(0,-171),new Vector2(800,90),21);
        ButtonAt(card,"Forget key","清除",new Vector2(-285,-270),new Vector2(220,52),()=>{try{GardenApiSettings.ClearKey();key.text="";remember.isOn=false;ShowResult("已清除");}catch{ShowResult("无法清除，请检查目录权限");}});
        ButtonAt(card,"Save","保存",new Vector2(0,-270),new Vector2(250,52),()=>{if(GardenApiSettings.Save(endpoint.text,model.text,key.text,remember.isOn,out var error)) {endpoint.text=GardenApiSettings.Endpoint; ShowResult(remember.isOn?"密钥已在本机加密保存":"密钥仅本次有效");} else ShowResult(error);});
        ButtonAt(card,"Close","返回",new Vector2(285,-270),new Vector2(220,52),Hide);
        editorCard=card.gameObject;
        notice=GardenPaper.Box(panel.transform,"Notice",0,0,700,260,Paper,true,true).gameObject;
        noticeText=GardenPaper.Text(notice.transform,"Message","",0,35,640,122,25,Ink);
        GardenPaper.Action(notice.transform,"Acknowledge","返回",0,-66,155,48,()=>{notice.SetActive(false);editorCard.SetActive(true);});
        notice.SetActive(false);
        GardenUiMotion.RegisterPanel(card.gameObject);
        GardenUiMotion.RegisterTree(panel);
        panel.SetActive(false);
    }
}
