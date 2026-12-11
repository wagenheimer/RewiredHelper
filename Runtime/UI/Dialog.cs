using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Scripting.APIUpdating;
using UnityEngine.UI;

namespace Wagenheimer.RewiredHelper.UI
{
    public enum ShowDialogEffect
    {
        Fade,
        Move,
        Scale,
        FadeAndScale,
        FadeAndMove
    }

    public enum SlideDirection
    {
        Up,
        Down,
        Left,
        Right
    }

    /// <summary>
    /// Legacy marker kept for compatibility: components implementing it register themselves
    /// in <see cref="Dialogs.ListaBloqueiaDialogosDeSerExibidos"/> to signal "do not show dialogs now".
    /// </summary>
    public interface IBloqueiaDialogosDeSerExibidos
    {
    }

    /// <summary>
    /// A modal dialog panel: overlay ("Black") + show/hide animation + optional
    /// Escape/OK button wiring for <see cref="ModalDialogStack"/>/<see cref="DefaultModalStackProvider"/>.
    ///
    /// Exposes public Show() and Hide() methods so it can be wired directly in UnityEvents
    /// (e.g. OnShowControllerHelp) without requiring custom scripts.
    /// </summary>
    [ExecuteInEditMode]
    [MovedFrom(true, sourceNamespace: "", sourceAssembly: "Assembly-CSharp")]
    [RequireComponent(typeof(CanvasGroup))]
    public class Dialog : MonoBehaviour
    {
        [Header("Overlay")]
        public Image Black;
        public Image Black2;
        public float BlackAlpha = 0.7f;

        [Header("Modal Buttons")]
        [Tooltip("Triggered when Escape is pressed while this dialog is the top of the modal stack.")]
        public Button EscapeButton;
        [Tooltip("Triggered when Return/OK is pressed while this dialog is the top of the modal stack.")]
        public Button OkButton;

        [Header("Timing")]
        public float ShowHideDialogTime = 0.15f;
        public float FadeBlackTime = 0.2f;

        [Header("Focus")]
        public Selectable FocusOnShow;

        [Header("Sprite Fade")]
        public bool UseFadeSpriteRenderers;

        [Header("Extended Effects")]
        public ShowDialogEffect ShowEffect = ShowDialogEffect.Fade;
        public SlideDirection MoveDirection = SlideDirection.Down;
        [Range(0f, 1f)]
        public float StartScale = 0.5f;

        [Header("Runtime Events")]
        public UnityEvent AfterShow;
        public UnityEvent AfterHide;

        /// <summary>Fired right when Show()/Hide() is invoked, before the animation starts.</summary>
        public Action OnShow;
        public Action OnHide;

        /// <summary>One-shot callback fired when the dialog is disabled (closed), then cleared.</summary>
        public Action OnClosed;

        private Action _okAction;
        private Action _pendingHide;
        private readonly List<ScrollRect> _frozenScrollRects = new();
        private readonly Dictionary<Image, Coroutine> _overlayTweens = new();
        private readonly Dictionary<SpriteRenderer, float> _authoredSpriteAlpha = new();
        private readonly Dictionary<TMP_Text, float> _authoredTextAlpha = new();
        private readonly List<Coroutine> _contentTweens = new();
        private float _showStartsAt;

        /// <summary>
        /// Raised whenever this dialog wants the host to suppress other input/UI for the given
        /// number of seconds (roughly the show/hide animation duration). Optional — a host can
        /// forward this into its own <see cref="IUiBlocker"/>-backed blocking mechanism.
        /// </summary>
        public static event Action<float> OnBlockUiRequested;

        private List<SpriteRenderer> _childSpriteRenderers;
        private List<TMP_Text> _childTextMeshPro;
        protected CanvasGroup _canvasGroup;
        private Coroutine _activeTween;

