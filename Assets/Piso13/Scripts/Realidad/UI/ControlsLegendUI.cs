using TMPro;
using Turno0313;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Piso13.Realidad.UI
{
    /// <summary>
    /// Indicador inferior izquierdo ([TAB] Ver botones) y panel desplegable de controles
    /// con el mismo fondo verde vintage del HUD.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ControlsLegendUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _legendPanelGroup;
        [SerializeField] private TMP_Text _hintLabelText;
        [SerializeField] private TMP_Text _hintKeyText;
        [SerializeField] private TMP_Text _controlsListText;
        [Min(0.05f)] [SerializeField] private float _fadeDuration = 0.18f;

        bool _isExpanded;
        bool _canToggle;
        int language = -1;
        InputPrompts.Scheme _lastScheme = (InputPrompts.Scheme)(-1);

        public bool IsExpanded => _isExpanded;

        void Awake()
        {
            if (_legendPanelGroup != null)
            {
                _legendPanelGroup.alpha = 0f;
                _legendPanelGroup.interactable = false;
                _legendPanelGroup.blocksRaycasts = false;
            }
            RefreshTexts();
        }

        public void SetHudActive(bool active)
        {
            _canToggle = active;
            if (!active)
            {
                _isExpanded = false;
                if (_legendPanelGroup != null) _legendPanelGroup.alpha = 0f;
            }
        }

        public void SetExpanded(bool expanded)
        {
            _isExpanded = expanded;
            RefreshTexts();
        }

        void Update()
        {
            if (_canToggle && WasTogglePressed())
            {
                _isExpanded = !_isExpanded;
                RefreshTexts();
            }

            if (InputPrompts.Current != _lastScheme || language != DemoSettings.Current.language)
            {
                RefreshTexts();
            }

            if (_legendPanelGroup != null)
            {
                float target = (_canToggle && _isExpanded) ? 1f : 0f;
                if (!Mathf.Approximately(_legendPanelGroup.alpha, target))
                {
                    float step = Time.unscaledDeltaTime / Mathf.Max(0.05f, _fadeDuration);
                    _legendPanelGroup.alpha = Mathf.MoveTowards(_legendPanelGroup.alpha, target, step);
                }
            }
        }

        static bool WasTogglePressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.bKey.wasPressedThisFrame) return true;
            var gp = Gamepad.current;
            if (gp != null && gp.dpad.down.wasPressedThisFrame) return true;
            return false;
        }

        void RefreshTexts()
        {
            var scheme = InputPrompts.Current;
            _lastScheme = scheme;
            language = DemoSettings.Current.language;

            if (_hintKeyText != null)
            {
                _hintKeyText.text = scheme == InputPrompts.Scheme.Keyboard ? "B" : "↓";
            }
            if (_hintLabelText != null)
            {
                _hintLabelText.text = DemoLanguage.T(_isExpanded ? "Ocultar botones" : "Ver botones");
            }
            if (_controlsListText != null)
            {
                string kInteract = KeyFor("Interact", "E", "A", "X", scheme);
                string kReport = KeyFor("Report", "R", "Y", "△", scheme);
                string kFlash = KeyFor("Flashlight", "F", "RB", "R1", scheme);
                string kCrouch = KeyFor("Crouch", "C", "R3", "R3", scheme);
                string kCam = KeyFor("Cameras", "V", "X", "□", scheme);
                string kNotes = KeyFor("Notes", "TAB", "VISTA", "CREATE", scheme);
                string kPause = scheme == InputPrompts.Scheme.Keyboard ? "ESC" : (scheme == InputPrompts.Scheme.PlayStation ? "OPTIONS" : "MENÚ");

                _controlsListText.text =
                    $"<color=#78D9B5><b>[{kInteract}]</b></color>  {DemoLanguage.T("Interactuar / Puerta / Casillero")}\n" +
                    $"<color=#78D9B5><b>[{kReport}]</b></color>  {DemoLanguage.T("Reportar anomalía")}\n" +
                    $"<color=#78D9B5><b>[{kFlash}]</b></color>  {DemoLanguage.T("Linterna")}\n" +
                    $"<color=#78D9B5><b>[{kCrouch}]</b></color>  {DemoLanguage.T("Agacharse")}\n" +
                    $"<color=#78D9B5><b>[{kCam}]</b></color>  {DemoLanguage.T("Cámaras CCTV")}\n" +
                    $"<color=#78D9B5><b>[{kNotes}]</b></color>  {DemoLanguage.T("Libreta")}\n" +
                    $"<color=#78D9B5><b>[{kPause}]</b></color>  {DemoLanguage.T("Pausa")}";
            }
        }

        static string KeyFor(string actionName, string kbFallback, string xbox, string ps, InputPrompts.Scheme scheme)
        {
            if (scheme == InputPrompts.Scheme.Keyboard)
            {
                GameInput.Enable();
                foreach (var a in GameInput.Actions)
                {
                    if (a.name == actionName && a.bindings.Count > 0)
                        return a.GetBindingDisplayString(0).ToUpperInvariant();
                }
                return kbFallback;
            }
            return scheme == InputPrompts.Scheme.PlayStation ? ps : xbox;
        }
    }
}
