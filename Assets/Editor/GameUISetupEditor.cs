#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Tạo UI Canvas đơn giản bằng các thành phần built-in của Unity (Canvas, CanvasScaler, GraphicRaycaster, Image, Button, Text, Outline, EventSystem):
/// - PlayPanel: Nút PLAY đơn giản ở đầu game (bấm PLAY -> ẩn panel, chờ nhấn SPACE để bắt đầu chạy).
/// - ReplayPanel: Nút REPLAY hiện ra khi Player chết (bấm REPLAY -> tải lại màn chơi với hiệu ứng Light).
/// - PressSpaceHint: Dòng chữ nhắc "PRESS SPACE TO RUN" khi ở trạng thái chờ chạy.
/// - HealthBarHUD: Thanh máu dùng sprite BoỏrderHeal + 4 ô Heal lồng chuẩn xác bên trong, chỉ hiện khi Player bấm Space bắt đầu chạy.
/// </summary>
public static class GameUISetupEditor
{
    private const string CanvasName = "GameUICanvas";
    private const string BorderHealSpritePath = "Assets/Sprites/Background/BoỏrderHeal.png";
    private const string HealSlotSpritePath = "Assets/Sprites/Background/Heal.png";
    private const string CoinSpritePath = "Assets/Sprites/Coin.png";
    private const string PixelFontPath = "Assets/Fonts/RushPixel.ttf";
    private const float UiPixelScale = 4f;

    [MenuItem("Tools/UI/Setup Simple Play & Replay Canvas")]
    public static void SetupSimplePlayReplayCanvas()
    {
        EnsureEventSystem();

        ConfigurePixelUiSprite(BorderHealSpritePath);
        ConfigurePixelUiSprite(HealSlotSpritePath);
        ConfigurePixelFont(PixelFontPath);
        AssetDatabase.Refresh();

        Sprite borderSprite = LoadFirstSprite(BorderHealSpritePath);
        Sprite healSprite = LoadFirstSprite(HealSlotSpritePath);
        Sprite coinSprite = LoadFirstSprite(CoinSpritePath);
        Font pixelFont = AssetDatabase.LoadAssetAtPath<Font>(PixelFontPath);

        GameObject existing = GameObject.Find(CanvasName);
        if (existing != null)
        {
            Undo.DestroyObjectImmediate(existing);
        }

        // Lấy tài nguyên UI mặc định có sẵn của Unity & ưu tiên toàn bộ dùng font pixel RushPixel
        Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        Font defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (defaultFont == null)
        {
            defaultFont = Font.CreateDynamicFontFromOSFont("Arial", 32);
        }
        Font uiFont = pixelFont != null ? pixelFont : defaultFont;

        // 1. Tạo Canvas gốc (Screen Space - Overlay, Scale With Screen Size 1920x1080)
        GameObject canvasObj = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(GameUIManager));
        Undo.RegisterCreatedObjectUndo(canvasObj, "Create GameUICanvas");

        Canvas canvas = canvasObj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // 2. Tạo HealthBarHUD (luôn active để lắng nghe sự kiện, con HealthBarFrame mặc định ẩn cho đến khi bấm Space chạy)
        PlayerHealthBarUI healthBarUI = CreateHealthBarHud(canvasObj.transform, borderSprite, healSprite);

        // 2b. Tạo GameStatsHUD (Điểm cộng dồn ở chính giữa trên cùng + Số xu & biểu tượng đồng xu ở góc phải trên cùng)
        GameHudStatsUI hudStatsUI = CreateStatsHud(canvasObj.transform, uiSprite, coinSprite, uiFont);

        // 3. Tạo PlayPanel + Tên game RUSH FOR TOMOROW (font pixel, màu lá BigTree) + PlayButton
        GameObject playPanel = CreateFullScreenPanel("PlayPanel", canvasObj.transform, new Color(0f, 0f, 0f, 0.25f));
        CreateGameTitle(playPanel.transform, uiFont);
        Button playButton = CreateStyledButton(
            "PlayButton",
            playPanel.transform,
            "PLAY",
            new Vector2(0f, 10f),
            new Vector2(320f, 96f),
            new Color(0.16f, 0.68f, 0.35f, 0.96f),
            uiSprite,
            uiFont);

        // 3b. Tạo GuidePanel (bảng hướng dẫn nút bấm hiện khi nhấn PLAY, bấm OK để vào game)
        GameObject guidePanel = CreateGuidePanel(canvasObj.transform, uiSprite, uiFont, out Button guideOkButton);
        guidePanel.SetActive(false);

