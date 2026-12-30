// Garden.Touch.v1
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
using Input=GardenTouchInput;
#endif
using System;
using System.Collections;
using UnityEngine;

public class TimeManager : MonoBehaviour
{
	public enum TimeState
	{
		Decay = 0,
		Prosperity = 1
	}

	[Header("过渡设置")]
	public CanvasGroup fadePanel;

	public float fadeDuration = 0.5f;

	public Move3D playerScript;

    public static TimeManager Instance { get; private set; }
    public TimeState CurrentState { get; private set; }
    public bool IsSwitching { get; private set; }
    public event Action<TimeState> OnTimeChanged;

    private void Awake()
    {
        Instance = this;
        if (fadePanel)
        {
            fadePanel.alpha = 0;
            fadePanel.blocksRaycasts = false;
        }
    }

    private void Start()
    {
        if (!playerScript || !playerScript.isActiveAndEnabled) playerScript = Move3D.Active;
    }

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.T) || IsSwitching || !GardenUiInput.CanExplore) return;
        if (AlembicPhotoEventListener.IsRepairing || PlaqueWipeInteraction.IsFinishing)
        {
            if (UIManager.Instance) UIManager.Instance.Notify("这处还在修缮，稍等片刻");
            return;
        }
        StartCoroutine(SwitchTimeRoutine());
    }

    // 淡到最暗时切换整座园子的状态。让出一帧后再显景，禁用或中断也要交还输入权。
    private IEnumerator SwitchTimeRoutine()
    {
        if (IsSwitching || !GardenUiInput.Begin(this, false)) yield break;
        IsSwitching = true;
        try
        {
            yield return Fade(0, 1);
            ApplyState(CurrentState == TimeState.Decay ? TimeState.Prosperity : TimeState.Decay);
            yield return null;
            yield return Fade(1, 0);
        }
        finally { FinishSwitch(); }
        if (UIManager.Instance) UIManager.Instance.NotifyWorldChange(CurrentState == TimeState.Decay ? "衰败时" : "兴盛时", 1.35f);
    }

    // 先通知双态物件，再同步物理变换。换时以后立刻按互动键，射线应看到新墙面和新水位下的碰撞体。
    public void ApplyState(TimeState state)
    {
        CurrentState = state;
        OnTimeChanged?.Invoke(CurrentState);
        Physics.SyncTransforms();
        if (!SkyboxManager.Instance) return;
        if (CurrentState == TimeState.Decay) SkyboxManager.Instance.SetDecaySky();
        else SkyboxManager.Instance.SetProsperitySky();
    }

    private IEnumerator Fade(float from, float to)
    {
        if (!fadePanel) yield break;
        float t = 0;
        while (t < fadeDuration)
        {
            t += Time.unscaledDeltaTime;
            fadePanel.alpha = Mathf.SmoothStep(from, to, t / fadeDuration);
            yield return null;
        }
        fadePanel.alpha = to;
    }

    private void FinishSwitch()
    {
        if (fadePanel) fadePanel.alpha = 0;
        IsSwitching = false;
        GardenUiInput.End(this);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (IsSwitching) FinishSwitch();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
