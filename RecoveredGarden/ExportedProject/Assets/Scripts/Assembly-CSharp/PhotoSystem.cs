// Garden.Touch.v1
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
using Input=GardenTouchInput;
#endif
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DefaultExecutionOrder(200)]
public class PhotoSystem : MonoBehaviour
{
	[Header("反馈效果")]
	public Image flashImage;

	public AudioClip shutterSound;

	public AudioSource audioSource;

	[Header("组件引用")]
	public Camera mainCamera;

	public UniversalCamera uniCam;

	[Header("UI 引用")]
	public GameObject photoUI;

	public Text targetNameText;

	public Image focusFrame;

	[Header("检测参数")]
	public Color normalColor = Color.white;

	public Color validColor = Color.green;

	public float maxCheckDistance = 30f;

    public static event Action<string> OnPhotoTakenSuccess;
    private PhotoTarget currentTarget, labelledTarget;
    public string FocusedId => currentTarget ? currentTarget.id : null;
    private readonly Plane[] planes = new Plane[6];
    private RaycastHit[] hits = new RaycastHit[24];
    private string actionLabel;
    private float noticeUntil, nextShot;
    private bool tooFar, blocked, offAxis;
    private static readonly Vector2[] Samples = {
        Vector2.zero, new Vector2(-.52f,0), new Vector2(.52f,0),
        new Vector2(0,.52f), new Vector2(0,-.52f)
    };

    private void Start()
    {
        if (flashImage) { flashImage.raycastTarget = false; flashImage.gameObject.SetActive(false); }
        if (!mainCamera) mainCamera = Camera.main;
        if (!uniCam) uniCam = UniversalCamera.Instance;
        if (photoUI) photoUI.SetActive(false);
        if (focusFrame)
        {
            // Reuse the original full-screen illustration from the scene.
            var rt = focusFrame.rectTransform;
            rt.anchorMin=Vector2.zero; rt.anchorMax=Vector2.one; rt.localScale=Vector3.one;
            rt.offsetMin=Vector2.zero;rt.offsetMax=Vector2.zero;
            focusFrame.preserveAspect=false;
            focusFrame.raycastTarget=false;
            focusFrame.color=normalColor;
        }
        if(targetNameText)
        {
            var label = targetNameText.rectTransform;
            label.anchorMin=label.anchorMax=new Vector2(.5f,.9375f);
            label.anchoredPosition=Vector2.zero;
            targetNameText.text="";
            targetNameText.raycastTarget=false;
            targetNameText.resizeTextForBestFit=true;
            targetNameText.resizeTextMinSize=15;
            targetNameText.resizeTextMaxSize=28;
            targetNameText.color=GardenPaper.Ink;
        }
    }
    void TopLabel(string text)
    {
        if(!targetNameText)return;
        if(photoUI && photoUI.transform is RectTransform parent){
            float w=parent.rect.width*.132f, h=parent.rect.height*.049f;
            Vector2 size=new Vector2(w,h);
            if((targetNameText.rectTransform.sizeDelta-size).sqrMagnitude>.2f)targetNameText.rectTransform.sizeDelta=size;
        }
        if(targetNameText.text!=text)targetNameText.text=text;
    }
    private void LateUpdate()
    {
        if (pending != null) { AdvanceCapture(false); return; }
        bool active = uniCam && mainCamera && uniCam.currentMode == UniversalCamera.CameraMode.Photo &&
            !GardenUiInput.BlockWorldInput && !uniCam.isInputLocked;
        if(photoUI && photoUI.activeSelf != active)
        {
            photoUI.SetActive(active);
            if(!active){noticeUntil=0;currentTarget=null;labelledTarget=null;TopLabel("");}
        }
        if(!active)return;
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        if (Input.GetMouseButtonDown(0) && Time.unscaledTime >= nextShot)
#else
        if (Input.GetMouseButtonDown(0) && Time.unscaledTime >= nextShot && !GardenUiInput.PointerOverUI)
#endif
            TakePhoto();
        else CheckSubjects();
        if(focusFrame)focusFrame.color=currentTarget?validColor:normalColor;
        if(Time.unscaledTime < noticeUntil)return;
        if (labelledTarget != currentTarget)
        {
            labelledTarget=currentTarget;
            actionLabel=currentTarget?"[ " + currentTarget.displayName + " ]":"";
        }
        TopLabel(currentTarget?actionLabel:"");
    }

