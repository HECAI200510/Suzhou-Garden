using System;
using System.Collections.Generic;
using UnityEngine;

public class FragmentCombineInteract : DualStateObject, IInteractable
{
	[Header("合成需求")]
	[Tooltip("拖入本处修缮所需的全部材料")]
	public List<ItemData> requiredFragments;

	[Header("替换结果")]
	[Tooltip("拼合成功后要生成的新模型预制体")]
	public GameObject repairedModelPrefab;

	[Tooltip("新模型生成的位置，不填则默认在当前物体位置")]
	public Transform spawnPoint;

	[Header("表现效果 (可选)")]
	public ParticleSystem combineEffect;

	public AudioClip combineSound;

    private int cachedRevision = -1;
    private string prompt;
    private bool ready;

    public string GetPrompt()
    {
        var bag = InventoryManager.Instance;
        if (!bag || !repairedModelPrefab || requiredFragments == null || requiredFragments.Count == 0) return null;
        if (bag.Revision == cachedRevision) return prompt;
        int present = 0;
        foreach (var part in requiredFragments)
        {
            if (!part) return null;
            if (bag.HasItem(part)) present++;
        }
        cachedRevision = bag.Revision;
        ready = present == requiredFragments.Count;
        string material = requiredFragments[0].DisplayName;
        if (ready) prompt = requiredFragments.Count > 1 ? "E 拼合" + material : "E 修缮 · " + material;
        else prompt = requiredFragments.Count > 1 ?
            material + " " + present + "/" + requiredFragments.Count : "需要" + material;
        return prompt;
    }

    // 碎片是否凑齐由持有物决定。改动碎片数量时，同步检查场景摆放、提示、教学页和旧档恢复。
    public void OnInteract()
    {
        if (GetPrompt() == null) return;
        if (!ready)
        {
            if (UIManager.Instance)
            {
                var part = requiredFragments[0];
                UIManager.Instance.Notify(part.id == "budding_branch" ? "兴盛时才有带芽枝条" :
                    requiredFragments.Count == 1 ? "还缺" + part.DisplayName : "收集" + prompt);
            }
            return;
        }
        var bag = InventoryManager.Instance;
        foreach (var part in requiredFragments) bag.RemoveItem(part);

        RevealModel();

        var origin = spawnPoint ? spawnPoint : transform;
        if (combineEffect) Instantiate(combineEffect, origin.position, Quaternion.identity);
        if (combineSound) AudioSource.PlayClipAtPoint(combineSound, origin.position, GardenAudio.Effects);
        if (UIManager.Instance) UIManager.Instance.NotifyWorldChange("修好了", .85f);
        Destroy(gameObject);
    }

    public void RevealModel()
    {
        // The water pavilion uses the same model as its prosperity counterpart.
        if (repairedModelPrefab.TryGetComponent<DualStateObject>(out var model) && model.objectEra != objectEra)
            model.MarkRestored();
        else repairedModelPrefab.SetActive(true);
    }
}
