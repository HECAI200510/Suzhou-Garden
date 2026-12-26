using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// World controls have one foreground owner. The AI settings window can temporarily
// cover the menu or a conversation without releasing the owner's cursor.
public static class GardenUiInput
{
    private static MonoBehaviour owner;
    private static CursorLockMode previousCursor;
    private static bool previousVisible;
    private static int releasedFrame = -1;

    public static bool Playing { get; private set; }
    public static bool HasOwner => owner;
    public static bool OwnedBy(MonoBehaviour candidate) => owner && owner == candidate;
    public static bool CanConfigure => (!owner || owner is Maomao) && !InTransition &&
        (!Move3D.Active || !Move3D.Active.InAir);

    public static bool IsTyping
    {
        get
        {
            var go = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (!go) return false;
            if (go.TryGetComponent<TMP_InputField>(out var tmp)) return tmp.isFocused;
            return go.TryGetComponent<InputField>(out var field) && field.isFocused;
        }
    }

    private static bool InTransition => UniversalCamera.Instance &&
        UniversalCamera.Instance.currentMode == UniversalCamera.CameraMode.Transition;

    public static bool WorldVisible => Playing && !owner && !GardenApiSettingsPanel.IsOpen && !InTransition;
    public static bool BlockWorldInput => !WorldVisible || releasedFrame == Time.frameCount ||
        GardenApiSettingsPanel.BlockGameplayInput || GardenTutorialHud.PointerRequested || IsTyping;

    public static bool Exploring => WorldVisible && (!UniversalCamera.Instance ||
        UniversalCamera.Instance.currentMode == UniversalCamera.CameraMode.ThirdPerson);
    public static bool CanExplore => Exploring && !BlockWorldInput &&
        (!Move3D.Active || (!Move3D.Active.isInputLocked && !Move3D.Active.InAir));
    public static bool PointerOverUI => Cursor.lockState != CursorLockMode.Locked &&
        EventSystem.current && EventSystem.current.IsPointerOverGameObject();

    public static void SetPlaying(bool value)
    {
        if (!value) owner = null;
        Playing = value;
        releasedFrame = Time.frameCount;
        SetPointer(!value);
        GardenTutorialHud.SetGameActive(value);
    }

    public static bool Begin(MonoBehaviour candidate, bool pointer, bool allowPhoto = false)
    {
        if (!candidate || (allowPhoto ? BlockWorldInput : !CanExplore)) return false;
        owner = candidate;
        previousCursor = Cursor.lockState;
        previousVisible = Cursor.visible;
        SetPointer(pointer);
        if (Move3D.Active) Move3D.Active.StopMovement();
        if (UIManager.Instance) UIManager.Instance.HideInteractPrompt();
        return true;
    }

    public static void End(MonoBehaviour candidate)
    {
        if (!OwnedBy(candidate)) return;
        owner = null;
        releasedFrame = Time.frameCount;
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        if (GardenApiSettingsPanel.IsOpen) return;
        Cursor.lockState = previousCursor;
        Cursor.visible = previousVisible;
    }

    public static void SetPointer(bool visible)
    {
        Cursor.lockState = visible ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = visible;
    }
}
