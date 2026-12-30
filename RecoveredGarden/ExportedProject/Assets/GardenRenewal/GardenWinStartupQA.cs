#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
// Optional standalone menu smoke test. Takes no input, never visits the
// garden, never opens settings and never creates or replaces a save.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public sealed class GardenWinStartupQA : MonoBehaviour
{
    private string screenshot;
    private float started;
    private bool navReady;
    private bool pending;
    private bool finished;
    private float requested;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnableForThisRun()
    {
        if (!Application.isBatchMode || Application.companyName != "GardenRenewal" ||
            Application.productName != "SuzhouGardenRenewed") return;
        var args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "-garden-menu-check") < 0) return;
        int index = Array.IndexOf(args, "-logFile");
        if (index < 0 || index + 1 >= args.Length || !Path.IsPathRooted(args[index + 1])) return;
        var log = new FileInfo(args[index + 1]);
        var directory = log.Directory;
        const string prefix = "GardenWinQA-";
        if (directory == null || !directory.Exists || log.Name != "Player-QA.log" ||
            !directory.Name.StartsWith(prefix, StringComparison.Ordinal) ||
            !Guid.TryParseExact(directory.Name.Substring(prefix.Length), "N", out _)) return;
        // No player data of any kind may be present. An empty directory
        // left by a prior smoke test is fine. Never touch PlayerPrefs here.
        string folder = Application.persistentDataPath;
        if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
        {
            Debug.LogError("GARDEN_QA_PROTECTED_DATA");
            Application.Quit(8);
            return;
        }
        var instance = new GameObject("Windows menu QA").AddComponent<GardenWinStartupQA>();
        instance.screenshot = Path.Combine(directory.FullName, "menu.png");
        instance.started = Time.realtimeSinceStartup;
        Debug.Log("GARDEN_QA_BEGIN");
    }

    private static bool Ready(Button b)
    {
        return b && b.isActiveAndEnabled && b.IsInteractable() && b.targetGraphic &&
            b.targetGraphic.isActiveAndEnabled && InView(b.transform as RectTransform);
    }

    private static bool InView(RectTransform rect)
    {
        if (!rect || !rect.gameObject.activeInHierarchy || rect.rect.width < 2 || rect.rect.height < 2)
            return false;
        var canvas = rect.GetComponentInParent<Canvas>();
        if (!canvas || !canvas.isActiveAndEnabled) return false;
        var root = canvas.rootCanvas;
        var camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
        Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
        return point.x >= 0 && point.x < Screen.width && point.y >= 0 && point.y < Screen.height;
    }

    private static bool VerifyGuide()
    {
        int enabledAgents = 0, attached = 0, clearBodies = 0;
        var guides = FindObjectsOfType<Agent>();
        foreach (var guide in guides)
        {
            if (!guide.isActiveAndEnabled || !guide.targeter || !guide.GetComponent<Maomao>()) continue;
            NavMeshAgent agent = guide.agent;
            if (!agent || !agent.isActiveAndEnabled) continue;
            ++enabledAgents;
            if (agent.isOnNavMesh) ++attached;
            var body = guide.GetComponent<CharacterController>();
            if (!body || !body.enabled) ++clearBodies;
        }
        Debug.Log("GARDEN_QA_NAV guides=" + guides.Length + " enabled=" + enabledAgents +
            " isOnNavMesh=" + attached + " bodyFree=" + clearBodies);
        return guides.Length == 1 && enabledAgents == 1 && attached == 1 && clearBodies == 1;
    }

    private void Update()
    {
        if (finished) return;
        var elapsed = Time.realtimeSinceStartup - started;
        if (pending && Time.realtimeSinceStartup - requested >= 1.8f)
        {
            RenderMenu();
            return;
        }
        if (elapsed > 22f)
        {
            finished = true;
            Debug.LogError("GARDEN_QA_NO_MENU");
            Application.Quit(4);
            return;
        }
        if (pending || elapsed < 3.5f || Time.frameCount < 8) return;
        var menu = FindObjectOfType<StartPanel>();
        if (!menu || menu.isHide || !menu.group || menu.group.alpha < .95f ||
            !menu.group.interactable || !menu.group.blocksRaycasts || !Ready(menu.start) ||
            !Ready(menu.setting) || !Ready(menu.extra) || !Ready(menu.quit) ||
            !InView(menu.transform.Find("Title/Image") as RectTransform)) return;
        navReady = VerifyGuide();
        pending = true;
        requested = Time.realtimeSinceStartup;
        Debug.Log("GARDEN_QA_MENU_VISIBLE buttons=4 title=1");
        StartCoroutine(Record());
    }

    private static bool Usable(Texture2D shot)
    {
        if (!shot || shot.width != 1280 || shot.height != 720) return false;
        Color32[] pixels = shot.GetPixels32();
        int low = 765, high = 0;
        for (int i=0; i<pixels.Length; i+=131)
        {
            int level = pixels[i].r + pixels[i].g + pixels[i].b;
            low = Mathf.Min(low, level);
            high = Mathf.Max(high, level);
        }
        return high - low > 92;
    }

    private void Finish(Texture2D shot, string source)
    {
        finished = true;
        try
        {
            if (!Usable(shot)) throw new InvalidOperationException();
            byte[] bytes = shot.EncodeToPNG();
            if (bytes == null || bytes.Length < 512) throw new InvalidOperationException();
            using (var file = new FileStream(screenshot, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                file.Write(bytes, 0, bytes.Length);
            Debug.Log("GARDEN_QA_CAPTURE " + shot.width + "x" + shot.height + " source=" + source);
            Application.Quit(navReady ? 0 : 9);
        }
        catch (Exception e)
        {
            Debug.LogError("GARDEN_QA_CAPTURE_FAILED " + e.GetType().Name);
            Application.Quit(5);
        }
        finally
        {
            if (shot) Destroy(shot);
        }
    }

    private IEnumerator Record()
    {
        yield return new WaitForEndOfFrame();
        if (finished) yield break;
        Texture2D shot = null;
        bool good = false;
        try
        {
            shot = ScreenCapture.CaptureScreenshotAsTexture();
            good = Usable(shot);
        }
        catch (Exception) { good = false; }
        if (good) { Finish(shot, "framebuffer"); yield break; }
        if (shot) Destroy(shot);
        // If this coroutine never resumes, Update has its own independent deadline.
        requested = -10f;
    }

    private void RenderMenu()
    {
        finished = true;
        Debug.Log("GARDEN_QA_FALLBACK_URP");
        Texture2D shot = null;
        try
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !Camera.main)
                throw new InvalidOperationException();
            shot = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            Draw(Camera.main, shot);
        }
        catch (Exception e)
        {
            if (shot) Destroy(shot);
            Debug.LogError("GARDEN_QA_CAPTURE_FAILED " + e.GetType().Name);
            Application.Quit(6);
            return;
        }
        Finish(shot, "urp-rerender");
    }

    // Standalone version of the existing GardenArtPreview capture. If batch
    // mode has no presentable swapchain, render the same camera and UI to an RT.
    private static void Draw(Camera view, Texture2D image)
    {
        int width = image.width, height = image.height;
        var layers = FindObjectsOfType<Canvas>().Where(c => c.isRootCanvas &&
            c.isActiveAndEnabled && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
        var cameras = layers.Select(c => c.worldCamera).ToArray();
        var distances = layers.Select(c => c.planeDistance).ToArray();
        var scalers = layers.Select(c => c.GetComponent<CanvasScaler>()).ToArray();
        var wasEnabled = scalers.Select(s => s && s.enabled).ToArray();
        var scales = layers.Select(c => c.scaleFactor).ToArray();
        var target = new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);
        var oldTarget = view.targetTexture;
        var oldActive = RenderTexture.active;
        var oldAspect = view.aspect;
        try
        {
            if (!target.Create()) throw new InvalidOperationException();
            view.targetTexture = target;
            view.aspect = (float)width/height;
            for (int i=0;i<layers.Length;i++)
            {
                if (wasEnabled[i] && scalers[i].uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                {
                    var scaler = scalers[i];
                    var size = scaler.referenceResolution;
                    float x = width/size.x, y = height/size.y;
                    scaler.enabled = false;
                    layers[i].scaleFactor = scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Expand ?
                        Mathf.Min(x,y) : scaler.screenMatchMode == CanvasScaler.ScreenMatchMode.Shrink ?
                        Mathf.Max(x,y) : Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(x,2),Mathf.Log(y,2),scaler.matchWidthOrHeight));
                }
                layers[i].renderMode = RenderMode.ScreenSpaceCamera;
                layers[i].worldCamera = view;
                layers[i].planeDistance = view.nearClipPlane + .065f;
            }
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(view, new UniversalRenderPipeline.SingleCameraRequest{destination=target});
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(view, new UniversalRenderPipeline.SingleCameraRequest{destination=target});
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0,0,width,height),0,0,false);
        }
        finally
        {
            view.targetTexture = oldTarget;
            view.aspect = oldAspect;
            RenderTexture.active = oldActive;
            for (int i=0;i<layers.Length;i++)
            {
                if (!layers[i]) continue;
                layers[i].renderMode = RenderMode.ScreenSpaceOverlay;
                layers[i].worldCamera = cameras[i];
                layers[i].planeDistance = distances[i];
                if (scalers[i]) scalers[i].enabled = wasEnabled[i];
                layers[i].scaleFactor = scales[i];
            }
            target.Release();
            Destroy(target);
        }
    }
}
#endif