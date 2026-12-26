using UnityEngine;

public class CharContor : MonoBehaviour
{
	private Animator animator;

	private CharacterController cc;

	private float vertical;

	private void Start()
	{
		cc = GetComponent<CharacterController>();
		animator = GetComponent<Animator>();
	}

	private void Update()
	{
		vertical = Input.GetAxis("Vertical");
		if (vertical != 0f)
		{
			animator.SetInteger("Int", 1);
		}
		else
		{
			animator.SetInteger("Int", 0);
		}
		cc.SimpleMove(base.transform.forward * vertical * Time.deltaTime * 300f);
	}
}