        // Stores original positions to reset after animations
        private Vector3 _originalLocalScale;
        private Vector2 _originalAnchoredPosition;
        private RectTransform _rectTransform;

        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            _rectTransform = GetComponent<RectTransform>();
            if (_rectTransform != null)
            {
                _originalAnchoredPosition = _rectTransform.anchoredPosition;
            }
            _originalLocalScale = transform.localScale;
        }

        /// <summary>Shows this dialog after <paramref name="delay"/> seconds, blocking input meanwhile.</summary>
        public void Show(float delay) => ModalDialogStack.ShowDialog(this, delay);

        /// <summary>Shows this dialog and runs <paramref name="onOk"/> when <see cref="OkClick"/> is called.</summary>
        public void Show(Action onOk)
        {
            _okAction = onOk;
            Show();
        }

        /// <summary>Wire to the OK button of a confirmation dialog.</summary>
        public void OkClick() => _okAction?.Invoke();

        private void OnDisable()
        {
            // Disabling kills the coroutines, so the animation flags would otherwise stay set forever.
            IsPlayingShow = false;
            IsPlayingHide = false;
            _pendingHide = null;
            _activeTween = null;
            _okAction = null;
            OnShow = null;
            _overlayTweens.Clear();
            _contentTweens.Clear();
            RestoreAuthoredAlpha();
            ReleaseScrollRects();
            if (Application.isPlaying) RestoreRestState();

            var closed = OnClosed;
            OnClosed = null;
            closed?.Invoke();
        }

        // A dialog disabled mid animation (CloseModals, scene change, parent hidden) or after a fade out
        // must not stay invisible, shrunk or off screen when something enables it again.
        private bool _raycastsBlockedByHide;

        private void RestoreRaycasts()
        {
            if (!_raycastsBlockedByHide) return;
            _raycastsBlockedByHide = false;
            if (_canvasGroup != null) _canvasGroup.blocksRaycasts = true;
        }

        private void RestoreRestState()
        {
            RestoreRaycasts();
            if (_canvasGroup != null) _canvasGroup.alpha = 1;
            if (_originalLocalScale != Vector3.zero) transform.localScale = _originalLocalScale;
            if (_rectTransform != null && ShowEffect is ShowDialogEffect.Move or ShowDialogEffect.FadeAndMove)
                _rectTransform.anchoredPosition = _originalAnchoredPosition;
        }

        private void FreezeScrollRects()
        {
            ReleaseScrollRects();
            foreach (var scrollRect in GetComponentsInChildren<ScrollRect>())
            {
                if (!scrollRect.enabled) continue;
                scrollRect.enabled = false;
                _frozenScrollRects.Add(scrollRect);
            }
        }

        private void ReleaseScrollRects()
        {
            foreach (var scrollRect in _frozenScrollRects)
                if (scrollRect != null) scrollRect.enabled = true;
            _frozenScrollRects.Clear();
        }

        private CanvasGroup Group
        {
            get
            {
                // Dialogs migrated from older code may not have a CanvasGroup.
                if (_canvasGroup == null && !TryGetComponent(out _canvasGroup))
                    _canvasGroup = gameObject.AddComponent<CanvasGroup>();
                return _canvasGroup;
            }
        }

        public void OnEnable()
        {
            _childSpriteRenderers = GetComponentsInChildren<SpriteRenderer>(true).ToList();
            _childTextMeshPro = GetComponentsInChildren<TMP_Text>(true).ToList();
        }

        /// <summary>
        /// Shows this dialog, placing it on the active modal stack (ModalDialogStack).
        /// Can be called directly from Inspector UnityEvents.
        /// </summary>
        public void Show()
        {
            ModalDialogStack.ShowDialog(this);
        }

        /// <summary>
        /// Closes this dialog, removing it from the active modal stack (ModalDialogStack).
        /// Can be called directly from Inspector UnityEvents.
        /// </summary>
        public void Hide()
        {
            ModalDialogStack.CloseDialog(this);
        }

