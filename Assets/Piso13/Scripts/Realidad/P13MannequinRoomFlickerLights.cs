using System;
using System.Collections.Generic;
using UnityEngine;

namespace Piso13.Realidad
{
    /// <summary>
    /// Controla las luminarias del techo del cuarto de maniquíes (lucesTechoCuartoManiquis):
    /// permanecen encendidas 5 segundos con intensidad suave, titilan brevemente y se apagan antes de repetir.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class P13MannequinRoomFlickerLights : MonoBehaviour
    {
        [Serializable]
        public sealed class CeilingFixture
        {
            public string Name;
            public Light LightSource;
            public Renderer EmissiveRenderer;
            public float PhaseOffset;
        }

        [Header("Luminarias del techo")]
        public List<CeilingFixture> Fixtures = new List<CeilingFixture>();

        [Header("Ciclo de intermitencia (segundos)")]
        [Min(0.5f)] public float OnDuration = 5.0f;
        [Min(0.1f)] public float FlickerOutDuration = 0.85f;
        [Min(0.2f)] public float OffDuration = 2.5f;
        [Min(0.1f)] public float FlickerInDuration = 0.55f;

        [Header("Intensidad y color (suave)")]
        [Range(0.05f, 3f)] public float MaxLightIntensity = 0.55f;
        [Range(0.1f, 5f)] public float MaxEmissionIntensity = 1.4f;
        public Color LightColor = new Color(0.86f, 0.93f, 1.0f, 1f);
        public bool SyncAllFixtures = true;
        public bool SteadyOnWhenPuzzleSolved = true;

        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock _mpb;
        float _elapsed;

        public float CurrentLevel { get; private set; } = 1f;

        void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            ApplyAll(1f);
        }

        public void ResetSession()
        {
            _elapsed = 0f;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            ApplyAll(1f);
        }

        void Update()
        {
            if (Time.timeScale <= 0f) return;
            var game = P13RealidadGame.Instance;
            if (game != null && (game.ShowModal || game.Phase == P13RealidadGame.GamePhase.Lost || game.Phase == P13RealidadGame.GamePhase.DemoEnded))
            {
                return;
            }

            if (SteadyOnWhenPuzzleSolved && game != null && game.SceneBindings != null &&
                game.SceneBindings.MannequinPuzzle != null && game.SceneBindings.MannequinPuzzle.SmokeActivated)
            {
                ApplyAll(1f);
                return;
            }

            _elapsed += Time.deltaTime;
            if (SyncAllFixtures)
            {
                float level = EvaluateCycleLevel(_elapsed);
                ApplyAll(level);
            }
            else
            {
                if (_mpb == null) _mpb = new MaterialPropertyBlock();
                for (int i = 0; i < Fixtures.Count; i++)
                {
                    var f = Fixtures[i];
                    if (f == null) continue;
                    float level = EvaluateCycleLevel(_elapsed + f.PhaseOffset);
                    if (i == 0) CurrentLevel = level;
                    ApplyFixture(f, level);
                }
            }
        }

        /// <summary>
        /// Evalúa el nivel luminoso [0..1] para un instante del ciclo:
        /// [0 .. OnDuration): encendida 5 s (con micro-variación sutil de tubo viejo).
        /// [OnDuration .. +FlickerOutDuration): titileo rápido antes de apagarse.
        /// [+FlickerOutDuration .. +OffDuration): completamente apagada.
        /// [resto]: breve titileo de reencendido.
        /// </summary>
        public float EvaluateCycleLevel(float time)
        {
            float total = OnDuration + FlickerOutDuration + OffDuration + FlickerInDuration;
            if (total <= 0.01f) return 1f;
            float t = Mathf.Repeat(Mathf.Max(0f, time), total);

            if (t < OnDuration)
            {
                // Encendida 5 s con leve vibración fluorescente
                float subtle = 0.94f + 0.06f * Mathf.Sin(t * 23f);
                return subtle;
            }
            t -= OnDuration;

            if (t < FlickerOutDuration)
            {
                float u = t / FlickerOutDuration;
                float pulse = Mathf.Sin(t * 58f) * Mathf.Cos(t * 29f);
                return pulse > (0.1f + u * 0.45f) ? (1f - u * 0.35f) : 0f;
            }
            t -= FlickerOutDuration;

            if (t < OffDuration)
            {
                return 0f;
            }
            t -= OffDuration;

            float uIn = t / FlickerInDuration;
            float pulseIn = Mathf.Sin(t * 52f);
            return pulseIn > (0.45f - uIn * 0.65f) ? Mathf.Lerp(0.35f, 1f, uIn) : 0f;
        }

        public void ApplyAll(float level)
        {
            CurrentLevel = Mathf.Clamp01(level);
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            if (Fixtures == null) return;
            for (int i = 0; i < Fixtures.Count; i++)
            {
                if (Fixtures[i] != null) ApplyFixture(Fixtures[i], CurrentLevel);
            }
        }

        void ApplyFixture(CeilingFixture fixture, float level)
        {
            if (fixture.LightSource != null)
            {
                fixture.LightSource.color = LightColor;
                fixture.LightSource.intensity = MaxLightIntensity * level;
                fixture.LightSource.enabled = level > 0.01f;
            }

            if (fixture.EmissiveRenderer != null)
            {
                fixture.EmissiveRenderer.GetPropertyBlock(_mpb);
                Color em = level > 0.01f ? (LightColor * (MaxEmissionIntensity * level)) : Color.black;
                _mpb.SetColor(EmissionColorId, em);
                fixture.EmissiveRenderer.SetPropertyBlock(_mpb);
            }
        }
    }
}
