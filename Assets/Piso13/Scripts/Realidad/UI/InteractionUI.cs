using TMPro;
using Turno0313;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Piso13.Realidad.UI
{
    /// <summary>
    /// Panel contextual compacto de interacción (inferior central) con tecla visual adaptada al dispositivo activo.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InteractionUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private GameObject _keyBadgeRoot;
        [SerializeField] private TMP_Text _keyText;
        [SerializeField] private TMP_Text _actionText;
        [SerializeField] private RectTransform _layoutRoot;

        [Header("Animación")]
        [Min(0.01f)] [SerializeField] private float _fadeDuration = 0.15f;

        string _lastRawPrompt;
        InputPrompts.Scheme _lastScheme;
        float _targetAlpha;
        bool _initialized;

        void Awake()
        {
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
                _canvasGroup.interactable = false;
                _canvasGroup.blocksRaycasts = false;
            }
            _initialized = true;
        }

        public void SetPrompt(string rawPrompt)
        {
            if (!_initialized) Awake();
            bool hasPrompt = !string.IsNullOrEmpty(rawPrompt);
            _targetAlpha = hasPrompt ? 1f : 0f;

            var scheme = InputPrompts.Current;
            if (hasPrompt && (rawPrompt != _lastRawPrompt || scheme != _lastScheme))
            {
                _lastRawPrompt = rawPrompt;
                _lastScheme = scheme;
                ParseAndApply(rawPrompt, scheme);
            }
            else if (!hasPrompt)
            {
                _lastRawPrompt = null;
            }
        }

        public void HideImmediate()
        {
            _targetAlpha = 0f;
            _lastRawPrompt = null;
            if (_canvasGroup != null) _canvasGroup.alpha = 0f;
        }

        void Update()
        {
            if (_canvasGroup == null) return;
            if (!Mathf.Approximately(_canvasGroup.alpha, _targetAlpha))
            {
                float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, _fadeDuration);
                _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, _targetAlpha, step);
            }
        }

        void ParseAndApply(string raw, InputPrompts.Scheme scheme)
        {
            string keyLabel = null;
            string desc = raw.Trim();

            // Detectar prefijo [E], [R], [F], [V], [C] o sufijo [R]
            if (TryExtractBracketKey(desc, out string extractedKey, out string cleaned))
            {
                keyLabel = ResolveDeviceKey(extractedKey, scheme);
                desc = cleaned;
            }

            if (_keyBadgeRoot != null)
            {
                _keyBadgeRoot.SetActive(!string.IsNullOrEmpty(keyLabel));
            }
            if (_keyText != null && !string.IsNullOrEmpty(keyLabel))
            {
                _keyText.text = keyLabel;
            }
            if (_actionText != null)
            {
                _actionText.text = desc;
            }

            if (_layoutRoot != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_layoutRoot);
            }
        }

        static bool TryExtractBracketKey(string text, out string key, out string remainder)
        {
            key = null;
            remainder = text;
            int open = text.IndexOf('[');
            int close = open >= 0 ? text.IndexOf(']', open + 1) : -1;
            if (open < 0 || close <= open + 1) return false;
            string inner = text.Substring(open + 1, close - open - 1).Trim();
            if (inner.Length > 6) return false;

            key = inner.ToUpperInvariant();
            string before = text.Substring(0, open).Trim();
            string after = text.Substring(close + 1).Trim();
            remainder = string.IsNullOrEmpty(before) ? after : (string.IsNullOrEmpty(after) ? before : (before + " " + after));
            return true;
        }

        static string ResolveDeviceKey(string key, InputPrompts.Scheme scheme)
        {
            if (scheme == InputPrompts.Scheme.Keyboard)
            {
                GameInput.Enable();
                string actionName = key == "E" ? "Interact" : key == "R" ? "Report" : key == "F" ? "Flashlight" : key == "C" ? "Crouch" : key == "V" ? "Cameras" : null;
                if (actionName != null)
                {
                    foreach (var a in GameInput.Actions)
                    {
                        if (a.name == actionName && a.bindings.Count > 0)
                            return a.GetBindingDisplayString(0).ToUpperInvariant();
                    }
                }
                return key;
            }

            bool ps = scheme == InputPrompts.Scheme.PlayStation;
            switch (key)
            {
                case "E": return ps ? "X" : "A";
                case "R": return ps ? "△" : "Y";
                case "F": return ps ? "R1" : "RB";
                case "V": return ps ? "□" : "X";
                case "C": return "R3";
                default: return key;
            }
        }
    }
}