        // 4. Tạo ReplayPanel + Game Over Text + Thống kê Score/Coins + ReplayButton
        GameObject replayPanel = CreateFullScreenPanel("ReplayPanel", canvasObj.transform, new Color(0f, 0f, 0f, 0.45f));
        Text gameOverText = CreateStyledText(
            "GameOverText",
            replayPanel.transform,
            "GAME OVER",
            52,
            FontStyle.Normal,
            new Vector2(0f, 175f),
            new Vector2(760f, 100f),
            new Color(1f, 0.92f, 0.78f, 1f),
            uiFont);
        gameOverText.horizontalOverflow = HorizontalWrapMode.Overflow;

        Text replayStatsText = CreateStyledText(
            "ReplayStatsText",
            replayPanel.transform,
            "SCORE: 0    |    COINS: 0",
            24,
            FontStyle.Normal,
            new Vector2(0f, 95f),
            new Vector2(960f, 64f),
            new Color(1f, 0.88f, 0.42f, 1f),
            uiFont);
        replayStatsText.horizontalOverflow = HorizontalWrapMode.Overflow;
        replayStatsText.raycastTarget = false;

        Button replayButton = CreateStyledButton(
            "ReplayButton",
            replayPanel.transform,
            "REPLAY",
            new Vector2(0f, -10f),
            new Vector2(360f, 96f),
            new Color(0.82f, 0.27f, 0.22f, 0.96f),
            uiSprite,
            uiFont);
        replayPanel.SetActive(false);

        // 5. Dòng nhắc nhấn Space khi sẵn sàng chạy
        Text hintText = CreateStyledText(
            "PressSpaceHint",
            canvasObj.transform,
            "PRESS SPACE TO RUN",
            28,
            FontStyle.Normal,
            new Vector2(0f, -260f),
            new Vector2(840f, 70f),
            new Color(1f, 1f, 1f, 0.92f),
            uiFont);
        hintText.horizontalOverflow = HorizontalWrapMode.Overflow;
        hintText.gameObject.SetActive(false);

        // 6. Gán reference vào GameUIManager
        GameUIManager uiManager = canvasObj.GetComponent<GameUIManager>();
        SerializedObject so = new SerializedObject(uiManager);
        so.FindProperty("playPanel").objectReferenceValue = playPanel;
        so.FindProperty("playButton").objectReferenceValue = playButton;
        so.FindProperty("guidePanel").objectReferenceValue = guidePanel;
        so.FindProperty("guideOkButton").objectReferenceValue = guideOkButton;
        so.FindProperty("replayPanel").objectReferenceValue = replayPanel;
        so.FindProperty("replayButton").objectReferenceValue = replayButton;
        so.FindProperty("replayStatsText").objectReferenceValue = replayStatsText;
        so.FindProperty("pressSpaceHint").objectReferenceValue = hintText.gameObject;
        so.FindProperty("healthBarUI").objectReferenceValue = healthBarUI;
        so.FindProperty("hudStatsUI").objectReferenceValue = hudStatsUI;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(canvasObj);
        if (canvasObj.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(canvasObj.scene);
            EditorSceneManager.SaveScene(canvasObj.scene);
        }

