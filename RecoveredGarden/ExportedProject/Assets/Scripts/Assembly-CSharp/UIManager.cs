using UnityEngine;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
	[Header("交互 UI 设置")]
	public GameObject interactUIPanel;

	public Text interactText;

	public static UIManager Instance { get; private set; }

    private string hint, notice;
    private float expires;
    private bool shown;
    private bool ambient;
    public bool HasNotice => notice != null && Time.unscaledTime < expires;
    public bool HasAction => notice != null || (!ambient && !string.IsNullOrEmpty(hint));
    public bool HasMessage => notice != null || !string.IsNullOrEmpty(hint);
    private TMPro.TMP_Text label;

    private void Awake()
    {
        Instance = this;
        if (interactUIPanel) interactUIPanel.SetActive(false);
    }

    private void Start()
    {
        var layer = GardenPaper.Layer(transform, "Garden actions", 70, false);
        label = GardenPaper.Hint(layer, "");
        label.transform.parent.gameObject.SetActive(false);
    }

    public void ShowInteractPrompt(string prompt, bool secondary = false)
    {
        hint = prompt;
        ambient = secondary;
    }
    public void HideInteractPrompt() => hint = null;

    public void Notify(string message, float seconds = 1.8f)
    {
        notice = message;
        expires = Time.unscaledTime + seconds;
    }

    private void LateUpdate()
    {
        if (Time.unscaledTime >= expires) notice = null;
        if (GardenTutorialHud.Instance && GardenTutorialHud.Instance.HasPriority) { if (shown) { label.transform.parent.gameObject.SetActive(false); shown = false; } return; }
        string text = GardenUiInput.Exploring && !GardenUiInput.BlockWorldInput ?
            (notice ?? hint) : null;
        bool visible = !string.IsNullOrEmpty(text);
        if (shown != visible && label)
        {
            label.transform.parent.gameObject.SetActive(visible);
            shown = visible;
        }
        if (visible && label && label.text != text) label.text = text;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
