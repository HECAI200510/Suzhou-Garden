// Garden.Touch.v1
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Applies the garden's paper-and-ink visual language to the robot dialogue.</summary>
public static class GardenDialoguePresentation
{
    private static TMP_FontAsset songFont;
    private static Sprite roundedSprite;
    private static readonly Color Paper = new Color(.95f, .925f, .85f, .99f);
    private static readonly Color Ink = new Color(.14f, .22f, .19f, 1f);
    private static readonly Color Green = new Color(.20f, .34f, .28f, 1f);
    private static readonly Color Gold = new Color(.65f, .49f, .25f, 1f);

    public static TMP_FontAsset ResolveSongFont(TMP_FontAsset fallback)
    {
        if (songFont) return songFont;
        var source = Resources.Load<Font>("GardenFonts/GardenSong");
        if (source)
        {
            songFont = TMP_FontAsset.CreateFontAsset(source, 58, 6,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            if (songFont)
            {
                songFont.name = "Garden Song";
                songFont.hideFlags = HideFlags.DontSave;
                songFont.isMultiAtlasTexturesEnabled = true;
                if (songFont.fallbackFontAssetTable == null)
                    songFont.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
                if (fallback && fallback != songFont && !songFont.fallbackFontAssetTable.Contains(fallback))
                    songFont.fallbackFontAssetTable.Add(fallback);
                songFont = GardenLettering.Ink(source,songFont);
            }
        }
        return songFont ? songFont : fallback;
    }

    public static Sprite RoundedSprite()
    {
        if (roundedSprite) return roundedSprite;
        const int size = 64;
        const float radius = 13f;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
        {
            name = "Garden rounded UI",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Abs(x - (size - 1) * .5f) - ((size - 1) * .5f - radius);
            float dy = Mathf.Abs(y - (size - 1) * .5f) - ((size - 1) * .5f - radius);
            float outsideX = Mathf.Max(dx, 0f), outsideY = Mathf.Max(dy, 0f);
            float signedDistance = Mathf.Sqrt(outsideX * outsideX + outsideY * outsideY)
                + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
            float alpha = Mathf.Clamp01(.5f - signedDistance);
            pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        roundedSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(18f, 18f, 18f, 18f));
        roundedSprite.name = "Garden rounded nine-slice";
        roundedSprite.hideFlags = HideFlags.DontSave;
        return roundedSprite;
    }

    private static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static TMP_Text AddLabel(Transform parent, string name, string value, TMP_FontAsset font,
        int size, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 extent)
    {
        var label = Rect(parent, name, anchorMin, anchorMax, pivot, position, extent).gameObject
            .AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = value;
        label.fontSize = size;
        label.color = color;
        label.richText = false;
        label.enableWordWrapping = true;
        label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        return label;
    }

    private static void SkinImage(Image image, Color color, Color outlineColor, float outlineSize)
    {
        if (!image) return;
        image.sprite = RoundedSprite();
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = true;
        var outline = image.GetComponent<Outline>() ?? image.gameObject.AddComponent<Outline>();
        outline.effectColor = outlineColor;
        outline.effectDistance = new Vector2(outlineSize, -outlineSize);
        outline.useGraphicAlpha = true;
    }

    public static void Apply(Maomao robot)
    {
        if (!robot || !robot.dialoguePanel || !robot.playerInput || !robot.npcText || !robot.sendButton) return;
        var root = robot.dialoguePanel.transform;
        var button = root.Find("AI configuration");
        var fallback = robot.npcText.font ? robot.npcText.font : TMP_Settings.defaultFontAsset;
        var font = ResolveSongFont(fallback);

        // The exported dialogue text still owns the old sci-fi frame and a duplicate
        // nameplate. They are decoration only and would scroll over every reply.
        foreach (string decoration in new[] { "Image", "Text (Legacy)" })
        {
            var legacy = robot.npcText.transform.Find(decoration);
            if (legacy) legacy.gameObject.SetActive(false);
        }
        if (root.TryGetComponent<Image>(out var dimmer))
        {
            dimmer.sprite = null;
            dimmer.type = Image.Type.Simple;
            dimmer.color = new Color(.029f, .082f, .069f, .64f);
            dimmer.raycastTarget = true;
        }
        var canvas = root.GetComponentInParent<Canvas>(true);
        if (canvas && canvas.TryGetComponent<CanvasScaler>(out var scaler))
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600,900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }
        var panel = root.GetComponent<RectTransform>();
        if (panel) GardenPaper.Fill(panel);
        var cardRect = Rect(root, "Garden dialogue card", new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(.5f, .5f), new Vector2(0f, -96f), new Vector2(1120f, 468f));
        var cardImage = cardRect.gameObject.AddComponent<Image>();
        SkinImage(cardImage, Paper, new Color(.19f, .27f, .22f, .95f), 2.2f);
        var shadow = cardRect.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(.04f, .08f, .06f, .32f);
        shadow.effectDistance = new Vector2(0f, -8f);
        cardRect.SetAsLastSibling();
        GardenPaper.Box(cardRect, "Red binding", -514, 185, 5, 32, GardenPaper.Seal);

        var rule = Rect(cardRect, "Garden gold rule", new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(.5f, 1f), new Vector2(0f, -76f), new Vector2(-72f, 2f));
        var ruleImage = rule.gameObject.AddComponent<Image>();
        ruleImage.color = new Color(Gold.r, Gold.g, Gold.b, .72f);
        ruleImage.raycastTarget = false;

        AddLabel(cardRect, "Garden dialogue title", "园林问答", font, 31, Ink,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -23f), new Vector2(360f, 45f));
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
        AddLabel(cardRect, "Garden dialogue controls", "左上角退出", font, 17,
#else
        AddLabel(cardRect, "Garden dialogue controls", "Esc 离开", font, 17,
#endif
            new Color(.21f, .29f, .22f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(42f, 7f), new Vector2(450f, 24f));

        var textRect = robot.npcText.rectTransform;
        var scroll = GardenPaper.Scroll(cardRect, "Replies", 0, 14, 1030, 238, out var viewport);
        textRect.SetParent(viewport, false);
        textRect.anchorMin = new Vector2(0, 1);
        textRect.anchorMax = Vector2.one;
        textRect.pivot = new Vector2(.5f, 1);
        textRect.anchoredPosition = textRect.sizeDelta = Vector2.zero;
        textRect.localScale = Vector3.one;
        scroll.content = textRect;
        var fitter = textRect.GetComponent<ContentSizeFitter>();
        if (!fitter) fitter = textRect.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        robot.npcText.overflowMode = TextOverflowModes.Overflow;
        robot.npcText.font = font;
        robot.npcText.enableAutoSizing = false;
        robot.npcText.fontSize = 25f;
        robot.npcText.lineSpacing = 12;
        robot.npcText.raycastTarget = false;
        robot.npcText.color = Ink;
        robot.npcText.alignment = TextAlignmentOptions.TopLeft;
        robot.npcText.enableWordWrapping = true;
        robot.npcText.richText = false;
        robot.npcText.margin = new Vector4(4f, 6f, 4f, 4f);
        var track = GardenPaper.Box(cardRect,"Reply scroll",525,14,7,238,new Color(.81f,.78f,.69f),true);
        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        var grip = GardenPaper.Box(track.transform,"Handle",0,0,7,0,Gold,true);
        GardenPaper.Fill(grip.rectTransform);
        scrollbar.handleRect = grip.rectTransform;
        scrollbar.targetGraphic = grip;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        var inputRect = robot.playerInput.GetComponent<RectTransform>();
        inputRect.SetParent(cardRect, false);
        inputRect.anchorMin = inputRect.anchorMax = new Vector2(0f, 0f);
        inputRect.pivot = new Vector2(0f, 0f);
        inputRect.anchoredPosition = new Vector2(42f, 39f);
        inputRect.sizeDelta = new Vector2(842f, 58f);
        var inputImage = robot.playerInput.GetComponent<Image>();
        SkinImage(inputImage, new Color(1f, .99f, .95f, 1f), new Color(.68f, .59f, .42f, .8f), 1.2f);
        robot.playerInput.targetGraphic = inputImage;
        robot.playerInput.lineType = TMP_InputField.LineType.SingleLine;
        robot.playerInput.richText = false;
        robot.playerInput.characterLimit = 300;
        if (robot.playerInput.textComponent)
        {
            robot.playerInput.textComponent.font = font;
            robot.playerInput.textComponent.fontSize = 20f;
            robot.playerInput.textComponent.color = Ink;
        }
        if (robot.playerInput.placeholder is TMP_Text placeholder)
        {
            placeholder.font = font;
            placeholder.fontSize = 19f;
            placeholder.fontStyle = FontStyles.Normal;
            placeholder.color = new Color(.27f, .33f, .27f);
            placeholder.text = "写下问题";
        }

        var buttonRect = robot.sendButton.GetComponent<RectTransform>();
        buttonRect.SetParent(cardRect, false);
        buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(1f, 0f);
        buttonRect.pivot = new Vector2(1f, 0f);
        buttonRect.anchoredPosition = new Vector2(-42f, 39f);
        buttonRect.sizeDelta = new Vector2(150f, 58f);
        var sendImage = robot.sendButton.GetComponent<Image>();
        SkinImage(sendImage, Green, new Color(.58f, .47f, .29f, .9f), 1.3f);
        robot.sendButton.targetGraphic = sendImage;
        var sendLabel = robot.sendButton.GetComponentInChildren<TMP_Text>(true);
        if (sendLabel)
        {
            sendLabel.font = font;
            sendLabel.fontSize = 20f;
            sendLabel.color = new Color(1f, .98f, .91f);
            GardenLettering.Heading(sendLabel);
            sendLabel.text = "发 送";
            sendLabel.alignment = TextAlignmentOptions.Center;
        }
        var legacyLabel = robot.sendButton.GetComponentInChildren<Text>(true);
        if (legacyLabel) legacyLabel.text = "发 送";

        if (button)
        {
            button.SetParent(cardRect, false);
            var launcher = button.GetComponent<RectTransform>();
            launcher.anchorMin = launcher.anchorMax = new Vector2(1f, 1f);
            launcher.pivot = new Vector2(1f, 1f);
            launcher.anchoredPosition = new Vector2(-40f, -22f);
            var launcherImage = button.GetComponent<Image>();
            SkinImage(launcherImage, new Color(.89f, .87f, .77f, 1f), new Color(.68f, .59f, .42f, .8f), 1f);
            var launcherText = button.GetComponentInChildren<TMP_Text>(true);
#if UNITY_ANDROID || UNITY_IOS || GARDEN_TOUCH_TEST
            if (launcherText) { launcherText.font = font; launcherText.color = Ink; launcherText.fontSize = 18f; launcherText.text = "设置"; }
#else
            if (launcherText) { launcherText.font = font; launcherText.color = Ink; launcherText.fontSize = 18f; launcherText.text = "F8 设置"; }
#endif
        }

        GardenUiMotion.RegisterPanel(cardRect.gameObject);
        if (robot.sendButton) GardenUiMotion.Attach(robot.sendButton.gameObject);
        if (robot.playerInput) GardenUiMotion.Attach(robot.playerInput.gameObject);
    }
}