        Debug.Log("[GameUISetup] Đã tạo GameUICanvas + GuidePanel + HealthBarHUD + Score/Coin HUD và lưu Scene!");
    }

    private static GameObject CreateGuidePanel(Transform canvasTransform, Sprite uiSprite, Font font, out Button okButton)
    {
        GameObject panel = CreateFullScreenPanel("GuidePanel", canvasTransform, new Color(0f, 0f, 0f, 0.62f));

        // Thẻ hộp hướng dẫn ở giữa màn hình
        GameObject card = new GameObject("GuideCard", typeof(RectTransform), typeof(Image), typeof(Outline));
        card.transform.SetParent(panel.transform, false);

        RectTransform cardRt = card.GetComponent<RectTransform>();
        cardRt.anchorMin = new Vector2(0.5f, 0.5f);
        cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.anchoredPosition = Vector2.zero;
        cardRt.sizeDelta = new Vector2(1060f, 640f);

        Image cardImg = card.GetComponent<Image>();
        if (uiSprite != null)
        {
            cardImg.sprite = uiSprite;
            cardImg.type = Image.Type.Sliced;
        }
        cardImg.color = new Color(0.09f, 0.11f, 0.17f, 0.96f);

        Outline cardOutline = card.GetComponent<Outline>();
        cardOutline.effectColor = new Color(0.95f, 0.80f, 0.35f, 0.85f);
        cardOutline.effectDistance = new Vector2(4f, -4f);

        // Tiêu đề
        Text guideTitle = CreateStyledText(
            "GuideTitle",
            card.transform,
            "HOW TO PLAY",
            38,
            FontStyle.Normal,
            new Vector2(0f, 240f),
            new Vector2(920f, 80f),
            new Color(1f, 0.88f, 0.42f, 1f),
            font);
        guideTitle.horizontalOverflow = HorizontalWrapMode.Overflow;

        // Đường kẻ phân cách
        GameObject divider = new GameObject("Divider", typeof(RectTransform), typeof(Image));
        divider.transform.SetParent(card.transform, false);
        RectTransform divRt = divider.GetComponent<RectTransform>();
        divRt.anchorMin = new Vector2(0.5f, 0.5f);
        divRt.anchorMax = new Vector2(0.5f, 0.5f);
        divRt.anchoredPosition = new Vector2(0f, 185f);
        divRt.sizeDelta = new Vector2(920f, 4f);
        divider.GetComponent<Image>().color = new Color(1f, 0.88f, 0.42f, 0.4f);

        // 4 dòng hướng dẫn phím bấm khớp 100% với PlayerInputHandler
        (string key, string desc)[] controls =
        {
            ("SPACE", "Start Run / Jump / Double Jump"),
            ("SHIFT", "Slide under low obstacles"),
            ("J", "Slash attack enemies (Ground & Air)"),
            ("S / DOWN", "Drop through platform / Fast Fall")
        };

        float startY = 120f;
        float rowStepY = 82f;
        for (int i = 0; i < controls.Length; i++)
        {
            CreateControlRow(
                $"ControlRow_{i}",
                card.transform,
                controls[i].key,
                controls[i].desc,
                startY - (i * rowStepY),
                uiSprite,
                font);
        }

        // Nút OK để vào game
        okButton = CreateStyledButton(
            "OkButton",
            card.transform,
            "OK",
            new Vector2(0f, -235f),
            new Vector2(280f, 84f),
            new Color(0.16f, 0.68f, 0.35f, 0.96f),
            uiSprite,
            font);

        return panel;
    }

    private static void CreateControlRow(
        string name,
        Transform parent,
        string keyLabel,
        string description,
        float posY,
        Sprite uiSprite,
        Font font)
    {
        GameObject row = new GameObject(name, typeof(RectTransform));
        row.transform.SetParent(parent, false);

        RectTransform rowRt = row.GetComponent<RectTransform>();
        rowRt.anchorMin = new Vector2(0.5f, 0.5f);
        rowRt.anchorMax = new Vector2(0.5f, 0.5f);
        rowRt.anchoredPosition = new Vector2(0f, posY);
        rowRt.sizeDelta = new Vector2(940f, 68f);

        // Ô phím bấm (badge)
        GameObject badge = new GameObject("KeyBadge", typeof(RectTransform), typeof(Image), typeof(Outline));
        badge.transform.SetParent(row.transform, false);

        RectTransform badgeRt = badge.GetComponent<RectTransform>();
        badgeRt.anchorMin = new Vector2(0f, 0.5f);
        badgeRt.anchorMax = new Vector2(0f, 0.5f);
        badgeRt.pivot = new Vector2(0f, 0.5f);
        badgeRt.anchoredPosition = new Vector2(0f, 0f);
        badgeRt.sizeDelta = new Vector2(220f, 58f);

        Image badgeImg = badge.GetComponent<Image>();
        if (uiSprite != null)
        {
            badgeImg.sprite = uiSprite;
            badgeImg.type = Image.Type.Sliced;
        }
        badgeImg.color = new Color(0.20f, 0.25f, 0.36f, 1f);

        Outline badgeOutline = badge.GetComponent<Outline>();
        badgeOutline.effectColor = new Color(0.95f, 0.80f, 0.35f, 0.65f);
        badgeOutline.effectDistance = new Vector2(2f, -2f);

        Text keyTxt = CreateStyledText(
            "KeyText",
            badge.transform,
            keyLabel,
            20,
            FontStyle.Normal,
            Vector2.zero,
            badgeRt.sizeDelta,
            new Color(1f, 0.92f, 0.55f, 1f),
            font);
        RectTransform keyRt = keyTxt.GetComponent<RectTransform>();
        keyRt.anchorMin = Vector2.zero;
        keyRt.anchorMax = Vector2.one;
        keyRt.offsetMin = Vector2.zero;
        keyRt.offsetMax = Vector2.zero;
        keyTxt.raycastTarget = false;

        // Mô tả thao tác
        Text descTxt = CreateStyledText(
            "DescText",
            row.transform,
            description,
            18,
            FontStyle.Normal,
            new Vector2(248f, 0f),
            new Vector2(692f, 60f),
            new Color(0.94f, 0.96f, 1f, 1f),
            font);
        RectTransform descRt = descTxt.GetComponent<RectTransform>();
        descRt.anchorMin = new Vector2(0f, 0.5f);
        descRt.anchorMax = new Vector2(0f, 0.5f);
        descRt.pivot = new Vector2(0f, 0.5f);
        descRt.anchoredPosition = new Vector2(248f, 0f);
        descTxt.alignment = TextAnchor.MiddleLeft;
        descTxt.raycastTarget = false;
    }

    private static PlayerHealthBarUI CreateHealthBarHud(Transform canvasTransform, Sprite borderSprite, Sprite healSprite)
    {
        GameObject hudObj = new GameObject("HealthBarHUD", typeof(RectTransform), typeof(PlayerHealthBarUI));
        hudObj.transform.SetParent(canvasTransform, false);

        RectTransform hudRt = hudObj.GetComponent<RectTransform>();
        hudRt.anchorMin = Vector2.zero;
        hudRt.anchorMax = Vector2.one;
        hudRt.offsetMin = Vector2.zero;
        hudRt.offsetMax = Vector2.zero;

        // Khung BoỏrderHeal: rect gốc 96x42 px -> phóng 4x = 384x168 ở góc trên bên trái
        GameObject frameObj = new GameObject("HealthBarFrame", typeof(RectTransform), typeof(Image));
        frameObj.transform.SetParent(hudObj.transform, false);

        RectTransform frameRt = frameObj.GetComponent<RectTransform>();
        frameRt.anchorMin = new Vector2(0f, 1f);
        frameRt.anchorMax = new Vector2(0f, 1f);
        frameRt.pivot = new Vector2(0f, 1f);
        frameRt.anchoredPosition = new Vector2(36f, -24f);

        Vector2 framePixelSize = borderSprite != null ? borderSprite.rect.size : new Vector2(96f, 42f);
        frameRt.sizeDelta = framePixelSize * UiPixelScale;

        Image frameImg = frameObj.GetComponent<Image>();
        frameImg.sprite = borderSprite;
        frameImg.preserveAspect = true;
        frameImg.raycastTarget = false;

        // 4 ô Heal lồng vào 4 khoang tối bên trong khung BoỏrderHeal (tính động theo rect.center của 2 sprite trên canvas 128x128)
        Player player = Object.FindAnyObjectByType<Player>();
        int initialMaxHealth = (player != null && player.TryGetComponent(out PlayerHealth ph)) ? Mathf.Max(1, ph.MaxHealth) : 4;

        Vector2 borderCenter = borderSprite != null ? borderSprite.rect.center : new Vector2(62.5f, 63.5f);
        Vector2 healCenter = healSprite != null ? healSprite.rect.center : new Vector2(58.5f, 65.5f);
        Vector2 slot1OffsetPx = healCenter - borderCenter;

        Vector2 healPixelSize = healSprite != null ? healSprite.rect.size : new Vector2(25f, 23f);
        List<Image> slots = new List<Image>(initialMaxHealth);

        const float stepPx = 16f;
        float baseOffsetX = slot1OffsetPx.x - stepPx; // Khoang đầu tiên bên trái
        float baseOffsetY = slot1OffsetPx.y;

        for (int i = 0; i < initialMaxHealth; i++)
        {
            GameObject slotObj = new GameObject($"HealSlot_{i}", typeof(RectTransform), typeof(Image));
            slotObj.transform.SetParent(frameObj.transform, false);

            RectTransform slotRt = slotObj.GetComponent<RectTransform>();
            slotRt.anchorMin = new Vector2(0.5f, 0.5f);
            slotRt.anchorMax = new Vector2(0.5f, 0.5f);
            slotRt.pivot = new Vector2(0.5f, 0.5f);
            slotRt.anchoredPosition = new Vector2((baseOffsetX + i * stepPx) * UiPixelScale, baseOffsetY * UiPixelScale);
            slotRt.sizeDelta = healPixelSize * UiPixelScale;

            Image slotImg = slotObj.GetComponent<Image>();
            slotImg.sprite = healSprite;
            slotImg.preserveAspect = true;
            slotImg.raycastTarget = false;
            slots.Add(slotImg);
        }

        // Mặc định ẩn thanh máu cho đến khi bấm Space bắt đầu chạy
        frameObj.SetActive(false);

        PlayerHealthBarUI healthBarUI = hudObj.GetComponent<PlayerHealthBarUI>();
        SerializedObject healthSo = new SerializedObject(healthBarUI);
        healthSo.FindProperty("rootContainer").objectReferenceValue = frameObj;
        SerializedProperty listProp = healthSo.FindProperty("healSegments");
        listProp.arraySize = slots.Count;
        for (int i = 0; i < slots.Count; i++)
        {
            listProp.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];
        }
        healthSo.ApplyModifiedPropertiesWithoutUndo();

        return healthBarUI;
    }

    private static GameHudStatsUI CreateStatsHud(Transform canvasTransform, Sprite uiSprite, Sprite coinSprite, Font font)
    {
        GameObject hudObj = new GameObject("GameStatsHUD", typeof(RectTransform), typeof(GameHudStatsUI));
        hudObj.transform.SetParent(canvasTransform, false);

        RectTransform hudRt = hudObj.GetComponent<RectTransform>();
        hudRt.anchorMin = Vector2.zero;
        hudRt.anchorMax = Vector2.one;
        hudRt.offsetMin = Vector2.zero;
        hudRt.offsetMax = Vector2.zero;

        GameObject containerObj = new GameObject("StatsContainer", typeof(RectTransform));
        containerObj.transform.SetParent(hudObj.transform, false);

        RectTransform containerRt = containerObj.GetComponent<RectTransform>();
        containerRt.anchorMin = Vector2.zero;
        containerRt.anchorMax = Vector2.one;
        containerRt.offsetMin = Vector2.zero;
        containerRt.offsetMax = Vector2.zero;

        // 1. Điểm số cộng dồn ở CHÍNH GIỮA TRÊN CÙNG màn hình
        GameObject scorePanel = new GameObject("ScorePanel", typeof(RectTransform), typeof(Image), typeof(Outline));
        scorePanel.transform.SetParent(containerObj.transform, false);

        RectTransform scorePanelRt = scorePanel.GetComponent<RectTransform>();
        scorePanelRt.anchorMin = new Vector2(0.5f, 1f);
        scorePanelRt.anchorMax = new Vector2(0.5f, 1f);
        scorePanelRt.pivot = new Vector2(0.5f, 1f);
        scorePanelRt.anchoredPosition = new Vector2(0f, -24f);
        scorePanelRt.sizeDelta = new Vector2(340f, 96f);

        Image scoreBg = scorePanel.GetComponent<Image>();
        if (uiSprite != null)
        {
            scoreBg.sprite = uiSprite;
            scoreBg.type = Image.Type.Sliced;
        }
        scoreBg.color = new Color(0.08f, 0.10f, 0.16f, 0.72f);
        scoreBg.raycastTarget = false;

        Outline scoreOutline = scorePanel.GetComponent<Outline>();
        scoreOutline.effectColor = new Color(0.95f, 0.80f, 0.35f, 0.72f);
        scoreOutline.effectDistance = new Vector2(2f, -2f);

        Text scoreLabel = CreateStyledText(
            "ScoreLabel",
            scorePanel.transform,
            "SCORE",
            18,
            FontStyle.Normal,
            new Vector2(0f, 26f),
            new Vector2(300f, 28f),
            new Color(1f, 0.88f, 0.42f, 0.95f),
            font);
        scoreLabel.raycastTarget = false;

        Text scoreValueText = CreateStyledText(
            "ScoreValueText",
            scorePanel.transform,
            "0",
            32,
            FontStyle.Normal,
            new Vector2(0f, -14f),
            new Vector2(316f, 52f),
            Color.white,
            font);
        scoreValueText.horizontalOverflow = HorizontalWrapMode.Overflow;
        scoreValueText.raycastTarget = false;

        // 2. Số xu tích lũy + biểu tượng đồng xu ở GÓC TRÊN BÊN PHẢI
        GameObject coinPanel = new GameObject("CoinPanel", typeof(RectTransform), typeof(Image), typeof(Outline));
        coinPanel.transform.SetParent(containerObj.transform, false);

        RectTransform coinPanelRt = coinPanel.GetComponent<RectTransform>();
        coinPanelRt.anchorMin = new Vector2(1f, 1f);
        coinPanelRt.anchorMax = new Vector2(1f, 1f);
        coinPanelRt.pivot = new Vector2(1f, 1f);
        coinPanelRt.anchoredPosition = new Vector2(-36f, -24f);
        coinPanelRt.sizeDelta = new Vector2(280f, 84f);

        Image coinBg = coinPanel.GetComponent<Image>();
        if (uiSprite != null)
        {
            coinBg.sprite = uiSprite;
            coinBg.type = Image.Type.Sliced;
        }
        coinBg.color = new Color(0.08f, 0.10f, 0.16f, 0.72f);
        coinBg.raycastTarget = false;

        Outline coinOutline = coinPanel.GetComponent<Outline>();
        coinOutline.effectColor = new Color(0.95f, 0.80f, 0.35f, 0.72f);
        coinOutline.effectDistance = new Vector2(2f, -2f);

        // Biểu tượng đồng xu bên trái ô CoinPanel
        GameObject coinIconObj = new GameObject("CoinIcon", typeof(RectTransform), typeof(Image));
        coinIconObj.transform.SetParent(coinPanel.transform, false);

        RectTransform coinIconRt = coinIconObj.GetComponent<RectTransform>();
        coinIconRt.anchorMin = new Vector2(0f, 0.5f);
        coinIconRt.anchorMax = new Vector2(0f, 0.5f);
        coinIconRt.pivot = new Vector2(0.5f, 0.5f);
        coinIconRt.anchoredPosition = new Vector2(44f, 0f);
        coinIconRt.sizeDelta = new Vector2(54f, 54f);

        Image coinIconImg = coinIconObj.GetComponent<Image>();
        coinIconImg.sprite = coinSprite;
        coinIconImg.preserveAspect = true;
        coinIconImg.raycastTarget = false;

        // Con số xu tích lũy nằm cạnh biểu tượng đồng xu
        Text coinValueText = CreateStyledText(
            "CoinValueText",
            coinPanel.transform,
            "0",
            28,
            FontStyle.Normal,
            Vector2.zero,
            Vector2.zero,
            new Color(1f, 0.90f, 0.40f, 1f),
            font);
        RectTransform coinTextRt = coinValueText.GetComponent<RectTransform>();
        coinTextRt.anchorMin = new Vector2(0f, 0f);
        coinTextRt.anchorMax = new Vector2(1f, 1f);
        coinTextRt.offsetMin = new Vector2(82f, 0f);
        coinTextRt.offsetMax = new Vector2(-20f, 0f);
        coinValueText.alignment = TextAnchor.MiddleRight;
        coinValueText.horizontalOverflow = HorizontalWrapMode.Overflow;
        coinValueText.raycastTarget = false;

        // Mặc định ẩn cho đến khi bấm Space bắt đầu chạy
        containerObj.SetActive(false);

        GameHudStatsUI statsUI = hudObj.GetComponent<GameHudStatsUI>();
        SerializedObject statsSo = new SerializedObject(statsUI);
        statsSo.FindProperty("rootContainer").objectReferenceValue = containerObj;
        statsSo.FindProperty("scoreValueText").objectReferenceValue = scoreValueText;
        statsSo.FindProperty("coinValueText").objectReferenceValue = coinValueText;
        statsSo.ApplyModifiedPropertiesWithoutUndo();

        return statsUI;
    }

    private static void CreateGameTitle(Transform playPanelTransform, Font pixelFont)
    {
        GameObject titleObj = new GameObject("GameTitleText", typeof(RectTransform), typeof(Text), typeof(Outline), typeof(Shadow));
        titleObj.transform.SetParent(playPanelTransform, false);

        RectTransform rt = titleObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, 220f);
        rt.sizeDelta = new Vector2(1760f, 160f);

        // Màu lấy trực tiếp từ tán lá BigTree.png (#BF004F), viền lá đậm (#4A0022), đổ bóng thân cây (#210063)
        Text txt = titleObj.GetComponent<Text>();
        txt.text = "RUSH FOR TOMOROW";
        txt.font = pixelFont;
        txt.fontSize = 84;
        txt.fontStyle = FontStyle.Normal;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.color = new Color32(191, 0, 79, 255);
        txt.raycastTarget = false;

        Outline outline = titleObj.GetComponent<Outline>();
        outline.effectColor = new Color32(74, 0, 34, 255);
        outline.effectDistance = new Vector2(4f, -4f);

        Shadow shadow = titleObj.GetComponent<Shadow>();
        shadow.effectColor = new Color32(33, 0, 99, 235);
        shadow.effectDistance = new Vector2(8f, -9f);
    }

    private static void ConfigurePixelFont(string assetPath)
    {
        TrueTypeFontImporter importer = AssetImporter.GetAtPath(assetPath) as TrueTypeFontImporter;
        if (importer == null) return;

        bool changed = false;
        if (importer.fontRenderingMode != FontRenderingMode.HintedRaster)
        {
            importer.fontRenderingMode = FontRenderingMode.HintedRaster;
            changed = true;
        }
        if (importer.fontTextureCase != FontTextureCase.Dynamic)
        {
            importer.fontTextureCase = FontTextureCase.Dynamic;
            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
        }
    }

    private static void ConfigurePixelUiSprite(string assetPath)
    {
        TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null) return;

        bool changed = false;
        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            changed = true;
        }
        if (importer.filterMode != FilterMode.Point)
        {
            importer.filterMode = FilterMode.Point;
            changed = true;
        }
        if (importer.mipmapEnabled)
        {
            importer.mipmapEnabled = false;
            changed = true;
        }
        if (importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            changed = true;
        }

        if (changed)
        {
            importer.SaveAndReimport();
        }
    }

    private static Sprite LoadFirstSprite(string assetPath)
    {
        Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        if (direct != null) return direct;

        return AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Sprite>().FirstOrDefault();
    }

    private static void EnsureEventSystem()
    {
        EventSystem es = Object.FindAnyObjectByType<EventSystem>();
        if (es == null)
        {
            GameObject esObj = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Undo.RegisterCreatedObjectUndo(esObj, "Create EventSystem");
            return;
        }

        if (es.GetComponent<InputSystemUIInputModule>() == null)
        {
            es.gameObject.AddComponent<InputSystemUIInputModule>();
        }
    }

    private static GameObject CreateFullScreenPanel(string name, Transform parent, Color bgColor)
    {
        GameObject panel = new GameObject(name, typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(parent, false);

        RectTransform rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image img = panel.GetComponent<Image>();
        img.color = bgColor;
        img.raycastTarget = true;

        return panel;
    }

    private static Button CreateStyledButton(
        string name,
        Transform parent,
        string label,
        Vector2 anchoredPos,
        Vector2 size,
        Color buttonColor,
        Sprite uiSprite,
        Font font)
    {
        GameObject btnObj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
        btnObj.transform.SetParent(parent, false);

        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Image img = btnObj.GetComponent<Image>();
        if (uiSprite != null)
        {
            img.sprite = uiSprite;
            img.type = Image.Type.Sliced;
        }
        img.color = buttonColor;

        Outline outline = btnObj.GetComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.65f);
        outline.effectDistance = new Vector2(3f, -3f);

        Button btn = btnObj.GetComponent<Button>();
        Navigation nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;

        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
        colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
        btn.colors = colors;

        Text labelText = CreateStyledText(
            "Text",
            btnObj.transform,
            label,
            32,
            FontStyle.Normal,
            Vector2.zero,
            size,
            Color.white,
            font);

        RectTransform textRt = labelText.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = Vector2.zero;
        labelText.raycastTarget = false;

        return btn;
    }

    private static Text CreateStyledText(
        string name,
        Transform parent,
        string content,
        int fontSize,
        FontStyle fontStyle,
        Vector2 anchoredPos,
        Vector2 size,
        Color textColor,
        Font font)
    {
        GameObject textObj = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow));
        textObj.transform.SetParent(parent, false);

        RectTransform rt = textObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;

        Text txt = textObj.GetComponent<Text>();
        txt.text = content;
        txt.font = font;
        txt.fontSize = fontSize;
        txt.fontStyle = fontStyle;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = textColor;

        Shadow shadow = textObj.GetComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(2f, -2f);

        return txt;
    }
}
#endif
