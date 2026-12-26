using System;
using System.Collections.Generic;
using UnityEngine;

public class InventoryManager : MonoBehaviour
{
	public List<ItemData> inventory = new List<ItemData>();

	public static InventoryManager Instance { get; private set; }

	public static event Action OnInventoryChanged;

	public static event Action<ItemData> OnItemRemovedEvent;

    public int Revision { get; private set; }
    private readonly HashSet<ItemData> used = new HashSet<ItemData>();

    private void Awake()
    {
        Instance = this;
        inventory.RemoveAll(item => !item);
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;
        OnInventoryChanged = null;
        OnItemRemovedEvent = null;
    }

    public void AddItem(ItemData item)
    {
        if (!item || HasItem(item)) return;
        inventory.Add(item);
        Revision++;
        OnInventoryChanged?.Invoke();
    }

    public void RemoveItem(ItemData item)
    {
        if (!item || !inventory.Remove(item)) return;
        used.Add(item);
        Revision++;
        OnInventoryChanged?.Invoke();
        OnItemRemovedEvent?.Invoke(item);
    }

    public IEnumerable<ItemData> Used => used;

    // Restore both sets before notifying observers. Water levels depend on the entire set.
    public void Restore(IEnumerable<ItemData> held, IEnumerable<ItemData> consumed)
    {
        inventory.Clear();
        inventory.AddRange(held);
        used.Clear();
        used.UnionWith(consumed);
        Revision++;
        OnInventoryChanged?.Invoke();
        foreach (var part in used) OnItemRemovedEvent?.Invoke(part);
    }

    public bool HasItem(ItemData item) => item && inventory.Contains(item);
    public bool WasUsed(ItemData item) => item && used.Contains(item);
    public bool HasItemById(string itemId) => inventory.Exists(item => item && item.id == itemId);
}
