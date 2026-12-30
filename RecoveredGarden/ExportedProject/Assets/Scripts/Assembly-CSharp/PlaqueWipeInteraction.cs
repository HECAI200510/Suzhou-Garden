using System;
using System.Collections;
using UnityEngine;

public class PlaqueWipeInteraction : DualStateObject, IInteractable
{
	[Header("擦拭奖励")]
	public ItemData itemToAdd;

	public GameObject obj;

	[Header("动画设置")]
	public Animator animator;

	public string wipeSuccessAnimationStateName = "WipeSuccess";

    private static PlaqueWipeInteraction finishing;
    public static bool IsFinishing => finishing;
    private bool completed;

    public string GetPrompt() => completed ? null : "E 擦拭牌匾";

    public void OnInteract()
    {
        if (!completed && WipeMiniGameUI.Instance) WipeMiniGameUI.Instance.StartWipeGame(OnWipeSuccess);
    }

    private void OnWipeSuccess()
    {
        if (completed) return;
        completed = true;
        finishing = this;
        if (itemToAdd && InventoryManager.Instance)
        {
            InventoryManager.Instance.AddItem(itemToAdd);
            InventoryManager.Instance.RemoveItem(itemToAdd);
        }
        if (animator && !string.IsNullOrEmpty(wipeSuccessAnimationStateName))
            animator.SetTrigger("WipeFinished");
        if (UIManager.Instance) UIManager.Instance.NotifyWorldChange("牌匾擦净了", .92f);
        StartCoroutine(Reveal());
    }

    private IEnumerator Reveal()
    {
        yield return new WaitForSeconds(2);
        newObj();
        finishing = null;
        Destroy(gameObject);
    }

    public void newObj()
    {
        if (obj) obj.SetActive(true);
    }
}
