using UnityEngine;
using UnityEngine.UI;

public class InventorySlot : MonoBehaviour
{
	[Header("UI 组件")]
	public Image icon;

	private ItemData item;

	public void AddItem(ItemData newItem)
	{
		item = newItem;
		icon.sprite = item.icon;
		icon.enabled = true;
	}

	public void ClearSlot()
	{
		item = null;
		icon.sprite = null;
		icon.enabled = false;
	}

	public void OnSlotClick()
	{
		if (item != null)
		{
			if (UIManager.Instance) UIManager.Instance.Notify(item.DisplayName);
		}
	}
}
