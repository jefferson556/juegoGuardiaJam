using System.Collections.Generic;
using TMPro;
using Turno0313;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Piso13.Realidad.UI
{
    /// <summary>
    /// Controlador principal del HUD uGUI/TextMeshPro para PISO 13.
    /// Lee únicamente estado público de P13RealidadGame sin modificar ninguna mecánica ni IA.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HUDController : MonoBehaviour
    {
        [Header("Conexión con el juego")]
        [SerializeField] private P13RealidadGame _game;
        [SerializeField] private int _floorNumber = 13;

        [Header("Grupos principales")]
        [SerializeField] private CanvasGroup _hudRootGroup;
        [SerializeField] private GameObject _reticleObject;

        [Header("Superior Izquierda: Reloj, Piso y Anomalías")]
        [SerializeField] private TMP_Text _clockText;
        [SerializeField] private TMP_Text _floorText;
        [SerializeField] private TMP_Text _anomalyCounterText;
        [SerializeField] private List<Image> _anomalyPips = new List<Image>();
        [SerializeField] private Color _emptyPipColor = new Color(0.16f, 0.22f, 0.21f, 0.85f);

        [Header("Módulos")]
        [SerializeField] private RealityBarUI _realityBar;
        [SerializeField] private InteractionUI _interactionUI;
        [SerializeField] private NotificationUI _notificationUI;
        [SerializeField] private RadioMessageUI _radioMessageUI;
        [SerializeField] private RoundIntroUI _roundIntroUI;
        [SerializeField] private ControlsLegendUI _controlsLegendUI;
        [SerializeField] private CanvasGroup _skipCallGroup;
        [SerializeField] private Button _skipCallButton;

        int _lastMinute = -1;
        int _lastFound = -1;
        int _lastTotal = -1;
        bool _hadInitialRadio;
        bool _wasModalDismissed;
        P13RealidadGame.GamePhase _lastPhase = P13RealidadGame.GamePhase.Playing;

        public RealityBarUI RealityBar => _realityBar;
        public InteractionUI Interaction => _interactionUI;
        public NotificationUI Notifications => _notificationUI;
        public RadioMessageUI Radio => _radioMessageUI;
        public RoundIntroUI RoundIntro => _roundIntroUI;
        public ControlsLegendUI ControlsLegend => _controlsLegendUI;

        int language = -1;
        readonly Dictionary<TMP_Text, string> staticLabels = new Dictionary<TMP_Text, string>();
        static TMP_FontAsset international;
        void Awake()
        {
            // Only touch scene instances. Never edit the serialized TMP fallback assets.
            if (!international) international = TMP_FontAsset.CreateFontAsset(DemoLanguage.Font);
            foreach (var label in GetComponentsInChildren<TMP_Text>(true))
            {
                if (label.text == "CONTROLES" || label.text == "ESPACIO" || label.text == "Omitir llamada" ||
                    label.text == "SEGURIDAD / TURNO NOCTURNO" || label.text == "REALIDAD")
                    staticLabels[label] = label.text;
                label.font = international;
            }
        }

        void OnEnable()
        {
            ResolveGame();
            if (_skipCallButton != null)
            {
                _skipCallButton.onClick.RemoveListener(HandleSkipCallClicked);
                _skipCallButton.onClick.AddListener(HandleSkipCallClicked);
            }
            if (_game != null && _game.UI != null)
            {
                _game.UI.UseModernUGUI = true;
            }
        }

        void HandleSkipCallClicked()
        {
            if (_game != null && _game.VintagePhone != null)
            {
                _game.VintagePhone.SkipCall();
            }
        }

        void OnDisable()
        {
            if (_game != null && _game.UI != null)
            {
                _game.UI.UseModernUGUI = false;
            }
        }

        void ResolveGame()
        {
            if (_game == null) _game = P13RealidadGame.Instance;
            if (_game == null) _game = FindFirstObjectByType<P13RealidadGame>();
            if (_game != null && _roundIntroUI != null)
            {
                _roundIntroUI.Bind(_game);
            }
        }

        void Update()
        {
            if (_game == null)
            {
                ResolveGame();
                if (_game == null) return;
            }

            if (_game.UI != null && !_game.UI.UseModernUGUI)
            {
                _game.UI.UseModernUGUI = true;
            }

            if (language != DemoSettings.Current.language)
            {
                language = DemoSettings.Current.language;
                _lastFound = _lastMinute = -1;
                foreach (var pair in staticLabels) if (pair.Key) pair.Key.text = DemoLanguage.T(pair.Value);
            }
            bool circuitOpen = _game.Gdd != null && _game.Gdd.CircuitOpen;
            bool isPlaying = _game.Phase == P13RealidadGame.GamePhase.Playing;
            bool showRoundIntro = isPlaying && _game.ShowModal && !circuitOpen && !_game.CCTV;
            bool showHud = isPlaying && _game.Access?.Travelling != true && !_game.ShowModal && !_game.CCTV && !circuitOpen;

            // Detectar reinicio de sesión (GameTime vuelve a ~0)
            if (_lastPhase != _game.Phase && _game.Phase == P13RealidadGame.GamePhase.Playing)
            {
                ResetSessionVisuals();
            }
            _lastPhase = _game.Phase;

            var ending = _game.Menus != null ? _game.Menus.Ending : null;
            int found = ending != null ? ending.Found : 0;
            int total = ending != null ? Mathf.Max(1, ending.Total) : 4;

            if (_roundIntroUI != null)
            {
                _roundIntroUI.UpdateState(showRoundIntro, _floorNumber, total);
            }

            if (_hudRootGroup != null)
            {
                _hudRootGroup.alpha = showHud ? 1f : 0f;
                _hudRootGroup.interactable = false;
                _hudRootGroup.blocksRaycasts = false;
            }

            if (_controlsLegendUI != null)
            {
                _controlsLegendUI.SetHudActive(showHud);
            }

            if (!showHud)
            {
                if (_interactionUI != null) _interactionUI.HideImmediate();
                return;
            }

            if (_reticleObject != null)
            {
                _reticleObject.SetActive(!_game.IsInLocker && !_game.IsPhoneCallActive);
            }

            UpdateTopLeft(found, total);

            if (_realityBar != null)
            {
                _realityBar.SetVisible(_game.ModalDismissed);
                if (_game.ModalDismissed)
                {
                    _realityBar.UpdateReality(_game.Reality);
                }
            }

            if (_interactionUI != null)
            {
                _interactionUI.SetPrompt(LocalizedPrompt(_game.CurrentInteractionPrompt));
            }

            if (_notificationUI != null)
            {
                if (!string.IsNullOrEmpty(_game.NotificationMessage))
                {
                    _notificationUI.EnqueueFromGameMessage(_game.NotificationMessage);
                }
                else
                {
                    _notificationUI.ClearLastRawTracker();
                }
            }

            UpdateNarrativeRadio();
            UpdateSkipCallUI();
        }

        static string LocalizedPrompt(string prompt)
        {
            const string report = ": ¿Deseas reportar que encontraste una anomalía? [R]";
            if (DemoSettings.Current.language != 0 && !string.IsNullOrEmpty(prompt) && prompt.EndsWith(report, System.StringComparison.Ordinal))
                return "[R] " + DemoLanguage.T(prompt.Substring(0, prompt.Length - report.Length)) + " · " + DemoLanguage.T("Reportar anomalía");
            if (!string.IsNullOrEmpty(prompt) && (prompt.StartsWith("[E] Abrir · ") || prompt.StartsWith("[E] Cerrar · ")))
            {
                int separator = prompt.IndexOf(" · ", System.StringComparison.Ordinal);
                return DemoLanguage.T(prompt.Substring(0, separator)) + prompt.Substring(separator);
            }
            return DemoLanguage.T(prompt);
        }

        void UpdateSkipCallUI()
        {
            bool canSkip = _game != null && _game.VintagePhone != null && _game.VintagePhone.CanSkipCall;
            if (_skipCallGroup != null)
            {
                _skipCallGroup.alpha = canSkip ? 1f : 0f;
                _skipCallGroup.interactable = canSkip;
                _skipCallGroup.blocksRaycasts = canSkip;
            }
            if (canSkip)
            {
                var kb = Keyboard.current;
                var gp = Gamepad.current;
                bool skipKey = (kb != null && kb.spaceKey.wasPressedThisFrame) ||
                               (gp != null && gp.buttonSouth.wasPressedThisFrame);
                if (skipKey)
                {
                    _game.VintagePhone.SkipCall();
                }
            }
        }

        void UpdateTopLeft(int found, int total)
        {
            int floor = _game.Access?.Floor ?? 13;
            if (_game.Minute != _lastMinute || _floorNumber != floor)
            {
                _floorNumber = floor;
                _lastMinute = _game.Minute;
                int hour = (_game.Minute / 60) % 24;
                int minute = _game.Minute % 60;
                if (_clockText != null) _clockText.text = string.Format("{0:00}:{1:00}", hour, minute);
                if (_floorText != null) _floorText.text = string.Format(DemoLanguage.T("PISO {0}"), _floorNumber);
            }

            if (found != _lastFound || total != _lastTotal)
            {
                _lastFound = found;
                _lastTotal = total;
                if (_anomalyCounterText != null)
                {
                    _anomalyCounterText.text = DemoLanguage.T("Anomalías") + $" {found}/{total}";
                }
                if (_anomalyPips != null)
                {
                    for (int i = 0; i < _anomalyPips.Count; i++)
                    {
                        var pip = _anomalyPips[i];
                        if (pip == null) continue;
                        bool inRange = i < total;
                        pip.gameObject.SetActive(inRange);
                        if (inRange)
                        {
                            pip.color = i < found ? UIAnimator.Mint : _emptyPipColor;
                        }
                    }
                }
            }
        }

        void UpdateNarrativeRadio()
        {
            if (_radioMessageUI == null) return;

            // Mensaje narrativo inicial existente: solo aparece una vez que recoge la linterna
            if (!_hadInitialRadio && _game.HasFlashlight && !_game.ModalDismissed)
            {
                _hadInitialRadio = true;
                _radioMessageUI.ShowMessage(
                    "CENTRAL",
                    "Algo no parece normal, busca lo que no encaja. Revisa las cámaras de vez en cuando si no encuentras nada raro.",
                    UIAnimator.Mint);
            }

            // Mensaje narrativo existente al cerrar la advertencia
            if (!_wasModalDismissed && _game.ModalDismissed)
            {
                _wasModalDismissed = true;
                _radioMessageUI.ShowMessage(
                    "CENTRAL",
                    "Busca lo que no encaja, él se ha empezado a mover. Si no te das prisa te encontrará.",
                    UIAnimator.Warning);
            }
        }

        public void ResetSessionVisuals()
        {
            _lastMinute = -1;
            _lastFound = -1;
            _lastTotal = -1;
            _hadInitialRadio = false;
            _wasModalDismissed = false;
            if (_notificationUI != null) _notificationUI.ClearAll();
            if (_radioMessageUI != null) _radioMessageUI.HideImmediate();
            if (_interactionUI != null) _interactionUI.HideImmediate();
            if (_controlsLegendUI != null) _controlsLegendUI.SetExpanded(false);
        }
    }
}
