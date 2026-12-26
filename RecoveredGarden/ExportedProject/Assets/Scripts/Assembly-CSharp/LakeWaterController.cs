using System.Collections.Generic;
using UnityEngine;

public class LakeWaterController : MonoBehaviour
{
	[Header("水位设置")]
	public float startY = -4f;

	public float endY;

	public float riseSpeed = 0.5f;

	[Header("触发条件")]
	[Tooltip("当背包移除列表中的这些物品时，水位会按比例上升")]
	public List<ItemData> triggerItems;

    private float targetY;
    private bool initialized;

    private void OnEnable()
    {
        InventoryManager.OnItemRemovedEvent += HandleItemConsumed;
        if (initialized) RefreshLevel();
    }

    private void Start()
    {
        if (initialized) return;
        SyncToRepairs();
    }

    public void SyncToRepairs()
    {
        initialized = true;
        RefreshLevel();
        var p = transform.localPosition;
        p.y = targetY;
        transform.localPosition = p;
    }

    private void OnDisable() => InventoryManager.OnItemRemovedEvent -= HandleItemConsumed;
    private void HandleItemConsumed(ItemData item) => RefreshLevel();

    // Recompute from completed repairs, including items used while this era was hidden.
    private void RefreshLevel()
    {
        int count = 0, complete = 0;
        var inventory = InventoryManager.Instance;
        if (triggerItems != null)
            foreach (var item in triggerItems)
            {
                if (!item) continue;
                count++;
                if (inventory && inventory.WasUsed(item)) complete++;
            }
        targetY = count > 0 ? Mathf.Lerp(startY, endY, (float)complete / count) : startY;
    }

    private void Update()
    {
        var p = transform.localPosition;
        if (Mathf.Approximately(p.y, targetY)) return;
        p.y = Mathf.MoveTowards(p.y, targetY, riseSpeed * Time.deltaTime);
        transform.localPosition = p;
    }
}
