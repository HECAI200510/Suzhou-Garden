using UnityEngine;

public class TestAnim : MonoBehaviour
{
	private Animation anim;

	private void Start()
	{
		anim = GetComponent<Animation>();
		if (anim == null)
		{
			Debug.LogError("没找到 Animation 组件！");
			return;
		}
		Debug.Log("动画片段数量：" + anim.GetClipCount());
		if (anim.clip != null)
		{
			anim.Play(anim.clip.name);
		}
	}

	private void Update()
	{
		if (Input.GetKeyDown(KeyCode.Space) && anim != null && anim.clip != null)
		{
			anim.Stop();
			anim.Play();
			Debug.Log("播放动画：" + anim.clip.name);
		}
	}
}
