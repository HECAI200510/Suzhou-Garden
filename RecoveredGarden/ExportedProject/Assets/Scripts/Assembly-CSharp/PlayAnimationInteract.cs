using System;
using UnityEngine;

public class PlayAnimationInteract : DualStateObject, IInteractable
{
	[Header("动画设置")]
	[Tooltip("如果不拖入，默认获取物体自身的 Animator 组件")]
	public Animator targetAnimator;

	[Tooltip("在 Animator 状态机里设置的 Trigger 参数名称")]
	public string triggerName = "PlayAnim";

	[Header("交互设置")]
	public string interactPrompt = "启动机关";

	[Tooltip("勾选后，这个机关只能被触发一次（比如开宝箱、触发剧情塌陷）")]
	public bool playOnlyOnce = true;

    private bool hasTriggered;
    public bool Triggered => hasTriggered;
    public void RestoreOpen()
    {
        if (!targetAnimator) return;
        hasTriggered = true;
        targetAnimator.keepAnimatorStateOnDisable = true;
        if (targetAnimator.isActiveAndEnabled)
        {
            // Jump to the held final pose of the original study door animation.
            int state = Animator.StringToHash("Base Layer.Take 001");
            if (targetAnimator.HasState(0,state))
            {
                targetAnimator.Play(state,0,1);
                targetAnimator.Update(0);
            }
            else targetAnimator.SetTrigger(triggerName);
        }
    }

	protected override void Start()
	{
		base.Start();
		if (targetAnimator == null)
		{
			targetAnimator = GetComponent<Animator>();
		}
	}

	public string GetPrompt()
	{
		if (playOnlyOnce && hasTriggered)
		{
			return "";
		}
		return "E 启动机关";
	}

	public string GetInteractionPrompt()
	{
		return GetPrompt();
	}

	public void OnInteract()
	{
		if (!playOnlyOnce || !hasTriggered)
		{
			if (targetAnimator == null)
			{
				Debug.LogWarning("<color=red>" + base.gameObject.name + " 身上缺少 Animator 组件！</color>");
				return;
			}
            targetAnimator.keepAnimatorStateOnDisable = true;
			targetAnimator.SetTrigger(triggerName);
			hasTriggered = true;
			UIManager.Instance.HideInteractPrompt();
            if (UIManager.Instance) UIManager.Instance.Notify("机关已启动");
		}
	}

	public void RePrompt()
	{
	}
}
