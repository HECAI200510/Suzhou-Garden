using UnityEngine;

public class Bullet : MonoBehaviour
{
	public int speed = 5;

	private void Start()
	{
	}

	private void Update()
	{
		base.transform.Translate(Vector2.right * speed * Time.deltaTime);
	}
}
