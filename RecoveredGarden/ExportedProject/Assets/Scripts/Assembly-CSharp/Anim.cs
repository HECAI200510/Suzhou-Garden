using UnityEngine;

public class Anim : MonoBehaviour
{
	private Animator root;

	private void Start()
	{
		root = GetComponent<Animator>();
	}

	private void Update()
	{
		if (Input.GetKeyDown(KeyCode.H))
		{
			root.SetTrigger("1");
		}
	}
}
