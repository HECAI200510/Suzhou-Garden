using UnityEngine;

public class AsMove : MonoBehaviour
{
	public float h;

	public float v;

	public float speed;

	private void Start()
	{
	}

	private void Update()
	{
		h = Input.GetAxis("Horizontal");
		v = Input.GetAxis("Vertical");
		base.transform.Translate(Vector2.right * speed * h);
		base.transform.Translate(Vector2.up * speed * v);
	}
}
