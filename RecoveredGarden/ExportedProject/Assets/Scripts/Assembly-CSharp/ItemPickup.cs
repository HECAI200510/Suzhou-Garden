using System;
using UnityEngine;

public class ItemPickup : DualStateObject, IInteractable
{
	public ItemData itemToAdd;

    private string prompt;

    public string GetPrompt()
    {
        if (!itemToAdd) return null;
        return prompt ?? (prompt = "E 拾取 " + itemToAdd.DisplayName);
    }

    public void OnInteract()
    {
        var bag = InventoryManager.Instance;
        if (!itemToAdd || !bag || bag.HasItem(itemToAdd)) return;
        bag.AddItem(itemToAdd);
        if (UIManager.Instance)
        {
            int count = bag.inventory.FindAll(i => i && i.DisplayName == itemToAdd.DisplayName).Count;
            string label = itemToAdd.DisplayName;
            UIManager.Instance.NotifyPickup("已拾取 " + label + (count > 1 ? " ×" + count : ""));
        }
        Destroy(gameObject);
    }
}
