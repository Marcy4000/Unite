using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Unite.UI.ControllerNavigation;

namespace Unite.Editor.ControllerNavigation
{
    public static class ControllerNavigationAssetBuilder
    {
        private const string ResourcesFolder = "Assets/Resources/ControllerNavigation";
        private const string ThemeAssetPath = ResourcesFolder + "/DefaultControllerPromptTheme.asset";
        private const string RootPrefabPath = ResourcesFolder + "/ControllerNavigationRoot.prefab";
        private const string CommonSpritesDir = "Assets/Sprites/GenericUI/Common";
        private const string FontPath = "Assets/Sprites/Fonts/Nishiki_Font_en_Bold SDF.asset";

        [MenuItem("Tools/Controller Navigation/Rebuild Theme & Prefabs")]
        public static void RebuildAllAssets()
        {
            EnsureFolder(ResourcesFolder);
            var theme = BuildOrUpdateTheme();
            BuildOrUpdateRootPrefab(theme);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ControllerNavigation] Rebuilt DefaultControllerPromptTheme.asset and ControllerNavigationRoot.prefab.");
        }

        [MenuItem("Tools/Controller Navigation/Select Default Prompt Theme")]
        public static void SelectThemeAsset()
        {
            var theme = AssetDatabase.LoadAssetAtPath<ControllerPromptTheme>(ThemeAssetPath);
            if (theme == null)
            {
                RebuildAllAssets();
                theme = AssetDatabase.LoadAssetAtPath<ControllerPromptTheme>(ThemeAssetPath);
            }
            Selection.activeObject = theme;
            EditorGUIUtility.PingObject(theme);
        }

        [MenuItem("GameObject/UI/Controller Navigation/Add Menu Scope", false, 10)]
        private static void AddMenuScopeToSelection()
        {
            if (Selection.activeGameObject == null) return;
            if (Selection.activeGameObject.GetComponent<ControllerMenuScope>() == null)
            {
                Undo.AddComponent<ControllerMenuScope>(Selection.activeGameObject);
            }
        }

        [MenuItem("GameObject/UI/Controller Navigation/Add Focus Target", false, 11)]
        private static void AddFocusTargetToSelection()
        {
            if (Selection.activeGameObject == null) return;
            if (Selection.activeGameObject.GetComponent<ControllerFocusTarget>() == null)
            {
                Undo.AddComponent<ControllerFocusTarget>(Selection.activeGameObject);
            }
        }

        [MenuItem("GameObject/UI/Controller Navigation/Add Navigation Group", false, 12)]
        private static void AddNavigationGroupToSelection()
        {
            if (Selection.activeGameObject == null) return;
            if (Selection.activeGameObject.GetComponent<ControllerNavigationGroup>() == null)
            {
                Undo.AddComponent<ControllerNavigationGroup>(Selection.activeGameObject);
            }
        }

        public static ControllerPromptTheme BuildOrUpdateTheme()
        {
            EnsureFolder(ResourcesFolder);
            var theme = AssetDatabase.LoadAssetAtPath<ControllerPromptTheme>(ThemeAssetPath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<ControllerPromptTheme>();
                AssetDatabase.CreateAsset(theme, ThemeAssetPath);
            }

            theme.roundedRectFrameSprite = LoadSprite($"{CommonSpritesDir}/t_common_ns_frame_select4.png");
            theme.pillFrameSprite = LoadSprite($"{CommonSpritesDir}/t_common_ns_frame_select2.png");
            theme.circleFrameSprite = LoadSprite($"{CommonSpritesDir}/t_common_ns_frame_circle.png");
            theme.arrowSprite = LoadSprite($"{CommonSpritesDir}/t_common_ns_icon_arrow.png");
            theme.promptFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);

            theme.frameTint = Color.white;
            theme.defaultFramePadding = new Vector4(4f, 4f, 4f, 4f);
            theme.arrowSize = new Vector2(36f, 36f);
            theme.arrowBaseGap = 6f;
            theme.arrowWaveAmplitude = 6f;
            theme.arrowWaveHalfPeriod = 0.45f;
            theme.boundaryWiggleAmplitude = 10f;
            theme.boundaryWiggleDuration = 0.2f;

            theme.barBackgroundColor = new Color(0f, 0f, 0f, 0.94f);
            theme.promptTextColor = Color.white;
            theme.promptDisabledTextColor = new Color(0.6f, 0.6f, 0.6f, 0.85f);
            theme.barHeight = 46f;
            theme.iconSize = 28f;
            theme.promptFontSize = 22f;
            theme.itemSpacing = 28f;
            theme.iconTextSpacing = 8f;
            theme.horizontalPadding = 34f;
            theme.barFadeDuration = 0.12f;

