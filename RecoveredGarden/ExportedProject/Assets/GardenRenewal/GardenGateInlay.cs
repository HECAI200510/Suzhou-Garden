using System;
using UnityEngine;

// The 21 cm square at the centre of the gate screen. Leave the openwork,
// the separate roundel, repair state, colliders and photo target untouched.
[DisallowMultipleComponent]
public sealed class GardenGateInlay : MonoBehaviour
{
    const int N = 128;
    readonly MeshRenderer[] faces = new MeshRenderer[2];
    Material original, tile;
    Texture2D clay, normal;
    bool waiting;

    void OnEnable()
    {
        if (!Application.isPlaying || !gameObject.scene.isLoaded) return;
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            if (root.name != "新场景") continue;
            foreach (Transform gate in root.transform)
            {
                if (gate.name.Trim() != "A区：迎翠门庭（障景）") continue;
                foreach (Transform state in gate)
                {
                    var id = state.name.Trim();
                    if (id != "完好2" && id != "2") continue;
                    var inset = state.Find("场景根/om.cn_33");
                    if (inset) faces[id == "完好2" ? 0 : 1] = inset.GetComponent<MeshRenderer>();
                }
            }
        }
        waiting = faces[0] && faces[1];
    }

    // Entrance02 masks both original insets in Start. Keep their fallback available
    // if the replacement is disabled, without painting hidden relief on every reload.
    void LateUpdate()
    {
        if (!waiting) return;
        if (!faces[0] || !faces[1]) { waiting = false; return; }
        if (faces[0].forceRenderingOff && faces[1].forceRenderingOff) return;
        waiting = false;
        // Resolve the inactive counterpart, too. Only replace the identified
        // pair if neither renderer has already received a different finish.
        var a = faces[0].sharedMaterials;
        var b = faces[1].sharedMaterials;
        if (a.Length != 2 || b.Length != 2 || !a[1] || a[1] != b[1] ||
            a[1].name != "Lime._vray_Material41" || !a[1].HasProperty("_BaseMap")) return;
        var map = a[1].GetTexture("_BaseMap");
        if (!map || map.name != "Lime._om.cn_2024060112090200029331") return;

        original = a[1];
        tile = new Material(original.shader) { name = "Garden | Plum brick", hideFlags = HideFlags.DontSave };
        Paint();
        tile.SetTexture("_BaseMap", clay);
        if (tile.HasProperty("_MainTex")) tile.SetTexture("_MainTex", clay);
        tile.SetTexture("_BumpMap", normal);
        tile.EnableKeyword("_NORMALMAP");
        tile.SetFloat("_Smoothness", .22f);
        tile.SetFloat("_Metallic", 0f);
        // Both the compressed original and the static batch have UVs outside
        // 0..1, and cover less than one complete repeat of the source tile.
        var scale = new Vector2(1f / .9190f, 1f / .9887f);
        tile.SetTextureScale("_BaseMap", scale);
        tile.SetTextureOffset("_BaseMap", new Vector2(-3.0514f * scale.x, -17.9894f * scale.y));
        a[1] = b[1] = tile;
        faces[0].sharedMaterials = a;
        faces[1].sharedMaterials = b;
    }

    void OnDisable()
    {
        waiting = false;
        if (tile)
        {
            foreach (var face in faces)
            {
                if (!face) continue;
                var materials = face.sharedMaterials;
                if (materials.Length != 2 || materials[1] != tile) continue;
                materials[1] = original;
                face.sharedMaterials = materials;
            }
            Destroy(tile);
        }
        if (clay) Destroy(clay);
        if (normal) Destroy(normal);
        faces[0] = faces[1] = null;
        original = tile = null;
        clay = normal = null;
    }

    static float Cut(float d, float w = .019f)
    {
        float t = Math.Max(0f, Math.Min(1f, .5f - .5f * d / w));
        return t * t * (3 - 2 * t);
    }

    static byte Byte(float v) => (byte)Math.Min(255f, Math.Max(0f, v + .5f));

    // Entirely analytic relief. Fold the blossom into five sectors and
    // carve an independent stepped key line into the four corners.
    internal static void Relief(Color32[] albedo, Color32[] slope)
    {
        var h = new float[N * N];
        uint seed = 29041;
        for (int j = 0; j < N; j++)
        for (int i = 0; i < N; i++)
        {
            int k = j * N + i;
            float x = (2 * i + 1f) / N - 1, y = (2 * j + 1f) / N - 1;
            double angle = Math.IEEERemainder(Math.Atan2(x, y) - .115, 2 * Math.PI / 5);
            float r = (float)Math.Sqrt(x * x + y * y);
            float u = (float)Math.Cos(angle) * r, v = (float)Math.Sin(angle) * r;
            float p = (u - .348f) / .249f, q = v / (.11f + .221f * u);
            float body = p * p + q * q;
            float petal = Cut(body - 1, .115f);
            float veins = Cut(Math.Abs(v) - .012f, .009f) * Cut(u - .395f) * Cut(.176f - u);
            float heart = Cut(r - .103f);
            petal *= Cut(.153f - r);
            float dot = Cut((u - .215f) * (u - .215f) + v * v - .00081f, .00053f);
            float well = Cut(r - .656f);
            float rim = Cut(Math.Abs(r - .721f) - .026f);
            x = Math.Abs(x); y = Math.Abs(y);
            float edge = Math.Max(x, y);
            float step = Math.Max(edge, Math.Min(x, y) + .2f);
            float groove = Cut(Math.Abs(step - .873f) - .025f);
            float stud = Cut(Math.Abs(x - .806f) + Math.Abs(y - .806f) - .074f);
            float bevel = Cut(.965f - edge, .042f);
            seed = unchecked(seed * 1664525u + 1013904223u);
            float grain = (seed >> 24) / 255f - .5f;
            float dust = (float)(Math.Sin(.36f*i + Math.Sin(.12f*j)) * Math.Sin(.196f*j + .058f*i));
            float rise = petal * (1.14f - .44f * body - .42f * veins);
            h[k] = .065f * grain - .92f * well + rise + .83f * heart + .56f * dot
                 - .38f * rim - .54f * groove + .31f * stud - .61f * bevel;
            float light = 186f + 15 * grain + 4 * dust - 98 * well + 103 * petal
                        - 39 * veins + 108 * heart + 56 * dot - 65 * rim - 90 * groove + 24 * stud - 42 * bevel;
            albedo[k] = new Color32(Byte(light - 8 + 19 * heart), Byte(light + 1), Byte(light - 1 - 20 * heart), 255);
        }
        for (int j = 0; j < N; j++)
        for (int i = 0; i < N; i++)
        {
            int k = j * N + i;
            float dx = h[i > 0 ? k - 1 : k] - h[i < N - 1 ? k + 1 : k];
            float dy = h[j > 0 ? k - N : k] - h[j < N - 1 ? k + N : k];
            float inv = 127f / (float)Math.Sqrt(dx * dx + dy * dy + 1);
            slope[k] = new Color32(Byte(128 + inv * dx), Byte(128 + inv * dy), Byte(128 + inv), 255);
        }
    }

    static Texture2D Make(Color32[] data, bool linear)
    {
        var t = new Texture2D(N, N, TextureFormat.RGBA32, true, linear)
        {
            name = linear ? "Plum brick | normal" : "Plum brick | clay",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
            hideFlags = HideFlags.DontSave
        };
        t.SetPixels32(data);
        t.Apply(true, true);
        return t;
    }

    void Paint()
    {
        var color = new Color32[N * N];
        var slope = new Color32[N * N];
        Relief(color, slope);
        clay = Make(color, false);
        normal = Make(slope, true);
    }
}
