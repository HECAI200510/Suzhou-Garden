// Garden.Touch.v1
using UnityEngine;
using UnityEngine.UI;

// Resolve the single action strip after camera, pause and guide have settled.
[DefaultExecutionOrder(650)]
public class UIManager : MonoBehaviour
{
	[Header("交互 UI 设置")]
	public GameObject interactUIPanel;

	public Text interactText;

	public static UIManager Instance { get; private set; }

    private string hint, notice;
    private float expires, releaseWorld;
    private bool shown;
    private bool ambient;
    private bool pickupReceipt, worldReceipt;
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
        // The guide contains the companion and inventory shortcuts.
        // Keep the exploration screen for actionable prompts only.
        hint = secondary ? null : prompt;
        ambient = secondary;
        // Move3D publishes only the reachable action selected by its focus query.
        // Discard an old pickup here, so it cannot reappear when focus is lost.
        if (pickupReceipt && !string.IsNullOrEmpty(hint))
        {
            worldReceipt = pickupReceipt = false;
            notice = null;
        }
    }
    public void HideInteractPrompt() => hint = null;

    public void NotifyPickup(string message)
    {
        Notify(message, .90f);
        pickupReceipt = true;
    }

    // A short world-state receipt may overlap the next reachable shears
    // action. Other notices (including failures) retain their normal priority.
    public void NotifyWorldChange(string message, float seconds = 1.8f)
    {
        Notify(message, seconds);
        worldReceipt = true;
        releaseWorld = Time.unscaledTime + .43f;
    }

    private static bool HasShearsAction()
    {
        var visitor = Move3D.Active;
        if (!visitor) return false;
        var action = visitor.CurrentAction;
        if (action is ItemPickup pickup && pickup)
            return pickup.itemToAdd && pickup.itemToAdd.id == "tool_clean1";
        return action is RubbleInteraction vine && vine &&
               vine.requiredTool && vine.requiredTool.id == "tool_clean1";
    }

    public void Notify(string message, float seconds = 1.8f)
    {
        pickupReceipt = false;
        worldReceipt = false;
        notice = message;
        expires = Time.unscaledTime + seconds;
    }

    private void LateUpdate()
    {
        if (notice != null && (Time.unscaledTime >= expires ||
            (worldReceipt && !string.IsNullOrEmpty(hint) && (HasShearsAction() || Time.unscaledTime>=releaseWorld))))
        {
            worldReceipt = pickupReceipt = false;
            notice = null;
        }
        bool guide = GardenTutorialHud.Instance && GardenTutorialHud.Instance.HasPriority;
        string text = !guide && GardenUiInput.Exploring && !GardenUiInput.BlockWorldInput ?
            (notice ?? hint) : null;
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        text=GardenTouchInput.Prompt(text);
#endif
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
