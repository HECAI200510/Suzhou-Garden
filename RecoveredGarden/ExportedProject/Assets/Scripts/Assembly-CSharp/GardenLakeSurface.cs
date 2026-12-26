using System.Collections.Generic;
using UnityEngine;

// Both lake meshes are unit cubes with different footprints. Check a foot point
// in each cube's local frame so raised paths and stepping stones remain usable.
[DisallowMultipleComponent]
public sealed class GardenLakeSurface : MonoBehaviour
{
    private static readonly List<GardenLakeSurface> lakes = new List<GardenLakeSurface>();
    public float riseToFull;
    private Transform basin;
    private float localStart;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetList() => lakes.Clear();

    private void OnEnable()
    {
        basin = transform.parent;
        var control = basin ? basin.GetComponent<LakeWaterController>() : null;
        localStart = control ? control.endY : 0;
        if (!lakes.Contains(this)) lakes.Add(this);
    }
    private void OnDisable() => lakes.Remove(this);

    public static float Depth(Vector3 worldFoot, bool atHighWater = false)
    {
        float greatest = float.NegativeInfinity;
        for(int i = 0; i < lakes.Count; i++)
        {
            var lake = lakes[i];
            if (!lake) continue;
            var t = lake.transform;
            var local = t.InverseTransformPoint(worldFoot);
            if (Mathf.Abs(local.x) > .5f || Mathf.Abs(local.z) > .5f) continue;
            float height = t.TransformPoint(new Vector3(local.x,.5f,local.z)).y;
            if (atHighWater && lake.riseToFull>0 && lake.basin)
                height += Mathf.Clamp(lake.localStart-lake.basin.localPosition.y,0,lake.riseToFull);
            greatest = Mathf.Max(greatest, height-worldFoot.y);
        }
        return greatest;
    }
}
