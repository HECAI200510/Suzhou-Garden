// Garden.Touch.v1
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// World controls have one foreground owner. The AI settings window can temporarily
// cover the menu or a conversation without releasing the owner's cursor.
public static class GardenUiInput
{
    private static MonoBehaviour owner;
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
    internal static MonoBehaviour TouchOwner => owner;
#endif
    private static CursorLockMode previousCursor;
    private static bool previousVisible;
    private static int releasedFrame = -1;

    public static bool Playing { get; private set; }
    public static bool HasOwner => owner;
    public static bool OwnedBy(MonoBehaviour candidate) => owner && owner == candidate;
    public static bool CanConfigure => !GardenScrollView.BlocksInput && !PhotoSystem.IsCapturing &&
        (!GardenJournal.Instance || !GardenJournal.Instance.IsResuming) &&
        (!owner || owner is Maomao) && !InTransition &&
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
    private static bool WorldBlocked => PhotoSystem.IsCapturing || !WorldVisible || releasedFrame == Time.frameCount ||
        GardenApiSettingsPanel.BlockGameplayInput || GardenScrollView.UsingArrows || IsTyping;
    public static bool BlockWorldInput => WorldBlocked || GardenTutorialHud.PointerRequested;

    public static bool Exploring => WorldVisible && (!UniversalCamera.Instance ||
        UniversalCamera.Instance.currentMode == UniversalCamera.CameraMode.ThirdPerson);
    public static bool CanExplore => ReadyToExplore && !GardenTutorialHud.PointerRequested;
    private static bool ReadyToExplore => Exploring && !WorldBlocked &&
        (!Move3D.Active || (!Move3D.Active.isInputLocked && !Move3D.Active.InAir));
    public static bool PointerOverUI => Cursor.lockState != CursorLockMode.Locked &&
        EventSystem.current && EventSystem.current.IsPointerOverGameObject();

    public static void SetPlaying(bool value)
    {
        if (!value) { GardenScrollView.ResetVisit(); owner = null; }
        Playing = value;
        releasedFrame = Time.frameCount;
        SetPointer(!value);
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        // The touch guide is opened by the illustrated help button.
#else
        GardenTutorialHud.SetGameActive(value);
#endif
    }

    // 每个弹层持有自己的输入权。相机处在取景模式时，只有显式允许的界面才能接手。
    public static bool Begin(MonoBehaviour candidate, bool pointer, bool allowPhoto = false)
    {
        if (!candidate) return false;
        // Alt exposes the desktop question mark. Only its own sheet may take
        // that pointer, and only when all ordinary exploration locks are clear.
        if (candidate is GardenScrollView)
        {
            if (!ReadyToExplore) return false;
        }
        else if (allowPhoto ? BlockWorldInput : !CanExplore) return false;
        owner = candidate;
        previousCursor = Cursor.lockState;
        previousVisible = Cursor.visible;
        SetPointer(pointer);
        if (Move3D.Active) Move3D.Active.StopMovement();
        if (UIManager.Instance) UIManager.Instance.HideInteractPrompt();
        return true;
    }

    // 只让原持有者交还输入。关闭按钮的这一帧仍要拦住世界操作，否则合卷的点击可能顺手拍下一张照片。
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
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        Cursor.lockState = CursorLockMode.None;
#else
        Cursor.lockState = visible ? CursorLockMode.None : CursorLockMode.Locked;
#endif
        Cursor.visible = visible;
    }
}
