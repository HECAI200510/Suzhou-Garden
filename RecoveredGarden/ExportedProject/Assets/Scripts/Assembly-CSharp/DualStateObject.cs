using UnityEngine;

public class DualStateObject : MonoBehaviour
{
    [Header("时空设置")]
    public TimeManager.TimeState objectEra;
    [Tooltip("仅切换此物体的渲染显示")]
    public bool visualOnly;

    private Renderer[] visuals;
    private TimeManager clock;
    private bool restored;

    protected virtual void Start()
    {
        clock = TimeManager.Instance;
        if (!clock) return;
        clock.OnTimeChanged += HandleTimeChange;
        HandleTimeChange(clock.CurrentState);
    }

    // A completed repair can reuse a model originally shown only in the prosperous era.
    public void MarkRestored()
    {
        restored = true;
        gameObject.SetActive(true);
        if (clock) HandleTimeChange(clock.CurrentState);
    }

    protected virtual void OnDestroy()
    {
        if (clock) clock.OnTimeChanged -= HandleTimeChange;
    }

    protected virtual void HandleTimeChange(TimeManager.TimeState newState)
    {
        bool active = restored || newState == objectEra;
        if (!visualOnly)
        {
            if (gameObject.activeSelf != active) gameObject.SetActive(active);
            return;
        }
        if (visuals == null) visuals = GetComponentsInChildren<Renderer>(true);
        foreach (var renderer in visuals) if (renderer) renderer.forceRenderingOff = !active;
    }
}
