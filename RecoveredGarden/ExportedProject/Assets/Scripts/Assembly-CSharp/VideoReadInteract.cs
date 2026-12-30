// Garden.Touch.v1
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
using Input=GardenTouchInput;
#endif
using System;
using UnityEngine;
using UnityEngine.Video;

public class VideoReadInteract : DualStateObject, IInteractable
{
	[Header("交互配置")]
	public string interactPrompt = "开始阅读";

	[Header("视频设置")]
	[Tooltip("场景中的 VideoPlayer 组件")]
	public VideoPlayer videoPlayer;

	[Tooltip("承载视频画面的 UI 对象 (比如带 RawImage 的 Panel)")]
	public GameObject videoCanvasObject;

	[Header("后续转场")]
	[Tooltip("视频播完后要打开的面板 (比如书籍阅读界面)")]
	public GameObject nextUIPanel;

    private bool reading, showingBook;
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
    internal bool TouchBook => showingBook;
#endif
    private RectTransform bookArea;
    private float prepareDeadline;
    private RectTransform hintLayer;
    private TMPro.TMP_Text hint;
    private book pages;
    private RectTransform arrows;
    private int shownPage;
    public string GetPrompt() => reading ? null : "E 阅读";

    public void OnInteract()
    {
        if (reading || (!videoPlayer && !nextUIPanel) || !GardenUiInput.Begin(this,false)) return;
        reading = true;
        showingBook = false;
        if (!hintLayer)
        {
            hintLayer = GardenPaper.Rect(null, "Book controls", 0,0,0,0);
            hint = GardenPaper.Hint(hintLayer, "", 450);
            hint.transform.parent.GetComponent<RectTransform>().anchoredPosition = new Vector2(0,45);
            if (nextUIPanel)
            {
                // Keep the authored page animation intact and reserve a separate margin for keys.
                var root = nextUIPanel.GetComponent<RectTransform>();
                if (root)
                {
                    if (root.TryGetComponent<UnityEngine.UI.Image>(out var bg))
                    {
                        bg.sprite = null;
                        bg.type = UnityEngine.UI.Image.Type.Simple;
                        bg.color = GardenPaper.Ink;
                    }
                    pages = root.GetComponentInChildren<book>(true);
                    if (pages)
                    {
                        arrows = GardenPaper.Rect(hintLayer,"Page buttons",0,45,450,52);
                        arrows.anchorMin = arrows.anchorMax = new Vector2(.5f,0);
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
                        GardenPaper.Action(arrows,"Previous","←",-222,0,110,74,pages.Previous);
#else
                        GardenPaper.Action(arrows,"Previous","←",-191,0,49,40,pages.Previous);
#endif
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
                        GardenPaper.Action(arrows,"Next","→",222,0,110,74,pages.PlayAnimation);
#else
                        GardenPaper.Action(arrows,"Next","→",191,0,49,40,pages.PlayAnimation);
#endif
                    }
                    bookArea = GardenPaper.Rect(root,"Page frame",0,0,0,0);
                    bookArea.anchorMin = new Vector2(.5f,.54f);
                    bookArea.anchorMax = bookArea.anchorMin;
                    foreach(var child in new[] { root.Find("book"), root.Find("Button (Legacy)") })
                        if (child) child.SetParent(bookArea,false);
                }
            }
        }
        if (arrows) arrows.gameObject.SetActive(false);
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        BindHint(videoCanvasObject, "点书页翻开");
#else
        BindHint(videoCanvasObject, "空格 翻开    Esc 返回");
#endif
        if (nextUIPanel) nextUIPanel.SetActive(false);
        if (!videoPlayer || (!videoPlayer.clip && videoPlayer.source == VideoSource.VideoClip))
        {
            ShowBook();
            return;
        }
        if (videoCanvasObject) videoCanvasObject.SetActive(true);
        videoPlayer.loopPointReached += Finished;
        videoPlayer.errorReceived += PlaybackError;
        prepareDeadline = Time.unscaledTime + 8f;
        // The page sound is mixed by GardenAudio and follows the player volume.
        videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
        videoPlayer.Play();
    }

    private void Update()
    {
        if (!reading) return;
        if (showingBook) { FitPages(); RefreshHint(); }
        if (Input.GetKeyDown(KeyCode.Escape) ||
            (showingBook && (!nextUIPanel || !nextUIPanel.activeInHierarchy))) { Close(); return; }
        if (!showingBook && (Input.GetKeyDown(KeyCode.Space) || !videoPlayer ||
            (!videoPlayer.isPlaying && Time.unscaledTime > prepareDeadline))) ShowBook();
    }

    private void BindHint(GameObject panel,string label)
    {
        hintLayer.gameObject.SetActive(panel != null);
        if (!panel) return;
        // Both panels share the scene canvas. Keep the hint above the animated page image.
        hintLayer.SetParent(panel.transform,false);
        hintLayer.SetAsLastSibling();
        hintLayer.localScale = Vector3.one;
        hintLayer.localRotation = Quaternion.identity;
        hintLayer.anchoredPosition3D = Vector3.zero;
        GardenPaper.Fill(hintLayer);
        hint.text = label;
    }

    private void RefreshHint()
    {
        if (!pages || shownPage == pages.Page) return;
        shownPage = pages.Page;
        hint.text = (shownPage+1) + "/" + pages.Count + (shownPage==pages.Count-1 ?
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
            "   右箭头回首页" : "   点箭头翻页");
#else
            "   空格 首页" : "   空格 翻页") + "   Esc 返回";
#endif
    }

    private void FitPages()
    {
        if (!bookArea || !(bookArea.parent is RectTransform root)) return;
        float h = Mathf.Max(1, Mathf.Min(Mathf.Min(root.rect.height * .89f, root.rect.height - 116f), root.rect.width * .5625f));
        var size = new Vector2(h * (16f/9),h);
        if (bookArea.sizeDelta != size) bookArea.sizeDelta = size;
    }

    private void Finished(VideoPlayer _) => ShowBook();
    private void PlaybackError(VideoPlayer _, string reason) => ShowBook();

    private void StopPlayback()
    {
        if (videoPlayer)
        {
            videoPlayer.loopPointReached -= Finished;
            videoPlayer.errorReceived -= PlaybackError;
            videoPlayer.Stop();
        }
        if (videoCanvasObject) videoCanvasObject.SetActive(false);
    }

    public void ShowBook()
    {
        if (!reading || showingBook) return;
        showingBook = true;
        StopPlayback();
        if (!nextUIPanel) { Close(); return; }
        nextUIPanel.SetActive(true);
        FitPages();
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        BindHint(nextUIPanel,"点箭头翻页");
#else
        BindHint(nextUIPanel,"空格 翻页    Esc 返回");
#endif
        shownPage = -1;
        if (arrows) arrows.gameObject.SetActive(true);
        RefreshHint();
        GardenUiInput.SetPointer(true);
    }

    public void Close()
    {
        if (!reading) return;
        reading = false;
        StopPlayback();
        if (nextUIPanel) nextUIPanel.SetActive(false);
        if (hintLayer) hintLayer.gameObject.SetActive(false);
        GardenUiInput.End(this);
    }

    private void OnDisable() => Close();
    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (hintLayer) Destroy(hintLayer.gameObject);
    }
}
