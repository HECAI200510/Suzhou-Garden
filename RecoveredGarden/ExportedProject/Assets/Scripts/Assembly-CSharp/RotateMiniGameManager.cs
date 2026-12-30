// Garden.Touch.v1
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
using Input=GardenTouchInput;
#endif
using System;
using UnityEngine;

public class RotateMiniGameManager : MonoBehaviour
{
	[Header("操作设置")]
	public float rotateSpeed = 100f;

	[Tooltip("角度容错率（正负几度内算作对齐）")]
	public float angleTolerance = 2f;

	[Header("摄像机控制")]
	public Camera mainCamera;

	public float cameraMoveSpeed = 5f;

    public static RotateMiniGameManager Instance { get; private set; }
    private Transform[] targets;
    private RotateAxis axis;
    private int index;
    private bool playing, sequential, waitForRelease;
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
    internal bool TouchSelect => playing && !sequential && targets!=null && targets.Length>1;
#endif
    private Vector3 originalPosition;
    private Quaternion originalRotation;
    private Action success;
    private RectTransform overlay;
    private TMPro.TMP_Text hint;
    private RectTransform compass, needle;
    private UnityEngine.UI.Image pointer;
    private Light detailLight;
    private Vector3[] centers;
    private Vector3 centre;
    private RectTransform marker;
    private UnityEngine.UI.Image[] progress;
    private static readonly Color Aligned = new Color(.47f,.96f,.71f);

    private void Awake() => Instance = this;

