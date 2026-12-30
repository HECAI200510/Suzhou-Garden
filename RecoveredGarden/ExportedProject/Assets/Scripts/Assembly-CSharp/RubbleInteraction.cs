using UnityEngine;

public class RubbleInteraction : DualStateObject, IInteractable
{
    public ItemData requiredTool;
    public GameObject gateToOpen;
    private string missing, action;

    // 两处藤障各自判定、共用一把剪刀。提示和执行必须读取同一份背包状态。
    public string GetPrompt()
    {
        if (!requiredTool || !InventoryManager.Instance) return null;
        if (!InventoryManager.Instance.HasItem(requiredTool))
            return missing ?? (missing = "需" + requiredTool.DisplayName + " · T 切换兴衰");
        return action ?? (action = requiredTool.id == "tool_clean1" ? "E 剪开藤蔓" : "E 清理障碍");
    }

    public void OnInteract()
    {
        var bag = InventoryManager.Instance;
        if (!bag || !requiredTool) return;
        if (!bag.HasItem(requiredTool))
        {
            if (UIManager.Instance) UIManager.Instance.Notify("去兴盛时找" + requiredTool.DisplayName);
            return;
        }
        // There is one pair of shears and two independent vine barriers.
        if (requiredTool.id != "tool_clean1") bag.RemoveItem(requiredTool);
        else GardenAudio.Prune();
        if (gateToOpen) gateToOpen.SetActive(false);
        if (UIManager.Instance) UIManager.Instance.NotifyWorldChange("障碍已清理");
        Destroy(gameObject);
    }
}