            theme.buttonIcons.Clear();
            AddIcon(theme, ControllerPromptButton.Confirm, "t_common_image_A.png");
            AddIcon(theme, ControllerPromptButton.Cancel, "t_common_image_B.png");
            AddIcon(theme, ControllerPromptButton.ActionX, "t_common_image_X.png");
            AddIcon(theme, ControllerPromptButton.ActionY, "t_common_image_Y.png");
            AddIcon(theme, ControllerPromptButton.LeftBumper, "t_common_image_L.png");
            AddIcon(theme, ControllerPromptButton.RightBumper, "t_common_image_R.png");
            AddIcon(theme, ControllerPromptButton.LeftTrigger, "t_common_image_ZL.png");
            AddIcon(theme, ControllerPromptButton.RightTrigger, "t_common_image_ZR.png");
            AddIcon(theme, ControllerPromptButton.Plus, "t_common_image_add.png");
            AddIcon(theme, ControllerPromptButton.Minus, "t_common_image_minus.png");
            AddIcon(theme, ControllerPromptButton.LeftStickClick, "t_common_image_PressedL.png");
            AddIcon(theme, ControllerPromptButton.RightStickClick, "t_common_image_PressedR.png");
            AddIcon(theme, ControllerPromptButton.DPadUp, "t_common_image_UP.png");
            AddIcon(theme, ControllerPromptButton.DPadDown, "t_common_image_down.png");
            AddIcon(theme, ControllerPromptButton.LeftStick, "t_common_image_PressRotateL.png");
            AddIcon(theme, ControllerPromptButton.RightStick, "t_common_image_PressRotateR.png");

