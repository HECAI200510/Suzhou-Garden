using UnityEngine;

// Forward contact from either face of the vine to the single saved puzzle.
[DisallowMultipleComponent]
public sealed class GardenDialGate : MonoBehaviour, IInteractable
{
    internal RotatePuzzleInteraction dial;

    public string GetPrompt()
    {
        if (!dial || dial.Solved) return null;
        return dial.isActiveAndEnabled ? dial.GetPrompt() : "T 切换兴衰";
    }

    public void OnInteract()
    {
        if (!dial || dial.Solved) return;
        if (dial.isActiveAndEnabled) dial.OnInteract();
        else if (UIManager.Instance) UIManager.Instance.Notify("T 切换兴衰");
    }
}