        public void ResetToDefaultTime()
        {
            ShowHideDialogTime = 0.15f;
            FadeBlackTime = 0.2f;
        }

        public void CloseDialog() => ModalDialogStack.CloseDialog(this);

        internal void RequestBlockUi(float seconds) => OnBlockUiRequested?.Invoke(seconds);

        /// <summary>True while the show animation is running.</summary>
        public bool IsPlayingShow { get; private set; }

        /// <summary>True while the hide animation is running (dialog is already removed from the modal stack).</summary>
        public bool IsPlayingHide { get; private set; }

        /// <summary>Drops a hide that is waiting for the show animation, because the dialog was reopened.</summary>
        internal bool TryCancelPendingHide()
        {
            if (!IsPlayingShow || _pendingHide == null) return false;
            _pendingHide = null;
            return true;
        }

        internal void PlayShow(float delay, Action onComplete)
        {
            IsPlayingHide = false;
            RestoreRaycasts();
            IsPlayingShow = true;
            _pendingHide = null;
            _showStartsAt = Time.unscaledTime + delay;
            StopContentTweens();
            Action onShowComplete = () =>
            {
                IsPlayingShow = false;
                ReleaseScrollRects();
                onComplete?.Invoke();

                var hide = _pendingHide;
                _pendingHide = null;
                if (hide != null) PlayHide(hide);
            };

            gameObject.SetActive(true);
            _ = Group;
            FreezeScrollRects();
            FocusOnShow?.Select();
            gameObject.SendMessage("OnShow", SendMessageOptions.DontRequireReceiver);
            OnShow?.Invoke();

            FadeInSpriteRenderers(delay);

            // For effects that move/scale the panel (Move, Scale), the Black overlay is hidden (alpha 0) and only
            // begins to appear with a quick fade once the entry animation completes —
            // prevents the overlay from shrinking/sliding along with the panel.
            bool overlayWaitsForTransform = ShowEffect == ShowDialogEffect.Move || ShowEffect == ShowDialogEffect.Scale;
            float overlayDelay = delay + (overlayWaitsForTransform ? ShowHideDialogTime : 0f);
            float overlayDuration = overlayWaitsForTransform ? Mathf.Min(FadeBlackTime, 0.1f) : FadeBlackTime;

            SetOverlayAlphaImmediate(Black, 0);
            SetOverlayAlphaImmediate(Black2, 0);
            FadeOverlay(Black, 0, BlackAlpha, overlayDuration, overlayDelay);
            FadeOverlay(Black2, 0, BlackAlpha, overlayDuration, overlayDelay);

            if (_activeTween != null) StopCoroutine(_activeTween);

            if (!isActiveAndEnabled)
            {
                RestoreRestState();
                onShowComplete();
                return;
            }

            switch (ShowEffect)
            {
                case ShowDialogEffect.Fade:
                    _activeTween = StartCoroutine(FadeInCoroutine(delay, onShowComplete));
                    break;
                case ShowDialogEffect.Move:
                    _activeTween = StartCoroutine(MoveInCoroutine(delay, onShowComplete, false));
                    break;
                case ShowDialogEffect.Scale:
                    _activeTween = StartCoroutine(ScaleInCoroutine(delay, onShowComplete, false));
                    break;
                case ShowDialogEffect.FadeAndScale:
                    _activeTween = StartCoroutine(ScaleInCoroutine(delay, onShowComplete, true));
                    break;
                case ShowDialogEffect.FadeAndMove:
                    _activeTween = StartCoroutine(MoveInCoroutine(delay, onShowComplete, true));
                    break;
            }
        }

