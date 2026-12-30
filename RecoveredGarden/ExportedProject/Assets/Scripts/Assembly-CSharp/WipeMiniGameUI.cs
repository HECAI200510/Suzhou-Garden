// Garden.Touch.v1
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
using Input=GardenTouchInput;
#endif
using System;
using UnityEngine;
using UnityEngine.UI;

public class WipeMiniGameUI : MonoBehaviour
{
	[Header("UI 引用")]
	public GameObject wipePanel;

	public RawImage dirtyImage;

	public Texture2D dirtyTextureMap;

	[Header("视觉反馈 (抹布)")]
	public RectTransform ragUI;

	public Vector2 ragOffset = Vector2.zero;

	[Header("擦拭参数")]
	public int brushRadius = 30;

	public float wipeThreshold = 0.85f;

    public static WipeMiniGameUI Instance { get; private set; }
    private Texture2D currentTexture;
    private Color32[] pixels;
    private Action completed;
    private int goal, cleaned, radius, lastPercent;
    private bool playing, drawing;
    private Vector2 previous;
    private RectTransform overlay;
    private TMPro.TMP_Text message;
    private Camera uiCamera;
    private Texture original;

    private void Awake()
    {
        Instance = this;
        if (wipePanel) wipePanel.SetActive(false);
        if (ragUI) ragUI.gameObject.SetActive(false);
    }

    public void StartWipeGame(Action successCallback)
    {
        if (playing || !wipePanel || !dirtyTextureMap || !dirtyImage) return;
        if (!GardenUiInput.Begin(this,true)) return;
        playing = true;
        completed = successCallback;
        if (!currentTexture) original = dirtyImage.texture;
        try
        {
            wipePanel.SetActive(true);
            var canvas = dirtyImage.canvas;
            uiCamera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (!overlay)
            {
                overlay = GardenPaper.Layer(transform,"Plaque progress",120,false);
                message = GardenPaper.Hint(overlay,"",380);
            }
            overlay.gameObject.SetActive(true);
            if (ragUI) { ragUI.gameObject.SetActive(true); Cursor.visible = false; }
            if (!currentTexture) PrepareImage();
            drawing = false;
            lastPercent = -1;
            Progress();
            if (goal == 0) Finish(true);
        }
        catch (Exception ex)
        {
            Finish(false);
            ReleaseImage();
            Debug.LogException(ex);
        }
    }

