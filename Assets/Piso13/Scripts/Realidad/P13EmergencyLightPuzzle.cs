using System;
using System.Collections.Generic;
using UnityEngine;

namespace Piso13.Realidad
{
    [DisallowMultipleComponent]
    public sealed class P13EmergencyLightPuzzle : MonoBehaviour
    {
        [Serializable]
        public sealed class ColorBinding
        {
            [SerializeField] private P13PuzzleColor _color;
            [Tooltip("Intercambia estos números entre colores. La secuencia siempre es 1 → 2 → 3 → 4.")]
            [SerializeField, Range(1, 4)] private int _number = 1;
            [SerializeField] private Color _lightColor = Color.white;
            [SerializeField] private P13PuzzleButton _button;
            [SerializeField] private P13PuzzleLightGroup _emergencyLight;
            [SerializeField] private P13PuzzleLightGroup _buttonLight;
            public P13PuzzleColor ColorId => _color;
            public int Number => _number;
            public Color LightColor => _lightColor;
            public P13PuzzleButton Button => _button;
            public P13PuzzleLightGroup EmergencyLight => _emergencyLight;
            public P13PuzzleLightGroup ButtonLight => _buttonLight;
        }
        [Header("Correspondencias color–número")]
        [SerializeField] private ColorBinding[] _colors = Array.Empty<ColorBinding>();
        [Header("Indicadores en orden numérico: Uno, Dos, Tres, Cuatro")]
        [SerializeField] private P13PuzzleLightGroup[] _indicators = Array.Empty<P13PuzzleLightGroup>();
        [SerializeField] private P13PuzzleLightGroup _completeIndicator;
        [SerializeField] private Color _completeColor = Color.green;
        [Header("Confirmación y puerta")]
        [SerializeField] private P13PuzzleButton _finalButton;
        [SerializeField] private P13PuzzleLightGroup _finalButtonLight;
        [SerializeField] private P13FalseDoor _door;
        [Header("Interacción")]
        [SerializeField, Min(0.1f)] private float _interactionDistance = 2f;
        [SerializeField] private LayerMask _interactionMask = Physics.DefaultRaycastLayers;
        private readonly P13PuzzleSequence _sequence = new P13PuzzleSequence();
        private bool _configurationValid;
        public int NextRequiredNumber => Mathf.Min(4, _sequence.NextRequiredNumber);
        public bool IsComplete => _sequence.IsComplete;
        public ColorBinding[] Colors => _colors;
        public P13PuzzleLightGroup[] Indicators => _indicators;
        public P13PuzzleLightGroup CompleteIndicator => _completeIndicator;
        public P13PuzzleButton FinalButton => _finalButton;
        public P13FalseDoor Door => _door;
        public float InteractionDistance => _interactionDistance;
        public bool CanInteract(P13RealidadGame game) => game != null && game.isActiveAndEnabled && game.Phase == P13RealidadGame.GamePhase.Playing && !game.CCTV && !game.ShowModal && !game.IsPlayerMovementFrozen && !game.IsPhoneCallActive && !game.IsInLocker && !game.IsRealityFrozen && Time.timeScale > 0 && (game.Menus == null || !game.Menus.Paused);

