using UnityEngine;

namespace Spine.Unity.Examples
{
	[DisallowMultipleComponent]
	public class SetRigidbodySolverIterations : MonoBehaviour
	{
		public int solverIterations = 30;

		private void Awake()
		{
			Rigidbody[] componentsInChildren = GetComponentsInChildren<Rigidbody>();
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].solverIterations = solverIterations;
			}
		}
	}
}
