// Garden.Touch.v1
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
using Input=GardenTouchInput;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;

// Escape always belongs to the topmost interaction first. Pausing while exploring
// never consumes a key that was used to dismiss another panel in the same frame.
[DefaultExecutionOrder(400)]
public sealed class GardenPause : MonoBehaviour
{
    private RectTransform layer;
    private GameObject primary, confirm;
    private bool paused, busy;
    private CanvasGroup controls;
    private UnityEngine.UI.Button gate;
    private float speed;
    public bool IsOpen => paused;

    private void Update()
    {
        if (busy) return;
        if (paused)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (confirm.activeSelf) Confirm(false);
                else Resume();
            }
            else if (Input.GetKeyDown(KeyCode.F5) && primary.activeSelf) Save();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape) && !Input.GetKeyDown(KeyCode.F5) && GardenUiInput.CanExplore) Open();
    }

    private void Build()
    {
        layer = GardenPaper.Layer(transform,"Garden pause",150,true);
        controls = layer.gameObject.AddComponent<CanvasGroup>();
        var panel = GardenPaper.Box(layer,"Pause sheet",0,0,422,344,GardenPaper.Paper,true,true);
        GardenPaper.Box(panel.transform,"Top rule",0,154,371,2,GardenPaper.Gold);
        GardenPaper.Box(panel.transform,"Bottom rule",0,-154,371,2,GardenPaper.Gold);
        var content = GardenPaper.Rect(panel.transform,"Choices",0,0,390,306);
        primary = content.gameObject;
        GardenPaper.Text(content,"Title","稍歇",0,100,180,45,31,GardenPaper.Ink);
        GardenPaper.Action(content,"Resume","继续",0,34,272,54,Resume);
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        GardenPaper.Action(content,"Save","保存进度",0,-35,272,52,Save,true);
#else
        GardenPaper.Action(content,"Save","F5  保存",0,-35,272,52,Save,true);
#endif
        gate = GardenPaper.Action(content,"Gate","园门",-80,-101,142,52,ReturnToGate,true);
        // A gate pictogram distinguishes the in-world return from leaving the visit.
        gate.GetComponentInChildren<TMPro.TMP_Text>().rectTransform.anchoredPosition = new Vector2(16,0);
        var door = GardenPaper.Rect(gate.transform,"Garden entrance",-26,0,36,36);
        var ink = GardenPaper.Ink;
        GardenPaper.Box(door,"Threshold",0,-11,29,2,ink);
        GardenPaper.Box(door,"Left",-10,-1,3,21,ink);
        GardenPaper.Box(door,"Right",10,-1,3,21,ink);
        GardenPaper.Box(door,"Beam",0,8,32,3,ink);
        GardenPaper.Box(door,"Roof",0,12,22,3,ink);
        GardenPaper.Action(content,"Menu","主菜单",80,-101,142,52,()=>Confirm(true),true);
        var warning = GardenPaper.Rect(panel.transform,"Confirmation",0,0,390,306);
        confirm = warning.gameObject;
        GardenPaper.Text(warning,"Title","返回主菜单",0,100,286,48,29,GardenPaper.Ink);
        GardenPaper.Action(warning,"Save and leave","保存并返回",0,34,272,54,()=>GoHome(true));
        GardenPaper.Action(warning,"Leave","放弃未存进度",0,-35,272,52,()=>GoHome(false),true);
        GardenPaper.Action(warning,"Back","取消",0,-101,272,52,()=>Confirm(false),true);
    }

    public void Open()
    {
        if (paused || !GardenUiInput.Begin(this,true)) return;
        if (!layer) Build();
        paused = true;
        speed = Time.timeScale;
        Time.timeScale = 0;
        gate.interactable = CanReturn();
        layer.gameObject.SetActive(true);
        Confirm(false);
    }

    private void Confirm(bool show)
    {
        primary.SetActive(!show);
        confirm.SetActive(show);
    }

    public void Resume()
    {
        if (!paused) return;
        paused = false;
        busy = false;
        if (controls) controls.interactable = true;
        Time.timeScale = speed;
        if (layer) layer.gameObject.SetActive(false);
        GardenUiInput.End(this);
    }

    private bool CanReturn()
    {
        var player = Move3D.Active;
        return player && player.controller && player.controller.enabled && !player.isInputLocked &&
            !AlembicPhotoEventListener.IsRepairing && !PlaqueWipeInteraction.IsFinishing &&
            TimeManager.Instance && !TimeManager.Instance.IsSwitching;
    }

    private void ReturnToGate()
    {
        if (!paused || !primary.activeSelf || !GardenUiInput.OwnedBy(this) || !CanReturn()) return;
        Resume();
        Move3D.Active.ReturnToGate();
        if (UIManager.Instance) UIManager.Instance.Notify("已回到安全处");
    }

    private void Save() => Request(false,true);
    private void GoHome(bool save) => Request(true,save);

    private void Request(bool leave,bool save)
    {
        if (!paused || busy) return;
        busy = true;
        controls.interactable = false;
        StartCoroutine(ContinueAfterWrite(leave,save));
    }

    private System.Collections.IEnumerator ContinueAfterWrite(bool leave,bool save)
    {
        var journal = GardenJournal.Instance;
        while (journal && journal.IsSaving) yield return null;
        if (!paused || !journal) { Resume(); yield break; }
        if (save) journal.SaveAsync(ok => {
            if (!this || !paused) return;
            if (ok && leave) LoadMenu();
            else Resume();
        });
        else LoadMenu();
    }

    private void LoadMenu()
    {
        // Keep the existing pause screen and exclusive UI ownership until Unity
        // unloads this scene. A failed request must leave this visit usable.
        try
        {
            var scene = SceneManager.GetActiveScene();
            if (SceneManager.LoadSceneAsync(scene.name,new LoadSceneParameters(LoadSceneMode.Single)) != null)
            {
                GardenUiInput.SetPlaying(false);
                return;
            }
        }
        catch (System.Exception e) { Debug.LogWarning("Garden menu load failed: " + e.GetType().Name); }
        Resume();
    }

    private void OnDisable() => Resume();
}