        public List<string> ValidateConfiguration()
        {
            var errors = new List<string>();
            var numbers = new List<int>();
            var colors = new HashSet<P13PuzzleColor>();
            if (_colors == null || _colors.Length != 4) errors.Add("Se requieren cuatro colores.");
            if (_colors != null) foreach (var binding in _colors)
            {
                if (binding == null) { errors.Add("Correspondencia nula."); continue; }
                numbers.Add(binding.Number);
                if (!Enum.IsDefined(typeof(P13PuzzleColor), binding.ColorId) || !colors.Add(binding.ColorId)) errors.Add("Color duplicado o inválido.");
                if (binding.Button == null || binding.Button.IsFinalButton || binding.Button.Color != binding.ColorId || binding.Button.InteractionCollider == null) errors.Add("Botón incorrecto o sin collider: " + binding.ColorId);
                if (binding.EmergencyLight == null || !binding.EmergencyLight.HasValidReferences() || binding.ButtonLight == null || !binding.ButtonLight.HasValidReferences()) errors.Add("Grupo de luz incompleto: " + binding.ColorId);
            }
            if (!P13PuzzleSequence.IsPermutation(numbers)) errors.Add("Los números deben ser una permutación única de 1, 2, 3, 4.");
            if (_indicators == null || _indicators.Length != 4) errors.Add("Faltan indicadores Uno–Cuatro.");
            else foreach (var indicator in _indicators) if (indicator == null || !indicator.HasValidReferences()) errors.Add("Indicador incompleto.");
            if (_completeIndicator == null || !_completeIndicator.HasValidReferences()) errors.Add("Falta indicador Cinco.");
            if (_finalButton == null || !_finalButton.IsFinalButton || _finalButton.InteractionCollider == null) errors.Add("Falta botón final.");
            if (_finalButtonLight == null || !_finalButtonLight.HasValidReferences()) errors.Add("Falta luz del botón final.");
            if (_door == null || !_door.IsConfigured) errors.Add("Puerta/bisagra/audio incompletos.");
            return errors;
        }
        public void ResetSession()
        {
            _configurationValid = ValidateConfiguration().Count == 0;
            ResetLightsAndSequence();
            if (_door != null) _door.ResetSession();
        }
        private void ResetLightsAndSequence()
        {
            _sequence.Reset();
            if (_colors != null) foreach (var binding in _colors)
            {
                if (binding == null) continue;
                if (binding.EmergencyLight != null) binding.EmergencyLight.SetLit(false, binding.LightColor);
                if (binding.ButtonLight != null) binding.ButtonLight.SetLit(false, binding.LightColor);
                if (binding.Number >= 1 && _indicators != null && binding.Number <= _indicators.Length && _indicators[binding.Number - 1] != null) _indicators[binding.Number - 1].SetLit(false, binding.LightColor);
            }
            if (_completeIndicator != null) _completeIndicator.SetLit(false, _completeColor);
            if (_finalButtonLight != null) _finalButtonLight.SetLit(false, Color.red);
        }
        public P13PuzzlePressResult PressColor(P13PuzzleColor color)
        {
            if (!_configurationValid) return P13PuzzlePressResult.Invalid;
            ColorBinding binding = null;
            foreach (var entry in _colors) if (entry.ColorId == color) { binding = entry; break; }
            if (binding == null) return P13PuzzlePressResult.Invalid;
            var result = _sequence.Press(binding.Number);
            if (result == P13PuzzlePressResult.Reset) ResetLightsAndSequence();
            else if (result == P13PuzzlePressResult.Accepted || result == P13PuzzlePressResult.Complete)
            {
                binding.EmergencyLight.SetLit(true, binding.LightColor);
                binding.ButtonLight.SetLit(true, binding.LightColor);
                _indicators[binding.Number - 1].SetLit(true, binding.LightColor);
                if (IsComplete)
                {
                    _completeIndicator.SetLit(true, _completeColor);
                    _finalButtonLight.SetLit(true, Color.red);
                }
            }
            return result;
        }
        public bool TryOpenDoor(P13RealidadAudio audio) => _configurationValid && IsComplete && _door != null && _door.TryOpen(audio);
        public void Tick(float deltaTime, P13RealidadGame game)
        {
            // La puerta también se pausa durante llamadas y modales aunque timeScale siga en 1.
            if (CanInteract(game) && _door != null) _door.Tick(deltaTime);
        }
        public P13PuzzleButton GetTarget(Camera camera)
        {
            if (camera == null || !isActiveAndEnabled || !_configurationValid) return null;
            var ray = new Ray(camera.transform.position, camera.transform.forward);
            if (!Physics.Raycast(ray, out var hit, _interactionDistance, _interactionMask, QueryTriggerInteraction.Collide)) return null;
            var button = hit.collider.GetComponentInParent<P13PuzzleButton>();
            if (button == null || !button.isActiveAndEnabled || button.InteractionCollider != hit.collider) return null;
            if (button == _finalButton) return button;
            foreach (var entry in _colors) if (entry.Button == button) return button;
            return null;
        }
        public bool TryInteract(P13RealidadGame game)
        {
            if (!CanInteract(game)) return false;
            var target = GetTarget(game.View);
            if (target == null) return false;
            if (!game.FourAnomaliesCompleted)
            {
                game.ShowNotification("Aún hay anomalías por reportar antes de activar este panel", 3.0f);
                return true;
            }
            if (target.IsFinalButton)
            {
                if (!IsComplete) game.ShowNotification("Debes resolver el puzzle para entrar", 2.5f);
                else if (TryOpenDoor(game.Audio)) game.OnFalseDoorOpened();
            }
            else
            {
                var result = PressColor(target.Color);
                if (result == P13PuzzlePressResult.Reset)
                {
                    game.ShowNotification("Secuencia incorrecta. Las luces se reiniciaron.", 2f);
                    if (game.Enemy != null) game.Enemy.OnPuzzleLightError(game.PlayerPosition);
                }
                else if (result == P13PuzzlePressResult.Complete) game.ShowNotification("Luces completas. Pulsa el botón rojo del panel.", 3f);
            }
            return true; // También consumir pulsaciones incorrectas o bloqueadas.
        }
        public string GetPrompt(P13RealidadGame game)
        {
            if (!CanInteract(game)) return null;
            var target = GetTarget(game.View);
            if (target == null) return null;
            if (!game.FourAnomaliesCompleted) return "Aún hay anomalías por reportar antes de activar este panel";
            if (target.IsFinalButton) return !IsComplete ? "Debes resolver el puzzle para entrar" : (_door.IsOpen || _door.IsOpening ? "Puerta falsa activada" : "[E] Abrir puerta falsa");
            if (IsComplete) return "Luces completas";
            switch (target.Color)
            {
                case P13PuzzleColor.Azul: return "[E] Pulsar botón azul";
                case P13PuzzleColor.Rojo: return "[E] Pulsar botón rojo";
                case P13PuzzleColor.Amarillo: return "[E] Pulsar botón amarillo";
                default: return "[E] Pulsar botón verde";
            }
        }
    }
}