    // 先查视线中央，再检查边缘采样。窗格中间常是空的，仅靠一根中心射线会漏掉已经对正的窗框。
    public void CheckSubjects()
    {
        currentTarget = null;
        tooFar = blocked = offAxis = false;
        float best = float.PositiveInfinity;
        Vector3 eye = mainCamera.transform.position;
        GeometryUtility.CalculateFrustumPlanes(mainCamera,planes);
        var candidates = PhotoTarget.Active;
        for (int i=0;i<candidates.Count;i++)
        {
            var target = candidates[i];
            if (!target || !target.isActiveAndEnabled || !target.col || !target.col.enabled) continue;
            if (target.id == "zhaobi_full" && AlembicPhotoEventListener.IsRepairing) continue;
            var bounds = target.col.bounds;
            if (!GeometryUtility.TestPlanesAABB(planes,bounds)) continue;
            var centre = mainCamera.WorldToViewportPoint(bounds.center);
            if (centre.z <= mainCamera.nearClipPlane) continue;
            if (bounds.SqrDistance(eye) > maxCheckDistance * maxCheckDistance) { tooFar = true; continue; }

            // Sample the lens axis first, then the target centre and its visible edges.
            for (int k=-1;k<Samples.Length;k++)
            {
                Vector3 aim = mainCamera.transform.forward;
                if (k >= 0)
                {
                    Vector2 sample = Samples[k];
                    Vector3 right = mainCamera.transform.right;
                    float span = Mathf.Abs(right.x)*bounds.extents.x + Mathf.Abs(right.z)*bounds.extents.z;
                    aim = bounds.center + right * (sample.x*span) + Vector3.up * (sample.y*bounds.extents.y) - eye;
                    if (aim.sqrMagnitude < .0001f) continue;
                    aim.Normalize();
                }
                var ray = new Ray(eye,aim);
                if (!target.col.Raycast(ray,out var point,maxCheckDistance)) continue;
                var screen = mainCamera.WorldToViewportPoint(point.point);
                if (screen.z < mainCamera.nearClipPlane || Mathf.Abs(screen.x-.5f) > .17f ||
                    Mathf.Abs(screen.y-.5f) > .195f) { offAxis = true; continue; }
                float score = Mathf.Pow((screen.x-.5f)*mainCamera.aspect,2) + Mathf.Pow(screen.y-.5f,2) +
                    point.distance * .00008f;
                if (score >= best) continue;
                if (Occluded(ray,point.distance,target))
                {
                    blocked = true;
                    // If the reticle hits an obstruction before the subject, a sliver
                    // visible at the edge of that subject cannot qualify the shot.
                    if (k == -1) break;
                    continue;
                }
                best = score;
                currentTarget = target;
                if (k == -1) break;
            }
        }
    }

