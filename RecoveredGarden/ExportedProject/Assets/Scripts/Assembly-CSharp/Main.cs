using UnityEngine;

public class Main : MonoBehaviour
{
    private void Awake()
    {
        GardenUiInput.SetPlaying(false);
        // Both original canvases use 1920 x 1080 artwork. Fit their complete design
        // even in narrow windows or on an ultrawide display.
        foreach (var canvas in FindObjectsOfType<UnityEngine.UI.CanvasScaler>(true))
            if ((canvas.name == "Canva" || canvas.name == "Canvas") &&
                canvas.uiScaleMode == UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize)
                canvas.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
        if (!GetComponent<GardenJournal>()) gameObject.AddComponent<GardenJournal>();
        if (GetComponent<AudioSource>() && !GetComponent<GardenAudio>()) gameObject.AddComponent<GardenAudio>();
    }
    private void Start() => PanelMgr.Instance.ShowPanel<StartPanel>();
}
