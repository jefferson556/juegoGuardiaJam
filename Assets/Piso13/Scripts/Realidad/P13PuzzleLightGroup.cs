using System;
using UnityEngine;

namespace Piso13.Realidad
{
[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class P13PuzzleLightGroup : MonoBehaviour
    {
        [Header("Elementos luminosos (no incluir la carcasa sin máscara)")]
        [SerializeField] private Renderer[] _renderers = Array.Empty<Renderer>();
        [SerializeField] private Light[] _lights = Array.Empty<Light>();
        [Header("Ajustes de encendido")]
        [SerializeField, Min(0)] private float _emissionIntensity = 3f;
        [SerializeField, Min(0)] private float _lightIntensity = 0.6f;
        [Tooltip("Alcance real en metros; independiente del tamaño del difusor.")]
        [SerializeField, Min(0.001f)] private float _range = 2f;
        [SerializeField, Min(0)] private float _referenceRadius = 0.0242f;
        private MaterialPropertyBlock _block;
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        public bool IsLit { get; private set; }
        public Color CurrentColor { get; private set; } = Color.white;
        public Light[] Lights => _lights;
        public Renderer[] Renderers => _renderers;
        public float Range => _range;

        private void OnEnable()
        {
            SetLit(IsLit, CurrentColor);
        }

        public void SetLit(bool lit, Color color)
        {
            IsLit = lit;
            CurrentColor = color;
            if (_block == null) _block = new MaterialPropertyBlock();
            foreach (var renderer in _renderers)
            {
                if (renderer == null) continue;
                renderer.GetPropertyBlock(_block);
                _block.SetColor(EmissionColor, lit ? color * _emissionIntensity : Color.black);
                renderer.SetPropertyBlock(_block);
                _block.Clear();
            }
            foreach (var light in _lights)
            {
                if (light == null) continue;
                light.color = color;
                light.intensity = _lightIntensity;
                light.range = _range;
                light.enabled = lit;
            }
        }
        public bool HasValidReferences()
        {
            if (_renderers == null || _renderers.Length == 0 || _lights == null || _lights.Length == 0) return false;
            foreach (var r in _renderers)
            {
                if (r == null || r.sharedMaterial == null || !r.sharedMaterial.HasProperty(EmissionColor) || !r.sharedMaterial.IsKeywordEnabled("_EMISSION")) return false;
            }
            foreach (var light in _lights) if (light == null) return false;
            return true;
        }
        private void OnDrawGizmosSelected()
        {
            if (_lights == null) return;
            foreach (var light in _lights)
            {
                if (light == null) continue;
                Gizmos.color = new Color(CurrentColor.r, CurrentColor.g, CurrentColor.b, 0.4f);
                Gizmos.DrawWireSphere(light.transform.position, _range);
                Gizmos.color = Color.white;
                Gizmos.DrawWireSphere(light.transform.position, _referenceRadius);
            }
        }
    }
}
