using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class PanelMgr
{
    private Transform canvasTrs;
    // Only the menu prefab is shared by every return to the gate. Keep the
    // resource, never an instantiated panel, its callbacks or a scene canvas.
    private GameObject menuPrefab;
    public static PanelMgr Instance { get; } = new PanelMgr();
    public readonly Dictionary<string, BasePanel> panelsDic = new Dictionary<string, BasePanel>();

    private PanelMgr() { }

    public T ShowPanel<T>() where T : BasePanel
    {
        var existing = GetPanel<T>();
        if (existing) return existing;
        if (!canvasTrs) canvasTrs = GameObject.Find("Canvas").transform;
        string key = typeof(T).Name;
        bool menu = typeof(T) == typeof(StartPanel);
        var prefab = menu && menuPrefab ? menuPrefab : Resources.Load<GameObject>("UI/" + key);
        if (menu) menuPrefab = prefab;
        var panel = Object.Instantiate(prefab, canvasTrs, false).GetComponent<T>();
        panelsDic[key] = panel;
        panel.ShowMe();
        return panel;
    }

    public void HidePanel<T>(UnityAction call = null) where T : BasePanel
    {
        var panel = GetPanel<T>();
        panelsDic.Remove(typeof(T).Name);
        if (panel) panel.HideMe(call);
    }

    public T GetPanel<T>() where T : BasePanel
    {
        return panelsDic.TryGetValue(typeof(T).Name, out var panel) && panel ? panel as T : null;
    }
}
