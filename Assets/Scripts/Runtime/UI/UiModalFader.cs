using UnityEngine;

namespace WhereKingdomsGrow.Runtime.UI
{
    /// <summary>
    /// Reusable CanvasGroup fade-in helper for Vietnamese UI modals and overlays.
    /// Smoothly fades modal panels in over 0.14s unscaled time when shown while keeping
    /// raycasts and interactivity immediately active so clicks and PlayMode tests never stall.
    /// </summary>
    public sealed class UiModalFader : MonoBehaviour
    {
        public const float DefaultFadeDuration = 0.14f;

        [SerializeField] private float _fadeDuration = DefaultFadeDuration;

        private CanvasGroup _canvasGroup;
        private float _elapsed;
        private bool _isFading;

        public static UiModalFader Attach(GameObject target, float fadeDuration = DefaultFadeDuration)
        {
            if (target == null) return null;

            var fader = target.GetComponent<UiModalFader>();
            if (fader == null)
                fader = target.AddComponent<UiModalFader>();

            fader._fadeDuration = Mathf.Max(0.01f, fadeDuration);
            fader.EnsureCanvasGroup();
            return fader;
        }

        private void Awake()
        {
            EnsureCanvasGroup();
        }

        private void OnEnable()
        {
            PlayFadeIn();
        }

        private void OnDisable()
        {
            _isFading = false;
            _elapsed = 0f;
            if (_canvasGroup != null)
                _canvasGroup.alpha = 1f;
        }

        public void PlayFadeIn()
        {
            EnsureCanvasGroup();
            if (_canvasGroup == null) return;

            // Keep modal immediately interactive so rapid clicks and automated tests are never blocked
            _canvasGroup.interactable = true;
            _canvasGroup.blocksRaycasts = true;

            if (!Application.isPlaying || _fadeDuration <= 0.001f)
            {
                _canvasGroup.alpha = 1f;
                _isFading = false;
                return;
            }

            _elapsed = 0f;
            _canvasGroup.alpha = 0f;
            _isFading = true;
        }

        private void Update()
        {
            if (!_isFading || _canvasGroup == null) return;

            _elapsed += Mathf.Max(0f, Time.unscaledDeltaTime);
            float t = Mathf.Clamp01(_elapsed / _fadeDuration);
            // Smooth cubic ease-out for warm dó-paper reveal
            float inv = 1f - t;
            _canvasGroup.alpha = 1f - (inv * inv * inv);

            if (t >= 1f)
            {
                _canvasGroup.alpha = 1f;
                _isFading = false;
            }
        }

        private void EnsureCanvasGroup()
        {
            if (_canvasGroup != null) return;
            _canvasGroup = GetComponent<CanvasGroup>();
            if (_canvasGroup == null)
                _canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }
    }
}