    public void StartPuzzle(Transform[] parts,bool ordered,RotateAxis turnAxis,Action onSuccess)
    {
        if (playing || parts == null || parts.Length == 0 || Array.Exists(parts,p => !p)) return;
        if (!mainCamera) mainCamera = Camera.main;
        if (!mainCamera || !GardenUiInput.Begin(this,false)) return;
        playing = true;
        if (UniversalCamera.Instance) UniversalCamera.Instance.ShowViewfinder(true);
        targets = parts;
        sequential = ordered;
        axis = turnAxis;
        success = onSuccess;
        originalPosition = mainCamera.transform.position;
        originalRotation = mainCamera.transform.rotation;
        waitForRelease = false;
        index = 0;
        if (!overlay)
        {
            overlay = GardenPaper.Layer(transform,"Mechanism",120,false);
            hint = GardenPaper.Hint(overlay,"",400);
        }
        overlay.gameObject.SetActive(true);
        if (!compass) BuildCompass();
        if (progress == null || progress.Length != parts.Length)
        {
            if (progress != null)
                foreach (var old in progress) if (old) Destroy(old.gameObject);
            progress = new UnityEngine.UI.Image[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                progress[i] = GardenPaper.Box(compass,"Ring " + (i+1),
                    (i - (parts.Length - 1)*.5f)*23, -74, 16, 7, GardenPaper.Gold);
        }
        centers=new Vector3[targets.Length];
        for(int i=0;i<targets.Length;i++)
        {
            var visuals=targets[i].GetComponentsInChildren<Renderer>();
            if(visuals.Length==0) {centers[i]=targets[i].position;continue;}
            var box=visuals[0].bounds;
            for(int j=1;j<visuals.Length;j++) box.Encapsulate(visuals[j].bounds);
            centers[i]=box.center;
        }
        centre = Vector3.zero;
        foreach (var c in centers) centre += c;
        centre /= centers.Length;
        marker.gameObject.SetActive(sequential);
        if (!detailLight)
        {
            detailLight=new GameObject("Puzzle light").AddComponent<Light>();
            detailLight.transform.SetParent(transform,false);
            detailLight.type=LightType.Point;
            detailLight.color=new Color(1f,.91f,.74f);
            detailLight.shadows=LightShadows.None;
            detailLight.range=3.4f;
        }
        detailLight.intensity = sequential ? .50f : 2.45f;
        detailLight.enabled=true;
        if (sequential)
        {
            while (index < targets.Length && Mathf.Abs(Angle(targets[index])) < .001f) index++;
            if (index == targets.Length) { Finish(true); return; }
        }
        RefreshHint();
    }

    private void BuildCompass()
    {
        // A fixed notch and a rotating needle make the original zero angle visible
        // even when the dark carved pattern on a stone cannot be read.
        compass=GardenPaper.Box(overlay,"Alignment guide",137,-121,122,122,
            new Color(.052f,.117f,.089f,.88f),false,true).rectTransform;
        compass.anchorMin=compass.anchorMax=new Vector2(0,1);
        marker=GardenPaper.Box(overlay,"Selected carving",0,0,22,22,GardenPaper.Ink).rectTransform;
        marker.localEulerAngles=new Vector3(0,0,45);
        GardenPaper.Box(marker,"Highlight",0,0,15,15,new Color(1f,.78f,.37f));
        for(int n=0;n<12;n++)
        {
            var r=GardenPaper.Rect(compass,"Tick",0,0,1,1);
            r.localEulerAngles=new Vector3(0,0,30*n);
            GardenPaper.Box(r,"Mark",0,42,n==0?6:2,n%3==0?12:7,n==0?GardenPaper.Paper:GardenPaper.Gold);
        }
        needle=GardenPaper.Rect(compass,"Direction",0,0,1,1);
        pointer=GardenPaper.Box(needle,"Pointer",0,18,4,37,new Color(1,.73f,.32f));
        GardenPaper.Box(needle,"Tip",0,34,8,8,GardenPaper.Paper).rectTransform.localEulerAngles=new Vector3(0,0,45);
        GardenPaper.Box(compass,"Pivot",0,0,8,8,GardenPaper.Paper).rectTransform.localEulerAngles=new Vector3(0,0,45);
    }

    private float Angle(Transform part) => Mathf.DeltaAngle(0,part.localEulerAngles[(int)axis]);

    private void SetAngle(Transform part,float degrees)
    {
        var euler = part.localEulerAngles;
        euler[(int)axis] = degrees;
        part.localEulerAngles = euler;
    }

    private void Update()
    {
        if (!playing) return;
        if (Input.GetKeyDown(KeyCode.Escape) || !mainCamera || !targets[index])
        {
            Finish(false);
            return;
        }
        if (!sequential)
        {
            int select = Input.GetKeyDown(KeyCode.W) ? -1 : Input.GetKeyDown(KeyCode.S) ? 1 : 0;
            if (select != 0)
            {
                SelectPart(select);
            }
        }

        var current = targets[index];
        Vector3 normal = axis == RotateAxis.X ? current.right : axis == RotateAxis.Y ? current.up : current.forward;
        Vector3 up = Mathf.Abs(Vector3.Dot(normal,Vector3.up)) > .94f ? Vector3.forward : Vector3.up;
        float blend = 1-Mathf.Exp(-cameraMoveSpeed*Time.unscaledDeltaTime);
        var lens = mainCamera.transform;
        float angle = Angle(current);
        needle.localEulerAngles = new Vector3(0,0,angle);
        pointer.color = Mathf.Abs(angle)<=angleTolerance ? new Color(.47f,.96f,.71f) : new Color(1,.73f,.32f);
        var aim=sequential ? centre : centers[index];
        float distance=sequential ? 2.36f : 1.56f;
        Vector3 view=aim+normal*distance;
        detailLight.transform.position=centers[index]+normal*.82f+up*.22f;
        lens.SetPositionAndRotation(Vector3.Lerp(lens.position,view,blend),
            Quaternion.Slerp(lens.rotation,Quaternion.LookRotation(-normal,up),blend));

        if (sequential)
        {
            // Mark the selected figure outside the ring, keeping its carvings clear.
            var p=mainCamera.WorldToViewportPoint(centers[index]);
            var delta=Vector2.Scale(new Vector2(p.x-.5f,p.y-.5f),overlay.rect.size);
            marker.anchoredPosition=delta.normalized * 329;
        }

        float direction = (Input.GetKey(KeyCode.A)?1:0) - (Input.GetKey(KeyCode.D)?1:0);
        Turn(direction,Time.unscaledDeltaTime);
    }

    public void SelectPart(int direction)
    {
        if (!playing || sequential || direction == 0) return;
        index = (index + (direction < 0 ? -1 : 1) + targets.Length) % targets.Length;
        waitForRelease = false;
        RefreshHint();
    }

    public void Cancel() => Finish(false);

    public void Turn(float direction,float seconds)
    {
        if (!playing || !targets[index]) return;
        if (direction == 0)
        {
            if (waitForRelease) { waitForRelease = false; RefreshHint(); }
            return;
        }
        var current = targets[index];
        if (waitForRelease) return;
        float angle = Angle(current);
        float step = Mathf.Sign(direction) * rotateSpeed * Mathf.Clamp(seconds,0,.1f);
        float next = angle + step;
        if (Mathf.Abs(next) > angleTolerance && angle*next > 0)
        {
            SetAngle(current,next);
            return;
        }
        SetAngle(current,0);
        waitForRelease = true;
        if (sequential)
        {
            do { index++; } while (index < targets.Length && targets[index] && Mathf.Abs(Angle(targets[index])) < .001f);
            if (index >= targets.Length) { Finish(true); return; }
        }
        else
        {
            bool done = true;
            foreach (var part in targets)
                if (!part || Mathf.Abs(Angle(part)) > angleTolerance) { done = false; break; }
            if (done)
            {
                foreach (var part in targets) SetAngle(part,0);
                Finish(true);
                return;
            }
        }
        RefreshHint();
    }

    private void RefreshHint()
    {
        for (int i = 0; i < progress.Length; i++)
        {
            bool aligned = targets[i] && Mathf.Abs(Angle(targets[i])) < .001f;
            progress[i].color = aligned ? Aligned : i == index ? GardenPaper.Paper : GardenPaper.Gold;
            progress[i].rectTransform.localScale = new Vector3(1, i == index ? 1.65f : 1, 1);
        }
        string part = (index+1) + "/" + targets.Length;
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        hint.text = part + (TouchSelect ? "  上下切换  按住旋转" : "  按住旋转  归位后松手");
#else
        hint.text = sequential && waitForRelease
            ? part + "   归位后松手   Esc 返回"
            : part + (sequential ? "   A D 旋转" : "   W S 切换   A D 旋转") + "   Esc 返回";
#endif
    }

    private void Finish(bool solved)
    {
        if (!playing) return;
        playing = false;
        if (UniversalCamera.Instance) UniversalCamera.Instance.ShowViewfinder(false);
        if (mainCamera) mainCamera.transform.SetPositionAndRotation(originalPosition,originalRotation);
        if (overlay) overlay.gameObject.SetActive(false);
        if (detailLight) detailLight.enabled=false;
        centers=null;
        GardenUiInput.End(this);
        var callback = success;
        success = null;
        targets = null;
        if (solved) callback?.Invoke();
    }

    private void OnDisable() => Finish(false);
    private void OnDestroy() { if (Instance == this) Instance = null; }
}
