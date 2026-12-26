using UnityEngine;

public class but1 : MonoBehaviour
{
	public void IsActivly()
	{
		base.gameObject.SetActive(value: false);
		Time.timeScale = 1f;
	}

	private void Start()
	{
		base.gameObject.SetActive(value: false);
	}

	private void Update()
	{
	}
}