    // 命中取景目标后，还要排除镜头到目标之间的实墙。目标自身的子碰撞体不能把自己判成遮挡。
    private bool Occluded(Ray ray, float distance, PhotoTarget target)
    {
        int count;
        while (true)
        {
            count = Physics.RaycastNonAlloc(ray,hits,Mathf.Max(0,distance-.035f),
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if (count < hits.Length) break;
            Array.Resize(ref hits,hits.Length*2);
        }
        for (int i=0;i<count;i++)
        {
            var col = hits[i].collider;
            if (col == target.col || col.transform.IsChildOf(target.transform) ||
                col is CharacterController || col.GetComponentInParent<Move3D>() || col.GetComponentInParent<Agent>()) continue;
            return true;
        }
        return false;
    }

    private void Notice(string message, float duration = 1.45f)
    {
        TopLabel(message);
        noticeUntil = Time.unscaledTime + duration;
    }

    public void TakePhoto()
    {
        if (!uniCam || uniCam.currentMode != UniversalCamera.CameraMode.Photo || GardenUiInput.BlockWorldInput || Time.unscaledTime < nextShot) return;
        CheckSubjects();
        nextShot = Time.unscaledTime + .45f;
        if (!currentTarget)
        {
            Notice(AlembicPhotoEventListener.IsRepairing ? "正在修补照壁" : blocked ? "挡住了，换个角度" :
                offAxis ? "把镜头对准景物" : tooFar ? "太远了，靠近些" : "镜头里还没找到景物");
            return;
        }
        if (!AlbumManager.Instance) { Notice("暂时打不开影册"); return; }
        var shot = new Capture {
            id = currentTarget.id, title = currentTarget.displayName,
            annotation = GetAnnotationByID(currentTarget.id)
        };
        capturing = this;
        pending = shot;
        try
        {
            RenderShot(shot);
            StartCoroutine(FlashEffect());
            if (SystemInfo.supportsAsyncGPUReadback)
            {
                try
                {
                    shot.request = AsyncGPUReadback.Request(shot.target,0,TextureFormat.RGBA32);
                    shot.reading = true;
                }
                catch (Exception) { /* Driver rejected async reads. Keep the original target. */ }
            }
            if (!shot.reading) AdvanceCapture(false);
        }
        catch (Exception e) { CaptureFailed(e); }
    }

    // One transaction at a time, including the thumbnail. Keep the render target
    // alive until the request completes, including during a pause or scene unload.
    private sealed class Capture
    {
        public string id,title,annotation;
        public RenderTexture target;
        public bool reading;
        public AsyncGPUReadbackRequest request;
        public System.Threading.Tasks.Task<PhotoData> encode;
    }
    private Capture pending;
    private static PhotoSystem capturing;
    internal static bool IsCapturing => capturing && capturing.pending != null;

    // 快门时锁定取景内容。随后的回读和图像编码可以跨帧，不能再去读玩家已经移动过的实时相机。
    private void RenderShot(Capture shot)
    {
        int width = Mathf.Max(1,mainCamera.pixelWidth);
        int height = Mathf.Max(1,mainCamera.pixelHeight);
        float scale = Mathf.Min(1,1600f/Mathf.Max(width,height));
        width = Mathf.Max(1,Mathf.RoundToInt(width*scale));
        height = Mathf.Max(1,Mathf.RoundToInt(height*scale));
        var previous = RenderTexture.active;
        var original = mainCamera.targetTexture;
        shot.target = RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
        try
        {
            RenderPipeline.SubmitRenderRequest(mainCamera,
                new UniversalRenderPipeline.SingleCameraRequest { destination = shot.target });
        }
        finally
        {
            mainCamera.targetTexture = original;
            RenderTexture.active = previous;
        }
    }

    private static byte[] ReadNow(RenderTexture rt)
    {
        var previous=RenderTexture.active;
        Texture2D cpu=null;
        try
        {
            RenderTexture.active=rt;
            cpu=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false);
            cpu.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
            return cpu.GetRawTextureData<byte>().ToArray();
        }
        finally
        {
            RenderTexture.active=previous;
            if (cpu) Destroy(cpu);
        }
    }

