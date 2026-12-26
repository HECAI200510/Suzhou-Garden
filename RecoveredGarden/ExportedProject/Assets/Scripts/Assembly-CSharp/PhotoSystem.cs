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
    private readonly Image[] corners = new Image[8];
    private RectTransform viewfinder;
    private TMPro.TMP_Text status;
    private string actionLabel;
    private float noticeUntil, nextShot;
    private bool tooFar, blocked, offAxis;
    private static readonly Vector2[] Samples = {
        Vector2.zero, new Vector2(-.52f,0), new Vector2(.52f,0),
        new Vector2(0,.52f), new Vector2(0,-.52f)
    };

    private void Start()
    {
        if (photoUI) photoUI.SetActive(false);
        if (flashImage) { flashImage.raycastTarget = false; flashImage.gameObject.SetActive(false); }
        if (!mainCamera) mainCamera = Camera.main;
        if (!uniCam) uniCam = UniversalCamera.Instance;
        normalColor = GardenPaper.Paper;
        validColor = new Color(1f, .829f, .43f);
        viewfinder = GardenPaper.Layer(transform, "Viewfinder", 68, false);
        viewfinder.gameObject.SetActive(false);
        for (int i=0;i<4;i++)
        {
            int x = i%2 == 0 ? -1 : 1;
            int y = i<2 ? -1 : 1;
            corners[2*i] = GardenPaper.Box(viewfinder,"Frame",x*239,y*165,42,3,normalColor);
            corners[2*i+1] = GardenPaper.Box(viewfinder,"Frame",x*259,y*145,3,43,normalColor);
        }
        GardenPaper.Box(viewfinder,"Centre",0,0,5,5,normalColor);
        status = GardenPaper.Hint(viewfinder, "",420);
    }

    private void LateUpdate()
    {
        bool active = uniCam && mainCamera && uniCam.currentMode == UniversalCamera.CameraMode.Photo &&
            !GardenUiInput.BlockWorldInput && !uniCam.isInputLocked;
        if (viewfinder.gameObject.activeSelf != active)
        {
            viewfinder.gameObject.SetActive(active);
            if (!active) { noticeUntil = 0; currentTarget = null; }
        }
        if (!active) return;
        if (Input.GetMouseButtonDown(0) && Time.unscaledTime >= nextShot && !GardenUiInput.PointerOverUI)
            TakePhoto();
        else CheckSubjects();
        var frameColor = currentTarget ? validColor : normalColor;
        if (corners[0].color != frameColor)
            foreach (var corner in corners) corner.color = frameColor;
        if (Time.unscaledTime < noticeUntil) return;
        if (labelledTarget != currentTarget)
        {
            labelledTarget = currentTarget;
            if (currentTarget) actionLabel = "左键 拍摄 " + currentTarget.displayName + "     R 返回";
        }
        string hint = currentTarget ? actionLabel : (AlembicPhotoEventListener.IsRepairing ?
            "照壁修缮中     R 返回" : "对准景物     Q 降 E 升     R 返回");
        if (status.text != hint) status.text = hint;
    }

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
        status.text = message;
        noticeUntil = Time.unscaledTime + duration;
    }

    public void TakePhoto()
    {
        if (!uniCam || uniCam.currentMode != UniversalCamera.CameraMode.Photo || GardenUiInput.BlockWorldInput || Time.unscaledTime < nextShot) return;
        CheckSubjects();
        nextShot = Time.unscaledTime + .45f;
        if (!currentTarget)
        {
            Notice(AlembicPhotoEventListener.IsRepairing ? "照壁修缮中" : blocked ? "有遮挡，换个角度" :
                offAxis ? "把景物移到框内" : tooFar ? "距离太远，靠近一些" : "未找到可记录的景物");
            return;
        }
        var target = currentTarget;
        if (!AlbumManager.Instance) { Notice("相册暂不可用"); return; }
        Texture2D capture = null;
        try
        {
            capture = CaptureCameraView();
            var photo = new PhotoData(target.id,target.displayName,GetAnnotationByID(target.id),capture);
            AlbumManager.Instance.SavePhoto(photo);
        }
        catch (Exception ex)
        {
            Notice("未保存，请重新拍摄");
            Debug.LogException(ex);
            return;
        }
        finally { if (capture) Destroy(capture); }
        StartCoroutine(FlashEffect());
        Notice("已收录 · " + PhotoTarget.Technique(target.id) + "     Tab 相册");
        OnPhotoTakenSuccess?.Invoke(target.id);
    }

    private Texture2D CaptureCameraView()
    {
        int width = Mathf.Max(1,mainCamera.pixelWidth);
        int height = Mathf.Max(1,mainCamera.pixelHeight);
        float scale = Mathf.Min(1,1600f/Mathf.Max(width,height));
        width = Mathf.Max(1,Mathf.RoundToInt(width*scale));
        height = Mathf.Max(1,Mathf.RoundToInt(height*scale));
        var previous = RenderTexture.active;
        var original = mainCamera.targetTexture;
        var destination = RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
        Texture2D texture = null;
        try
        {
            RenderPipeline.SubmitRenderRequest(mainCamera,
                new UniversalRenderPipeline.SingleCameraRequest { destination = destination });
            RenderTexture.active = destination;
            texture = new Texture2D(width,height,TextureFormat.RGB24,false);
            texture.ReadPixels(new Rect(0,0,width,height),0,0,false);
            texture.Apply(false,false);
            return texture;
        }
        catch
        {
            if (texture) Destroy(texture);
            throw;
        }
        finally
        {
            mainCamera.targetTexture = original;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(destination);
        }
    }

	public static string GetAnnotationByID(string targetID)
	{
		return targetID switch
		{
			"zhaobi_full" => "障景，又称“抑景”，在园林入口处设置山石或是其他景物，适当藏住园中风光，抑制视线，亦能引导游人转变游览路线。在园林中，抑，是为了更好的显，所谓“欲扬先抑”，游人转过重重迷障之后，忽而柳暗花明，更能体现出一种含蓄无尽的意味。\r\n《红楼梦》第十七回，贾政领人游园，园门左右粉墙雪白，下面虎皮石随势而砌，不落俗套，开门只见一带翠嶂挡在前面，众人连声赞好，贾政道：“非此一山，一进来园中所有之景悉入目中，则有何趣？”如若一览无余，则佳趣尽失，谈何幽致？必得叠石成山，苔藓斑斑，小径随意曲折，藤木随意遮映，方觉含蓄蕴藉。含蓄，往往比直白耐人寻味。园林掇山，除了增添一份山林野趣之外，还能起到抑景的作用。", 
			"louchuang" => "隔景，利用粉墙、游廊、篱落等划分空间，分隔景区，使得庭院内外，景色迥异，这种造景手法叫做隔景。隔景重在“隔”，隔出庭院深深的深致，隔出柳暗花明的幽趣。", 
			"duijing_ting" => "对景，位于园林轴线及风景视线端点的景叫做对景。对景的设计，使两处景点互见，相映成趣。拙政园中部远香堂对山面水，轩敞通透，立于厅堂中北望，土山上秋色微微，雪香云蔚亭恰与远香堂相对，相得益彰。", 
			"kuangjing" => "框景，框景是园林造景艺术中十分常见的手法，即有选择地将园中好景摄取到景框中来，充当景框的可以是洞门、空窗、石洞、乔木的枝干等。地区公园和园林“佳则收之，俗则屏之”，景框与框中之景，共同组成一幅意境隽永的中国画。", 
			"loujing" => "漏景，漏景是由框景演变而来的更高阶玩法。它利用花窗、漏明墙、漏屏风等带有孔隙的隔断，让光线和景色产生“透风漏景”的效果。它比框景更含蓄，讲究的是“似隔非隔、影影绰绰”，不能让你一眼看透全貌。", 
			"jiejing" => "借景，“借”之一字，极为巧妙。借景就是将园外的景色“偷梁换柱”般组合到园内来，使之成为园景的一部分，从而打破园林物理空间的局限性，达到“无限”的视觉体验。借景没有定式，邻家一枝红杏、远处一抹青山、甚至天上的明月，只要动人情思，皆可借取。", 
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