            EditorUtility.SetDirty(theme);
            return theme;
        }

        public static GameObject BuildOrUpdateRootPrefab(ControllerPromptTheme theme)
        {
            var root = new GameObject("ControllerNavigationRoot");
            var manager = root.AddComponent<ControllerNavigationManager>();

            // 1. Focus Overlay Canvas (sortingOrder 90)
            var focusGo = new GameObject("ControllerFocusOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            focusGo.transform.SetParent(root.transform, false);
            var focusCanvas = focusGo.GetComponent<Canvas>();
            focusCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            focusCanvas.sortingOrder = 90;
            var focusScaler = focusGo.GetComponent<CanvasScaler>();
            focusScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            focusScaler.referenceResolution = new Vector2(1920f, 1080f);
            focusScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            focusScaler.matchWidthOrHeight = 0.5f;

            var focusOverlay = focusGo.AddComponent<ControllerFocusOverlay>();

            var indicatorRoot = new GameObject("FocusIndicatorRoot", typeof(RectTransform));
            indicatorRoot.transform.SetParent(focusGo.transform, false);
            var indRt = indicatorRoot.GetComponent<RectTransform>();
            indRt.anchorMin = new Vector2(0.5f, 0.5f);
            indRt.anchorMax = new Vector2(0.5f, 0.5f);
            indRt.pivot = new Vector2(0.5f, 0.5f);
            indRt.sizeDelta = new Vector2(260f, 64f);

            var frameGo = new GameObject("NSFrame", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(indicatorRoot.transform, false);
            var frameRt = frameGo.GetComponent<RectTransform>();
            frameRt.anchorMin = Vector2.zero;
            frameRt.anchorMax = Vector2.one;
            frameRt.offsetMin = Vector2.zero;
            frameRt.offsetMax = Vector2.zero;
            var frameImg = frameGo.GetComponent<Image>();
            frameImg.sprite = theme != null ? theme.roundedRectFrameSprite : null;
            frameImg.type = Image.Type.Sliced;
            frameImg.raycastTarget = false;

            var pivotGo = new GameObject("NSArrowPivot", typeof(RectTransform));
            pivotGo.transform.SetParent(indicatorRoot.transform, false);
            var pivotRt = pivotGo.GetComponent<RectTransform>();
            pivotRt.anchorMin = new Vector2(0.5f, 0.5f);
            pivotRt.anchorMax = new Vector2(0.5f, 0.5f);
            pivotRt.pivot = new Vector2(0.5f, 0.5f);
            pivotRt.sizeDelta = Vector2.zero;

            var arrowGo = new GameObject("NSArrow", typeof(RectTransform), typeof(Image));
            arrowGo.transform.SetParent(pivotGo.transform, false);
            var arrowRt = arrowGo.GetComponent<RectTransform>();
            arrowRt.anchorMin = new Vector2(0.5f, 0.5f);
            arrowRt.anchorMax = new Vector2(0.5f, 0.5f);
            arrowRt.pivot = new Vector2(0.5f, 0.5f);
            arrowRt.sizeDelta = theme != null ? theme.arrowSize : new Vector2(36f, 36f);
            var arrowImg = arrowGo.GetComponent<Image>();
            arrowImg.sprite = theme != null ? theme.arrowSprite : null;
            arrowImg.preserveAspect = true;
            arrowImg.raycastTarget = false;

            indicatorRoot.SetActive(false);

            var focusSO = new SerializedObject(focusOverlay);
            focusSO.FindProperty("overlayCanvas").objectReferenceValue = focusCanvas;
            focusSO.FindProperty("canvasRect").objectReferenceValue = focusGo.GetComponent<RectTransform>();
            focusSO.FindProperty("indicatorRoot").objectReferenceValue = indRt;
            focusSO.FindProperty("frameImage").objectReferenceValue = frameImg;
            focusSO.FindProperty("arrowPivot").objectReferenceValue = pivotRt;
            focusSO.FindProperty("arrowRect").objectReferenceValue = arrowRt;
            focusSO.FindProperty("arrowImage").objectReferenceValue = arrowImg;
            focusSO.ApplyModifiedPropertiesWithoutUndo();

            // 2. Bottom Prompt Bar Canvas (sortingOrder 95)
            var barCanvasGo = new GameObject("ControllerPromptBar", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            barCanvasGo.transform.SetParent(root.transform, false);
            var barCanvas = barCanvasGo.GetComponent<Canvas>();
            barCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            barCanvas.sortingOrder = 95;
            var barScaler = barCanvasGo.GetComponent<CanvasScaler>();
            barScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            barScaler.referenceResolution = new Vector2(1920f, 1080f);
            barScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            barScaler.matchWidthOrHeight = 0.5f;

            var promptBar = barCanvasGo.AddComponent<ControllerPromptBarUI>();

            var barRootGo = new GameObject("BottomPromptBar", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            barRootGo.transform.SetParent(barCanvasGo.transform, false);
            var barRt = barRootGo.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 0f);
            barRt.anchorMax = new Vector2(1f, 0f);
            barRt.pivot = new Vector2(0.5f, 0f);
            barRt.anchoredPosition = Vector2.zero;
            barRt.sizeDelta = new Vector2(0f, theme != null ? theme.barHeight : 46f);
            var barBg = barRootGo.GetComponent<Image>();
            barBg.color = theme != null ? theme.barBackgroundColor : new Color(0f, 0f, 0f, 0.94f);
            barBg.raycastTarget = false;
            var barCg = barRootGo.GetComponent<CanvasGroup>();
            barCg.blocksRaycasts = false;
            barCg.interactable = false;
            barCg.alpha = 0f;

            var itemsGo = new GameObject("PromptItems", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            itemsGo.transform.SetParent(barRootGo.transform, false);
            var itemsRt = itemsGo.GetComponent<RectTransform>();
            itemsRt.anchorMin = Vector2.zero;
            itemsRt.anchorMax = Vector2.one;
            itemsRt.offsetMin = Vector2.zero;
            itemsRt.offsetMax = Vector2.zero;
            var hlg = itemsGo.GetComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.spacing = theme != null ? theme.itemSpacing : 28f;
            int pad = Mathf.RoundToInt(theme != null ? theme.horizontalPadding : 34f);
            hlg.padding = new RectOffset(pad, pad, 0, 0);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            barRootGo.SetActive(false);

            var barSO = new SerializedObject(promptBar);
            barSO.FindProperty("barCanvas").objectReferenceValue = barCanvas;
            barSO.FindProperty("barCanvasGroup").objectReferenceValue = barCg;
            barSO.FindProperty("barRoot").objectReferenceValue = barRt;
            barSO.FindProperty("barBackground").objectReferenceValue = barBg;
            barSO.FindProperty("itemsContainer").objectReferenceValue = itemsRt;
            barSO.FindProperty("itemsLayout").objectReferenceValue = hlg;
            barSO.ApplyModifiedPropertiesWithoutUndo();

            // Wire manager references
            var mgrSO = new SerializedObject(manager);
            mgrSO.FindProperty("theme").objectReferenceValue = theme;
            mgrSO.FindProperty("focusOverlay").objectReferenceValue = focusOverlay;
            mgrSO.FindProperty("promptBar").objectReferenceValue = promptBar;
            mgrSO.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, RootPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void AddIcon(ControllerPromptTheme theme, ControllerPromptButton button, string fileName)
        {
            var sprite = LoadSprite($"{CommonSpritesDir}/{fileName}");
            if (sprite == null)
            {
                Debug.LogWarning($"[ControllerNavigation] Missing prompt sprite: {CommonSpritesDir}/{fileName}");
                return;
            }

            theme.buttonIcons.Add(new ControllerPromptTheme.ButtonIconEntry
            {
                button = button,
                sprite = sprite
            });
        }

        private static Sprite LoadSprite(string assetPath)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            string fullPath = Path.Combine(Application.dataPath.Substring(0, Application.dataPath.Length - "Assets".Length), assetFolderPath);
            if (!Directory.Exists(fullPath))
            {
                Directory.CreateDirectory(fullPath);
                AssetDatabase.Refresh();
            }
        }
    }
}
