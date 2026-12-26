// Only for the offline checks, outside Assets. These stand in for scene dependencies.
using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class ItemData : ScriptableObject { public string id; }
public sealed class GardenPause : MonoBehaviour { }
public sealed class ItemPickup : MonoBehaviour { public ItemData itemToAdd; }
public sealed class FragmentCombineInteract : MonoBehaviour
{
    public List<ItemData> requiredFragments = new List<ItemData>();
    public void RevealModel() { }
}
public sealed class PlaqueWipeInteraction : MonoBehaviour
{
    public static bool IsFinishing;
    public ItemData itemToAdd;
    public void newObj() { }
}
public sealed class RubbleInteraction : MonoBehaviour
{
    public ItemData requiredTool;
    public GameObject gateToOpen;
}
public sealed class RotatePuzzleInteraction : MonoBehaviour
{
    public ItemData rewardItem;
    public Transform[] puzzleTargets = new Transform[4];
    public float[] angles = new float[4];
    public bool solved;
    public float[] Angles() => angles;
    public void RestoreAngles(float[] saved, bool complete) { angles = saved; solved = complete; }
}
public sealed class PlayAnimationInteract : MonoBehaviour
{
    public bool Triggered;
    public void RestoreOpen() => Triggered = true;
}
public sealed class AlembicPhotoEventListener : MonoBehaviour
{
    public static bool IsRepairing;
    public GameObject obj;
    public string requiredTargetID;
}
public sealed class PhotoDestroyEventListener : MonoBehaviour { public string requiredTargetID; }
public static class GardenUiInput
{
    public static bool Playing, BlockWorldInput;
    public static bool Exploring => Playing;
    public static bool CanExplore => Playing;
    public static bool OwnedBy(GardenPause pause) => false;
}
public sealed class Move3D : MonoBehaviour
{
    public static Move3D Active;
    public CharacterController controller;
    public bool InAir;
    public float WaterDepth;
    public const float DeepWater = .61f;
    public void WarpToSurface(Vector3 position, Quaternion rotation) => transform.position = position;
}
public sealed class UniversalCamera : MonoBehaviour
{
    public static UniversalCamera Instance;
    public float currentX, currentY, currentDistance = 5, minDistance = 1, maxDistance = 10;
    public void EnterGarden() { }
}
public sealed class TimeManager : MonoBehaviour
{
    public enum TimeState { Decay, Prosperity }
    public static TimeManager Instance;
    public TimeState CurrentState;
    public bool IsSwitching;
    public void ApplyState(TimeState era) => CurrentState = era;
}
public sealed class WipeMiniGameUI : MonoBehaviour
{
    public static WipeMiniGameUI Instance;
    public byte[] mask = Array.Empty<byte>();
    public int MaskLength => 2;
    public byte[] SavedMask() => mask;
    public void RestoreMask(byte[] saved) => mask = saved;
}
public sealed class UIManager : MonoBehaviour
{
    public static UIManager Instance;
    public void Notify(string message) { }
}
public sealed class AlbumManager : MonoBehaviour
{
    public static AlbumManager Instance;
    public List<PhotoData> savedPhotos = new List<PhotoData>();
    public void SavePhoto(PhotoData p) => savedPhotos.Add(p);
}
public static class PhotoSystem { public static string GetAnnotationByID(string id) => id; }
public sealed class LakeWaterController : MonoBehaviour { public void SyncToRepairs() { } }
public static class Agent { public static void Rejoin(Move3D player) { } }
