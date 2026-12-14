using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Piso13.Realidad.UI
{
    /// <summary>
    /// Indicador minimalista de Realidad (esquina superior derecha) con barra segmentada y pulsación crítica.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RealityBarUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private TMP_Text _labelText;
        [SerializeField] private TMP_Text _percentText;
        [SerializeField] private List<Image> _segments = new List<Image>();

        [Header("Colores")]
        [SerializeField] private Color _emptySegmentColor = new Color(0.14f, 0.19f, 0.18f, 0.72f);
        [SerializeField] private float _criticalPulseSpeed = 4.2f;

        int _lastPercent = -1;
        bool _visible;

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = visible ? 1f : 0f;
                _canvasGroup.interactable = false;
                _canvasGroup.blocksRaycasts = false;
            }
        }

        public void UpdateReality(float reality0To100)
        {
            if (!_visible) return;
            float clamped = Mathf.Clamp(reality0To100, 0f, 100f);
            int pct = Mathf.CeilToInt(clamped);

            Color activeColor = pct >= 61
                ? UIAnimator.Mint
                : pct >= 31
                    ? UIAnimator.Warning
                    : UIAnimator.Danger;

            if (pct != _lastPercent)
            {
                _lastPercent = pct;
                if (_percentText != null)
                {
                    _percentText.text = pct + "%";
                    _percentText.color = activeColor;
                }
                if (_labelText != null)
                {
                    _labelText.color = pct <= 30 ? UIAnimator.Danger : UIAnimator.TextSecondary;
                }

                int count = _segments != null ? _segments.Count : 0;
                int filled = count > 0 ? Mathf.RoundToInt((clamped / 100f) * count) : 0;
                if (pct > 0 && filled == 0 && count > 0) filled = 1;

                for (int i = 0; i < count; i++)
                {
                    if (_segments[i] == null) continue;
                    _segments[i].color = i < filled ? activeColor : _emptySegmentColor;
                }
            }

            // Pulsación sutil cuando la realidad es crítica (0% a 30%)
            if (_canvasGroup != null)
            {
                if (pct <= 30)
                {
                    float pulse = 0.74f + 0.26f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * _criticalPulseSpeed));
                    _canvasGroup.alpha = pulse;
                }
                else
                {
                    _canvasGroup.alpha = 1f;
                }
            }
        }
    }
}
