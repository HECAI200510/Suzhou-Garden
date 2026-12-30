using UnityEngine;
using UnityEngine.Rendering;

public class SkyboxManager : MonoBehaviour
{
    [Header("天空盒材质")]
    public Material prosperitySkybox;
    public Material decaySkybox;
    public static SkyboxManager Instance { get; private set; }

    private void Awake()
    {
        if (Instance && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    private void Start()
    {
        // The exported scene starts with the daytime sky even in the ruined era.
        Apply(TimeManager.Instance && TimeManager.Instance.CurrentState == TimeManager.TimeState.Prosperity);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void SetProsperitySky() => Apply(true);
    public void SetDecaySky() => Apply(false);

    private void Apply(bool day)
    {
        // Keep the legacy setup when the chapter grade is absent or disabled.
        if (GardenEraGrade.OwnsLighting) return;
        var sky = day ? prosperitySkybox : decaySkybox;
        bool change = sky && sky != RenderSettings.skybox;
        if (sky) RenderSettings.skybox = sky;
        // Keep the plaster neutral. The bright cyan sky previously tinted all shaded surfaces.
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = day ? new Color(.78f,.84f,.89f) : new Color(.71f,.71f,.72f);
        RenderSettings.ambientEquatorColor = day ? new Color(.58f,.62f,.57f) : new Color(.58f,.53f,.49f);
        RenderSettings.ambientGroundColor = day ? new Color(.38f,.40f,.34f) : new Color(.35f,.32f,.29f);
        RenderSettings.reflectionIntensity = day ? .52f : .39f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = day ? .009f : .011f;
        RenderSettings.fogColor = day ? new Color(.74f,.83f,.8f) : new Color(.76f,.69f,.59f);
        if (change) DynamicGI.UpdateEnvironment();
    }
}
