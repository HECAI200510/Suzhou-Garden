using UnityEngine;

public class PhotoDestroyEventListener : MonoBehaviour
{
	[Header("触发条件")]
	[Tooltip("留空则拍任何物体都触发销毁；填入ID则只在拍特定物体时触发")]
	public string requiredTargetID = "";

	[Header("销毁设置")]
	[Tooltip("延迟几秒后销毁（建议配合闪光灯的时间，比如填 0.5）")]
	public float delayTime = 0.5f;

	private bool isDestroying;

	private void OnEnable()
	{
		PhotoSystem.OnPhotoTakenSuccess += HandlePhotoTaken;
	}

	private void OnDisable()
	{
		PhotoSystem.OnPhotoTakenSuccess -= HandlePhotoTaken;
	}

	private void HandlePhotoTaken(string targetID)
	{
		if (!isDestroying && (string.IsNullOrEmpty(requiredTargetID) || !(targetID != requiredTargetID)))
		{
			isDestroying = true;
			Debug.Log($"<color=red>接收到信号！{base.gameObject.name} 将在 {delayTime} 秒后被抹除。</color>");
			Object.Destroy(base.gameObject, delayTime);
		}
	}
}
