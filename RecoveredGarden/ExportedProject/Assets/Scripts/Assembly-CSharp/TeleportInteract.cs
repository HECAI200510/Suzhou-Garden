using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class TeleportInteract : DualStateObject, IInteractable
{
	[Header("传送设置")]
	[Tooltip("你想把玩家传送到哪个位置？（拖入一个空物体作为目标点）")]
	public Transform destinationPoint;

	[Header("视觉演出")]
	[Tooltip("拖入你刚才建好的白屏 Image")]
	public Image fadeImage;

	[Tooltip("白屏渐入和渐出的时间（秒）")]
	public float fadeDuration = 0.5f;

    [Header("地点")]
    public string destinationName = "前往书斋";
    private string travelPrompt;
    private bool travelling;

    protected override void Start()
    {
        travelPrompt = "E " + destinationName;
        base.Start();
    }

    public static IEnumerator Cross(Move3D player, Transform marker, Image screen, float duration)
    {
        if (screen) { screen.gameObject.SetActive(true); screen.raycastTarget = false; }
        yield return Fade(screen, duration, 0,1);
        if (player && marker)
        {
            player.WarpToSurface(marker.position,marker.rotation);
            Agent.Rejoin(player);
        }
        yield return null;
        yield return Fade(screen, duration, 1,0);
        if (screen) screen.gameObject.SetActive(false);
    }
    public string GetPrompt() => travelling || !destinationPoint ? null : travelPrompt;

    public void OnInteract()
    {
        if (GetPrompt() == null || !Move3D.Active || !GardenUiInput.Begin(this,false)) return;
        StartCoroutine(Travel(Move3D.Active));
    }

    private IEnumerator Travel(Move3D player)
    {
        travelling = true;
        try
        {
            yield return Cross(player, destinationPoint, fadeImage, fadeDuration);
        }
        finally { End(); }
    }

    private static IEnumerator Fade(Image fadeImage, float fadeDuration, float from, float to)
    {
        if (!fadeImage) yield break;
        float duration = Mathf.Max(.01f,fadeDuration);
        for (float t=0;t<duration;t+=Time.unscaledDeltaTime)
        {
            fadeImage.color = new Color(1,1,1,Mathf.SmoothStep(from,to,t/duration));
            yield return null;
        }
        fadeImage.color = new Color(1,1,1,to);
    }

    private void End()
    {
        travelling = false;
        if (fadeImage) fadeImage.gameObject.SetActive(false);
        GardenUiInput.End(this);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (travelling) End();
    }
}
