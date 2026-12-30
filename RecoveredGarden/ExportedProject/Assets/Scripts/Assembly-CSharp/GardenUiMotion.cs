using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class GardenUiMotion : MonoBehaviour
{
    private static GardenUiMotion instance;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if(instance)return;instance=new GameObject("Garden UI motion").AddComponent<GardenUiMotion>();DontDestroyOnLoad(instance.gameObject);
    }
    private void OnEnable(){SceneManager.sceneLoaded+=Loaded;StartCoroutine(Discover());}
    private void OnDisable(){SceneManager.sceneLoaded-=Loaded;}
    private void Loaded(Scene s,LoadSceneMode mode){StartCoroutine(Discover());}
    private IEnumerator Discover(){yield return null;RegisterScenePanels();ScanControls();}
    public static GardenJellyMotion Attach(GameObject go)
    {
        if(!go || go.GetComponent<UnityEngine.UI.InputField>() || go.GetComponent<TMPro.TMP_InputField>() || !(go.transform is RectTransform) || go.GetComponent<Canvas>() || go.GetComponent<Animator>() || go.GetComponent<Animation>())return null;
        var motion=go.GetComponent<GardenJellyMotion>();return motion?motion:go.AddComponent<GardenJellyMotion>();
    }
    public static void RegisterTree(GameObject root)
    {
        if(!root)return;foreach(var c in root.GetComponentsInChildren<Selectable>(true))Attach(c.gameObject);
    }
    public static void RegisterPanel(GameObject root)
    {
        if(!root)return;
        if(root.GetComponent<StartPanel>()){RegisterTree(root);return;}
        if(root.GetComponent<Canvas>())
        {
            foreach(Transform child in root.transform)if(child.GetComponent<Graphic>() || child.GetComponentsInChildren<Selectable>(true).Length>0)Attach(child.gameObject);
        }
        else Attach(root);
        RegisterTree(root);
    }
    public static void ScanControls(){foreach(var c in Object.FindObjectsOfType<Selectable>(true))Attach(c.gameObject);}
    public static void RegisterScenePanels()
    {
        foreach(var p in Object.FindObjectsOfType<BasePanel>(true))RegisterPanel(p.gameObject);
        foreach(var p in Object.FindObjectsOfType<AlbumManager>(true)){RegisterPanel(p.albumUIPanel);RegisterPanel(p.fullScreenPanel);}
        foreach(var p in Object.FindObjectsOfType<InventoryUI>(true))RegisterPanel(p.inventoryPanel);
        // Guide and viewfinder stay fixed while targeting.
        foreach(var p in Object.FindObjectsOfType<Maomao>(true)){RegisterPanel(p.dialoguePanel);RegisterPanel(p.loadingPanel);}
        foreach(var p in Object.FindObjectsOfType<PhotoSystem>(true))RegisterTree(p.photoUI);
        foreach(var p in Object.FindObjectsOfType<WipeMiniGameUI>(true))RegisterPanel(p.wipePanel);
        foreach(var p in Object.FindObjectsOfType<VideoReadInteract>(true)){RegisterPanel(p.videoCanvasObject);RegisterPanel(p.nextUIPanel);}
    }
}
