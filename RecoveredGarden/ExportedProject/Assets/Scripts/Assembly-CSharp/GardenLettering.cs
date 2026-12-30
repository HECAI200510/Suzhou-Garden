using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

// The same mobile TMP shader as the existing UI. No native WebP decoder or extra material per label.
// Bake.py reads the transparent lossless WebP master and writes bottom-up Alpha8 SDF + glyph metrics.
[AddComponentMenu("")]
[DisallowMultipleComponent]
public sealed class GardenLettering : BaseMeshEffect
{
    private sealed class Captions : ITextPreprocessor
    {
        internal readonly Dictionary<string,string> marks = new Dictionary<string,string>(StringComparer.Ordinal);
        public string PreprocessText(string value)
        {
            // Shape only complete, approved captions. Original TMP text, save data and input stay unchanged.
            return value != null && marks.TryGetValue(value,out var mark) ? mark : value;
        }
    }
    private static TMP_FontAsset brush;
    private static Captions captions;

    public static TMP_FontAsset Ink(Font source, TMP_FontAsset dynamicSong)
    {
        if (brush) return brush;
        TextAsset data = Resources.Load<TextAsset>("GardenLettering/GardenInk");
        if (!data) { Debug.LogWarning("[GardenInk] Missing atlas. Using Song."); return dynamicSong; }
        try
        {
            var phrases = new Captions();
            using (var input = new BinaryReader(new MemoryStream(data.bytes,false)))
            {
                if (input.ReadInt32() != 0x31494E47) throw new InvalidDataException("Invalid atlas");
                int width = input.ReadInt32(), height = input.ReadInt32(), size = input.ReadInt32();
                int padding = input.ReadInt32(), count = input.ReadInt32();
                if (count < 1 || count > 65535 || width < 1 || height < 1 ||
                    width > SystemInfo.maxTextureSize || height > SystemInfo.maxTextureSize)
                    throw new InvalidDataException("Atlas size");
                var face = TMP_FontAsset.CreateFontAsset(source,size,padding,GlyphRenderMode.SDFAA,
                    width,height,AtlasPopulationMode.Static,false);
                if (!face) return dynamicSong;
                face.name = "Garden Ink";
                face.hideFlags = HideFlags.DontSave;
                var atlas = face.atlasTextures[0];
                atlas.name = "GardenInk WebP SDF";
                atlas.hideFlags = HideFlags.DontSave;
                atlas.wrapMode = TextureWrapMode.Clamp;
                atlas.filterMode = FilterMode.Bilinear;
                face.material.name = "Garden Ink Atlas Material";
                face.material.hideFlags = HideFlags.DontSave;
                for (int i=0;i<count;i++)
                {
                    uint unicode = input.ReadUInt32();
                    int x = input.ReadInt32(), y = input.ReadInt32(), w = input.ReadInt32(), h = input.ReadInt32();
                    float bx = input.ReadSingle(), by = input.ReadSingle(), advance = input.ReadSingle();
                    int n = input.ReadInt32();
                    if (n<0 || n>1024 || x<padding || y<padding || x+w>width-padding || y+h>height-padding)
                        throw new InvalidDataException("Glyph bounds");
                    if (n>0) phrases.marks.Add(Encoding.UTF8.GetString(input.ReadBytes(n)),char.ConvertFromUtf32((int)unicode));
                    // Distance field and fallback share the Song line grid. Align the slightly lower brush baseline.
                    var metrics = new GlyphMetrics(w,h,bx,by+size*.025f,advance);
                    var glyph = new Glyph((uint)(i+1),metrics,new GlyphRect(x,y,w,h),1,0);
                    face.glyphTable.Add(glyph);
                    face.characterTable.Add(new TMP_Character(unicode,face,glyph));
                }
                if (input.BaseStream.Length-input.BaseStream.Position != width*height)
                    throw new InvalidDataException("Atlas length");
                if (!atlas.Reinitialize(width,height,TextureFormat.Alpha8,false))
                    throw new InvalidDataException("Alpha8 texture");
                atlas.LoadRawTextureData(input.ReadBytes(width*height));
                atlas.Apply(false,true);
                face.material.mainTexture = atlas;
                face.fallbackFontAssetTable = new List<TMP_FontAsset>{dynamicSong};
                face.ReadFontAssetDefinition();
                if (!face.HasCharacter('园') || !face.HasCharacter('A') || !face.HasCharacter('影'))
                    throw new InvalidDataException("Character table");
                captions = phrases;
                brush = face;
                Debug.Log("[GardenInk] WebP atlas "+width+"x"+height+" loaded, "+count+" glyphs, "+phrases.marks.Count+" captions.");
                return brush;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GardenInk] Using Song fallback. "+e.Message);
            return dynamicSong;
        }
        finally { Resources.UnloadAsset(data); }
    }

