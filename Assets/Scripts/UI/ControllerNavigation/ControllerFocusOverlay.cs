using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Unite.UI.ControllerNavigation
{
    /// <summary>
    /// Shared scalable NS selection indicator overlay that draws the Nintendo Switch orange/black frame
    /// around whichever UI element is currently focused in controller mode, plus the DOTween sine-wave
    /// animated arrow pointing at it and boundary wiggle feedback.
    /// Supports per-button graphic & setting overrides via <see cref="ControllerFocusTarget"/>.
    /// </summary>
    public class ControllerFocusOverlay : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Canvas overlayCanvas;
        [SerializeField] private RectTransform canvasRect;
        [SerializeField] private RectTransform indicatorRoot;
        [SerializeField] private Image frameImage;
        [SerializeField] private RectTransform arrowPivot;
        [SerializeField] private RectTransform arrowRect;
        [SerializeField] private Image arrowImage;

        private readonly Vector3[] worldCorners = new Vector3[4];
        private ControllerPromptTheme theme;
        private Tween arrowWaveTween;
        private Sequence boundaryWiggleSequence;
        private Vector2 boundaryWiggleOffset;
        private GameObject lastTrackedObject;
        private bool isShowing;

        private ControllerFocusFrameStyle appliedFrameStyle = (ControllerFocusFrameStyle)(-1);
        private Sprite appliedFrameSprite;
        private Image.Type appliedFrameImageType = (Image.Type)(-1);
        private float appliedFramePpu = -1f;
        private Color appliedFrameColor = new Color(-1f, -1f, -1f, -1f);
        private Material appliedFrameMaterial;
        private bool appliedFrameMaterialSet;

        private Sprite appliedArrowSprite;
        private Color appliedArrowColor = new Color(-1f, -1f, -1f, -1f);
        private Vector2 appliedArrowSize = new Vector2(-1f, -1f);
        private float appliedArrowWaveAmp = -1f;
        private float appliedArrowWaveHalfPeriod = -1f;

        public Vector2 BoundaryWiggleOffset => boundaryWiggleOffset;
        public bool IsShowing => isShowing;

        public void Initialize(ControllerPromptTheme promptTheme)
        {
            theme = promptTheme;
            EnsureVisualHierarchy();
            ApplyThemeAssets();
            Hide();
        }

        private void OnDestroy()
        {
            KillArrowTween();
            KillBoundaryWiggle();
        }

        private void OnDisable()
        {
            KillArrowTween();
            KillBoundaryWiggle();
        }

        public void Hide()
        {
            isShowing = false;
            lastTrackedObject = null;
            KillArrowTween();
            KillBoundaryWiggle();
            if (indicatorRoot != null && indicatorRoot.gameObject.activeSelf)
            {
                indicatorRoot.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Triggers a crisp DOTween wiggle of the focus frame in the blocked navigation direction.
        /// </summary>
        public void PlayBoundaryWiggle(MoveDirection direction)
        {
            if (!isShowing || indicatorRoot == null || !indicatorRoot.gameObject.activeInHierarchy)
            {
                return;
            }

            Vector2 dir;
            switch (direction)
            {
                case MoveDirection.Left:
                    dir = Vector2.left;
                    break;
                case MoveDirection.Right:
                    dir = Vector2.right;
                    break;
                case MoveDirection.Up:
                    dir = Vector2.up;
                    break;
                case MoveDirection.Down:
                    dir = Vector2.down;
                    break;
                default:
                    return;
            }

            KillBoundaryWiggle();

            float amplitude = theme != null ? Mathf.Max(2f, theme.boundaryWiggleAmplitude) : 10f;
            float totalDuration = theme != null ? Mathf.Max(0.08f, theme.boundaryWiggleDuration) : 0.2f;

            float t1 = totalDuration * 0.22f;
            float t2 = totalDuration * 0.28f;
            float t3 = totalDuration * 0.25f;
            float t4 = totalDuration * 0.25f;

            boundaryWiggleOffset = Vector2.zero;
            boundaryWiggleSequence = DOTween.Sequence().SetUpdate(true);
            boundaryWiggleSequence.Append(DOTween.To(() => boundaryWiggleOffset, v => boundaryWiggleOffset = v, dir * amplitude, t1).SetEase(Ease.OutQuad));
            boundaryWiggleSequence.Append(DOTween.To(() => boundaryWiggleOffset, v => boundaryWiggleOffset = v, -dir * (amplitude * 0.55f), t2).SetEase(Ease.InOutSine));
            boundaryWiggleSequence.Append(DOTween.To(() => boundaryWiggleOffset, v => boundaryWiggleOffset = v, dir * (amplitude * 0.25f), t3).SetEase(Ease.InOutSine));
            boundaryWiggleSequence.Append(DOTween.To(() => boundaryWiggleOffset, v => boundaryWiggleOffset = v, Vector2.zero, t4).SetEase(Ease.OutSine));
            boundaryWiggleSequence.OnComplete(() =>
            {
                boundaryWiggleOffset = Vector2.zero;
                boundaryWiggleSequence = null;
            });
        }

        public void UpdateFocusVisual(GameObject selectedObject)
        {
            if (selectedObject == null || !selectedObject.activeInHierarchy)
            {
                Hide();
                return;
            }

            if (selectedObject != lastTrackedObject)
            {
                lastTrackedObject = selectedObject;
                KillBoundaryWiggle();
            }

            EnsureVisualHierarchy();

            var focusTarget = selectedObject.GetComponent<ControllerFocusTarget>();
            RectTransform targetRect = focusTarget != null ? focusTarget.TargetRect : selectedObject.transform as RectTransform;
            if (targetRect == null || !targetRect.gameObject.activeInHierarchy)
            {
                Hide();
                return;
            }

            ControllerFocusFrameStyle style = focusTarget != null ? focusTarget.FrameStyle : ControllerFocusFrameStyle.Auto;
            bool showArrow = focusTarget == null || focusTarget.ShowArrow;
            if (style == ControllerFocusFrameStyle.None && !showArrow)
            {
                Hide();
                return;
            }

            // Compute target bounds in our ScreenSpaceOverlay canvas local space.
            var sourceCanvas = targetRect.GetComponentInParent<Canvas>();
            Camera sourceCamera = null;
            if (sourceCanvas != null && sourceCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                sourceCamera = sourceCanvas.worldCamera != null ? sourceCanvas.worldCamera : Camera.main;
            }

            targetRect.GetWorldCorners(worldCorners);

            Vector2 minLocal = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 maxLocal = new Vector2(float.MinValue, float.MinValue);

            for (int i = 0; i < 4; i++)
            {
                Vector2 screenPt = RectTransformUtility.WorldToScreenPoint(sourceCamera, worldCorners[i]);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPt, null, out var localPt))
                {
                    if (localPt.x < minLocal.x) minLocal.x = localPt.x;
                    if (localPt.y < minLocal.y) minLocal.y = localPt.y;
                    if (localPt.x > maxLocal.x) maxLocal.x = localPt.x;
                    if (localPt.y > maxLocal.y) maxLocal.y = localPt.y;
                }
            }

            float width = maxLocal.x - minLocal.x;
            float height = maxLocal.y - minLocal.y;
            if (width < 2f || height < 2f)
            {
                Hide();
                return;
            }

            // Hide if completely clipped outside the viewport.
            var canvasBounds = canvasRect.rect;
            if (maxLocal.x < canvasBounds.xMin - 40f || minLocal.x > canvasBounds.xMax + 40f ||
                maxLocal.y < canvasBounds.yMin - 40f || minLocal.y > canvasBounds.yMax + 40f)
            {
                Hide();
                return;
            }

            Vector4 padding = focusTarget != null
                ? focusTarget.FramePadding
                : (theme != null ? theme.defaultFramePadding : new Vector4(4f, 4f, 4f, 4f));
            Vector2 frameOffset = focusTarget != null ? focusTarget.FrameOffset : Vector2.zero;

            minLocal.x -= padding.x;
            minLocal.y -= padding.y;
            maxLocal.x += padding.z;
            maxLocal.y += padding.w;

            Vector2 center = (minLocal + maxLocal) * 0.5f + frameOffset;
            Vector2 size = maxLocal - minLocal;

            if (!indicatorRoot.gameObject.activeSelf)
            {
                indicatorRoot.gameObject.SetActive(true);
            }

            indicatorRoot.anchoredPosition = center + boundaryWiggleOffset;
            indicatorRoot.sizeDelta = size;

            // Resolve frame style, sprite, and per-button overrides.
            Sprite customSprite = focusTarget != null ? focusTarget.CustomFrameSprite : null;
            ControllerFocusFrameStyle resolvedStyle = style == ControllerFocusFrameStyle.Auto
                ? (customSprite != null ? ControllerFocusFrameStyle.CustomSprite : InferFrameStyle(targetRect, size))
                : style;

            Sprite desiredSprite = theme != null
                ? theme.GetFrameSprite(resolvedStyle, customSprite)
                : customSprite;

            ApplyFrameVisuals(focusTarget, resolvedStyle, desiredSprite);

            // Position arrow pivot on the requested side and run DOTween sine-wave motion.
            ApplyArrowVisuals(focusTarget, showArrow, size);

            isShowing = true;
        }

        private void ApplyFrameVisuals(ControllerFocusTarget focusTarget, ControllerFocusFrameStyle resolvedStyle, Sprite desiredSprite)
        {
            if (frameImage == null) return;

            bool showFrame = resolvedStyle != ControllerFocusFrameStyle.None && desiredSprite != null;
            frameImage.enabled = showFrame;
            if (!showFrame) return;

            Image.Type desiredType;
            if (focusTarget != null && focusTarget.OverrideFrameImageType)
            {
                desiredType = focusTarget.FrameImageType;
            }
            else
            {
                desiredType = resolvedStyle == ControllerFocusFrameStyle.Circle || desiredSprite.border == Vector4.zero
                    ? Image.Type.Simple
                    : Image.Type.Sliced;
            }

            float desiredPpu = focusTarget != null && focusTarget.OverridePixelsPerUnitMultiplier
                ? Mathf.Max(0.01f, focusTarget.FramePixelsPerUnitMultiplier)
                : 1f;

            Color desiredColor = focusTarget != null && focusTarget.OverrideFrameColor
                ? focusTarget.FrameColor
                : (theme != null ? theme.frameTint : Color.white);

            Material desiredMaterial = focusTarget != null ? focusTarget.CustomFrameMaterial : null;

            if (appliedFrameStyle != resolvedStyle || appliedFrameSprite != desiredSprite)
            {
                appliedFrameStyle = resolvedStyle;
                appliedFrameSprite = desiredSprite;
                frameImage.sprite = desiredSprite;
            }

            if (appliedFrameImageType != desiredType)
            {
                appliedFrameImageType = desiredType;
                frameImage.type = desiredType;
            }

            if (!Mathf.Approximately(appliedFramePpu, desiredPpu))
            {
                appliedFramePpu = desiredPpu;
                frameImage.pixelsPerUnitMultiplier = desiredPpu;
            }

            if (appliedFrameColor != desiredColor)
            {
                appliedFrameColor = desiredColor;
                frameImage.color = desiredColor;
            }

            if (!appliedFrameMaterialSet || appliedFrameMaterial != desiredMaterial)
            {
                appliedFrameMaterialSet = true;
                appliedFrameMaterial = desiredMaterial;
                frameImage.material = desiredMaterial;
            }
        }

        private void ApplyArrowVisuals(ControllerFocusTarget focusTarget, bool showArrow, Vector2 size)
        {
            if (arrowPivot == null || arrowImage == null || arrowRect == null) return;

            Sprite desiredArrowSprite = focusTarget != null && focusTarget.CustomArrowSprite != null
                ? focusTarget.CustomArrowSprite
                : (theme != null ? theme.arrowSprite : null);

            if (appliedArrowSprite != desiredArrowSprite)
            {
                appliedArrowSprite = desiredArrowSprite;
                arrowImage.sprite = desiredArrowSprite;
                arrowImage.preserveAspect = true;
            }

            bool displayArrow = showArrow && arrowImage.sprite != null;
            arrowPivot.gameObject.SetActive(displayArrow);

            if (!displayArrow)
            {
                KillArrowTween();
                return;
            }

            Color desiredArrowColor = focusTarget != null && focusTarget.OverrideArrowColor
                ? focusTarget.ArrowColor
                : Color.white;
            if (appliedArrowColor != desiredArrowColor)
            {
                appliedArrowColor = desiredArrowColor;
                arrowImage.color = desiredArrowColor;
            }

            Vector2 desiredArrowSize = focusTarget != null && focusTarget.OverrideArrowSize
                ? focusTarget.ArrowSize
                : (theme != null ? theme.arrowSize : new Vector2(36f, 36f));
            if (appliedArrowSize != desiredArrowSize)
            {
                appliedArrowSize = desiredArrowSize;
                arrowRect.sizeDelta = desiredArrowSize;
            }

            var side = focusTarget != null ? focusTarget.ArrowSide : ControllerArrowSide.Left;
            var offset = focusTarget != null ? focusTarget.ArrowOffset : Vector2.zero;
            float gap = focusTarget != null && focusTarget.OverrideArrowGap
                ? focusTarget.ArrowBaseGap
                : (theme != null ? theme.arrowBaseGap : 6f);

            PositionArrowPivot(side, size, gap, offset);

            float waveAmp = focusTarget != null && focusTarget.OverrideArrowWave
                ? focusTarget.ArrowWaveAmplitude
                : (theme != null ? theme.arrowWaveAmplitude : 6f);
            float waveHalfPeriod = focusTarget != null && focusTarget.OverrideArrowWave
                ? Mathf.Max(0.05f, focusTarget.ArrowWaveHalfPeriod)
                : (theme != null ? Mathf.Max(0.1f, theme.arrowWaveHalfPeriod) : 0.45f);

            bool waveParamsChanged = !Mathf.Approximately(appliedArrowWaveAmp, waveAmp) ||
                                     !Mathf.Approximately(appliedArrowWaveHalfPeriod, waveHalfPeriod);

            if (!isShowing || arrowWaveTween == null || !arrowWaveTween.IsActive() || waveParamsChanged)
            {
                StartArrowWaveTween(waveAmp, waveHalfPeriod);
            }
        }

        private ControllerFocusFrameStyle InferFrameStyle(RectTransform targetRect, Vector2 size)
        {
            if (targetRect.TryGetComponent<Image>(out var img) && img.sprite != null)
            {
                string spriteName = img.sprite.name;
                if (spriteName.IndexOf("circle", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    spriteName.IndexOf("round", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (Mathf.Abs(size.x - size.y) <= Mathf.Max(size.x, size.y) * 0.2f)
                    {
                        return ControllerFocusFrameStyle.Circle;
                    }
                }
            }

            // Pill buttons/tabs are wide and relatively slim.
            if (size.y <= 92f && size.x >= size.y * 2.15f)
            {
                return ControllerFocusFrameStyle.Pill;
            }

            return ControllerFocusFrameStyle.RoundedRect;
        }

        private void PositionArrowPivot(ControllerArrowSide side, Vector2 frameSize, float gap, Vector2 extraOffset)
        {
            float halfW = frameSize.x * 0.5f;
            float halfH = frameSize.y * 0.5f;
            float arrowHalf = arrowRect != null ? arrowRect.sizeDelta.x * 0.5f : 18f;

            switch (side)
            {
                case ControllerArrowSide.Right:
                    arrowPivot.anchoredPosition = new Vector2(halfW + gap + arrowHalf, 0f) + extraOffset;
                    arrowPivot.localRotation = Quaternion.Euler(0f, 0f, 180f);
                    break;
                case ControllerArrowSide.Top:
                    arrowPivot.anchoredPosition = new Vector2(0f, halfH + gap + arrowHalf) + extraOffset;
                    arrowPivot.localRotation = Quaternion.Euler(0f, 0f, -90f);
                    break;
                case ControllerArrowSide.Bottom:
                    arrowPivot.anchoredPosition = new Vector2(0f, -(halfH + gap + arrowHalf)) + extraOffset;
                    arrowPivot.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    break;
                case ControllerArrowSide.Left:
                default:
                    arrowPivot.anchoredPosition = new Vector2(-(halfW + gap + arrowHalf), 0f) + extraOffset;
                    arrowPivot.localRotation = Quaternion.identity;
                    break;
            }
        }

        private void StartArrowWaveTween(float amplitude, float halfPeriod)
        {
            KillArrowTween();
            if (arrowRect == null) return;

            appliedArrowWaveAmp = amplitude;
            appliedArrowWaveHalfPeriod = halfPeriod;

            if (amplitude <= 0.01f)
            {
                arrowRect.anchoredPosition = Vector2.zero;
                return;
            }

            arrowRect.anchoredPosition = new Vector2(-amplitude, 0f);
            arrowWaveTween = arrowRect.DOAnchorPosX(amplitude, halfPeriod)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true);
        }

        private void KillArrowTween()
        {
            if (arrowWaveTween != null)
            {
                arrowWaveTween.Kill();
                arrowWaveTween = null;
            }
        }

        private void KillBoundaryWiggle()
        {
            if (boundaryWiggleSequence != null)
            {
                boundaryWiggleSequence.Kill();
                boundaryWiggleSequence = null;
            }
            boundaryWiggleOffset = Vector2.zero;
        }

        private void ApplyThemeAssets()
        {
            if (theme == null) return;
            if (arrowImage != null && theme.arrowSprite != null)
            {
                appliedArrowSprite = theme.arrowSprite;
                arrowImage.sprite = theme.arrowSprite;
                arrowImage.preserveAspect = true;
            }

            if (arrowRect != null)
            {
                appliedArrowSize = theme.arrowSize;
                arrowRect.sizeDelta = theme.arrowSize;
            }
        }

        private void EnsureVisualHierarchy()
        {
            if (overlayCanvas == null)
            {
                overlayCanvas = GetComponent<Canvas>();
                if (overlayCanvas == null)
                {
                    overlayCanvas = gameObject.AddComponent<Canvas>();
                }
                overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                overlayCanvas.sortingOrder = 90;

                var scaler = GetComponent<CanvasScaler>();
                if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }

            if (canvasRect == null)
            {
                canvasRect = overlayCanvas.transform as RectTransform;
            }

            if (indicatorRoot == null)
            {
                var rootGo = new GameObject("FocusIndicatorRoot", typeof(RectTransform));
                rootGo.transform.SetParent(transform, false);
                indicatorRoot = rootGo.GetComponent<RectTransform>();
                indicatorRoot.anchorMin = new Vector2(0.5f, 0.5f);
                indicatorRoot.anchorMax = new Vector2(0.5f, 0.5f);
                indicatorRoot.pivot = new Vector2(0.5f, 0.5f);
            }

            if (frameImage == null)
            {
                var frameGo = new GameObject("NSFrame", typeof(RectTransform), typeof(Image));
                frameGo.transform.SetParent(indicatorRoot, false);
                var rt = frameGo.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                frameImage = frameGo.GetComponent<Image>();
                frameImage.raycastTarget = false;
            }

            if (arrowPivot == null)
            {
                var pivotGo = new GameObject("NSArrowPivot", typeof(RectTransform));
                pivotGo.transform.SetParent(indicatorRoot, false);
                arrowPivot = pivotGo.GetComponent<RectTransform>();
                arrowPivot.anchorMin = new Vector2(0.5f, 0.5f);
                arrowPivot.anchorMax = new Vector2(0.5f, 0.5f);
                arrowPivot.pivot = new Vector2(0.5f, 0.5f);
                arrowPivot.sizeDelta = Vector2.zero;
            }

            if (arrowRect == null || arrowImage == null)
            {
                var arrowGo = new GameObject("NSArrow", typeof(RectTransform), typeof(Image));
                arrowGo.transform.SetParent(arrowPivot, false);
                arrowRect = arrowGo.GetComponent<RectTransform>();
                arrowRect.anchorMin = new Vector2(0.5f, 0.5f);
                arrowRect.anchorMax = new Vector2(0.5f, 0.5f);
                arrowRect.pivot = new Vector2(0.5f, 0.5f);
                arrowRect.sizeDelta = theme != null ? theme.arrowSize : new Vector2(36f, 36f);
                arrowImage = arrowGo.GetComponent<Image>();
                arrowImage.raycastTarget = false;
                arrowImage.preserveAspect = true;
            }
        }
    }
}
