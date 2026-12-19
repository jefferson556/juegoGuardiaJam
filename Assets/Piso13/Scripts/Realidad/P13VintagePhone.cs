using System.Collections;
using UnityEngine;

namespace Piso13.Realidad
{
    /// <summary>
    /// Gestiona la lógica del teléfono vintage rojo:
    /// - Timbrado por proximidad al escritorio.
    /// - Interacción para contestar con tecla [E].
    /// - Secuencia de llamada: voz-llamada -> spawn reloj pentagrama + cuelga-telefono.
    /// - Inmovilización y ocultamiento de mano durante la llamada.
    /// </summary>
    public sealed class P13VintagePhone : MonoBehaviour
    {
        [Header("Referencias")]
        public P13RealidadGame Game;

        [Header("Distancias de Proximidad")]
        public float ProximityDistance = 1.35f;
        public float ExitDistance = 1.9f;

        [Header("Clips de Audio")]
        public AudioClip RingClip;
        public AudioClip VoiceClip;
        public AudioClip HangupClip;
        public AudioClip VoiceElenaFinalClip;

        [SerializeField] private AudioSource ringSource;
        [SerializeField] private AudioSource callSource;

        public void ResetSession()
        {
            StopAllCoroutines();
            SetupAudioSources();
            hasAnswered = false; isRinging = false; isCallInProgress = false; isEndingCall = false; IsReported = false;
            ringSource.Stop(); callSource.Stop();
        }

        private bool hasAnswered = false;
        private bool isRinging = false;
        private bool isCallInProgress = false;
        private bool isEndingCall = false;

        [Header("Reporte de Falsa Anomalía")]
        public float MaxReportDistance = 2.5f;
        public float FalseAlarmPenalty = 10f;
        public bool IsReported { get; private set; } = false;

        public bool HasAnswered => hasAnswered;
        public bool IsRinging => isRinging;
        public bool IsCallInProgress => isCallInProgress;
        public bool IsEndingCall => isEndingCall;
        public bool CanAnswer => isRinging && !isCallInProgress && (!hasAnswered || isEndingCall);
        public bool CanReport => hasAnswered && !isCallInProgress && !IsReported && !isEndingCall;

        void Awake()
        {
            SetupAudioSources();
        }

        public void SetupAudioSources()
        {
            if (ringSource != null && callSource != null) return;

            // Cargar clips si no están asignados en el inspector
            if (RingClip == null) RingClip = Resources.Load<AudioClip>("Audio/sonido-llamada");
            if (VoiceClip == null) VoiceClip = Resources.Load<AudioClip>("Audio/voz-llamada");
            if (HangupClip == null) HangupClip = Resources.Load<AudioClip>("Audio/cuelga-telefono");

            // AudioSource para el timbrado (3D espacial proveniente del teléfono)
            if (ringSource == null) ringSource = gameObject.AddComponent<AudioSource>();
            ringSource.playOnAwake = false;
            ringSource.loop = true;
            ringSource.spatialBlend = 1.0f;
            ringSource.minDistance = 1.0f;
            ringSource.maxDistance = 12.0f;
            ringSource.rolloffMode = AudioRolloffMode.Linear;
            ringSource.clip = RingClip;
            ringSource.volume = 0.85f;

            // AudioSource para la llamada (Voz y colgado con presencia cercana)
            callSource = gameObject.AddComponent<AudioSource>();
            callSource.playOnAwake = false;
            callSource.loop = false;
            callSource.spatialBlend = 0.25f; // Semiespacial para claridad
            callSource.volume = 1.0f;
            Turno0313.DemoSettingsRuntime.Route(callSource, "Voices");
        }

        void Update()
        {
            if (isEndingCall)
            {
                // Durante la llamada final, timbra continuamente hasta que el jugador conteste
                if (!hasAnswered && !isCallInProgress && !isRinging)
                {
                    StartEndingRinging();
                }
                return;
            }

            if (hasAnswered || isCallInProgress || (Game && Game.EndingSequenceTriggered))
            {
                if (isRinging) StopRinging();
                return;
            }

            if (Game == null) return;

            // Medir distancia al guardia (usando PlayerPosition)
            Vector3 playerPos = Game.PlayerPosition;
            float dist = Vector3.Distance(transform.position, playerPos);

            if (!isRinging && dist <= ProximityDistance)
            {
                StartRinging();
            }
            else if (isRinging && dist > ExitDistance)
            {
                StopRinging();
            }
        }

        public void StartEndingRinging()
        {
            if (isCallInProgress) return;
            isEndingCall = true;
            hasAnswered = false; // Permite contestar esta llamada especial
            isRinging = true;
            if (ringSource != null && RingClip != null)
            {
                ringSource.clip = RingClip;
                ringSource.loop = true;
                if (!ringSource.isPlaying) ringSource.Play();
            }
        }

        void StartRinging()
        {
            if (hasAnswered || isCallInProgress || isRinging) return;
            isRinging = true;
            if (ringSource != null && RingClip != null)
            {
                ringSource.clip = RingClip;
                ringSource.Play();
            }
        }

        void StopRinging()
        {
            if (!isRinging) return;
            isRinging = false;
            if (ringSource != null && ringSource.isPlaying)
            {
                ringSource.Stop();
            }
        }

