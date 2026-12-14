using System.Collections.Generic;
using Piso13.Realidad;
using Piso13.Realidad.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Piso13.Editor
{
    public static class P13HorrorUIGenerator
    {
        const string CanvasName = "P13_HorrorUI_Canvas";
        const string PrefabDir = "Assets/Piso13/Prefabs/UI";

        static readonly Color ColBgPrimary = new Color(0.063f, 0.086f, 0.082f, 0.90f);      // #101615
        static readonly Color ColBgSecondary = new Color(0.071f, 0.106f, 0.102f, 0.88f);    // #121B1A
        static readonly Color ColPlateTint = new Color(0.88f, 0.92f, 0.90f, 0.93f);
        static readonly Color ColBorder = new Color(0.471f, 0.851f, 0.710f, 0.24f);
        static readonly Color ColDivider = new Color(0.722f, 0.769f, 0.749f, 0.30f);
        static readonly Color ColTextPrimary = new Color(0.929f, 0.914f, 0.875f, 1f);       // #EDE9DF
        static readonly Color ColTextSecondary = new Color(0.722f, 0.769f, 0.749f, 1f);     // #B8C4BF
        static readonly Color ColMint = new Color(0.471f, 0.851f, 0.710f, 1f);              // #78D9B5
        static readonly Color ColWarning = new Color(0.890f, 0.647f, 0.294f, 1f);           // #E3A54B

        [MenuItem("Tools/PISO 13/Generate Horror UI")]
        public static void GenerateHorrorUI()
        {
            var titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Piso13/UI/Fonts/P13_Title_SDF.asset");
            var bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Piso13/UI/Fonts/P13_Body_SDF.asset");
            var monoFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Piso13/UI/Fonts/P13_Mono_SDF.asset");

            var plateSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Piso13/UI/Sprites/Plate_SecurityConsole.png");
            var roundedSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Piso13/UI/Sprites/UI_RoundedPanel.png");
            var keycapSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Piso13/UI/Sprites/UI_Keycap.png");
            var reticleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Piso13/UI/Sprites/UI_Reticle.png");
            var iconClock = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Piso13/UI/Sprites/UI_Icon_Clock.png");
            var iconRadio = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Piso13/UI/Sprites/UI_Icon_Radio.png");
            var iconWarning = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Piso13/UI/Sprites/UI_Icon_Warning.png");
            var iconCheck = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Piso13/UI/Sprites/UI_Icon_Check.png");
            var iconInfo = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Piso13/UI/Sprites/UI_Icon_Info.png");

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Generate PISO 13 Horror UI");
            int undoGroup = Undo.GetCurrentGroup();

            // Evitar duplicar el Canvas al ejecutarse nuevamente
            var existing = GameObject.Find(CanvasName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            // Asegurar EventSystem compatible con New Input System
            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var esGo = new GameObject("EventSystem");
                Undo.RegisterCreatedObjectUndo(esGo, "Create EventSystem");
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<InputSystemUIInputModule>();
            }

            // 1. Canvas raíz responsive (1920x1080, Match 0.5)
            var canvasGo = new GameObject(CanvasName);
            Undo.RegisterCreatedObjectUndo(canvasGo, "Create Horror UI Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            var hudController = canvasGo.AddComponent<HUDController>();

            // Contenedor principal del HUD (se oculta durante modal/CCTV)
            var hudRoot = CreateUIObject("HUD_Root", canvasGo.transform);
            StretchFull(hudRoot);
            var hudRootGroup = hudRoot.AddComponent<CanvasGroup>();

            // 2. Retícula central
            var reticleGo = CreateUIObject("Center_Reticle", hudRoot.transform);
            var reticleRect = reticleGo.GetComponent<RectTransform>();
            reticleRect.anchorMin = reticleRect.anchorMax = new Vector2(0.5f, 0.5f);
            reticleRect.sizeDelta = new Vector2(8f, 8f);
            var reticleImg = reticleGo.AddComponent<Image>();
            reticleImg.sprite = reticleSprite;
            reticleImg.color = new Color(ColTextPrimary.r, ColTextPrimary.g, ColTextPrimary.b, 0.80f);
            reticleImg.raycastTarget = false;

            // 3. Superior Izquierda: Hora, Piso y Anomalías (con placa de consola vintage)
            var topLeft = CreatePanel("TopLeft_StatusPanel", hudRoot.transform, plateSprite != null ? plateSprite : roundedSprite, plateSprite != null ? ColPlateTint : ColBgPrimary);
            var tlRect = topLeft.GetComponent<RectTransform>();
            tlRect.anchorMin = tlRect.anchorMax = new Vector2(0f, 1f);
            tlRect.pivot = new Vector2(0f, 1f);
            tlRect.anchoredPosition = new Vector2(44f, -40f);
            tlRect.sizeDelta = new Vector2(390f, 114f);

            var tlLayout = topLeft.AddComponent<VerticalLayoutGroup>();
            tlLayout.padding = new RectOffset(30, 30, 16, 16);
            tlLayout.spacing = 10f;
            tlLayout.childAlignment = TextAnchor.MiddleLeft;
            tlLayout.childControlWidth = true;
            tlLayout.childControlHeight = false;
            tlLayout.childForceExpandWidth = true;

            // Fila 1: [Icono reloj] 00:00 | PISO 12
            var rowTop = CreateUIObject("Row_TimeFloor", topLeft.transform);
            rowTop.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 36f);
            var rowTopH = rowTop.AddComponent<HorizontalLayoutGroup>();
            rowTopH.spacing = 12f;
            rowTopH.childAlignment = TextAnchor.MiddleLeft;
            rowTopH.childControlWidth = false;
            rowTopH.childControlHeight = false;

            var clockIconImg = CreateIcon("Icon_Clock", rowTop.transform, iconClock, 24f, ColMint);
            var clockTxt = CreateTMP("Text_Clock", rowTop.transform, "00:00", monoFont, 32f, ColTextPrimary, FontStyles.Bold);
            clockTxt.GetComponent<RectTransform>().sizeDelta = new Vector2(106f, 36f);

            CreateDivider("Divider", rowTop.transform, 2f, 24f, ColDivider);

            var floorTxt = CreateTMP("Text_Floor", rowTop.transform, "PISO 13", titleFont, 28f, ColTextSecondary, FontStyles.Bold);
            floorTxt.GetComponent<RectTransform>().sizeDelta = new Vector2(140f, 36f);

            // Fila 2: Anomalías 0/4 + cuadros de progreso
            var rowAnom = CreateUIObject("Row_Anomalies", topLeft.transform);
            rowAnom.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 30f);
            var rowAnomH = rowAnom.AddComponent<HorizontalLayoutGroup>();
            rowAnomH.spacing = 14f;
            rowAnomH.childAlignment = TextAnchor.MiddleLeft;
            rowAnomH.childControlWidth = false;
            rowAnomH.childControlHeight = false;

            var anomTxt = CreateTMP("Text_Anomalies", rowAnom.transform, "Anomalías 0/4", bodyFont, 22f, ColTextSecondary, FontStyles.Normal);
            anomTxt.GetComponent<RectTransform>().sizeDelta = new Vector2(168f, 28f);

            var pipsRow = CreateUIObject("AnomalyPips", rowAnom.transform);
            pipsRow.GetComponent<RectTransform>().sizeDelta = new Vector2(140f, 20f);
            var pipsH = pipsRow.AddComponent<HorizontalLayoutGroup>();
            pipsH.spacing = 7f;
            pipsH.childAlignment = TextAnchor.MiddleLeft;
            pipsH.childControlWidth = false;
            pipsH.childControlHeight = false;

            var anomalyPips = new List<Image>();
            for (int i = 0; i < 6; i++)
            {
                var pipGo = CreateUIObject("Pip_" + i, pipsRow.transform);
                pipGo.GetComponent<RectTransform>().sizeDelta = new Vector2(16f, 16f);
                var pipImg = pipGo.AddComponent<Image>();
                pipImg.sprite = roundedSprite;
                pipImg.type = Image.Type.Sliced;
                pipImg.color = new Color(0.16f, 0.22f, 0.21f, 0.85f);
                pipImg.raycastTarget = false;
                pipGo.SetActive(i < 4);
                anomalyPips.Add(pipImg);
            }

            // 4. Superior Derecha: REALIDAD 96% + barra segmentada
            var topRight = CreatePanel("TopRight_RealityPanel", hudRoot.transform, plateSprite != null ? plateSprite : roundedSprite, plateSprite != null ? ColPlateTint : ColBgPrimary);
            var trRect = topRight.GetComponent<RectTransform>();
            trRect.anchorMin = trRect.anchorMax = new Vector2(1f, 1f);
            trRect.pivot = new Vector2(1f, 1f);
            trRect.anchoredPosition = new Vector2(-44f, -40f);
            trRect.sizeDelta = new Vector2(320f, 98f);
            var realityCg = topRight.AddComponent<CanvasGroup>();
            var realityUI = topRight.AddComponent<RealityBarUI>();

            var trLayout = topRight.AddComponent<VerticalLayoutGroup>();
            trLayout.padding = new RectOffset(28, 28, 16, 16);
            trLayout.spacing = 12f;
            trLayout.childControlWidth = true;
            trLayout.childControlHeight = false;
            trLayout.childForceExpandWidth = true;

            var realityHeader = CreateUIObject("Header", topRight.transform);
            realityHeader.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 30f);
            var rhH = realityHeader.AddComponent<HorizontalLayoutGroup>();
            rhH.childAlignment = TextAnchor.MiddleCenter;
            rhH.childControlWidth = true;
            rhH.childControlHeight = true;
            rhH.childForceExpandWidth = true;

            var realityLabel = CreateTMP("Label_Reality", realityHeader.transform, "REALIDAD", titleFont, 22f, ColTextSecondary, FontStyles.Bold);
            realityLabel.alignment = TextAlignmentOptions.MidlineLeft;
            var realityPct = CreateTMP("Text_Percent", realityHeader.transform, "100%", monoFont, 26f, ColMint, FontStyles.Bold);
            realityPct.alignment = TextAlignmentOptions.MidlineRight;

            var segRow = CreateUIObject("Segments", topRight.transform);
            segRow.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 14f);
            var segH = segRow.AddComponent<HorizontalLayoutGroup>();
            segH.spacing = 5f;
            segH.childControlWidth = true;
            segH.childControlHeight = true;
            segH.childForceExpandWidth = true;
            segH.childForceExpandHeight = true;

            var segments = new List<Image>();
            for (int i = 0; i < 10; i++)
            {
                var segGo = CreateUIObject("Seg_" + i, segRow.transform);
                var segImg = segGo.AddComponent<Image>();
                segImg.sprite = roundedSprite;
                segImg.type = Image.Type.Sliced;
                segImg.color = ColMint;
                segImg.raycastTarget = false;
                segments.Add(segImg);
            }

            // 5. Superior Central: Notificaciones con cola
            var notifPanel = CreatePanel("TopCenter_NotificationPanel", hudRoot.transform, plateSprite != null ? plateSprite : roundedSprite, plateSprite != null ? ColPlateTint : ColBgPrimary);
            var npRect = notifPanel.GetComponent<RectTransform>();
            npRect.anchorMin = npRect.anchorMax = new Vector2(0.5f, 1f);
            npRect.pivot = new Vector2(0.5f, 1f);
            npRect.anchoredPosition = new Vector2(0f, -44f);
            npRect.sizeDelta = new Vector2(580f, 92f);
            var notifCg = notifPanel.AddComponent<CanvasGroup>();
            notifCg.alpha = 0f;
            var notifUI = notifPanel.AddComponent<NotificationUI>();

            var npH = notifPanel.AddComponent<HorizontalLayoutGroup>();
            npH.padding = new RectOffset(34, 30, 14, 14);
            npH.spacing = 14f;
            npH.childAlignment = TextAnchor.MiddleLeft;
            npH.childControlWidth = false;
            npH.childControlHeight = false;

            var notifIcon = CreateIcon("Icon_Notif", notifPanel.transform, iconInfo, 28f, ColMint);
            var notifAccent = CreateDivider("AccentBar", notifPanel.transform, 3f, 44f, ColMint);

            var notifTextCol = CreateUIObject("Texts", notifPanel.transform);
            notifTextCol.GetComponent<RectTransform>().sizeDelta = new Vector2(445f, 60f);
            var ntV = notifTextCol.AddComponent<VerticalLayoutGroup>();
            ntV.spacing = 2f;
            ntV.childControlWidth = true;
            ntV.childControlHeight = false;
            ntV.childForceExpandWidth = true;

            var notifTitle = CreateTMP("Text_Title", notifTextCol.transform, "AVISO DE SEGURIDAD", titleFont, 18f, ColMint, FontStyles.Bold);
            notifTitle.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 22f);
            var notifDesc = CreateTMP("Text_Description", notifTextCol.transform, "Registro actualizado.", bodyFont, 24f, ColTextPrimary, FontStyles.Normal);
            notifDesc.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 34f);

            // 6. Inferior Central: Interacción contextual compacta (auto-width, KeyBadge misma altura 56px)
            var interPanel = CreatePanel("BottomCenter_InteractionPanel", hudRoot.transform, plateSprite != null ? plateSprite : roundedSprite, plateSprite != null ? ColPlateTint : ColBgPrimary);
            var ipRect = interPanel.GetComponent<RectTransform>();
            ipRect.anchorMin = ipRect.anchorMax = new Vector2(0.5f, 0f);
            ipRect.pivot = new Vector2(0.5f, 0f);
            ipRect.anchoredPosition = new Vector2(0f, 48f);
            ipRect.sizeDelta = new Vector2(260f, 56f);

            var interCg = interPanel.AddComponent<CanvasGroup>();
            interCg.alpha = 0f;
            var interUI = interPanel.AddComponent<InteractionUI>();

            var ipH = interPanel.AddComponent<HorizontalLayoutGroup>();
            ipH.padding = new RectOffset(14, 24, 0, 0);
            ipH.spacing = 12f;
            ipH.childAlignment = TextAnchor.MiddleCenter;
            ipH.childControlWidth = true;
            ipH.childControlHeight = true;
            ipH.childForceExpandWidth = false;
            ipH.childForceExpandHeight = true;

            var ipFitter = interPanel.AddComponent<ContentSizeFitter>();
            ipFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            ipFitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            var keyBadge = CreatePanel("KeyBadge", interPanel.transform, keycapSprite, ColMint);
            keyBadge.GetComponent<RectTransform>().sizeDelta = new Vector2(52f, 56f);
            var kbLE = keyBadge.AddComponent<LayoutElement>();
            kbLE.minWidth = 52f;
            kbLE.preferredWidth = 52f;
            kbLE.minHeight = 56f;
            kbLE.preferredHeight = 56f;
            var kbH = keyBadge.AddComponent<HorizontalLayoutGroup>();
            kbH.padding = new RectOffset(8, 8, 4, 4);
            kbH.childAlignment = TextAnchor.MiddleCenter;
            kbH.childControlWidth = true;
            kbH.childControlHeight = true;
            var keyTxt = CreateTMP("Text_Key", keyBadge.transform, "E", monoFont, 22f, ColTextPrimary, FontStyles.Bold);
            keyTxt.alignment = TextAlignmentOptions.Center;

            var actionTxt = CreateTMP("Text_Action", interPanel.transform, "Interactuar", bodyFont, 24f, ColTextPrimary, FontStyles.Normal);
            actionTxt.alignment = TextAlignmentOptions.MidlineLeft;
            actionTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var actLE = actionTxt.gameObject.AddComponent<LayoutElement>();
            actLE.preferredHeight = 56f;

            // 6b. Inferior Izquierda: [TAB] Ver botones + Panel desplegable de controles (mismo fondo verde)
            var controlsRoot = CreateUIObject("BottomLeft_ControlsRoot", hudRoot.transform);
            var crRect = controlsRoot.GetComponent<RectTransform>();
            crRect.anchorMin = crRect.anchorMax = new Vector2(0f, 0f);
            crRect.pivot = new Vector2(0f, 0f);
            crRect.anchoredPosition = new Vector2(44f, 44f);
            crRect.sizeDelta = new Vector2(410f, 385f);
            var controlsUI = controlsRoot.AddComponent<ControlsLegendUI>();

            var hintPill = CreatePanel("BottomLeft_ControlsHint", controlsRoot.transform, plateSprite != null ? plateSprite : roundedSprite, plateSprite != null ? ColPlateTint : ColBgPrimary);
            var hpRect = hintPill.GetComponent<RectTransform>();
            hpRect.anchorMin = hpRect.anchorMax = new Vector2(0f, 0f);
            hpRect.pivot = new Vector2(0f, 0f);
            hpRect.anchoredPosition = Vector2.zero;
            hpRect.sizeDelta = new Vector2(228f, 52f);

            var hpH = hintPill.AddComponent<HorizontalLayoutGroup>();
            hpH.padding = new RectOffset(22, 20, 8, 8);
            hpH.spacing = 12f;
            hpH.childAlignment = TextAnchor.MiddleLeft;
            hpH.childControlWidth = false;
            hpH.childControlHeight = false;

            var hintKeyBadge = CreatePanel("HintKeyBadge", hintPill.transform, keycapSprite, ColMint);
            hintKeyBadge.GetComponent<RectTransform>().sizeDelta = new Vector2(40f, 34f);
            var hintKeyTxt = CreateTMP("Text_HintKey", hintKeyBadge.transform, "B", monoFont, 18f, ColTextPrimary, FontStyles.Bold);
            StretchFull(hintKeyTxt.gameObject);
            hintKeyTxt.alignment = TextAlignmentOptions.Center;

            var hintLabelTxt = CreateTMP("Text_HintLabel", hintPill.transform, "Ver botones", bodyFont, 20f, ColTextPrimary, FontStyles.Normal);
            hintLabelTxt.GetComponent<RectTransform>().sizeDelta = new Vector2(138f, 34f);

            var legendPanel = CreatePanel("BottomLeft_ControlsPanel", controlsRoot.transform, plateSprite != null ? plateSprite : roundedSprite, plateSprite != null ? ColPlateTint : ColBgPrimary);
            var lpRect = legendPanel.GetComponent<RectTransform>();
            lpRect.anchorMin = lpRect.anchorMax = new Vector2(0f, 0f);
            lpRect.pivot = new Vector2(0f, 0f);
            lpRect.anchoredPosition = new Vector2(0f, 62f);
            lpRect.sizeDelta = new Vector2(410f, 316f);
            var legendCg = legendPanel.AddComponent<CanvasGroup>();
            legendCg.alpha = 0f;

            var lpV = legendPanel.AddComponent<VerticalLayoutGroup>();
            lpV.padding = new RectOffset(30, 28, 22, 22);
            lpV.spacing = 8f;
            lpV.childControlWidth = true;
            lpV.childControlHeight = false;
            lpV.childForceExpandWidth = true;

            var legendTitle = CreateTMP("Text_ControlsTitle", legendPanel.transform, "CONTROLES", monoFont, 18f, ColMint, FontStyles.Bold);
            legendTitle.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 24f);
            var legendDiv = CreateDivider("Divider_Controls", legendPanel.transform, 340f, 2f, ColDivider);
            legendDiv.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 2f);
            var controlsListTxt = CreateTMP("Text_ControlsList", legendPanel.transform, "", bodyFont, 20f, ColTextPrimary, FontStyles.Normal);
            controlsListTxt.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 232f);
            controlsListTxt.lineSpacing = 8f;

            // 7. Inferior Central (bien separado encima de interacción): Radio / Mensajes Narrativos
            var radioPanel = CreatePanel("BottomCenter_RadioPanel", hudRoot.transform, plateSprite != null ? plateSprite : roundedSprite, plateSprite != null ? ColPlateTint : ColBgSecondary);
            var rpRect = radioPanel.GetComponent<RectTransform>();
            rpRect.anchorMin = rpRect.anchorMax = new Vector2(0.5f, 0f);
            rpRect.pivot = new Vector2(0.5f, 0f);
            rpRect.anchoredPosition = new Vector2(0f, 165f);
            rpRect.sizeDelta = new Vector2(780f, 122f);
            var radioCg = radioPanel.AddComponent<CanvasGroup>();
            radioCg.alpha = 0f;
            var radioAudio = radioPanel.AddComponent<AudioSource>();
            radioAudio.playOnAwake = false;
            radioAudio.spatialBlend = 0f;
            var radioUI = radioPanel.AddComponent<RadioMessageUI>();

            var rpH = radioPanel.AddComponent<HorizontalLayoutGroup>();
            rpH.padding = new RectOffset(34, 34, 16, 16);
            rpH.spacing = 16f;
            rpH.childAlignment = TextAnchor.MiddleLeft;
            rpH.childControlWidth = false;
            rpH.childControlHeight = false;

            var radioIcon = CreateIcon("Icon_Radio", radioPanel.transform, iconRadio, 30f, ColMint);
            CreateDivider("Divider", radioPanel.transform, 2f, 62f, ColDivider);

            var radioTextCol = CreateUIObject("Texts", radioPanel.transform);
            radioTextCol.GetComponent<RectTransform>().sizeDelta = new Vector2(648f, 88f);
            var rtV = radioTextCol.AddComponent<VerticalLayoutGroup>();
            rtV.spacing = 8f;
            rtV.childAlignment = TextAnchor.UpperLeft;
            rtV.childControlWidth = true;
            rtV.childControlHeight = false;
            rtV.childForceExpandWidth = true;

            var radioSender = CreateTMP("Text_Sender", radioTextCol.transform, "CENTRAL", monoFont, 18f, ColMint, FontStyles.Bold);
            radioSender.alignment = TextAlignmentOptions.TopLeft;
            radioSender.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 22f);
            var radioMsg = CreateTMP("Text_Message", radioTextCol.transform, "", bodyFont, 18f, ColTextPrimary, FontStyles.Normal);
            radioMsg.alignment = TextAlignmentOptions.TopLeft;
            radioMsg.enableAutoSizing = true;
            radioMsg.fontSizeMin = 14f;
            radioMsg.fontSizeMax = 18f;
            radioMsg.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 56f);
            radioMsg.maxVisibleLines = 3;

            // 7b. Botón Skip de llamada (solo visible en reintentos durante la llamada telefónica)
            var skipPanel = CreatePanel("BottomRight_SkipCallButton", hudRoot.transform, plateSprite != null ? plateSprite : roundedSprite, plateSprite != null ? ColPlateTint : ColBgPrimary);
            var skRect = skipPanel.GetComponent<RectTransform>();
            skRect.anchorMin = skRect.anchorMax = new Vector2(1f, 0f);
            skRect.pivot = new Vector2(1f, 0f);
            skRect.anchoredPosition = new Vector2(-44f, 48f);
            skRect.sizeDelta = new Vector2(268f, 52f);
            var skipCg = skipPanel.AddComponent<CanvasGroup>();
            skipCg.alpha = 0f;
            skipCg.interactable = false;
            skipCg.blocksRaycasts = false;
            var skipBtn = skipPanel.AddComponent<Button>();
            var skipImg = skipPanel.GetComponent<Image>();
            skipImg.raycastTarget = true;

            var skH = skipPanel.AddComponent<HorizontalLayoutGroup>();
            skH.padding = new RectOffset(20, 20, 8, 8);
            skH.spacing = 10f;
            skH.childAlignment = TextAnchor.MiddleCenter;
            skH.childControlWidth = false;
            skH.childControlHeight = false;

            var skipKeyBadge = CreatePanel("SkipKeyBadge", skipPanel.transform, keycapSprite, ColMint);
            skipKeyBadge.GetComponent<RectTransform>().sizeDelta = new Vector2(84f, 32f);
            var skipKeyTxt = CreateTMP("Text_SkipKey", skipKeyBadge.transform, "ESPACIO", monoFont, 14f, ColTextPrimary, FontStyles.Bold);
            StretchFull(skipKeyTxt.gameObject);
            skipKeyTxt.alignment = TextAlignmentOptions.Center;

            var skipLabelTxt = CreateTMP("Text_SkipLabel", skipPanel.transform, "Omitir llamada", bodyFont, 18f, ColTextPrimary, FontStyles.Bold);
            skipLabelTxt.GetComponent<RectTransform>().sizeDelta = new Vector2(138f, 32f);

            // 8. Panel Lateral Izquierdo: Inicio de Ronda / Advertencia
            var introPanel = CreatePanel("Left_RoundIntroPanel", canvasGo.transform, roundedSprite, new Color(0.063f, 0.086f, 0.082f, 0.93f));
            var inRect = introPanel.GetComponent<RectTransform>();
            inRect.anchorMin = new Vector2(0f, 0f);
            inRect.anchorMax = new Vector2(0f, 1f);
            inRect.pivot = new Vector2(0f, 0.5f);
            inRect.anchoredPosition = new Vector2(48f, 0f);
            inRect.sizeDelta = new Vector2(560f, -96f);
            var introOutline = introPanel.AddComponent<Outline>();
            introOutline.effectColor = ColBorder;
            introOutline.effectDistance = new Vector2(1.5f, -1.5f);

            var introCg = introPanel.AddComponent<CanvasGroup>();
            introCg.alpha = 0f;
            introCg.interactable = false;
            introCg.blocksRaycasts = false;
            var introUI = introPanel.AddComponent<RoundIntroUI>();

            var inV = introPanel.AddComponent<VerticalLayoutGroup>();
            inV.padding = new RectOffset(40, 40, 44, 40);
            inV.spacing = 22f;
            inV.childAlignment = TextAnchor.UpperLeft;
            inV.childControlWidth = true;
            inV.childControlHeight = false;
            inV.childForceExpandWidth = true;

            // Cabecera radio
            var introHeaderRow = CreateUIObject("Header_Security", introPanel.transform);
            introHeaderRow.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 30f);
            var ihH = introHeaderRow.AddComponent<HorizontalLayoutGroup>();
            ihH.spacing = 12f;
            ihH.childAlignment = TextAnchor.MiddleLeft;
            ihH.childControlWidth = false;
            ihH.childControlHeight = false;
            CreateIcon("Icon_Radio", introHeaderRow.transform, iconRadio, 24f, ColMint);
            var introHeaderTxt = CreateTMP("Text_Header", introHeaderRow.transform, "SEGURIDAD / TURNO NOCTURNO", monoFont, 19f, ColMint, FontStyles.Bold);
            introHeaderTxt.GetComponent<RectTransform>().sizeDelta = new Vector2(400f, 26f);

            var introTitle = CreateTMP("Text_FloorTitle", introPanel.transform, "Ronda del piso 13", titleFont, 50f, ColTextPrimary, FontStyles.Bold);
            introTitle.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 64f);

            var introDiv = CreateDivider("Divider_H", introPanel.transform, 480f, 2f, ColDivider);
            introDiv.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 2f);

            var introObj = CreateTMP("Text_Objective", introPanel.transform, "Encuentra y reporta 4 anomalías.", titleFont, 28f, ColTextPrimary, FontStyles.Bold);
            introObj.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 44f);

            var introSub = CreateTMP("Text_SubObjective", introPanel.transform, "Revisa las habitaciones y las cámaras.", bodyFont, 24f, ColTextSecondary, FontStyles.Normal);
            introSub.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 40f);

            // Caja de advertencia discreta
            var warnBox = CreatePanel("WarningBox", introPanel.transform, roundedSprite, new Color(0.12f, 0.10f, 0.06f, 0.78f));
            warnBox.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 88f);
            var wbH = warnBox.AddComponent<HorizontalLayoutGroup>();
            wbH.padding = new RectOffset(18, 18, 14, 14);
            wbH.spacing = 14f;
            wbH.childAlignment = TextAnchor.MiddleLeft;
            wbH.childControlWidth = false;
            wbH.childControlHeight = false;
            CreateIcon("Icon_Warn", warnBox.transform, iconWarning, 28f, ColWarning);
            var introWarnTxt = CreateTMP("Text_Warning", warnBox.transform, "No todo lo extraño es una anomalía.", bodyFont, 22f, ColWarning, FontStyles.Normal);
            introWarnTxt.GetComponent<RectTransform>().sizeDelta = new Vector2(390f, 56f);

            // Espaciador flexible
            var spacer = CreateUIObject("Spacer", introPanel.transform);
            var spLE = spacer.AddComponent<LayoutElement>();
            spLE.flexibleHeight = 1f;

            // Botón verde menta [E] Iniciar ronda
            var startBtnGo = CreatePanel("Button_StartRound", introPanel.transform, roundedSprite, ColMint);
            startBtnGo.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 62f);
            var startBtn = startBtnGo.AddComponent<Button>();
            var btnColors = startBtn.colors;
            btnColors.normalColor = ColMint;
            btnColors.highlightedColor = new Color(0.58f, 0.92f, 0.78f, 1f);
            btnColors.pressedColor = new Color(0.36f, 0.72f, 0.59f, 1f);
            startBtn.colors = btnColors;

            var startBtnTxt = CreateTMP("Text_Start", startBtnGo.transform, "[E] Iniciar ronda", titleFont, 26f, new Color(0.05f, 0.09f, 0.08f, 1f), FontStyles.Bold);
            StretchFull(startBtnTxt.gameObject);
            startBtnTxt.alignment = TextAlignmentOptions.Center;

            // 9. Conectar todas las referencias serializadas de forma segura
            WireRealityBar(realityUI, realityCg, realityLabel, realityPct, segments);
            WireInteraction(interUI, interCg, keyBadge, keyTxt, actionTxt, ipRect);
            WireNotification(notifUI, notifCg, npRect, notifIcon, notifAccent, notifTitle, notifDesc, iconInfo, iconCheck, iconWarning, iconWarning);
            WireRadio(radioUI, radioCg, rpRect, radioIcon, radioSender, radioMsg, radioAudio);
            WireRoundIntro(introUI, introCg, introHeaderTxt, introTitle, introObj, introSub, introWarnTxt, startBtn, startBtnTxt);
            WireControlsLegend(controlsUI, legendCg, hintLabelTxt, hintKeyTxt, controlsListTxt);
            WireHUDController(hudController, Object.FindFirstObjectByType<P13RealidadGame>(), hudRootGroup, reticleGo, clockTxt, floorTxt, anomTxt, anomalyPips, realityUI, interUI, notifUI, radioUI, introUI, controlsUI, skipCg, skipBtn);

            // 10. Guardar prefabs reutilizables
            System.IO.Directory.CreateDirectory(PrefabDir);
            PrefabUtility.SaveAsPrefabAsset(interPanel, PrefabDir + "/P13_InteractionPanel.prefab");
            PrefabUtility.SaveAsPrefabAsset(notifPanel, PrefabDir + "/P13_NotificationPanel.prefab");
            PrefabUtility.SaveAsPrefabAsset(radioPanel, PrefabDir + "/P13_RadioPanel.prefab");
            PrefabUtility.SaveAsPrefabAsset(canvasGo, PrefabDir + "/P13_HorrorUI_Canvas.prefab");

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(canvasGo.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[P13HorrorUIGenerator] Interfaz PISO 13 generada y prefabs guardados en " + PrefabDir);
        }

        static GameObject CreateUIObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        static GameObject CreatePanel(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = CreateUIObject(name, parent);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            if (sprite != null && sprite.name.Contains("Plate_SecurityConsole"))
            {
                img.pixelsPerUnitMultiplier = 2.6f;
            }
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        static Image CreateIcon(string name, Transform parent, Sprite sprite, float size, Color color)
        {
            var go = CreateUIObject(name, parent);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(size, size);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        static Image CreateDivider(string name, Transform parent, float w, float h, Color color)
        {
            var go = CreateUIObject(name, parent);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(w, h);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static TMP_Text CreateTMP(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color, FontStyles style)
        {
            var go = CreateUIObject(name, parent);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            if (font != null) tmp.font = font;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.raycastTarget = false;
            return tmp;
        }

        static void StretchFull(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static void WireRealityBar(RealityBarUI ui, CanvasGroup cg, TMP_Text lbl, TMP_Text pct, List<Image> segs)
        {
            var so = new SerializedObject(ui);
            so.FindProperty("_canvasGroup").objectReferenceValue = cg;
            so.FindProperty("_labelText").objectReferenceValue = lbl;
            so.FindProperty("_percentText").objectReferenceValue = pct;
            var list = so.FindProperty("_segments");
            list.arraySize = segs.Count;
            for (int i = 0; i < segs.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = segs[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void WireInteraction(InteractionUI ui, CanvasGroup cg, GameObject badge, TMP_Text key, TMP_Text action, RectTransform root)
        {
            var so = new SerializedObject(ui);
            so.FindProperty("_canvasGroup").objectReferenceValue = cg;
            so.FindProperty("_keyBadgeRoot").objectReferenceValue = badge;
            so.FindProperty("_keyText").objectReferenceValue = key;
            so.FindProperty("_actionText").objectReferenceValue = action;
            so.FindProperty("_layoutRoot").objectReferenceValue = root;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void WireNotification(NotificationUI ui, CanvasGroup cg, RectTransform rect, Image icon, Image accent, TMP_Text title, TMP_Text desc, Sprite sInfo, Sprite sSuccess, Sprite sWarn, Sprite sErr)
        {
            var so = new SerializedObject(ui);
            so.FindProperty("_canvasGroup").objectReferenceValue = cg;
            so.FindProperty("_panelRect").objectReferenceValue = rect;
            so.FindProperty("_iconImage").objectReferenceValue = icon;
            so.FindProperty("_accentBar").objectReferenceValue = accent;
            so.FindProperty("_titleText").objectReferenceValue = title;
            so.FindProperty("_descriptionText").objectReferenceValue = desc;
            so.FindProperty("_infoIcon").objectReferenceValue = sInfo;
            so.FindProperty("_successIcon").objectReferenceValue = sSuccess;
            so.FindProperty("_warningIcon").objectReferenceValue = sWarn;
            so.FindProperty("_errorIcon").objectReferenceValue = sErr;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void WireRadio(RadioMessageUI ui, CanvasGroup cg, RectTransform rect, Image icon, TMP_Text sender, TMP_Text msg, AudioSource audio)
        {
            var so = new SerializedObject(ui);
            so.FindProperty("_canvasGroup").objectReferenceValue = cg;
            so.FindProperty("_panelRect").objectReferenceValue = rect;
            so.FindProperty("_iconImage").objectReferenceValue = icon;
            so.FindProperty("_senderText").objectReferenceValue = sender;
            so.FindProperty("_messageText").objectReferenceValue = msg;
            so.FindProperty("_audioSource").objectReferenceValue = audio;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void WireRoundIntro(RoundIntroUI ui, CanvasGroup cg, TMP_Text header, TMP_Text title, TMP_Text obj, TMP_Text sub, TMP_Text warn, Button btn, TMP_Text btnTxt)
        {
            var so = new SerializedObject(ui);
            so.FindProperty("_canvasGroup").objectReferenceValue = cg;
            so.FindProperty("_headerText").objectReferenceValue = header;
            so.FindProperty("_floorTitleText").objectReferenceValue = title;
            so.FindProperty("_objectiveText").objectReferenceValue = obj;
            so.FindProperty("_subObjectiveText").objectReferenceValue = sub;
            so.FindProperty("_warningText").objectReferenceValue = warn;
            so.FindProperty("_startButton").objectReferenceValue = btn;
            so.FindProperty("_startButtonText").objectReferenceValue = btnTxt;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void WireControlsLegend(ControlsLegendUI ui, CanvasGroup cg, TMP_Text hintLbl, TMP_Text hintKey, TMP_Text listTxt)
        {
            var so = new SerializedObject(ui);
            so.FindProperty("_legendPanelGroup").objectReferenceValue = cg;
            so.FindProperty("_hintLabelText").objectReferenceValue = hintLbl;
            so.FindProperty("_hintKeyText").objectReferenceValue = hintKey;
            so.FindProperty("_controlsListText").objectReferenceValue = listTxt;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void WireHUDController(HUDController hud, P13RealidadGame game, CanvasGroup hudGroup, GameObject reticle, TMP_Text clock, TMP_Text floor, TMP_Text anom, List<Image> pips, RealityBarUI reality, InteractionUI inter, NotificationUI notif, RadioMessageUI radio, RoundIntroUI intro, ControlsLegendUI controls, CanvasGroup skipCg, Button skipBtn)
        {
            var so = new SerializedObject(hud);
            so.FindProperty("_game").objectReferenceValue = game;
            so.FindProperty("_hudRootGroup").objectReferenceValue = hudGroup;
            so.FindProperty("_reticleObject").objectReferenceValue = reticle;
            so.FindProperty("_clockText").objectReferenceValue = clock;
            so.FindProperty("_floorText").objectReferenceValue = floor;
            so.FindProperty("_anomalyCounterText").objectReferenceValue = anom;
            var list = so.FindProperty("_anomalyPips");
            list.arraySize = pips.Count;
            for (int i = 0; i < pips.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = pips[i];
            so.FindProperty("_realityBar").objectReferenceValue = reality;
            so.FindProperty("_interactionUI").objectReferenceValue = inter;
            so.FindProperty("_notificationUI").objectReferenceValue = notif;
            so.FindProperty("_radioMessageUI").objectReferenceValue = radio;
            so.FindProperty("_roundIntroUI").objectReferenceValue = intro;
            so.FindProperty("_controlsLegendUI").objectReferenceValue = controls;
            so.FindProperty("_skipCallGroup").objectReferenceValue = skipCg;
            so.FindProperty("_skipCallButton").objectReferenceValue = skipBtn;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
