using System.Collections.Generic;
using UnityEngine;

public class PhotoTarget : MonoBehaviour
{
    [Header("目标信息")]
    public string id;
    public string displayName;
    [HideInInspector] public Collider col;

    private static readonly List<PhotoTarget> targets = new List<PhotoTarget>();
    public static IReadOnlyList<PhotoTarget> Active => targets;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Clear() => targets.Clear();

    private void OnEnable()
    {
        if (!col) col = GetComponent<Collider>();
        if (col && !string.IsNullOrWhiteSpace(id) && !targets.Contains(this)) targets.Add(this);
    }

    private void OnDisable() => targets.Remove(this);

    public static string Technique(string id)
    {
        switch (id)
        {
            case "zhaobi_full": return "障景";
            case "louchuang": return "隔景";
            case "duijing_ting": return "对景";
            case "kuangjing": return "框景";
            case "loujing": return "漏景";
            case "jiejing": return "借景";
            default: return "园景";
        }
    }
}