        internal void PlayHide(Action onComplete)
        {
            // A hide requested while the show animation is still running waits for it to finish, so
            // both never fight for the same visual state and the request is not lost.
            // Still waiting for its delay: nothing is on screen yet, so drop it right away.
            if (IsPlayingShow && Time.unscaledTime < _showStartsAt)
            {
                if (_activeTween != null) StopCoroutine(_activeTween);
                IsPlayingShow = false;
                onComplete?.Invoke();
                return;
            }

            if (IsPlayingShow)
            {
                _pendingHide = onComplete;
                return;
            }

            // A second tap during the close animation must not run the button's action again.
            if (Group.blocksRaycasts)
            {
                Group.blocksRaycasts = false;
                _raycastsBlockedByHide = true;
            }
            IsPlayingShow = false;
            IsPlayingHide = true;
            Action onHideComplete = () =>
            {
                IsPlayingHide = false;
                onComplete?.Invoke();
            };

            gameObject.SendMessage("OnHide", SendMessageOptions.DontRequireReceiver);
            OnHide?.Invoke();

            if (!isActiveAndEnabled)
            {
                onHideComplete();
                return;
            }

            FadeOutSpriteRenderers();
            FadeOverlay(Black, BlackAlpha, 0, FadeBlackTime, 0);
            FadeOverlay(Black2, BlackAlpha, 0, FadeBlackTime, 0);

            if (_activeTween != null) StopCoroutine(_activeTween);

            switch (ShowEffect)
            {
                case ShowDialogEffect.Fade:
                    _activeTween = StartCoroutine(FadeOutCoroutine(onHideComplete));
                    break;
                case ShowDialogEffect.Move:
                    _activeTween = StartCoroutine(MoveOutCoroutine(onHideComplete, false));
                    break;
                case ShowDialogEffect.Scale:
                    _activeTween = StartCoroutine(ScaleOutCoroutine(onHideComplete, false));
                    break;
                case ShowDialogEffect.FadeAndScale:
                    _activeTween = StartCoroutine(ScaleOutCoroutine(onHideComplete, true));
                    break;
                case ShowDialogEffect.FadeAndMove:
                    _activeTween = StartCoroutine(MoveOutCoroutine(onHideComplete, true));
                    break;
            }
        }

        // Sprites and TMP texts do not follow the CanvasGroup: fade them from 0 up to whatever alpha
        // they were authored with, and put that alpha back when the dialog closes.
        private void FadeInSpriteRenderers(float delay)
        {
            if (!UseFadeSpriteRenderers || !isActiveAndEnabled) return;

            foreach (var sr in _childSpriteRenderers.Where(sr => sr != null))
            {
                if (!_authoredSpriteAlpha.ContainsKey(sr)) _authoredSpriteAlpha[sr] = sr.color.a;
                SetAlpha(sr, 0);
                _contentTweens.Add(StartCoroutine(FadeSpriteRoutine(sr, _authoredSpriteAlpha[sr], ShowHideDialogTime, delay)));
            }

            foreach (var tmp in _childTextMeshPro.Where(tmp => tmp != null))
            {
                if (!_authoredTextAlpha.ContainsKey(tmp)) _authoredTextAlpha[tmp] = tmp.alpha;
                tmp.alpha = 0;
                _contentTweens.Add(StartCoroutine(FadeTmpRoutine(tmp, _authoredTextAlpha[tmp], ShowHideDialogTime, delay)));
            }
        }

        private void FadeOutSpriteRenderers()
        {
            if (!UseFadeSpriteRenderers) return;
            StopContentTweens();

            foreach (var sr in _childSpriteRenderers.Where(sr => sr != null))
                _contentTweens.Add(StartCoroutine(FadeSpriteRoutine(sr, 0, ShowHideDialogTime, FadeBlackTime)));

            foreach (var tmp in _childTextMeshPro.Where(tmp => tmp != null))
                _contentTweens.Add(StartCoroutine(FadeTmpRoutine(tmp, 0, ShowHideDialogTime, FadeBlackTime)));
        }

        private void StopContentTweens()
        {
            foreach (var tween in _contentTweens)
                if (tween != null) StopCoroutine(tween);
            _contentTweens.Clear();
        }

