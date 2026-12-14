using TMPro;
using Turno0313;
using UnityEngine;
using UnityEngine.UI;

namespace Piso13.Realidad.UI
{
    /// <summary>
    /// Panel lateral izquierdo de inicio de ronda / advertencia que deja ver parcialmente el escenario.
    /// Mantiene el flujo actual de pausa y continuación mediante Game.DismissModal().
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoundIntroUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private TMP_Text _headerText;
        [SerializeField] private TMP_Text _floorTitleText;
        [SerializeField] private TMP_Text _objectiveText;
        [SerializeField] private TMP_Text _subObjectiveText;
        [SerializeField] private TMP_Text _warningText;
        [SerializeField] private Button _startButton;
        [SerializeField] private TMP_Text _startButtonText;

        P13RealidadGame _game;
        bool _isVisible;
        InputPrompts.Scheme _lastScheme;

        public bool IsVisible => _isVisible;

        void Awake()
        {
            if (_startButton != null)
            {
                _startButton.onClick.RemoveListener(HandleStartClicked);
                _startButton.onClick.AddListener(HandleStartClicked);
            }
            SetVisibleImmediate(false);
        }

        public void Bind(P13RealidadGame game)
        {
            _game = game;
        }

        public void UpdateState(bool shouldShow, int floorNumber, int totalAnomalies)
        {
            if (shouldShow != _isVisible)
            {
                SetVisibleImmediate(shouldShow);
            }

            if (!shouldShow) return;

            if (_floorTitleText != null)
                _floorTitleText.text = $"Ronda del piso {floorNumber}";

            if (_objectiveText != null)
                _objectiveText.text = $"Encuentra y reporta {totalAnomalies} anomalías.";

            var scheme = InputPrompts.Current;
            if (_startButtonText != null && (scheme != _lastScheme || string.IsNullOrEmpty(_startButtonText.text)))
            {
                _lastScheme = scheme;
                string key = scheme == InputPrompts.Scheme.Keyboard ? "[E]" : (scheme == InputPrompts.Scheme.PlayStation ? "[X]" : "[A]");
                _startButtonText.text = $"{key} Iniciar ronda";
            }
        }

        void SetVisibleImmediate(bool visible)
        {
            _isVisible = visible;
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = visible ? 1f : 0f;
                _canvasGroup.interactable = visible;
                _canvasGroup.blocksRaycasts = visible;
            }
        }

        void HandleStartClicked()
        {
            if (_game != null && _game.ShowModal)
            {
                _game.DismissModal();
            }
        }
    }
}
