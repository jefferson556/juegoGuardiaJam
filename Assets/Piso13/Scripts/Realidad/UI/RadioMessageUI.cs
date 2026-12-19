using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Piso13.Realidad.UI
{
    /// <summary>
    /// Comunicaciones de radio y mensajes narrativos (inferior central, encima del panel de interacción).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RadioMessageUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private RectTransform _panelRect;
        [SerializeField] private Image _iconImage;
        [SerializeField] private TMP_Text _senderText;
        [SerializeField] private TMP_Text _messageText;
        [SerializeField] private AudioSource _audioSource;

        [Header("Configuración")]
        [SerializeField] private float _fadeInDuration = 0.25f;
        [SerializeField] private float _fadeOutDuration = 0.35f;
        [SerializeField] private float _minDuration = 4.0f;
        [SerializeField] private float _secondsPerCharacter = 0.045f;
        [SerializeField] private float _maxDuration = 9.0f;

        Coroutine _activeRoutine;
        Vector2 _restPosition;
        bool _capturedRest;

        public bool IsShowing => _activeRoutine != null;

        void Awake()
        {
            CaptureRest();
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
                _canvasGroup.interactable = false;
                _canvasGroup.blocksRaycasts = false;
            }
        }

        void CaptureRest()
        {
            if (_capturedRest || _panelRect == null) return;
            _restPosition = _panelRect.anchoredPosition;
            _capturedRest = true;
        }

        public void ShowMessage(string sender, string message, Color? senderColor = null, float durationOverride = -1f, AudioClip clip = null)
        {
            if (string.IsNullOrEmpty(message)) return;
            CaptureRest();

            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }

            sender = Turno0313.DemoLanguage.Narrative(sender);
            message = Turno0313.DemoLanguage.Narrative(message);
            Color accent = senderColor ?? UIAnimator.Mint;
            if (_senderText != null)
            {
                _senderText.text = string.IsNullOrEmpty(sender) ? "CENTRAL" : sender.ToUpperInvariant();
                _senderText.color = accent;
            }
            if (_iconImage != null) _iconImage.color = accent;
            if (_messageText != null)
            {
                _messageText.text = message;
                _messageText.color = UIAnimator.TextPrimary;
            }
            if (clip != null && _audioSource != null)
            {
                _audioSource.PlayOneShot(clip, 0.75f);
            }

            float stay = durationOverride > 0f
                ? durationOverride
                : Mathf.Clamp(_minDuration + message.Length * _secondsPerCharacter, _minDuration, _maxDuration);

            if (isActiveAndEnabled)
            {
                _activeRoutine = StartCoroutine(ShowRoutine(stay));
            }
        }

        public void HideImmediate()
        {
            if (_activeRoutine != null)
            {
                StopCoroutine(_activeRoutine);
                _activeRoutine = null;
            }
            if (_canvasGroup != null) _canvasGroup.alpha = 0f;
        }

        IEnumerator ShowRoutine(float stayDuration)
        {
            Vector2 startPos = _restPosition - new Vector2(0f, 14f);
            yield return UIAnimator.SlideAndFade(_canvasGroup, _panelRect, startPos, _restPosition, 0f, 1f, _fadeInDuration);

            float elapsed = 0f;
            while (elapsed < stayDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            yield return UIAnimator.FadeTo(_canvasGroup, 0f, _fadeOutDuration);
            _activeRoutine = null;
        }
    }
}
