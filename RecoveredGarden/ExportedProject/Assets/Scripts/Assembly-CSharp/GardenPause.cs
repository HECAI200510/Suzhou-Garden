using UnityEngine;
using UnityEngine.SceneManagement;

// Escape always belongs to the topmost interaction first. Pausing while exploring
// never consumes a key that was used to dismiss another panel in the same frame.
[DefaultExecutionOrder(400)]
public sealed class GardenPause : MonoBehaviour
{
    private RectTransform layer;
    private GameObject primary, confirm;
    private bool paused;
    private float speed;
    public bool IsOpen => paused;

    private void Update()
    {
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
        var panel = GardenPaper.Box(layer,"Pause sheet",0,0,422,344,GardenPaper.Paper,true,true);
        GardenPaper.Box(panel.transform,"Top rule",0,154,371,2,GardenPaper.Gold);
        GardenPaper.Box(panel.transform,"Bottom rule",0,-154,371,2,GardenPaper.Gold);
        var content = GardenPaper.Rect(panel.transform,"Choices",0,0,390,306);
        primary = content.gameObject;
        GardenPaper.Text(content,"Title","稍歇",0,100,180,45,31,GardenPaper.Ink);
        GardenPaper.Action(content,"Resume","继续游园",0,34,272,54,Resume);
        GardenPaper.Action(content,"Save","F5  保存进度",0,-35,272,52,Save,true);
        GardenPaper.Action(content,"Menu","返回主菜单",0,-101,272,52,()=>Confirm(true),true);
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
        Time.timeScale = speed;
        if (layer) layer.gameObject.SetActive(false);
        GardenUiInput.End(this);
    }

    private void Save()
    {
        GardenJournal.Instance.Save();
        Resume();
    }

    private void GoHome(bool save)
    {
        if (save && !GardenJournal.Instance.Save()) { Resume(); return; }
        Resume();
        GardenUiInput.SetPlaying(false);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void OnDisable() => Resume();
}
