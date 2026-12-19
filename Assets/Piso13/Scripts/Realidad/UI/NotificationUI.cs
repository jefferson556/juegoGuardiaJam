using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Turno0313;
using UnityEngine;
using UnityEngine.UI;

namespace Piso13.Realidad.UI
{
    public enum NotificationKind
    {
        Info,
        Success,
        Warning,
        Error
    }

    /// <summary>
    /// Sistema reutilizable de notificaciones temporales con cola (superior central) para evitar superposiciones.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NotificationUI : MonoBehaviour
    {
        struct Entry
        {
            public string Title;
            public string Description;
            public NotificationKind Kind;
            public float Duration;
        }

        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private RectTransform _panelRect;
        [SerializeField] private Image _iconImage;
        [SerializeField] private Image _accentBar;
        [SerializeField] private TMP_Text _titleText;
        [SerializeField] private TMP_Text _descriptionText;

        [Header("Iconos por tipo")]
        [SerializeField] private Sprite _infoIcon;
        [SerializeField] private Sprite _successIcon;
        [SerializeField] private Sprite _warningIcon;
        [SerializeField] private Sprite _errorIcon;

        [Header("Animación")]
        [SerializeField] private float _slideOffsetY = 25f;
        [SerializeField] private float _fadeInDuration = 0.25f;
        [SerializeField] private float _defaultStayDuration = 3.5f;
        [SerializeField] private float _fadeOutDuration = 0.30f;

        readonly Queue<Entry> _queue = new Queue<Entry>();
        Coroutine _runner;
        Vector2 _restPosition;
        bool _capturedRest;
        string _lastEnqueuedRaw;

        public int QueuedCount => _queue.Count;
        public bool IsShowing => _runner != null;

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

        public void EnqueueFromGameMessage(string rawMessage)
        {
            if (string.IsNullOrEmpty(rawMessage) || rawMessage == _lastEnqueuedRaw) return;
            _lastEnqueuedRaw = rawMessage;

            ClassifyMessage(rawMessage, out string title, out string desc, out NotificationKind kind);
            Enqueue(title, desc, kind, _defaultStayDuration);
        }

        public void ClearLastRawTracker()
        {
            _lastEnqueuedRaw = null;
        }

        public void Enqueue(string title, string description, NotificationKind kind = NotificationKind.Info, float duration = 3.5f)
        {
            _queue.Enqueue(new Entry
            {
                Title = string.IsNullOrEmpty(title) ? "AVISO" : title.ToUpperInvariant(),
                Description = description ?? "",
                Kind = kind,
                Duration = Mathf.Clamp(duration, 2.0f, 5.0f)
            });

            if (_runner == null && isActiveAndEnabled)
            {
                _runner = StartCoroutine(ProcessQueue());
            }
        }

        public void ClearAll()
        {
            _queue.Clear();
            _lastEnqueuedRaw = null;
            if (_runner != null)
            {
                StopCoroutine(_runner);
                _runner = null;
            }
            if (_canvasGroup != null) _canvasGroup.alpha = 0f;
        }

        IEnumerator ProcessQueue()
        {
            CaptureRest();
            while (_queue.Count > 0)
            {
                var item = _queue.Dequeue();
                ApplyVisual(item);

                Vector2 startPos = _restPosition + new Vector2(0f, _slideOffsetY);
                yield return UIAnimator.SlideAndFade(_canvasGroup, _panelRect, startPos, _restPosition, 0f, 1f, _fadeInDuration);

                float stay = item.Duration;
                while (stay > 0f)
                {
                    stay -= Time.unscaledDeltaTime;
                    yield return null;
                }

                yield return UIAnimator.FadeTo(_canvasGroup, 0f, _fadeOutDuration);
            }
            _runner = null;
        }

        void ApplyVisual(Entry entry)
        {
            Color accent;
            Sprite icon;
            switch (entry.Kind)
            {
                case NotificationKind.Success:
                    accent = UIAnimator.Mint;
                    icon = _successIcon != null ? _successIcon : _infoIcon;
                    break;
                case NotificationKind.Warning:
                    accent = UIAnimator.Warning;
                    icon = _warningIcon != null ? _warningIcon : _infoIcon;
                    break;
                case NotificationKind.Error:
                    accent = UIAnimator.Danger;
                    icon = _errorIcon != null ? _errorIcon : _warningIcon;
                    break;
                default:
                    accent = UIAnimator.TextPrimary;
                    icon = _infoIcon;
                    break;
            }

            if (_iconImage != null)
            {
                _iconImage.sprite = icon;
                _iconImage.color = accent;
            }
            if (_accentBar != null) _accentBar.color = accent;
            if (_titleText != null)
            {
                _titleText.text = DemoLanguage.T(entry.Title);
                _titleText.color = accent;
            }
            if (_descriptionText != null)
            {
                _descriptionText.text = DescriptionText(entry.Description);
                _descriptionText.color = UIAnimator.TextPrimary;
            }
        }

        // Keep classification in the original language so warning colors and icons
        // never depend on a translation. Localize the visible text at display time.
        static string DescriptionText(string text)
        {
            if (text == "Debo recoger mi linterna para empezar el turno" ||
                text == "Creo que debería revisar las cámaras, tal vez encuentre algo.")
                return DemoLanguage.Narrative(text);
            if (DemoSettings.Current.language == 0) return text;

            const string reward = " (+10% Realidad)";
            if (text.EndsWith(reward, System.StringComparison.Ordinal))
                return DemoLanguage.T(text.Substring(0, text.Length - reward.Length)) + " (+10% " + DemoLanguage.T("Realidad") + ")";
            if (text.StartsWith("FALSA ALARMA:", System.StringComparison.Ordinal))
            {
                int end = text.IndexOf(" no es una anomalía", System.StringComparison.Ordinal);
                string subject = end > "FALSA ALARMA: ".Length ? text.Substring("FALSA ALARMA: ".Length, end - "FALSA ALARMA: ".Length) : "";
                if (subject == "El teléfono vintage") subject = "Teléfono Vintage";
                if (subject == "La cafetera") subject = "Cafetera";
                string label = subject.Length == 0 ? "" : " · " + DemoLanguage.T(subject);
                int value = text.LastIndexOf("Realidad: ", System.StringComparison.Ordinal);
                string remaining = value >= 0 ? " · " + text.Substring(value + "Realidad: ".Length).TrimEnd(')') : "";
                return DemoLanguage.T("FALSA ALARMA") + label + " (-10% " + DemoLanguage.T("Realidad") + remaining + ")";
            }
            const string wait = "No puedes reportar todavía. Debes inspeccionar la zona (";
            if (text.StartsWith(wait, System.StringComparison.Ordinal) && text.EndsWith("s)", System.StringComparison.Ordinal))
                return string.Format(DemoLanguage.T(wait + "{0}s)"), text.Substring(wait.Length, text.Length - wait.Length - 2));
            return DemoLanguage.T(text);
        }

        static void ClassifyMessage(string raw, out string title, out string description, out NotificationKind kind)
        {
            string upper = raw.ToUpperInvariant();
            if (upper.Contains("ANOMALÍA ENCONTRADA") || upper.Contains("ANOMALIA ENCONTRADA"))
            {
                title = "ANOMALÍA CONFIRMADA";
                int colon = raw.IndexOf(':');
                description = colon >= 0 && colon + 1 < raw.Length ? raw.Substring(colon + 1).Trim() : "Registro actualizado.";
                kind = NotificationKind.Success;
                return;
            }
            if (upper.Contains("NUEVO LUGAR") || upper.Contains("PUERTA") || upper.Contains("LUCES COMPLETAS"))
            {
                title = "NUEVO ACCESO DISPONIBLE";
                description = raw;
                kind = NotificationKind.Success;
                return;
            }
            if (upper.Contains("FALSA ALARMA") || upper.Contains("SECUENCIA INCORRECTA") || upper.Contains("NO NECESITA ESE OBJETO"))
            {
                title = upper.Contains("FALSA ALARMA") ? "REPORTE INCORRECTO" : "ERROR DE OPERACIÓN";
                description = raw;
                kind = NotificationKind.Error;
                return;
            }
            if (upper.Contains("DEJAR EL OBJETO") || upper.Contains("RESOLVER EL PUZZLE") || upper.Contains("AÚN HAY ANOMALÍAS") || upper.Contains("DEMASIADO LEJOS") || upper.Contains("MÁSCARA SOLO") || upper.Contains("SOLO PUEDE COLOCARSE"))
            {
                title = "ADVERTENCIA";
                description = raw;
                kind = NotificationKind.Warning;
                return;
            }

            title = "AVISO DE SEGURIDAD";
            description = raw;
            kind = NotificationKind.Info;
        }
    }
}
