using System;
using UnityEngine;
using UnityEngine.Events;

public abstract class BasePanel : MonoBehaviour
{
	public bool isHide;

	public CanvasGroup group;

	public float speed = 3f;

	public UnityAction callback;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (!group) group = gameObject.AddComponent<CanvasGroup>();
        Init();
        foreach (var label in GetComponentsInChildren<UnityEngine.UI.Text>(true)) GardenLettering.Apply(label);
    }

    protected abstract void Init();

    public virtual void ShowMe()
    {
        GardenUiMotion.RegisterPanel(gameObject);
        group.alpha = 0f;
        group.blocksRaycasts = group.interactable = true;
        isHide = false;
    }

    public virtual void HideMe(UnityAction call = null)
    {
        if (isHide) return;
        group.blocksRaycasts = group.interactable = false;
        callback = call;
        isHide = true;
    }

    private void Update()
    {
        float target = isHide ? 0f : 1f;
        if (group.alpha != target)
            group.alpha = Mathf.MoveTowards(group.alpha, target, Mathf.Max(.1f, speed) * Time.unscaledDeltaTime);
        if (!isHide || group.alpha > 0) return;
        enabled = false;
        Destroy(gameObject);
        callback?.Invoke();
    }
}
