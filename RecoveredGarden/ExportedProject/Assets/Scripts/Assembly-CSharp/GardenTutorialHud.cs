using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(500)]
public sealed class GardenTutorialHud : MonoBehaviour
{
    public const string CollapsedPreference = "Garden.Tutorial.Collapsed", PagePreference = "Garden.Tutorial.Page";
    private static GardenTutorialHud instance;
    private GameObject canvasRoot, compact;
    private RectTransform card;
    private bool gameActive, pointerOwned, oldVisible;
    private CursorLockMode oldCursor;
    public static GardenTutorialHud Instance => instance;
    public bool IsCollapsed => !GardenScrollView.WorldOpen;
    public bool IsVisible => gameActive && canvasRoot && canvasRoot.activeInHierarchy;
    public bool HasPriority => GardenScrollView.WorldOpen;
    public int CurrentPage => Mathf.Max(0,GardenScrollView.PageNumber-1);
    public RectTransform Card => card;
    public static bool PointerRequested => instance && instance.IsVisible && GardenUiInput.Exploring &&
        (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt));
    float lastMotion;
    bool waitingForMove;
    public static void SetGameActive(bool active)
    {
        if (!instance && !active) return;
        if (!instance) {
            instance = new GameObject("Garden help").AddComponent<GardenTutorialHud>();
            instance.Build();
        }
        if(!instance.gameActive || !active) {
            instance.waitingForMove=active;
            instance.lastMotion=Time.unscaledTime;
        }
        instance.gameActive = active;
        instance.canvasRoot.SetActive(active);
        if(!active)ReleasePointer();
    }
    void LateUpdate()
    {
        if(!gameActive)return;
        if(GardenScrollView.WorldOpen)
        {
            if(canvasRoot.activeSelf)canvasRoot.SetActive(false);
            return;
        }
        bool show=GardenUiInput.Exploring && !GardenUiInput.IsTyping && !GardenApiSettingsPanel.BlockGameplayInput;
        if(canvasRoot.activeSelf!=show)canvasRoot.SetActive(show);
        if(!show){ReleasePointer();return;}
        if(GardenScrollView.HelpKey && !GardenScrollView.BlocksInput && GardenScrollView.Open())
        {
            canvasRoot.SetActive(false);return;
        }
        bool walking=Mathf.Abs(Input.GetAxisRaw("Horizontal"))+Mathf.Abs(Input.GetAxisRaw("Vertical"))>.05f || Input.GetMouseButton(1);
        bool pointing=Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt);
        if(walking || (Input.GetMouseButtonDown(0)&&!GardenUiInput.PointerOverUI))waitingForMove=false;
        if(walking || Input.GetMouseButton(0) || Mathf.Abs(Input.GetAxis("Mouse X"))+Mathf.Abs(Input.GetAxis("Mouse Y"))>.01f)
            lastMotion=Time.unscaledTime;
        if(Time.unscaledTime-lastMotion>1.65f)waitingForMove=true;
        if(PointerRequested || waitingForMove || pointing)CapturePointer();else ReleasePointer();
    }
    // In the third-person view the mouse is free on arrival and after resting.
    // The camera resumes captured look when the player walks or clicks the scene.
    public static bool LookingAtHelp => instance && instance.IsVisible && instance.pointerOwned &&
        RectTransformUtility.RectangleContainsScreenPoint(instance.card,Input.mousePosition);
    public void CapturePointer(){
        if(pointerOwned)return;
        oldCursor=Cursor.lockState; oldVisible=Cursor.visible;
        pointerOwned=true; GardenUiInput.SetPointer(true);
    }
    public static void ReleasePointer(){
        if(!instance || !instance.pointerOwned)return;
        instance.pointerOwned=false;
        if(GardenApiSettingsPanel.IsOpen || GardenUiInput.HasOwner || !GardenUiInput.Playing)return;
        Cursor.lockState=instance.oldCursor;Cursor.visible=instance.oldVisible;
    }
    void OnDisable(){ReleasePointer();}
    void OnDestroy(){if(instance==this)instance=null;}
    public void SetCollapsed(bool value)
    {
        if(value)
        {
            if(GardenScrollView.WorldOpen)GardenScrollView.Close();
        }
        else if(IsVisible && GardenScrollView.Open())
        {
            canvasRoot.SetActive(false);
        }
    }
    public void SetPage(int value)
    {
        if(GardenScrollView.WorldOpen)GardenScrollView.GoTo(value+1);
    }
    void Build()
    {
        canvasRoot=GardenPaper.Layer(transform,"Tutorial canvas",80,false).gameObject;
        card=GardenPaper.Rect(canvasRoot.transform,"Guide",-28,-26,64,58);
        card.anchorMin=card.anchorMax=card.pivot=Vector2.one;
        compact=GardenPaper.Action(card,"Open instructions","?",0,0,64,58,()=>SetCollapsed(!IsCollapsed)).gameObject;
        GardenPaper.Fill(compact.GetComponent<RectTransform>());
        var title=compact.GetComponentInChildren<TMP_Text>(true);
        if(title){title.fontSize=39;title.fontStyle=FontStyles.Bold;}
    }
}
