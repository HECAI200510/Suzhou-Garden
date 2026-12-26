using System;
using UnityEngine;

public class RigidMove : MonoBehaviour
{
	public int speed;

	public int leap;

	private Rigidbody2D rb;

	private Animator robot;

	private bool z;

	private void Start()
	{
		rb = GetComponent<Rigidbody2D>();
		robot = GetComponent<Animator>();
	}

	private void Update()
	{
		if ((double)Input.GetAxis("Horizontal") > 0.5)
		{
			base.transform.localScale = new Vector3(1f, 1f, 1f);
			rb.velocity = new Vector2(speed, rb.velocity.y);
		}
		else if (Input.GetAxis("Horizontal") > 0f)
		{
			base.transform.localScale = new Vector3(1f, 1f, 1f);
			rb.velocity = new Vector2(1f, rb.velocity.y);
		}
		if ((double)Input.GetAxis("Horizontal") < -0.5)
		{
			base.transform.localScale = new Vector3(-1f, 1f, 1f);
			rb.velocity = new Vector2(-1 * speed, rb.velocity.y);
		}
		else if (Input.GetAxis("Horizontal") < 0f)
		{
			base.transform.localScale = new Vector3(-1f, 1f, 1f);
			rb.velocity = new Vector2(-1f, rb.velocity.y);
		}
		if (Input.GetKeyDown(KeyCode.W))
		{
			rb.AddRelativeForce(Vector2.up * Time.deltaTime * leap);
		}
		if (Input.GetKeyDown(KeyCode.Space))
		{
			rb.AddForce(Vector2.right * speed * 50f);
			robot.SetTrigger("Trigger");
		}
		if (Input.GetKey(KeyCode.Z))
		{
			rb.velocity = new Vector2(rb.velocity.x / 2f, rb.velocity.y);
			robot.SetBool("bool", value: true);
		}
		else
		{
			robot.SetBool("bool", value: false);
		}
		robot.SetFloat("float", Math.Abs(rb.velocity.x));
	}
}