        /// <summary>
        /// Inicia la secuencia al contestar el teléfono con [E].
        /// </summary>
        public bool AnswerCall()
        {
            if (!CanAnswer) return false;

            hasAnswered = true;
            StopRinging();

            if (isEndingCall)
            {
                StartCoroutine(EndingCallSequenceRoutine());
            }
            else
            {
                StartCoroutine(CallSequenceRoutine());
            }
            return true;
        }

        private IEnumerator EndingCallSequenceRoutine()
        {
            isCallInProgress = true;

            // 1. Inmovilizar al guardia en la oficina y congelar la barra de realidad (inmunidad a Game Over)
            if (Game != null)
            {
                Game.OnEndingCallAnswered();
            }

            // 2. Iniciar la reproducción de voz-elena-final
            if (VoiceElenaFinalClip == null) VoiceElenaFinalClip = Resources.Load<AudioClip>("Audio/voz-elena-final");
            if (callSource != null && VoiceElenaFinalClip != null)
            {
                callSource.clip = VoiceElenaFinalClip;
                callSource.Play();
            }

            // 3. Esperar 9 segundos a partir de que contesta el teléfono para pasar automáticamente a la cámara
            if (Game != null)
            {
                Game.StartCoroutine(Game.TransitionToCameraAfterDelay(9.0f));
            }

            // Esperar a que concluya el audio de voz de Elena
            if (VoiceElenaFinalClip != null)
            {
                yield return new WaitForSeconds(VoiceElenaFinalClip.length);
            }
            else
            {
                yield return new WaitForSeconds(15.0f);
            }

            // 4. Reproducir cuelga-telefono
            if (callSource != null && HangupClip != null)
            {
                callSource.clip = HangupClip;
                callSource.Play();
                yield return new WaitForSeconds(HangupClip.length);
            }
            else
            {
                yield return new WaitForSeconds(1.5f);
            }

            // 5. Corte inmediato a negro y fin de demo
            if (Game != null)
            {
                Game.OnEndingCallCompleted();
            }
        }

        private IEnumerator CallSequenceRoutine()
        {
            isCallInProgress = true;

            // 1. Inmovilizar guardia y ocultar mano
            if (Game != null)
            {
                Game.OnPhoneCallStarted();
            }

            // 2. Reproducir voz-llamada
            if (callSource != null && VoiceClip != null)
            {
                callSource.clip = VoiceClip;
                callSource.Play();
                yield return new WaitForSeconds(VoiceClip.length);
            }
            else
            {
                yield return new WaitForSeconds(3.0f);
            }

            // 3. Cuando termina voz-llamada:
            // a) Spawn del Reloj Pentagrama
            if (Game != null)
            {
                Game.SpawnClockPentagramAnomaly();
            }

            // b) Reproducir cuelga-telefono
            if (callSource != null && HangupClip != null)
            {
                callSource.clip = HangupClip;
                callSource.Play();
                yield return new WaitForSeconds(HangupClip.length);
            }
            else
            {
                yield return new WaitForSeconds(1.5f);
            }

            // 4. Liberar al guardia y restaurar mano
            if (Game != null)
            {
                Game.OnPhoneCallEnded();
            }

            isCallInProgress = false;
        }

        public string ActiveCaption
        {
            get
            {
                if (!isCallInProgress || !callSource || !callSource.isPlaying || Time.timeScale == 0 || AudioListener.pause ||
                    callSource.clip != (isEndingCall ? VoiceElenaFinalClip : VoiceClip)) return "";
                return Turno0313.DemoLanguage.Speech("Elena", Turno0313.DemoLanguage.Line(isEndingCall ? "final" : "elena", callSource.time));
            }
        }

        void OnGUI() => Turno0313.DemoLanguage.DrawCaption(ActiveCaption);

        public bool CanSkipCall => isCallInProgress && Game != null && !Game.EndingSequenceTriggered && P13RealidadGame.HasLostOnce;

        public bool SkipCall()
        {
            if (!CanSkipCall) return false;
            StopAllCoroutines();
            if (callSource != null)
            {
                callSource.Stop();
                if (HangupClip != null) callSource.PlayOneShot(HangupClip, 0.7f);
            }
            isCallInProgress = false;
            if (Game != null)
            {
                Game.SpawnClockPentagramAnomaly();
                Game.OnPhoneCallEnded();
            }
            return true;
        }

        public string GetReportPrompt()
        {
            return "Teléfono Vintage: ¿Deseas reportar que encontraste una anomalía? [R]";
        }

        public void ReportAsFakeAnomaly(P13RealidadGame game)
        {
            if (!CanReport || game == null) return;

            IsReported = true;

            // Penalización por falsa alarma (10% de Realidad/Sueño)
            float penalty = FalseAlarmPenalty;
            game.Reality = Mathf.Max(0f, game.Reality - penalty);

            if (game.Audio != null)
            {
                game.Audio.Spatial("P13_Door_Latch", transform.position, 0.6f);
            }

            game.ShowNotification(string.Format("FALSA ALARMA: El teléfono vintage no es una anomalía (-10% Realidad: {0}%)", Mathf.CeilToInt(game.Reality)), 3.5f);

            if (game.Enemy != null)
            {
                game.Enemy.OnFalseReport(transform.position);
            }
        }

        void OnDestroy()
        {
            StopAllCoroutines();
        }
    }
}
