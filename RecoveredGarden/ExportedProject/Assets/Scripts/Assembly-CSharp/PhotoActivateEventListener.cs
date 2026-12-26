using System.Collections;
using UnityEngine;

public class PhotoActivateEventListener : MonoBehaviour
{
	[Header("触发条件")]
	[Tooltip("留空则拍任何物体都触发激活；填入ID则只在拍特定物体时触发")]
	public string requiredTargetID = "";

	[Header("激活设置")]
	[Tooltip("需要被显示的隐藏物体（将它拖入此槽位）")]
	public GameObject targetObjectToActivate;

	[Tooltip("延迟几秒后激活（建议配合闪光灯的时间，比如填 0.5）")]
	public float delayTime = 0.5f;

	private bool hasActivated;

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
		if (!hasActivated && !(targetObjectToActivate == null) && (string.IsNullOrEmpty(requiredTargetID) || !(targetID != requiredTargetID)))
		{
			hasActivated = true;
			Debug.Log($"<color=green>接收到信号！{targetObjectToActivate.name} 将在 {delayTime} 秒后被激活显示。</color>");
			StartCoroutine(ActivateWithDelay());
		}
	}

	private IEnumerator ActivateWithDelay()
	{
		if (delayTime > 0f)
		{
			yield return new WaitForSeconds(delayTime);
		}
		if (targetObjectToActivate != null)
		{
            if (targetObjectToActivate.TryGetComponent<DualStateObject>(out var era) && TimeManager.Instance &&
                TimeManager.Instance.CurrentState != era.objectEra) yield break;
			targetObjectToActivate.SetActive(value: true);
		}
	}
}