    private void PrepareImage()
    {
        int w = dirtyTextureMap.width, h = dirtyTextureMap.height;
        currentTexture = new Texture2D(w,h,TextureFormat.RGBA32,false) { name="Plaque surface", wrapMode=TextureWrapMode.Clamp };
        if (dirtyTextureMap.isReadable) pixels = dirtyTextureMap.GetPixels32();
        else
        {
            var old = RenderTexture.active;
            var buffer = RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(dirtyTextureMap,buffer);
                RenderTexture.active = buffer;
                currentTexture.ReadPixels(new Rect(0,0,w,h),0,0,false);
                pixels = currentTexture.GetPixels32();
            }
            finally
            {
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(buffer);
            }
        }
        radius = Mathf.Clamp(brushRadius,1,Mathf.Max(w,h));
        int dirty = 0;
        for (int i=0;i<pixels.Length;i++) if (pixels[i].a > 25) dirty++;
        goal = Mathf.CeilToInt(dirty*Mathf.Clamp01(wipeThreshold));
        cleaned = 0;
        currentTexture.SetPixels32(pixels);
        currentTexture.Apply(false,false);
        dirtyImage.texture = currentTexture;
    }

    private void Update()
    {
        if (!playing) return;
        if (Input.GetKeyDown(KeyCode.Escape)) { Finish(false); return; }
        if (ragUI && RectTransformUtility.ScreenPointToLocalPointInRectangle(
            ragUI.parent as RectTransform,Input.mousePosition,uiCamera,out var pos)) ragUI.localPosition = pos+ragOffset;
        RectTransform rect = dirtyImage.rectTransform;
        if (!Input.GetMouseButton(0) || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
            rect,Input.mousePosition,uiCamera,out var local) || !rect.rect.Contains(local))
        {
            drawing = false;
            return;
        }
        var uv = Rect.PointToNormalized(rect.rect,local);
        uv = Rect.NormalizedToPoint(dirtyImage.uvRect,uv);
        Wipe(uv);
    }

    // Normalized coordinates allow a mouse, a touch surface, or a pen to use the same brush.
    public void Wipe(Vector2 uv)
    {
        if (!playing || !currentTexture) return;
        uv.x = Mathf.Clamp01(uv.x);
        uv.y = Mathf.Clamp01(uv.y);
        var next = Vector2.Scale(uv,new Vector2(currentTexture.width-1,currentTexture.height-1));
        if (drawing && (next-previous).sqrMagnitude < .25f) return;
        if (!drawing) previous = next;
        int steps = Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(next,previous)/Mathf.Max(1f,radius*.42f)));
        int before = cleaned;
        for (int i=1;i<=steps;i++) Stamp(Vector2.Lerp(previous,next,(float)i/steps));
        previous = next;
        drawing = true;
        if (cleaned == before) return;
        currentTexture.SetPixels32(pixels);
        currentTexture.Apply(false,false);
        Progress();
        if (cleaned >= goal) Finish(true);
    }

    private void Stamp(Vector2 point)
    {
        int cx = Mathf.RoundToInt(point.x), cy = Mathf.RoundToInt(point.y);
        int w = currentTexture.width, h = currentTexture.height;
        for (int y=Mathf.Max(0,cy-radius);y<=Mathf.Min(h-1,cy+radius);y++)
        {
            int row = w*y;
            int span = Mathf.FloorToInt(Mathf.Sqrt(radius*radius-(y-cy)*(y-cy)));
            int last = Mathf.Min(w-1,cx+span);
            for (int x=Mathf.Max(0,cx-span);x<=last;x++)
            {
                int p = row+x;
                if (pixels[p].a <= 25) continue;
                pixels[p].a = 0;
                cleaned++;
            }
        }
    }

    private void Progress()
    {
        int percent = goal == 0 ? 100 : Mathf.Min(100,Mathf.FloorToInt(100f*cleaned/goal));
        if (percent == lastPercent) return;
        lastPercent = percent;
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        message.text = "滑动擦拭   " + percent + "%";
#else
        message.text = "按住左键擦拭   " + percent + "%    Esc 返回";
#endif
    }

    public void Cancel() => Finish(false);

    private void Finish(bool success)
    {
        if (!playing) return;
        playing = drawing = false;
        if (wipePanel) wipePanel.SetActive(false);
        if (overlay) overlay.gameObject.SetActive(false);
        if (ragUI) ragUI.gameObject.SetActive(false);
        var callback = completed;
        completed = null;
        GardenUiInput.End(this);
        // Cancelling keeps the local brush progress until the next attempt in this play session.
        if (!success) return;
        ReleaseImage();
        callback?.Invoke();
    }

    public int Cleaned => cleaned;

    // A bit per pixel records only the wiped surface. The original texture stays in the scene.
    internal byte[] SavedMask()
    {
        if (!currentTexture || pixels == null || cleaned == 0) return Array.Empty<byte>();
        byte[] bits = new byte[(pixels.Length + 7) / 8];
        for (int i=0;i<pixels.Length;i++)
            if (pixels[i].a <= 25) bits[i>>3] |= (byte)(1 << (i & 7));
        return bits;
    }

    internal int MaskLength => dirtyTextureMap ? (dirtyTextureMap.width * dirtyTextureMap.height + 7) / 8 : 0;

    internal void RestoreMask(byte[] bits)
    {
        if (bits == null || bits.Length == 0 || bits.Length != MaskLength) return;
        if (!currentTexture)
        {
            original = dirtyImage.texture;
            PrepareImage();
        }
        for (int i=0;i<pixels.Length;i++)
        {
            if ((bits[i>>3] & (1 << (i&7))) == 0 || pixels[i].a <= 25) continue;
            pixels[i].a = 0;
            cleaned++;
        }
        currentTexture.SetPixels32(pixels);
        currentTexture.Apply(false,false);
    }

    private void ReleaseImage()
    {
        if (dirtyImage && dirtyImage.texture == currentTexture) dirtyImage.texture = original;
        if (currentTexture) Destroy(currentTexture);
        currentTexture = null;
        pixels = null;
        cleaned = 0;
    }

    private void OnDisable() => Finish(false);
    private void OnDestroy()
    {
        ReleaseImage();
        if (Instance == this) Instance = null;
    }
}
