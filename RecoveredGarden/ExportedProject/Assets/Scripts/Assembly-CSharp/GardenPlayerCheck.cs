using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Opt-in player verification. Never redirect gameplay sessions to a test save
// or touch a real visit, even if the player used F5 in an earlier game.
public sealed class GardenPlayerCheck : MonoBehaviour
{
    public static readonly bool Active = !Application.isEditor &&
        Array.IndexOf(Environment.GetCommandLineArgs(), "-garden-check") >= 0;
    private static string output;
    public static string Output
    {
        get
        {
            if (!Active) throw new InvalidOperationException("Garden check is disabled.");
            if (output == null)
            {
                string path = Path.Combine(Path.GetTempPath(), "GardenCheck-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(path);
                output = path;
            }
            return output;
        }
    }
    int passed, errors;
    float deadline;
    bool finished;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        if (!Active) return;
        var root = new GameObject("Garden player check");
        DontDestroyOnLoad(root);
        root.AddComponent<GardenPlayerCheck>();
    }
    void Awake()
    {
        deadline = Time.realtimeSinceStartup + 420f;
        Application.logMessageReceived += Observe;
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;
    }
    // Hidden players can skip presentation and report thousands of updates per second.
    // Pace just this diagnostic process so the controller has a meaningful physics step.
    void LateUpdate()
    {
        if (Time.unscaledDeltaTime < .006f) System.Threading.Thread.Sleep(10);
    }
    void Observe(string text, string trace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors++;
    }
    void OnDestroy() { Application.logMessageReceived -= Observe; }
    void Update()
    {
        if (!finished && Time.realtimeSinceStartup > deadline) Exit(false, "timeout");
    }
    void Exit(bool ok, string reason)
    {
        if (finished) return;
        finished = true;
        Debug.LogFormat("GARDEN_CHECK {0} checks={1} errors={2} {3}", ok ? "PASS" : "FAIL", passed, errors, reason);
        Application.Quit(ok ? 0 : 3);
    }
    void Expect(bool value,string name)
    {
        if (!value) throw new InvalidOperationException(name);
        passed++;
        Debug.Log("GARDEN_OK " + name);
    }
    IEnumerator Start()
    {
        Debug.Log("GARDEN_OUTPUT " + Output);
        IEnumerator route = Visit();
        while (!finished)
        {
            object delay;
            try
            {
                if (!route.MoveNext()) { Exit(errors == 0,"route-complete"); yield break; }
                delay = route.Current;
            }
            catch (Exception e)
            {
                Exit(false,e.GetType().Name+" "+e.Message);
                yield break;
            }
            yield return delay;
        }
    }
    void Picture(string name)
    {
        Camera camera=Camera.main;
        int width=Screen.width, height=Screen.height;
        var overlays=UnityEngine.Object.FindObjectsOfType<Canvas>().Where(c=>c.isRootCanvas && c.renderMode==RenderMode.ScreenSpaceOverlay).ToArray();
        var cameras=overlays.Select(c=>c.worldCamera).ToArray();var distances=overlays.Select(c=>c.planeDistance).ToArray();
        var scalers=overlays.Select(c=>c.GetComponent<CanvasScaler>()).ToArray();var enabled=scalers.Select(s=>s && s.enabled).ToArray();var factors=overlays.Select(c=>c.scaleFactor).ToArray();
        var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);target.Create();
        var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;var oldAspect=camera.aspect;
        var image=new Texture2D(width,height,TextureFormat.RGB24,false);
        try {
            camera.targetTexture=target;camera.aspect=(float)width/height;
            for(int i=0;i<overlays.Length;i++){
                if(scalers[i]) {scalers[i].enabled=false;var reference=scalers[i].referenceResolution;overlays[i].scaleFactor=scalers[i].screenMatchMode==CanvasScaler.ScreenMatchMode.Expand ? Mathf.Min(width/reference.x,height/reference.y) : Mathf.Pow(2,Mathf.Lerp(Mathf.Log(width/reference.x,2),Mathf.Log(height/reference.y,2),scalers[i].matchWidthOrHeight));}
                overlays[i].renderMode=RenderMode.ScreenSpaceCamera;overlays[i].worldCamera=camera;
                // Overlay UI normally ignores world depth. Keep this diagnostic camera-plane
                // conversion just beyond the near clip so the player cannot occlude the UI.
                overlays[i].planeDistance=camera.nearClipPlane+.065f;
            }
            Canvas.ForceUpdateCanvases();
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};
            RenderPipeline.SubmitRenderRequest(camera,request);
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
            RenderTexture.active=target;
            image.ReadPixels(new Rect(0,0,width,height),0,0);
            image.Apply();
            // A hidden or minimized swap chain may deliver an all-black screenshot.
            // Reject blank frames instead of accepting an encoded file by size alone.
            var pixels=image.GetRawTextureData<byte>();
            int low=255,high=0;
            for(int i=0;i<pixels.Length;i+=157){ low=Math.Min(low,pixels[i]);high=Math.Max(high,pixels[i]); }
            Expect(high-low>48,"render-"+name);
            File.WriteAllBytes(Path.Combine(Output,name+".png"),image.EncodeToPNG());
        }
        finally
        {
            for(int i=0;i<overlays.Length;i++)
            {
                overlays[i].renderMode=RenderMode.ScreenSpaceOverlay;
                overlays[i].worldCamera=cameras[i]; overlays[i].planeDistance=distances[i];
                overlays[i].scaleFactor=factors[i]; if(scalers[i])scalers[i].enabled=enabled[i];
            }
            camera.targetTexture=oldTarget;camera.aspect=oldAspect;RenderTexture.active=oldActive;
            Destroy(image); target.Release(); Destroy(target);
        }
    }
    IEnumerator Visit()
    {
        // Loading the scene and the first graphics pipeline can span multiple seconds on a cold start.
        // Give title tweens enough rendered frames as well as wall time.
        for (int i=0; i<35; i++) yield return null;
        yield return new WaitForSecondsRealtime(2);
        var menu = FindObjectOfType<StartPanel>();
        Expect(menu && menu.start && menu.start.interactable,"title");
        Expect(!GardenJournal.HasSave && !GardenUiInput.Playing,"isolated-visit");
        Picture("title");
        yield return new WaitForSecondsRealtime(.45f);
        menu.start.onClick.Invoke();
        yield return new WaitForSecondsRealtime(2);
        var visitor = Move3D.Active;
        var clock = TimeManager.Instance;
        float limit = Time.realtimeSinceStartup + 8f;
        while (visitor && (!visitor.controller.isGrounded || !GardenUiInput.CanExplore) && Time.realtimeSinceStartup < limit) yield return null;
        Picture("entry-state");
        Debug.LogFormat("GARDEN_ENTRY frames={0} playing={1} explore={2} blocked={3} visitor={4} grounded={5} position={6} time={7}",
            Time.frameCount,GardenUiInput.Playing,GardenUiInput.CanExplore,GardenUiInput.BlockWorldInput,visitor!=null,
            visitor && visitor.controller.isGrounded, visitor ? visitor.transform.position.ToString("F3") : "missing",Time.timeScale);
        foreach (var follower in FindObjectsOfType<UnityEngine.AI.NavMeshAgent>())
            Debug.LogFormat("GARDEN_NAV name={0} enabled={1} onMesh={2}",follower.name,follower.isActiveAndEnabled,follower.isActiveAndEnabled && follower.isOnNavMesh);
        yield return new WaitForSecondsRealtime(.45f);
        limit = Time.realtimeSinceStartup + 5f;
        while (visitor && (!visitor.controller.isGrounded || !GardenUiInput.CanExplore) && Time.realtimeSinceStartup < limit) yield return null;
        Expect(visitor && visitor.controller.isGrounded && GardenUiInput.CanExplore,"entry");
        Expect(Camera.main && Camera.main.isActiveAndEnabled && clock,"camera-clock");
        Picture("entrance");
        int first = Time.frameCount;
        float start = Time.realtimeSinceStartup;
        yield return new WaitForSecondsRealtime(4);
        Debug.LogFormat("GARDEN_SAMPLE frames={0} seconds={1:F3} width={2} height={3}",
            Time.frameCount-first,Time.realtimeSinceStartup-start,Screen.width,Screen.height);
        var pause = GardenJournal.Instance.GetComponent<GardenPause>();
        pause.Open();
        yield return new WaitForSecondsRealtime(.4f);
        Expect(pause.IsOpen && !GardenUiInput.CanExplore,"pause");
        Picture("pause");
        yield return new WaitForSecondsRealtime(.4f);
        pause.Resume();
        yield return new WaitForSecondsRealtime(.5f);
        Expect(!pause.IsOpen && GardenUiInput.CanExplore,"unpause");
        var before = clock.CurrentState;
        clock.StartCoroutine("SwitchTimeRoutine");
        yield return new WaitForSecondsRealtime(2.4f);
        Expect(clock.CurrentState != before && !clock.IsSwitching && GardenUiInput.CanExplore,"switch-era");
        var savedEra = clock.CurrentState;
        var pose = visitor.transform.position;
        Picture("other-era");
        float settle = Time.realtimeSinceStartup + 4f;
        while (!visitor.controller.isGrounded && Time.realtimeSinceStartup < settle) yield return null;
        Debug.LogFormat("GARDEN_SAVE grounded={0} air={1} water={2:F3} repair={3} plaque={4} canExplore={5}",
            visitor.controller.isGrounded,visitor.InAir,visitor.WaterDepth,AlembicPhotoEventListener.IsRepairing,PlaqueWipeInteraction.IsFinishing,GardenUiInput.CanExplore);
        Expect(GardenJournal.Instance.Save() && GardenJournal.HasSave,"first-save");
        yield return new WaitForSecondsRealtime(.6f);
        Expect(GardenJournal.Instance.Save(),"backup-write");
        string file = Path.Combine(Output,"GardenVisit","visit-v1.garden");
        Expect(File.Exists(file) && File.Exists(file+".bak"),"backup-present");
        for (int i=0; i<2; i++)
        {
            // Only this test process can create the generated visit below.
            if (i == 1) File.WriteAllBytes(file,new byte[]{0,1,2});
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            yield return new WaitForSecondsRealtime(2);
            menu = FindObjectOfType<StartPanel>();
            var resume = menu ? menu.transform.Find("Resume visit") : null;
            Expect(resume && resume.GetComponent<Button>(), "continue-visible-" + i);
            resume.GetComponent<Button>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(1.6f);
            Expect(GardenUiInput.CanExplore && TimeManager.Instance.CurrentState == savedEra &&
                Vector3.Distance(pose,Move3D.Active.transform.position)<.6f, i==0 ? "continue" : "backup-recovered");
        }
        Expect(GardenJournal.Instance.Save() && new FileInfo(file+".bak").Length>100,"save-after-restore");
        Picture("restored");
        yield return new WaitForSecondsRealtime(1);
        foreach (string name in new[]{"title","entrance","pause","other-era","restored"})
        {
            string path = Path.Combine(Output,name+".png");
            Expect(File.Exists(path) && new FileInfo(path).Length>10240,"image-"+name);
        }
    }
}
