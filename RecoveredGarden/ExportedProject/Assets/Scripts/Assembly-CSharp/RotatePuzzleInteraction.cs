using System;
using UnityEngine;

public class RotatePuzzleInteraction : DualStateObject, IInteractable
{
	[Header("解谜设置")]
	[Tooltip("把这个机关需要旋转的【空包装盒】拖进来")]
	public Transform[] puzzleTargets;

	[Tooltip("勾选：必须按拖入的顺序解。不勾选：随意切换，全对齐即可。")]
	public bool isSequential;

	[Tooltip("地上的机关选Y，墙面的机关通常选Z")]
	public RotateAxis axisToRotate = RotateAxis.Y;

	[Header("解谜奖励")]
	public ItemData rewardItem;

	public GameObject obj;

    public Transform summit;
    public UnityEngine.UI.Image fade;
    public bool Solved => completed;
    private bool completed;
    private bool climbing;
    public string GetPrompt() => climbing ? null : !completed ? "E 调查机关" : summit ? "E 登山亭" : null;

    protected override void Start()
    {
        // The authored moon gate has a removable vine mesh but no collider.
        // Both sides lead to the original dial, including a v1 save past the gate.
        if (!isSequential && rewardItem && rewardItem.id == "disk" && obj &&
            gameObject.scene.name == "level0" && !obj.GetComponent<Collider>() &&
            obj.TryGetComponent<MeshFilter>(out var mesh) && mesh.sharedMesh)
        {
            var scale = obj.transform.lossyScale;
            var bounds = mesh.sharedMesh.bounds;
            var block = obj.AddComponent<BoxCollider>();
            block.center = bounds.center;
            block.size = new Vector3(Mathf.Min(bounds.size.x, 2.9f / Mathf.Abs(scale.x)),
                bounds.size.y, .22f / Mathf.Abs(scale.z));
            var obstacle = obj.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
            obstacle.center = block.center;
            obstacle.size = block.size;
            obstacle.carving = true;

            var approach = new GameObject("Moon gate dial");
            approach.transform.SetParent(obj.transform, false);
            approach.layer = gameObject.layer;
            var reach = approach.AddComponent<BoxCollider>();
            reach.center = block.center;
            reach.size = block.size + Vector3.forward * (.20f / Mathf.Abs(scale.z));
            reach.isTrigger = true;
            approach.AddComponent<GardenDialGate>().dial = this;
        }
        base.Start();
    }


    public void OnInteract()
    {
        if (completed && summit && !climbing && Move3D.Active && GardenUiInput.Begin(this,false))
        {
            StartCoroutine(Ascend());
            return;
        }
        if (!completed && RotateMiniGameManager.Instance)
            RotateMiniGameManager.Instance.StartPuzzle(puzzleTargets, isSequential, axisToRotate, OnPuzzleSolved);
    }

    private System.Collections.IEnumerator Ascend()
    {
        climbing = true;
        try { yield return TeleportInteract.Cross(Move3D.Active,summit,fade,.58f); }
        finally { EndAscent(); }
        if (UIManager.Instance) UIManager.Instance.Notify("T 切换兴衰，找剪刀", 3);
    }

    private void EndAscent()
    {
        climbing = false;
        if (fade) fade.gameObject.SetActive(false);
        GardenUiInput.End(this);
    }

    private void OnDisable()
    {
        if (!climbing) return;
        StopAllCoroutines();
        EndAscent();
    }

    public float[] Angles()
    {
        return Array.ConvertAll(puzzleTargets,t => t.localEulerAngles[(int)axisToRotate]);
    }

    public void RestoreAngles(float[] angles,bool solved)
    {
        completed = solved;
        for (int i=0;i<puzzleTargets.Length;i++)
        {
            var e = puzzleTargets[i].localEulerAngles;
            e[(int)axisToRotate] = completed ? 0 : angles[i];
            puzzleTargets[i].localEulerAngles = e;
        }
        if (completed && obj) Destroy(obj);
    }

    private void OnPuzzleSolved()
    {
        if (completed) return;
        completed = true;
        if (obj) Destroy(obj);
        if (rewardItem && InventoryManager.Instance)
        {
            InventoryManager.Instance.AddItem(rewardItem);
            InventoryManager.Instance.RemoveItem(rewardItem);
        }
        if (UIManager.Instance) UIManager.Instance.Notify(summit ? "机关已解开 · E 登山亭" : "机关已解开");
    }
}
