using UnityEngine;

public class but : MonoBehaviour
{
    private float previousTimeScale;
    private bool paused;

    private void OnEnable()
    {
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0;
        paused = true;
    }

    private void OnDisable()
    {
        if (paused) Time.timeScale = previousTimeScale;
        paused = false;
    }

    public void IsActivly() => gameObject.SetActive(false);
}
