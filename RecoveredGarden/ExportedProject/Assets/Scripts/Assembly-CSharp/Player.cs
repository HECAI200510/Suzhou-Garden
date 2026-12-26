using UnityEngine;

public class Player : MonoBehaviour
{
	public int speed;

	private GameObject obj;

	private void Start()
	{
		obj = new GameObject();
		obj.AddComponent<SpriteRenderer>().sprite = LoadSpire.Instance.LoadMultiple("RobotBoyCrouchSprite", 1);
	}

	private void Update()
	{
		obj.transform.Translate(Vector2.up * Time.deltaTime * Input.GetAxis("Vertical"));
		obj.transform.Translate(Vector2.right * Time.deltaTime * Input.GetAxis("Horizontal"));
		if (Input.GetAxis("Horizontal") < 0f)
		{
			obj.transform.localScale = new Vector3(-1f, 1f, 1f);
		}
		else if (Input.GetAxis("Horizontal") > 0f)
		{
			obj.transform.localScale = new Vector3(1f, 1f, 1f);
		}
		if (Input.GetKeyDown(KeyCode.F))
		{
			Fire();
		}
	}

	public void Fire()
	{
		GameObject gameObject = Object.Instantiate(Resources.Load<GameObject>("Bullet"));
		gameObject.transform.position = obj.transform.position;
		if (Input.GetAxis("Horizontal") > 0f)
		{
			gameObject.transform.rotation = obj.transform.rotation;
		}
		else if (Input.GetAxis("Horizontal") < 0f)
		{
			gameObject.transform.rotation = obj.transform.rotation;
		}
	}
}