    // 异步回读不可用或失败时保留同步路径。影册接受照片后才发出成功事件，照壁等机关据此响应。
    private void AdvanceCapture(bool drain)
    {
        var shot = pending;
        if (shot == null) return;
        try
        {
            if (shot.encode == null)
            {
                byte[] pixels = null;
                if (shot.reading)
                {
                    if (drain && !shot.request.done) shot.request.WaitForCompletion();
                    if (!shot.request.done && !shot.request.hasError) return;
                    shot.reading = false;
                    if (!shot.request.hasError)
                        pixels = shot.request.GetData<byte>().ToArray();
                }
                if (pixels == null) pixels = ReadNow(shot.target);
                int w = shot.target.width, h = shot.target.height;
                RenderTexture.ReleaseTemporary(shot.target);
                shot.target = null;
                shot.encode = System.Threading.Tasks.Task.Run(
                    ()=>new PhotoData(shot.id,shot.title,shot.annotation,pixels,w,h));
            }
            if (!drain && !shot.encode.IsCompleted) return;
            var result = shot.encode.GetAwaiter().GetResult();
            if (!AlbumManager.Instance) throw new InvalidOperationException("Album unavailable");
            AlbumManager.Instance.SavePhoto(result);
        }
        catch (Exception e) { CaptureFailed(e); return; }

        ClearCapture();
        Notice("已收录 · " + PhotoTarget.Technique(shot.id));
        OnPhotoTakenSuccess?.Invoke(shot.id);
    }

    private void CaptureFailed(Exception error)
    {
        ClearCapture();
        Notice("照片没存上，请重拍");
        Debug.LogWarning("Garden photo failed: " + error.GetType().Name + " " + error.Message);
    }

    // 正常完成、切到后台和失败清理共用这份资源。放开下一次快门前归还本次拍摄占用的目标纹理。
    private void ClearCapture()
    {
        var shot = pending;
        pending = null;
        if (capturing == this) capturing = null;
        if (shot == null) return;
        try
        {
            if (shot.reading && !shot.request.done) shot.request.WaitForCompletion();
            if (shot.encode != null && !shot.encode.IsCompleted) shot.encode.Wait();
        }
        catch (Exception e) { Debug.LogWarning("Garden photo cleanup: " + e.GetType().Name); }
        finally { if (shot.target) RenderTexture.ReleaseTemporary(shot.target); }
    }

    private void OnApplicationPause(bool paused) { if (paused) AdvanceCapture(true); }
    private void OnDisable() => ClearCapture();

	// 这些标识还用于老存档和影册计数。改赏析文字可以保留原标识，改名则需同时处理已有存档。
	public static string GetAnnotationByID(string targetID)
	{
		return targetID switch
		{
			"zhaobi_full" => "还记得缺口那边的长窗吗？青砖补齐，照壁当中开出一朵金梅。想再看那扇窗，得绕过墙角。", 
			"louchuang" => "七块碎片，拼回一扇透窗。人走在廊下，竹长在另一院。隔着花格，几竿竹子也陪人走了一程。", 
			"duijing_ting" => "从水榭望出去，对岸正是月到风来亭。若有人倚着亭栏往回看，水榭，连同站在这里的你，都在他的景里。", 
			"kuangjing" => "这幅画的框，是泥瓦匠砌的。挪半步，竹子让出一角，远处的红亭便入了画。", 
			"loujing" => "月洞门那头，圆盘只露一角。循着石径走进竹庭，才看清日晷上围坐的四象。", 
			"jiejing" => "那座塔想必不在园子的地契上。站到山亭往外看，塔身半掩在树后，层层飞檐却都借进了园里。", 
			_ => "游园留影", 
		};
	}

    private IEnumerator FlashEffect()
    {
        if (shutterSound && audioSource) audioSource.PlayOneShot(shutterSound,GardenAudio.Effects);
        if (!flashImage) yield break;
        flashImage.gameObject.SetActive(true);
        float t = 0;
        while (t < .22f)
        {
            t += Time.unscaledDeltaTime;
            flashImage.color = new Color(1,.98f,.9f,.45f*Mathf.Clamp01(1-t/.22f));
            yield return null;
        }
        flashImage.gameObject.SetActive(false);
    }
}