    public static void Heading(TMP_Text label)
    {
        if (label && brush && label.font == brush && label.textPreprocessor == null)
            label.textPreprocessor = captions;
    }

    // Only serialized controls need discovery. Labels created by the paper factories use the face directly.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AttachScene()
    {
        SceneManager.sceneLoaded -= OnScene;
        SceneManager.sceneLoaded += OnScene;
    }
    private static void OnScene(Scene scene,LoadSceneMode mode)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        var ink = GardenPaper.Font;
        if (!ink || ink != brush) return;
        foreach (var text in UnityEngine.Object.FindObjectsOfType<TMP_Text>(true))
            if (text && text.gameObject.scene == scene && text.font != ink) text.font = ink;
        foreach (var text in UnityEngine.Object.FindObjectsOfType<Text>(true))
            if (text && text.gameObject.scene == scene) Apply(text);
    }
    public static void Apply(Text original)
    {
        if (original && !original.GetComponent<GardenLettering>() && GardenPaper.Font && brush)
            original.gameObject.AddComponent<GardenLettering>();
    }

    // Keep the legacy component alive for camera logic, sizing, colour and serialized references.
    // Only replace its generated mesh. The synchronized child ignores every pointer and layout event.
    private Text legacy;
    private TMP_Text mirror;
    protected override void OnEnable()
    {
        base.OnEnable();
        if (!Application.isPlaying) return;
        legacy = GetComponent<Text>();
        if (!legacy || !brush) return;
        if (!mirror)
        {
            var child = new GameObject("Ink",typeof(RectTransform),typeof(LayoutElement));
            child.GetComponent<LayoutElement>().ignoreLayout = true;
            child.transform.SetParent(legacy.transform,false);
            GardenPaper.Fill((RectTransform)child.transform);
            mirror = child.AddComponent<TextMeshProUGUI>();
            mirror.raycastTarget = false;
            mirror.font = brush;
            mirror.richText = false;
            Heading(mirror);
        }
        legacy.RegisterDirtyVerticesCallback(Sync);
        Sync();
        legacy.SetVerticesDirty();
    }
    protected override void OnDisable()
    {
        if (legacy) legacy.UnregisterDirtyVerticesCallback(Sync);
        if (mirror) mirror.enabled = false;
        base.OnDisable();
    }
    private static readonly TextAlignmentOptions[] Alignments = {
        TextAlignmentOptions.TopLeft,TextAlignmentOptions.Top,TextAlignmentOptions.TopRight,
        TextAlignmentOptions.MidlineLeft,TextAlignmentOptions.Midline,TextAlignmentOptions.MidlineRight,
        TextAlignmentOptions.BottomLeft,TextAlignmentOptions.Bottom,TextAlignmentOptions.BottomRight
    };
    private void Sync()
    {
        if (!legacy || !mirror) return;
        mirror.enabled = legacy.enabled;
        mirror.alignment = Alignments[(int)legacy.alignment];
        mirror.color = legacy.color;
        mirror.fontSize = Mathf.Max(1,legacy.fontSize);
        mirror.enableAutoSizing = legacy.resizeTextForBestFit;
        if (legacy.resizeTextForBestFit)
        {
            mirror.fontSizeMin = Mathf.Max(1,legacy.resizeTextMinSize);
            mirror.fontSizeMax = Mathf.Max(legacy.resizeTextMaxSize,legacy.resizeTextMinSize);
        }
        mirror.enableWordWrapping = !legacy.resizeTextForBestFit && legacy.horizontalOverflow == HorizontalWrapMode.Wrap;
        mirror.maskable = legacy.maskable;
        mirror.text = legacy.text;
    }
    private void LateUpdate()
    {
        if (!mirror || !legacy) return;
        if (legacy.enabled!=mirror.enabled || legacy.text!=mirror.text) Sync();
    }
    public override void ModifyMesh(VertexHelper mesh)
    {
        if (IsActive() && mirror && mirror.enabled && brush) mesh.Clear();
    }
}
