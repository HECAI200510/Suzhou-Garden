using UnityEngine;

[CreateAssetMenu(fileName = "New Item", menuName = "Inventory/Item Data")]
public class ItemData : ScriptableObject
{
	public string id;

	public string itemName;

	public Sprite icon;

	public bool isKeyItem;

	[TextArea]
	public string description;

    public string DisplayName
    {
        get
        {
            if (id != null && id.StartsWith("fragment", System.StringComparison.Ordinal))
                return "透窗碎片";
            if (id == "suipian" || id == "suipian1") return "水榭碎片";
            return itemName;
        }
    }
}