        private void RestoreAuthoredAlpha()
        {
            foreach (var pair in _authoredSpriteAlpha)
                if (pair.Key != null) SetAlpha(pair.Key, pair.Value);
            foreach (var pair in _authoredTextAlpha)
                if (pair.Key != null) pair.Key.alpha = pair.Value;
        }

        private static void SetAlpha(SpriteRenderer sr, float alpha)
        {
            var c = sr.color;
            sr.color = new Color(c.r, c.g, c.b, alpha);
        }

        private void SetOverlayAlphaImmediate(Image overlay, float alpha)
        {
            if (overlay == null) return;
            overlay.enabled = alpha > 0f;
            var c = overlay.color;
            overlay.color = new Color(c.r, c.g, c.b, alpha);
        }

        private void FadeOverlay(Image overlay, float from, float to, float duration, float delay)
        {
            if (overlay == null) return;
            overlay.enabled = true;
            var c = overlay.color;
            // An inactive parent runs no coroutines: jump straight to the final value.
            overlay.color = new Color(c.r, c.g, c.b, isActiveAndEnabled ? from : to);
            if (!isActiveAndEnabled) return;
            if (_overlayTweens.TryGetValue(overlay, out var running) && running != null) StopCoroutine(running);
            _overlayTweens[overlay] = StartCoroutine(FadeOverlayRoutine(overlay, from, to, duration, delay));
        }

