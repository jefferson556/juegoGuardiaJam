using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Turno0313
{
    public enum EnemyState
    {
        Dormant,       // Esperando o inactivo
        Patrolling,    // Patrullando la zona asignada
        Hunting,       // En persecución activa hacia el jugador / reporte
        Investigating  // Revisando el último punto visto tras perder el rastro
    }

    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class TurnoNavMeshEnemy : MonoBehaviour
    {
        [System.Serializable]
        public class PatrolZone
        {
            public string zoneName = "Zona";
            [Tooltip("Puntos de la ruta en la escena por donde patrullará el guardia")]
            public Transform[] waypoints = Array.Empty<Transform>();
        }

        [Header("Zonas de Patrulla")]
        [Tooltip("Configura aquí las zonas disponibles y sus puntos de patrulla")]
        [SerializeField] private List<PatrolZone> patrolZones = new List<PatrolZone>();
        [SerializeField] private int currentZoneIndex = 0;
        [SerializeField] private float waypointWaitTime = 2.0f;

        [Header("Velocidades del NavMeshAgent")]
        [SerializeField] private float patrolSpeed = 1.6f;
        [SerializeField] private float chaseSpeed = 3.6f;
        [SerializeField] private float investigateSpeed = 2.0f;

        [Header("Comportamiento de Persecución")]
        [Tooltip("Si está activo, el enemigo solo iniciará la cacería cuando el jugador presione [R] para reportar.")]
        [SerializeField] private bool onlyHuntOnReport = true;
        [Tooltip("Tiempo que busca en el último lugar conocido antes de regresar a patrullar")]
        [SerializeField] private float investigateDuration = 3.5f;
        [Tooltip("Distancia mínima para atrapar al jugador")]
        [SerializeField] private float catchDistance = 1.3f;

        [Header("Animaciones y Visuales")]
        [SerializeField] private Animation legacyAnimation;
        [SerializeField] private Animator animator;
        [SerializeField] private string idleAnim = "idle";
        [SerializeField] private string walkAnim = "walk";
        [SerializeField] private string runAnim = "run";
        [SerializeField] private string investigateAnim = "walk";

        [Header("Audio 3D")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip alertClip;
        [SerializeField] private AudioClip lostTrackClip;

        // Estado público
        public EnemyState CurrentState { get; private set; } = EnemyState.Patrolling;
        public int CurrentZoneIndex => currentZoneIndex;

        NavMeshAgent agent;
        int currentWaypointIndex = 0;
        float waitTimer = 0f;
        float investigateTimer = 0f;
        Vector3 lastSeenPlayerPos;
        string currentAnimPlaying = "";

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (legacyAnimation == null) legacyAnimation = GetComponentInChildren<Animation>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        void OnEnable()
        {
            PlayerReporter.OnReportTriggered += HandlePlayerReport;
        }

        void OnDisable()
        {
            PlayerReporter.OnReportTriggered -= HandlePlayerReport;
        }

        void Start()
        {
            agent.speed = patrolSpeed;
            if (patrolZones.Count > 0)
            {
                SetPatrolZone(currentZoneIndex, true);
            }
        }

        void Update()
        {
            switch (CurrentState)
            {
                case EnemyState.Dormant:
                    UpdateDormant();
                    break;
                case EnemyState.Patrolling:
                    UpdatePatrol();
                    break;
                case EnemyState.Hunting:
                    UpdateHunting();
                    break;
                case EnemyState.Investigating:
                    UpdateInvestigating();
                    break;
            }

            UpdateAnimation();
        }

        // =====================================================================
        // ZONAS DE PATRULLAJE DINÁMICAS
        // =====================================================================

        /// <summary>
        /// Cambia la zona de patrullaje activa por su índice.
        /// </summary>
        public void SetPatrolZone(int zoneIndex, bool redirectImmediately = true)
        {
            if (zoneIndex < 0 || zoneIndex >= patrolZones.Count)
            {
                Debug.LogWarning($"[TurnoNavMeshEnemy] Zona inválida: {zoneIndex}");
                return;
            }

            currentZoneIndex = zoneIndex;
            currentWaypointIndex = 0;

            if (redirectImmediately && CurrentState == EnemyState.Patrolling)
            {
                GoToNextWaypoint();
            }
        }

        /// <summary>
        /// Cambia la zona de patrullaje activa por su nombre.
        /// </summary>
        public void SetPatrolZone(string zoneName, bool redirectImmediately = true)
        {
            for (int i = 0; i < patrolZones.Count; i++)
            {
                if (string.Equals(patrolZones[i].zoneName, zoneName, StringComparison.OrdinalIgnoreCase))
                {
                    SetPatrolZone(i, redirectImmediately);
                    return;
                }
            }
            Debug.LogWarning($"[TurnoNavMeshEnemy] No se encontró la zona con nombre: {zoneName}");
        }

        void GoToNextWaypoint()
        {
            if (currentZoneIndex < 0 || currentZoneIndex >= patrolZones.Count) return;
            var zone = patrolZones[currentZoneIndex];
            if (zone.waypoints == null || zone.waypoints.Length == 0) return;

            Transform targetWp = zone.waypoints[currentWaypointIndex];
            if (targetWp != null)
            {
                agent.speed = patrolSpeed;
                agent.SetDestination(targetWp.position);
            }
        }

        void UpdatePatrol()
        {
            if (currentZoneIndex < 0 || currentZoneIndex >= patrolZones.Count) return;
            var zone = patrolZones[currentZoneIndex];
            if (zone.waypoints == null || zone.waypoints.Length == 0) return;

            if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.2f)
            {
                waitTimer += Time.deltaTime;
                if (waitTimer >= waypointWaitTime)
                {
                    waitTimer = 0f;
                    currentWaypointIndex = (currentWaypointIndex + 1) % zone.waypoints.Length;
                    GoToNextWaypoint();
                }
            }
        }

        // =====================================================================
        // PERSECUCIÓN Y REPORTES
        // =====================================================================

        void HandlePlayerReport(Vector3 reportPosition)
        {
            TriggerHuntOnReport(reportPosition);
        }

        /// <summary>
        /// Inicia la persecución inmediatamente al punto donde se reportó una anomalía.
        /// </summary>
        public void TriggerHuntOnReport(Vector3 reportPosition)
        {
            CurrentState = EnemyState.Hunting;
            agent.speed = chaseSpeed;
            lastSeenPlayerPos = reportPosition;
            agent.SetDestination(reportPosition);

            if (audioSource && alertClip)
                audioSource.PlayOneShot(alertClip);

            Debug.Log($"[TurnoNavMeshEnemy] ¡Alerta de Reporte! Iniciando persecución hacia {reportPosition}");
        }

        void UpdateHunting()
        {
            var player = PlayerController.Instance;
            if (player == null) return;

            // 1. Si el jugador entra a un escondite:
            if (TurnoHidingSpot.IsPlayerHidden)
            {
                // El enemigo se dirige solo al último punto conocido (la entrada del escondite)
                agent.SetDestination(TurnoHidingSpot.LastKnownPosition);

                if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.3f)
                {
                    // Al llegar a la entrada y no verlo, pasa a investigar
                    CurrentState = EnemyState.Investigating;
                    agent.speed = investigateSpeed;
                    investigateTimer = investigateDuration;
                    Debug.Log("[TurnoNavMeshEnemy] El jugador se escondió. Buscando en la zona...");
                }
                return;
            }

            // 2. Si el jugador NO está escondido, lo persigue en tiempo real:
            lastSeenPlayerPos = player.transform.position;
            agent.SetDestination(lastSeenPlayerPos);

            // 3. Chequeo de captura física
            float dist = Vector3.Distance(transform.position, player.transform.position);
            if (dist <= catchDistance)
            {
                CatchPlayer();
            }
        }

        void UpdateInvestigating()
        {
            // Si el jugador sale del escondite mientras el enemigo investiga:
            if (!TurnoHidingSpot.IsPlayerHidden && !onlyHuntOnReport)
            {
                CurrentState = EnemyState.Hunting;
                agent.speed = chaseSpeed;
                return;
            }

            investigateTimer -= Time.deltaTime;
            if (investigateTimer <= 0f)
            {
                // Pierde el rastro y regresa a patrullar su zona activa
                CurrentState = EnemyState.Patrolling;
                agent.speed = patrolSpeed;
                if (audioSource && lostTrackClip)
                    audioSource.PlayOneShot(lostTrackClip);

                Debug.Log("[TurnoNavMeshEnemy] Rastro perdido. Regresando a la patrulla.");
                GoToNextWaypoint();
            }
        }

        void UpdateDormant()
        {
            agent.ResetPath();
        }

        void CatchPlayer()
        {
            Debug.Log("[TurnoNavMeshEnemy] ¡Jugador capturado por el guardia!");
            // Notificar al sistema de juego (ej. reiniciar noche o captura)
            GameMessages.Show("¡Te ha atrapado el guardia!", 3.0f);
            var cycle = FindObjectOfType<NightCycle>();
            if (cycle != null)
            {
                cycle.Restart();
            }
            CurrentState = EnemyState.Patrolling;
            GoToNextWaypoint();
        }

        // =====================================================================
        // ANIMACIÓN
        // =====================================================================

        void UpdateAnimation()
        {
            float speed = agent.velocity.magnitude;

            string targetAnim = idleAnim;
            if (speed > 0.1f)
            {
                if (CurrentState == EnemyState.Hunting) targetAnim = runAnim;
                else if (CurrentState == EnemyState.Investigating) targetAnim = investigateAnim;
                else targetAnim = walkAnim;
            }

            if (legacyAnimation != null)
            {
                if (currentAnimPlaying != targetAnim && legacyAnimation[targetAnim] != null)
                {
                    legacyAnimation.CrossFade(targetAnim, 0.2f);
                    currentAnimPlaying = targetAnim;
                }
            }
            else if (animator != null)
            {
                animator.SetFloat("Speed", speed);
                animator.SetBool("IsHunting", CurrentState == EnemyState.Hunting);
            }
        }

        void OnDrawGizmosSelected()
        {
            if (patrolZones == null) return;
            for (int z = 0; z < patrolZones.Count; z++)
            {
                var zone = patrolZones[z];
                if (zone.waypoints == null) continue;
                Gizmos.color = z == currentZoneIndex ? Color.red : Color.yellow;
                for (int i = 0; i < zone.waypoints.Length; i++)
                {
                    if (zone.waypoints[i] == null) continue;
                    Gizmos.DrawSphere(zone.waypoints[i].position, 0.25f);
                    if (i + 1 < zone.waypoints.Length && zone.waypoints[i + 1] != null)
                    {
                        Gizmos.DrawLine(zone.waypoints[i].position, zone.waypoints[i + 1].position);
                    }
                }
            }
        }
    }
}
