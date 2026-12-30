using System.Collections;
using UnityEngine;
using UnityEngine.Formats.Alembic.Importer;

public class AlembicPhotoEventListener : MonoBehaviour
{
	[Header("Alembic 动画设置")]
	public AlembicStreamPlayer abcPlayer;

	public float duration = 8.3333f;

	[Header("完好对象")]
	public GameObject obj;

	[Header("触发条件")]
	[Tooltip("留空则拍任何物体都触发；填入ID则只在拍特定物体时触发")]
	public string requiredTargetID = "zhaobi_full";

    private static AlembicPhotoEventListener active;
    public static bool IsRepairing => active;
    private bool hasTriggered;
    private float elapsed;
    // Both native Alembic playback and the baked mobile wall advance this clock.
    public float RepairProgress => Mathf.Clamp01(elapsed / Mathf.Max(.01f, duration));

    private void OnEnable()
    {
        PhotoSystem.OnPhotoTakenSuccess += HandlePhotoTaken;
        if (hasTriggered) Resume();
    }

    private void OnDisable()
    {
        PhotoSystem.OnPhotoTakenSuccess -= HandlePhotoTaken;
        if (active == this) active = null;
        StopAllCoroutines();
    }

    // 只有匹配的照壁照片能启动这段复原。重拍或重新启用监听器，都不能再生成一次正在拼合的墙。
    private void HandlePhotoTaken(string targetID)
    {
        if (hasTriggered || (!string.IsNullOrEmpty(requiredTargetID) && targetID != requiredTargetID)) return;
        hasTriggered = true;
        Resume();
    }

    private void Resume()
    {
        active = this;
        StartCoroutine(PlayAlembic());
    }

    private IEnumerator PlayAlembic()
    {
        while (abcPlayer && elapsed < duration)
        {
            elapsed = Mathf.Min(duration, elapsed + Time.deltaTime);
            abcPlayer.CurrentTime = elapsed;
            yield return null;
        }
        if (obj) obj.SetActive(true);
        active = null;
        if (UIManager.Instance) UIManager.Instance.Notify("照壁已修复");
        Destroy(gameObject);
    }
}