        private IEnumerator FadeOverlayRoutine(Image overlay, float from, float to, float duration, float delay)
        {
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            float t = 0;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                var c = overlay.color;
                overlay.color = new Color(c.r, c.g, c.b, Mathf.Lerp(from, to, t / duration));
                yield return null;
            }
            var final = overlay.color;
            overlay.color = new Color(final.r, final.g, final.b, to);
            if (to <= 0f) overlay.enabled = false;
        }

        private IEnumerator FadeSpriteRoutine(SpriteRenderer sr, float to, float duration, float delay)
        {
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            float from = sr.color.a;
            float t = 0;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, Mathf.Lerp(from, to, t / duration));
                yield return null;
            }
            sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, to);
        }

        private IEnumerator FadeTmpRoutine(TMP_Text tmp, float to, float duration, float delay)
        {
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            float from = tmp.color.a;
            float t = 0;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                tmp.color = new Color(tmp.color.r, tmp.color.g, tmp.color.b, Mathf.Lerp(from, to, t / duration));
                yield return null;
            }
            tmp.color = new Color(tmp.color.r, tmp.color.g, tmp.color.b, to);
        }

        // ── Fade animations ──

        private IEnumerator FadeInCoroutine(float delay, Action onComplete)
        {
            _canvasGroup.alpha = 0;
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            float t = 0;
            while (t < ShowHideDialogTime)
            {
                t += Time.unscaledDeltaTime;
                _canvasGroup.alpha = Mathf.SmoothStep(0, 1, t / ShowHideDialogTime);
                yield return null;
            }
            _canvasGroup.alpha = 1;
            onComplete?.Invoke();
        }

        private IEnumerator FadeOutCoroutine(Action onComplete)
        {
            if (FadeBlackTime > 0) yield return new WaitForSecondsRealtime(FadeBlackTime);
            float t = 0;
            while (t < ShowHideDialogTime)
            {
                t += Time.unscaledDeltaTime;
                _canvasGroup.alpha = 1 - Mathf.SmoothStep(0, 1, t / ShowHideDialogTime);
                yield return null;
            }
            _canvasGroup.alpha = 0;
            onComplete?.Invoke();
        }

        // ── Scale animations ──

        private IEnumerator ScaleInCoroutine(float delay, Action onComplete, bool alsoFade)
        {
            transform.localScale = Vector3.one * StartScale;
            _canvasGroup.alpha = alsoFade || delay > 0 ? 0 : 1;
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            if (!alsoFade) _canvasGroup.alpha = 1;

            float t = 0;
            while (t < ShowHideDialogTime)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.SmoothStep(0, 1, t / ShowHideDialogTime);
                transform.localScale = Vector3.Lerp(Vector3.one * StartScale, _originalLocalScale, p);
                if (alsoFade) _canvasGroup.alpha = p;
                yield return null;
            }
            transform.localScale = _originalLocalScale;
            if (alsoFade) _canvasGroup.alpha = 1;
            onComplete?.Invoke();
        }

        private IEnumerator ScaleOutCoroutine(Action onComplete, bool alsoFade)
        {
            if (FadeBlackTime > 0) yield return new WaitForSecondsRealtime(FadeBlackTime);
            float t = 0;
            while (t < ShowHideDialogTime)
            {
                t += Time.unscaledDeltaTime;
                float p = t / ShowHideDialogTime;
                transform.localScale = Vector3.Lerp(_originalLocalScale, Vector3.one * StartScale, Mathf.SmoothStep(0, 1, p));
                if (alsoFade) _canvasGroup.alpha = 1 - p;
                yield return null;
            }
            transform.localScale = _originalLocalScale;
            onComplete?.Invoke();
        }

        // ── Move animations ──

        private Vector2 GetMoveOffset()
        {
            var size = _rectTransform != null ? _rectTransform.rect.size : new Vector2(Screen.width, Screen.height);
            switch (MoveDirection)
            {
                case SlideDirection.Up: return Vector2.up * size.y;
                case SlideDirection.Down: return Vector2.down * size.y;
                case SlideDirection.Left: return Vector2.left * size.x;
                case SlideDirection.Right: return Vector2.right * size.x;
                default: return Vector2.down * size.y;
            }
        }

        private IEnumerator MoveInCoroutine(float delay, Action onComplete, bool alsoFade)
        {
            _canvasGroup.alpha = alsoFade || delay > 0 ? 0 : 1;
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            if (!alsoFade) _canvasGroup.alpha = 1;
            Vector2 offset = GetMoveOffset();

            if (_rectTransform != null)
            {
                _rectTransform.anchoredPosition = _originalAnchoredPosition + offset;
            }
            else
            {
                transform.position = transform.position + (Vector3)offset;
            }

            float t = 0;
            while (t < ShowHideDialogTime)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.SmoothStep(0, 1, t / ShowHideDialogTime);

                if (_rectTransform != null)
                    _rectTransform.anchoredPosition = Vector2.Lerp(_originalAnchoredPosition + offset, _originalAnchoredPosition, p);
                else
                    transform.position = Vector3.Lerp(transform.position, transform.position - (Vector3)offset * (1 - p), p);

                if (alsoFade) _canvasGroup.alpha = p;
                yield return null;
            }

            if (_rectTransform != null) _rectTransform.anchoredPosition = _originalAnchoredPosition;
            if (alsoFade) _canvasGroup.alpha = 1;
            onComplete?.Invoke();
        }

        private IEnumerator MoveOutCoroutine(Action onComplete, bool alsoFade)
        {
            if (FadeBlackTime > 0) yield return new WaitForSecondsRealtime(FadeBlackTime);
            Vector2 offset = GetMoveOffset();
            Vector3 startPos = transform.position;

            float t = 0;
            while (t < ShowHideDialogTime)
            {
                t += Time.unscaledDeltaTime;
                float p = t / ShowHideDialogTime;
                float smoothP = Mathf.SmoothStep(0, 1, p);

                if (_rectTransform != null)
                    _rectTransform.anchoredPosition = Vector2.Lerp(_originalAnchoredPosition, _originalAnchoredPosition + offset, smoothP);
                else
                    transform.position = Vector3.Lerp(startPos, startPos + (Vector3)offset, smoothP);

                if (alsoFade) _canvasGroup.alpha = 1 - p;
                yield return null;
            }

            if (_rectTransform != null) _rectTransform.anchoredPosition = _originalAnchoredPosition;
            else transform.position = startPos;

            onComplete?.Invoke();
        }
    }
}
