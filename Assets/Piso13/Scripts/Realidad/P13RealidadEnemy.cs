using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace Piso13.Realidad
{
    public enum RealidadEnemyState
    {
        Dormant,       // En reposo los primeros 30 segundos
        Patrolling,    // Patrulla entre habitaciones del piso
        Investigating, // Acudiendo a un ruido, evento o última posición vista
        Hunting,       // Caza activa y persecución directa
        AtDoor,        // Golpeando la puerta cerrada de la oficina
        Retreating     // Retirándose de la puerta cerrada hacia el pasillo
    }

    public enum EnemyPatrolMode
    {
        AlmacenZone,           // Inicio (<4 anomalías y Realidad >= 50%): Zona_Almacen_Patrol (Punto1..3)
        RealityBelow50Graph,   // Realidad < 50% (con <4 anomalías): grafo Patrulla_0..8
        AllAnomaliesPatrol1To9 // 4 anomalías completadas: zonas Patrulla_1..9
    }

    public sealed class P13RealidadEnemy : MonoBehaviour
    {
        public P13RealidadGame Game;
        public Transform Root;
        public Transform Visual;
        public Animation Anim;
        public Vector3 Position;
        public float Yaw;

        [Header("Navegación NavMesh (Zonas y Waypoints)")]
        public NavMeshAgent Agent;
        [Tooltip("Waypoints de patrulla activos en la escena. Si está vacío, busca automáticamente 'Zona_Almacen_Patrol'.")]
        public Transform[] PatrolWaypoints;
        public int currentWaypointIndex = 0;
        public float waypointWaitTimer = 0f;

        [Header("Tiempos y Velocidades de Patrullaje")]
        [Tooltip("Tiempo mínimo de espera quieto al llegar a un punto de patrullaje")]
        public float patrolWaitMin = 0.6f;
        [Tooltip("Tiempo máximo de espera quieto al llegar a un punto de patrullaje")]
        public float patrolWaitMax = 1.2f;
        [Tooltip("Velocidad base de patrullaje")]
        public float patrolBaseSpeed = 1.45f;
        [Tooltip("Velocidad base de investigación")]
        public float investigateBaseSpeed = 1.6f;

        [Header("Configuración")]
        public string modelName = "MonsterGuard";
        public float characterHeight = 2.22f;

        // Punto de spawn idéntico al Piso 13 (Almacén CAM09)
        public Vector3 defaultSpawnPosition = new Vector3(6.8f, 0.8f, 6.2f);
        public float defaultSpawnYaw = 180f;

        [Header("Estado")]
        public RealidadEnemyState State = RealidadEnemyState.Dormant;
        public bool IsHunting = false;
        public bool SeesPlayer = false;
        public float Alert = 0f;
        public float Speed = 0f;
        public bool DisableProximityCapture { get; set; } = false;

        [Header("Sistema de Eventos del Mapa")]
        public bool HasActiveEvent = false;
        public string ActiveEventId = "";
        public Vector3 EventTargetPos;
        public float EventTimer = 0f;
        public float EventSpeedMultiplier = 1f;

        [Header("Ralentización por Reporte de Anomalías")]
        public float SlowTimer = 0f;
        public float SlowMultiplier = 0.5f;
        [Tooltip("Segundos de retraso antes de que el guardia se dirija al lugar de una anomalía reportada.")]
        [Min(0f)] public float reportInvestigationDelay = 5.0f;
        [Tooltip("Tiempo de revisión en cada punto reportado antes de continuar con el siguiente o patrullar.")]
        [Min(0.5f)] public float reportInspectDuration = 2.5f;

        [Header("Sigilo Agachado sin Linterna")]
        [Tooltip("Distancia máxima de visión cuando el jugador está agachado y con la linterna apagada.")]
        [Min(0.5f)] public float crouchedDarkVisionDistance = 2.2f;
        [Tooltip("Distancia de detección inmediata cuando el jugador está agachado y con la linterna apagada.")]
        [Min(0.5f)] public float crouchedDarkImmediateDistance = 1.6f;
        [Tooltip("Semiángulo del cono de visión cuando el jugador está agachado y con la linterna apagada.")]
        [Range(15f, 60f)] public float crouchedDarkHalfAngle = 35f;

        [Header("Penalización por Reporte Incorrecto")]
        public float SpeedBoostTimer = 0f;
        public float SpeedBoostMultiplier = 1.25f;

        [Header("Penalización por Error en Puzzle de Luces")]
        public float PuzzleErrorBoostTimer = 0f;
        public float PuzzleErrorBoostMultiplier = 1.10f;

        [Header("Percepción Auditiva (IA)")]
        [Tooltip("Multiplicador del radio de detección de ruidos del jugador (0.70 = 30% más cerca). No altera el volumen de AudioSources.")]
        [Range(0.1f, 2f)]
        public float hearingRadiusMultiplier = 0.70f;
        [Tooltip("Factor de atenuación del radio auditivo cuando hay paredes sólidas entre el guardia y el ruido.")]
        [Range(0.1f, 1f)]
        public float wallNoiseAttenuation = 0.50f;

        [Header("Audio del Enemigo")]
        public AudioClip BreathingClip;
        public AudioClip FeetClip;
        public AudioClip DraggingClip;
        public float MaxHearingDistance = 16f;
        public float MaxBreathingVolume = 0.85f;
        public float MaxFootstepVolume = 0.75f;

        [SerializeField] private AudioSource breathingSource;
        [SerializeField] private AudioSource stepSource; // pisadas en bucle mientras camina
        [SerializeField] private AudioSource dragSource; // arrastre en bucle mientras camina
        [SerializeField] private Transform _spawnPoint;
        private P13RealidadSceneBindings _scene;
        bool walking = false;
        // El clip de pisadas empieza con un fundido de entrada: el bucle se salta esos segundos
        const float FeetLoopStart = 12f;

        public static Action<string, Vector3, float> OnGlobalMapEvent;

        // Nodos del mapa idénticos a P13Guard en Piso 13
        public static readonly Vector3[] destinations = {
            P13RealidadRules.RK(0, .8f, .8f),      // 0: Oficinas
            P13RealidadRules.RK(-6.8f, .8f, .6f),   // 1: Recepcion
            P13RealidadRules.RK(0, .8f, 7.55f),     // 2: Ascensor
            P13RealidadRules.RK(0, .8f, 4.5f),      // 3: Pasillo central
            P13RealidadRules.RK(-6.2f, .8f, 5.9f),  // 4: Archivo
            P13RealidadRules.RK(6.2f, .8f, 5.9f),   // 5: Servidores
            P13RealidadRules.RK(6.8f, .8f, .6f),    // 6: Tecnica
            P13RealidadRules.RK(-6.8f, .8f, -6.2f), // 7: Abandonada
            P13RealidadRules.RK(6.8f, .8f, -6.2f),  // 8: Almacen (Spawn)
            P13RealidadRules.RK(0, .8f, 3.85f)      // 9: Puerta
        };

        static readonly int[][] neighbors = {
            new[]{1, 6, 3},       // 0: Oficinas -> Recepcion, Tecnica, Pasillo
            new[]{0, 7},          // 1: Recepcion -> Oficinas, Abandonada
            new[]{3},             // 2: Ascensor -> Pasillo
            new[]{0, 2, 4, 5, 9}, // 3: Pasillo -> Oficinas, Ascensor, Archivo, Servidores, Puerta
            new[]{3, 7},          // 4: Archivo -> Pasillo, Abandonada
            new[]{3, 8},          // 5: Servidores -> Pasillo, Almacen
            new[]{0, 8},          // 6: Tecnica -> Oficinas, Almacen
            new[]{1, 4},          // 7: Abandonada -> Recepcion, Archivo
            new[]{6, 5},          // 8: Almacen -> Tecnica, Servidores
            new[]{3}              // 9: Puerta -> Pasillo
        };

        P13RealidadNavigation navigation;
        P13EnemyNavigator navigator;
        P13EnemyPerception perception;
        int location = 8;
        int destination = 8;
        Vector3? memory = null;
        string currentAnimPlaying = "";

        float clock = 0f;
        float decisionTimer = 0f;
        float startupDelayTimer = 0f;
        float doorTimer = 0f;
        float confidence = 0f;
        float lastSeen = -999f;
        float lastHeard = -999f;
        float lastHuntStimulusTime = -999f;
        const float StimulusHuntDuration = 10.0f;
        float investigateWaitTimer = 0f;
        bool isPaused = false;
        bool _warnedInvalidWaypoints = false;
        int _patrolDirection = 1;
        bool _fourAnomaliesCompleted = false;
        bool _falseDoorOpened = false;
        bool _pendingPatrol7Visit = false;

        struct DelayedReport { public Vector3 Position; public float ReadyTime; }
        readonly List<DelayedReport> _delayedReports = new List<DelayedReport>();
        readonly Queue<Vector3> _readyReportQueue = new Queue<Vector3>();
        bool _isInvestigatingReport = false;
        float _stuckNearTargetTimer = 0f;

        public int PendingReportCount => _delayedReports.Count + _readyReportQueue.Count;

        public string LastTransitionReason { get; private set; } = "Init";
        public Vector3? CurrentTargetPosition => memory;
        [SerializeField] private string _targetSource = "None";
        public string CurrentTargetSource => memory.HasValue ? _targetSource : "None";
        public float StartupDelayRemaining => startupDelayTimer;
        public bool IsPaused => isPaused;
        public float LastCalculatedDesiredSpeed { get; private set; } = 0f;
        public EnemyPatrolMode ActivePatrolMode { get; private set; } = EnemyPatrolMode.AlmacenZone;
        public int CurrentPatrolNodeIndex => destination;
        public bool FalseDoorOpened => _falseDoorOpened;
        [field: SerializeField] public Vector3 SightEye { get; private set; }
        [field: SerializeField] public Vector3 SightHead { get; private set; }
        [field: SerializeField] public Vector3 SightTorso { get; private set; }
        [field: SerializeField] public bool SightHeadClear { get; private set; }
        [field: SerializeField] public bool SightTorsoClear { get; private set; }
        [field: SerializeField] public Collider SightBlocker { get; private set; }

        // Último resultado diagnóstico; la oclusión se consulta fresca antes de adquirir memoria.
        bool _cachedLineOfSight = false;

        void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying) return;
            Gizmos.color = SightHeadClear ? Color.green : Color.red;
            Gizmos.DrawLine(SightEye, SightHead);
            Gizmos.color = SightTorsoClear ? Color.green : Color.red;
            Gizmos.DrawLine(SightEye, SightTorso);
        }

        void Awake()
        {
            SetupCharacter();
            ApplySpawnPosition();
        }

        public void AutoDetectPatrolPoints()
        {
            if (PatrolWaypoints != null && PatrolWaypoints.Length > 0)
            {
                bool hasValidRef = false;
                for (int i = 0; i < PatrolWaypoints.Length; i++)
                {
                    if (PatrolWaypoints[i] != null)
                    {
                        hasValidRef = true;
                        break;
                    }
                }
                if (hasValidRef) return;
            }

            var zone = GameObject.Find("Zona_Almacen_Patrol");
            if (zone != null)
            {
                var list = new List<Transform>();
                foreach (Transform child in zone.transform)
                {
                    if (child != null) list.Add(child);
                }
                if (list.Count > 0)
                {
                    PatrolWaypoints = list.ToArray();
                    Debug.Log($"[RealidadEnemy] Se cargaron {PatrolWaypoints.Length} waypoints de 'Zona_Almacen_Patrol'.");
                    return;
                }
            }

            // Si por alguna razón no existe el GameObject o no tiene hijos, reutilizar o crear puntos de respaldo
            if (PatrolWaypoints == null || PatrolWaypoints.Length == 0)
            {
                var existingFallback = GameObject.Find("Zona_Almacen_Patrol_Fallback");
                if (existingFallback != null && existingFallback.transform.childCount > 0)
                {
                    var list = new List<Transform>();
                    foreach (Transform child in existingFallback.transform)
                    {
                        if (child != null) list.Add(child);
                    }
                    if (list.Count > 0)
                    {
                        PatrolWaypoints = list.ToArray();
                        return;
                    }
                }

                var fallbackParent = existingFallback != null ? existingFallback : new GameObject("Zona_Almacen_Patrol_Fallback");
                var wp1 = new GameObject("Punto1_Safe").transform;
                wp1.position = new Vector3(6.0f, 0.8f, 6.2f);
                wp1.SetParent(fallbackParent.transform);

                var wp2 = new GameObject("Punto2_Safe").transform;
                wp2.position = new Vector3(4.7f, 0.8f, 5.8f);
                wp2.SetParent(fallbackParent.transform);

                var wp3 = new GameObject("Punto3_Safe").transform;
                wp3.position = new Vector3(5.5f, 0.8f, 4.3f);
                wp3.SetParent(fallbackParent.transform);

                PatrolWaypoints = new Transform[] { wp1, wp2, wp3 };
            }
        }

        public void SetPatrolZone(Transform zoneParent)
        {
            if (zoneParent == null) return;
            var list = new List<Transform>();
            foreach (Transform child in zoneParent)
            {
                list.Add(child);
            }
            if (list.Count > 0)
            {
                PatrolWaypoints = list.ToArray();
                currentWaypointIndex = 0;
                Debug.Log($"[RealidadEnemy] Se actualizó la zona de patrullaje a '{zoneParent.name}' con {PatrolWaypoints.Length} puntos.");
                if (State == RealidadEnemyState.Patrolling)
                {
                    PickNextDestination();
                }
            }
        }

        public void SetPatrolWaypoints(Transform[] waypoints)
        {
            if (waypoints != null && waypoints.Length > 0)
            {
                PatrolWaypoints = waypoints;
                currentWaypointIndex = 0;
                if (State == RealidadEnemyState.Patrolling)
                {
                    PickNextDestination();
                }
            }
        }

        public void FixVisualHeight()
        {
            if (Visual == null && Root != null)
            {
                var visualTransform = Root.Find(modelName);
                if (visualTransform != null) Visual = visualTransform;
                else if (Root.childCount > 0) Visual = Root.GetChild(0);
            }

            if (Visual != null)
            {
                // Con NavMeshAgent, el pivot del Root ya camina sobre la superficie del NavMesh.
                // Si el modelo hijo tiene el offset legado de -0.8f, el personaje queda enterrado en el piso.
                var lp = Visual.localPosition;
                if (lp.y < -0.1f)
                {
                    lp.y = 0f;
                    Visual.localPosition = lp;
                    Debug.Log("[RealidadEnemy] Se ajustó la altura visual del modelo a Y=0 para apoyarse sobre el piso.");
                }
            }
        }

        public void SetupCharacter()
        {
            AutoDetectPatrolPoints();
            if (Agent == null)
            {
                if (Root != null) Agent = Root.GetComponent<NavMeshAgent>();
                if (Agent == null) Agent = GetComponentInChildren<NavMeshAgent>(true);
            }

            if (Agent != null)
            {
                Agent.angularSpeed = 360f;
                Agent.acceleration = 12f;
            }

            if (Root != null)
            {
                FixVisualHeight();
                if (Anim == null) Anim = Root.GetComponentInChildren<Animation>(true);
                SetupAudio();
                return;
            }

            var rootGo = new GameObject(modelName + "_Root");
            rootGo.transform.SetParent(transform, false);
            Root = rootGo.transform;

            // Instanciar modelo utilizando la conversión de ejes oficial de P13RealidadWorld
            Visual = P13RealidadWorld.Model(modelName, Root).transform;

            var renderers = Visual.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers)
                    b.Encapsulate(r.bounds);

                float scale = characterHeight / b.size.y;
                Visual.localScale = Vector3.one * scale;
                Visual.localPosition = new Vector3(0, (Agent != null ? 0f : -0.8f) - b.min.y * scale, 0);

                // Rotación de 180° para compensar el sistema de coordenadas de RealityKit -> Unity
                Visual.localRotation = Quaternion.Euler(0, 180, 0);

                foreach (var smr in Visual.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    smr.updateWhenOffscreen = true;
                    smr.localBounds = new Bounds(new Vector3(0, 1.1f, 0), new Vector3(2.5f, 2.5f, 2.5f));
                }
            }

            foreach (var c in Visual.GetComponentsInChildren<Collider>())
                Destroy(c);

            Anim = Visual.GetComponentInChildren<Animation>();
            if (Anim != null)
            {
                foreach (AnimationState state in Anim)
                    state.wrapMode = WrapMode.Loop;

                PlayAnimation("idle");
            }

            SetupAudio();
        }

        public void SetupAudio()
        {
            if (BreathingClip == null)
                BreathingClip = Resources.Load<AudioClip>("Audio/freesound_community-zombie-breathing-70682");
            if (FeetClip == null)
                FeetClip = Resources.Load<AudioClip>("Audio/freesound_community-feet-56316");
            if (DraggingClip == null)
                DraggingClip = Resources.Load<AudioClip>("Audio/freesound_community-dragging-on-floor-82114");

            Transform audioParent = Root != null ? Root : transform;

            if (breathingSource == null)
            {
                var breathGo = new GameObject("Enemy_BreathingAudio");
                breathGo.transform.SetParent(audioParent, false);
                breathGo.transform.localPosition = new Vector3(0, 1.6f, 0); // Nivel de cabeza / pecho
                breathingSource = breathGo.AddComponent<AudioSource>();
                breathingSource.playOnAwake = false;
                breathingSource.loop = true;
                breathingSource.spatialBlend = 1.0f; // 3D
                breathingSource.rolloffMode = AudioRolloffMode.Logarithmic;
                breathingSource.minDistance = 1.8f;
                breathingSource.maxDistance = MaxHearingDistance;
                breathingSource.clip = BreathingClip;
                breathingSource.volume = 0f;
            }

            if (stepSource == null) stepSource = StepLoopSource("Enemy_StepAudio", audioParent, FeetClip);
            if (dragSource == null) dragSource = StepLoopSource("Enemy_DragAudio", audioParent, DraggingClip);
        }

        AudioSource StepLoopSource(string name, Transform parent, AudioClip clip)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0, 0.2f, 0); // Nivel de pies
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 1.0f; // 3D
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 1.5f;
            source.maxDistance = MaxHearingDistance + 2f;
            source.clip = clip;
            source.volume = 0f;
            return source;
        }

        public void ApplySpawnPosition()
        {
            FixVisualHeight();
            if (_spawnPoint != null)
            {
                Position = _spawnPoint.position;
                Yaw = _spawnPoint.eulerAngles.y;
            }
            else
            {
                Position = defaultSpawnPosition;
                Yaw = defaultSpawnYaw;
            }

            if (Agent == null)
            {
                if (Root != null) Agent = Root.GetComponent<NavMeshAgent>();
                if (Agent == null) Agent = GetComponentInChildren<NavMeshAgent>(true);
            }

            if (Root != null)
            {
                Root.position = Position;
                Root.rotation = Quaternion.Euler(0f, Yaw, 0f);
            }

            if (Agent != null && Agent.isActiveAndEnabled)
            {
                NavMeshHit hit;
                if (NavMesh.SamplePosition(Position, out hit, 5.0f, NavMesh.AllAreas))
                {
                    Agent.Warp(hit.position);
                    Position = hit.position;
                }
                else if (Agent.isOnNavMesh)
                {
                    Agent.Warp(Position);
                }
                if (Root != null)
                {
                    Root.rotation = Quaternion.Euler(0f, Yaw, 0f);
                }
                if (Agent.isOnNavMesh)
                {
                    Agent.isStopped = false;
                    Agent.velocity = Vector3.zero;
                    Agent.ResetPath();
                }
            }

            clock = 0f; confidence = 0f; Alert = 0f; Speed = 0f; SeesPlayer = false;
            lastSeen = -999f; lastHeard = -999f; lastHuntStimulusTime = -999f; doorTimer = 0f; investigateWaitTimer = 0f;
            startupDelayTimer = 0f; decisionTimer = 0f; waypointWaitTimer = 0f; currentWaypointIndex = 0; _patrolDirection = 1;
            _fourAnomaliesCompleted = false; _falseDoorOpened = false; _pendingPatrol7Visit = false;
            _delayedReports.Clear(); _readyReportQueue.Clear();
            _isInvestigatingReport = false; _stuckNearTargetTimer = 0f;
            ActivePatrolMode = EnemyPatrolMode.AlmacenZone;
            _cachedLineOfSight = false;
            SightEye = SightHead = SightTorso = Vector3.zero;
            SightHeadClear = SightTorsoClear = false;
            SightBlocker = null; _targetSource = "None";
            _lastRouteTime = -999f; _lastRouteGoal = Vector3.zero;
            isPaused = false; _warnedInvalidWaypoints = false;
            LastTransitionReason = "Reset";
            LastCalculatedDesiredSpeed = 0f;
            DisableProximityCapture = false; ClearMapEvent(); currentAnimPlaying = "";
            location = 8;
            destination = 8;
            State = RealidadEnemyState.Dormant;
            IsHunting = false;
            memory = null;
            SlowTimer = 0f;
            SpeedBoostTimer = 0f;
            PuzzleErrorBoostTimer = 0f;
            walking = false;
            if (perception != null) perception.Reset();
            if (breathingSource != null)
            {
                breathingSource.volume = 0f;
                breathingSource.Stop();
            }
            foreach (var source in new[] { stepSource, dragSource })
            {
                if (source == null) continue;
                source.volume = 0f;
                source.Stop();
            }
            if (navigator != null) navigator.ClearPath();
            Publish();
        }

        Vector3[] _patrolDestinations;
        int[][] _patrolNeighbors;

        public void InitNavigation(P13RealidadWorld world)
        {
            if (world == null) return;
            _scene = world.Scene;
            if (_scene != null)
            {
                var nodes = _scene.OfKind(P13RealidadSpatialAuthoring.SpatialKind.Patrol).OrderBy(n => n.Id).ToArray();
                _patrolDestinations = nodes.Select(n => n.transform.position).ToArray();
                _patrolNeighbors = nodes.Select(n => n.Connections).ToArray();
            }
            navigation = new P13RealidadNavigation(world);
            navigator = new P13EnemyNavigator(world, navigation);
            if (Game != null)
            {
                perception = new P13EnemyPerception(Game, navigation);
            }
            if (navigation != null)
            {
                Position = navigation.Safe(Position);
                Publish();
            }
        }

        public void ReturnToSpawnPeaceful()
        {
            var destinations = _patrolDestinations ?? P13RealidadEnemy.destinations;
            DisableProximityCapture = true;
            IsHunting = false;
            startupDelayTimer = 0f;
            waypointWaitTimer = 0f;
            State = RealidadEnemyState.Retreating;
            LastTransitionReason = "PeacefulRetreat";
            destination = 8; // Almacén
            memory = null;
            confidence = 0f;
            SeesPlayer = false;
            Alert = 0f;
            RouteTo(destinations[8], true);
            Debug.Log("[RealidadEnemy] Todas las anomalías completadas. Enemigo regresa en paz al Almacén.");
        }

        public void StartHunting(float delayBeforeMoving = 0f)
        {
            if (PatrolWaypoints == null || PatrolWaypoints.Length == 0)
            {
                AutoDetectPatrolPoints();
            }

            IsHunting = true;
            State = RealidadEnemyState.Patrolling;
            startupDelayTimer = Mathf.Max(0f, delayBeforeMoving);
            waypointWaitTimer = 0f;
            decisionTimer = 0f;
            memory = null;
            confidence = 0f;
            Alert = 0f;
            SeesPlayer = false;
            Speed = 0f;
            walking = false;
            LastTransitionReason = "StartHunting";
            PlayAnimation("idle");

            if (Agent != null && Agent.isActiveAndEnabled)
            {
                if (!Agent.isOnNavMesh)
                {
                    NavMeshHit hit;
                    if (NavMesh.SamplePosition(Position, out hit, 5.0f, NavMesh.AllAreas))
                    {
                        Agent.Warp(hit.position);
                        Position = hit.position;
                    }
                    if (Root != null) Root.rotation = Quaternion.Euler(0f, Yaw, 0f);
                }

                if (Agent.isOnNavMesh)
                {
                    Agent.ResetPath();
                    Agent.velocity = Vector3.zero;
                    Agent.isStopped = startupDelayTimer > 0f || isPaused;
                }
            }
            if (navigator != null) navigator.ClearPath();

            if (startupDelayTimer <= 0f)
            {
                PickNextDestination();
            }
            Debug.Log($"[RealidadEnemy] Enemigo iniciado en estado Patrolling con espera de {startupDelayTimer:F1}s.");
        }

        // =====================================================================
        // EVENTOS Y REACCIONES DEL MAPA
        // =====================================================================

        public void TriggerMapEvent(string eventId, Vector3 eventPosition, float speedMultiplier = 1.5f, float duration = 10f)
        {
            if (Game != null && Game.IsPhoneCallActive) return;

            HasActiveEvent = true;
            ActiveEventId = eventId;
            EventTargetPos = eventPosition;
            EventSpeedMultiplier = Mathf.Max(1.0f, speedMultiplier);
            EventTimer = duration;

            Debug.Log($"[RealidadEnemy] Evento activado: {eventId} en {eventPosition} (Vel x{EventSpeedMultiplier:F1})");

            if (IsHunting && State != RealidadEnemyState.AtDoor)
            {
                State = RealidadEnemyState.Investigating;
                investigateWaitTimer = 2.5f;
                memory = eventPosition;
                _targetSource = "MapEvent";
                RouteTo(eventPosition);
            }
        }

        public void AlertNoise(Vector3 noisePos, float intensity = 1f)
        {
            if (!gameObject.activeInHierarchy || isPaused || startupDelayTimer > 0f || DisableProximityCapture) return;
            if (Game != null && (Game.ShowModal || Game.IsPhoneCallActive || Game.IsInLocker || Game.Phase != P13RealidadGame.GamePhase.Playing)) return;
            if (P13HidingSpot.IsPlayerHidden) return;
            if (!IsHunting || State == RealidadEnemyState.Dormant || State == RealidadEnemyState.AtDoor || State == RealidadEnemyState.Retreating) return;
            if ((Game != null && Game.Sleep <= 0f) || (perception != null && perception.IsExactTracking)) return;
            if (!IsSameFloorAndHeight(noisePos)) return;

            float flatDist = Vector2.Distance(new Vector2(Position.x, Position.z), new Vector2(noisePos.x, noisePos.z));
            float maxRadius = 18f * intensity * hearingRadiusMultiplier;

            // Atenuar ruidos detrás de paredes sólidas para no atravesar salas cerradas a alcance completo
            float enemyFloorY = (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh) ? Position.y : (Position.y - 0.8f);
            Vector3 earPos = new Vector3(Position.x, enemyFloorY + 1.45f, Position.z);
            Vector3 soundPos = new Vector3(noisePos.x, (noisePos.y - 0.8f) + 1.0f, noisePos.z);
            bool wallBlocked = (Game != null && Game.World != null && !Game.World.Clear(earPos, soundPos))
                               || !IsPhysicalSegmentClear(earPos, soundPos);
            if (wallBlocked)
            {
                maxRadius *= wallNoiseAttenuation;
            }

            if (flatDist < maxRadius)
            {
                lastHeard = clock;
                if (!SeesPlayer)
                {
                    memory = noisePos;
                    _targetSource = "Noise";
                }
                if (State != RealidadEnemyState.Hunting)
                {
                    State = RealidadEnemyState.Investigating;
                    LastTransitionReason = "Noise";
                    investigateWaitTimer = 2.0f;
                    RouteTo(noisePos);
                }
            }
        }

        public void ClearMapEvent()
        {
            HasActiveEvent = false;
            ActiveEventId = "";
            EventSpeedMultiplier = 1f;
            EventTimer = 0f;
        }

        public void ApplySlow(float duration = 15f, float multiplier = 0.9f)
        {
            SlowTimer = duration;
            SlowMultiplier = Mathf.Clamp(multiplier, 0.1f, 1f);
            Debug.Log($"[RealidadEnemy] Ralentizado a x{SlowMultiplier:F2} durante {SlowTimer:F1}s tras reporte de anomalía");
        }

        public void OnAnomalyReported()
        {
            Vector3 fallbackPos = Game != null ? Game.PlayerPosition : Position;
            OnAnomalyReported(fallbackPos);
        }

        public void OnAnomalyReported(Vector3 anomalyPosition)
        {
            ApplySlow(15f, 0.9f);
            if (DisableProximityCapture || State == RealidadEnemyState.Retreating) return;
            _delayedReports.Add(new DelayedReport
            {
                Position = anomalyPosition,
                ReadyTime = clock + Mathf.Max(0f, reportInvestigationDelay)
            });
            Debug.Log($"[RealidadEnemy] Anomalía reportada en {anomalyPosition}. Se revisará en {reportInvestigationDelay:F1}s (cola={PendingReportCount}).");
        }

        void StartReportInvestigation(Vector3 targetPos)
        {
            waypointWaitTimer = 0f;
            _stuckNearTargetTimer = 0f;
            _isInvestigatingReport = true;
            State = RealidadEnemyState.Investigating;
            memory = targetPos;
            _targetSource = "Report";
            LastTransitionReason = "ReportInvestigate";
            investigateWaitTimer = Mathf.Max(0.5f, reportInspectDuration);
            RouteTo(targetPos, true);
            Debug.Log($"[RealidadEnemy] Dirigiéndose a revisar anomalía reportada en {targetPos}.");
        }

        public void TriggerHuntOnReport(Vector3 reportPosition)
        {
            if (State != RealidadEnemyState.AtDoor && State != RealidadEnemyState.Retreating)
            {
                waypointWaitTimer = 0f;
                State = RealidadEnemyState.Hunting;
                memory = reportPosition;
                _targetSource = "Report";
                lastHuntStimulusTime = clock;
                LastTransitionReason = "ReportHunt";
                RouteTo(reportPosition, true);
                Debug.Log($"[RealidadEnemy] ¡Anomalía reportada en {reportPosition}! El enemigo inicia persecución.");
            }
        }

        void ComputeVisionParameters(Vector3 flatToPlayer, float distance, out bool isCrouched, out bool flashlightTowardsEnemy, out float maxVisionDist, out float visionAngleCos)
        {
            isCrouched = Game != null && Game.Crouched;
            bool flashlightOn = Game != null && Game.Flashlight && !Game.CCTV;
            flashlightTowardsEnemy = false;
            if (flashlightOn && distance > 0.0001f)
            {
                Vector3 playerLook = Quaternion.Euler(0f, Game.Yaw, 0f) * Vector3.forward;
                Vector3 playerToEnemy = -(flatToPlayer / distance);
                // La linterna solo delata a mayor distancia cuando su haz apunta hacia la dirección del guardia
                flashlightTowardsEnemy = Vector3.Dot(playerLook, playerToEnemy) >= 0.35f;
            }

            bool sameRoom = Game != null && P13RealidadRules.Room(Game.PlayerPosition) == P13RealidadRules.Room(Position);
            if (isCrouched)
            {
                if (!flashlightOn)
                {
                    // Agachado con linterna apagada: solo detectable a distancia muy corta sin obstáculos
                    maxVisionDist = crouchedDarkVisionDistance;
                    visionAngleCos = Mathf.Cos(crouchedDarkHalfAngle * Mathf.Deg2Rad);
                    return;
                }
                maxVisionDist = sameRoom
                    ? (flashlightTowardsEnemy ? 7.5f : 5.5f)
                    : (flashlightTowardsEnemy ? 5.8f : 4.2f);
            }
            else
            {
                // Misma sala: cubre la habitación completa (hasta 9.0m, o 11.5m alumbrando al guardia).
                // Otra sala: alcance acotado a sala/pasillo contiguo (6.5m, o 7.8m alumbrando al guardia),
                // evitando avistamientos diagonales de >8.5m cruzando tres habitaciones a través de la Oficina.
                maxVisionDist = sameRoom
                    ? (flashlightTowardsEnemy ? 11.5f : 9.0f)
                    : (flashlightTowardsEnemy ? 7.8f : 6.5f);
            }

            visionAngleCos = Mathf.Cos((isCrouched ? 50f : 60f) * Mathf.Deg2Rad);
        }

        bool CheckCurrentlySeesPlayerImmediate()
        {
            if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh && Root != null)
            {
                Position = Root.position;
                Yaw = Root.eulerAngles.y;
            }
            if (Game == null || P13HidingSpot.IsPlayerHidden || Game.IsInLocker) return false;

            Vector3 flat = new Vector3(Game.PlayerPosition.x - Position.x, 0f, Game.PlayerPosition.z - Position.z);
            float distance = flat.magnitude;
            if (distance <= 0.0001f) return false;

            Vector3 forward = Root != null ? new Vector3(Root.forward.x, 0f, Root.forward.z) : (Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward);
            if (forward.sqrMagnitude > 0.0001f) forward.Normalize();
            else forward = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;

            bool isCrouched;
            bool flashlightTowardsEnemy;
            float maxVisionDist;
            float visionAngleCos;
            ComputeVisionParameters(flat, distance, out isCrouched, out flashlightTowardsEnemy, out maxVisionDist, out visionAngleCos);

            if (distance >= maxVisionDist) return false;
            if (Vector3.Dot(forward, flat / distance) < visionAngleCos) return false;

            return HasLineOfSightToPlayer(true);
        }

        /// <summary>
        /// Reacción dedicada ante un fallo de secuencia en el puzzle de luces de emergencia:
        /// - Si Realidad == 0 (rastreo exacto sobrenatural), ignora el estímulo y el boost.
        /// - Refresca el boost de +10% a 5.0s sin apilar multiplicadores ni cancelar SlowTimer.
        /// - Si ya ve al jugador, prioriza la persecución visual activa.
        /// - Si no lo ve, entra en Hunting hacia el snapshot de posición del jugador en el instante del fallo.
        /// </summary>
        public void OnPuzzleLightError(Vector3 playerSnapshotPos)
        {
            if (!gameObject.activeInHierarchy || isPaused || startupDelayTimer > 0f || DisableProximityCapture) return;
            if (!IsHunting || State == RealidadEnemyState.Dormant) return;
            if (Game != null && (Game.ShowModal || Game.IsPhoneCallActive || Game.Phase != P13RealidadGame.GamePhase.Playing)) return;

            bool exactTracking = (Game != null && Game.Sleep <= 0f) || (perception != null && perception.IsExactTracking);
            if (exactTracking)
            {
                return;
            }

            // Refrescar temporizador de +10% a 5.0s sin acumular multiplicadores ni cancelar SlowTimer
            PuzzleErrorBoostTimer = 5.0f;

            bool seesNow = CheckCurrentlySeesPlayerImmediate();
            SeesPlayer = seesNow;
            if (seesNow)
            {
                lastSeen = clock;
                lastHuntStimulusTime = -999f;
                Vector3 livePos = Game != null ? Game.PlayerPosition : playerSnapshotPos;
                memory = livePos;
                _targetSource = "Vision";
                if (State != RealidadEnemyState.AtDoor && State != RealidadEnemyState.Retreating)
                {
                    waypointWaitTimer = 0f;
                    State = RealidadEnemyState.Hunting;
                    LastTransitionReason = "Vision+ErrorLucesBoost";
                    RouteTo(livePos, true);
                }
                return;
            }

            if (State != RealidadEnemyState.AtDoor && State != RealidadEnemyState.Retreating)
            {
                waypointWaitTimer = 0f;
                State = RealidadEnemyState.Hunting;
                memory = playerSnapshotPos;
                _targetSource = "ErrorLuces";
                lastHuntStimulusTime = clock;
                LastTransitionReason = "ErrorLuces";
                RouteTo(playerSnapshotPos, true);
            }
        }

        public void ApplySpeedBoost(float duration = 5f, float multiplier = 1.25f)
        {
            SpeedBoostTimer = duration;
            SpeedBoostMultiplier = Mathf.Max(1.0f, multiplier);
            SlowTimer = 0f; // Cancela cualquier ralentización previa
            Debug.Log($"[RealidadEnemy] Acelerado a x{SpeedBoostMultiplier:F2} durante {SpeedBoostTimer:F1}s por reporte incorrecto (penalización)");
        }

        public void OnFalseReport(Vector3 reportPosition)
        {
            ApplySpeedBoost(5f, 1.25f);
            AlertNoise(reportPosition, 0.75f);
            TriggerHuntOnReport(reportPosition);
        }

        // =====================================================================
        // RUTAS Y NAVEGACIÓN
        // =====================================================================

        Vector3 _lastRouteGoal;
        float _lastRouteTime = -999f;

        public void OnFourAnomaliesCompleted()
        {
            _fourAnomaliesCompleted = true;
            ActivePatrolMode = EnemyPatrolMode.AllAnomaliesPatrol1To9;
            if (gameObject.activeInHierarchy && IsHunting && State == RealidadEnemyState.Patrolling && startupDelayTimer <= 0f && !isPaused && !_pendingPatrol7Visit)
            {
                waypointWaitTimer = 0f;
                PickNextDestination();
            }
        }

        public void OnFalseDoorOpened()
        {
            _falseDoorOpened = true;
            _pendingPatrol7Visit = true;

            if (!gameObject.activeInHierarchy || !IsHunting || State == RealidadEnemyState.Dormant || DisableProximityCapture || startupDelayTimer > 0f || isPaused)
            {
                return;
            }

            bool exactTracking = (Game != null && Game.Sleep <= 0f) || (perception != null && perception.IsExactTracking);
            if (exactTracking || SeesPlayer || State == RealidadEnemyState.AtDoor || State == RealidadEnemyState.Retreating)
            {
                return;
            }

            RouteToPatrolNode7Now();
        }

        void RouteToPatrolNode7Now()
        {
            var destinations = _patrolDestinations ?? P13RealidadEnemy.destinations;
            if (destinations == null || destinations.Length <= 7) return;

            _pendingPatrol7Visit = false;
            waypointWaitTimer = 0f;
            memory = null;
            State = RealidadEnemyState.Patrolling;
            LastTransitionReason = "FalseDoorPatrol7";
            destination = 7;
            RouteTo(destinations[7], true);
            Debug.Log("[RealidadEnemy] PuertaFalsa abierta: redirigiendo patrulla hacia Patrulla_7.");
        }

        EnemyPatrolMode EvaluateDesiredPatrolMode()
        {
            if (_fourAnomaliesCompleted || (Game != null && Game.FourAnomaliesCompleted))
                return EnemyPatrolMode.AllAnomaliesPatrol1To9;
            if (Game != null && Game.Sleep < 50f)
                return EnemyPatrolMode.RealityBelow50Graph;
            return EnemyPatrolMode.AlmacenZone;
        }

        bool IsPatrolNodeReachable(Vector3 pos, out Vector3 sampledPos)
        {
            sampledPos = pos;
            if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
            {
                NavMeshHit hit;
                if (!NavMesh.SamplePosition(pos, out hit, 2.5f, NavMesh.AllAreas))
                    return false;
                var testPath = new NavMeshPath();
                if (!Agent.CalculatePath(hit.position, testPath) || testPath.status == NavMeshPathStatus.PathInvalid)
                    return false;
                sampledPos = hit.position;
            }
            return true;
        }

        void PickNextDestination()
        {
            var destinations = _patrolDestinations ?? P13RealidadEnemy.destinations;
            var neighbors = _patrolNeighbors ?? P13RealidadEnemy.neighbors;

            // 1. Si PuertaFalsa acaba de abrirse, priorizar visita inmediata a Patrulla_7
            if (_pendingPatrol7Visit && _falseDoorOpened && destinations != null && destinations.Length > 7)
            {
                Vector3 p7Pos;
                if (IsPatrolNodeReachable(destinations[7], out p7Pos))
                {
                    _pendingPatrol7Visit = false;
                    destination = 7;
                    waypointWaitTimer = 0f;
                    LastTransitionReason = "FalseDoorPatrol7";
                    RouteTo(p7Pos, true);
                    return;
                }
            }

            // 2. Actualizar modo de patrullaje según condiciones (Realidad < 50% o 4 anomalías completadas)
            ActivePatrolMode = EvaluateDesiredPatrolMode();

            // 3. Modo inicial: Zona_Almacen_Patrol (Punto1 <-> Punto2 <-> Punto3)
            if (ActivePatrolMode == EnemyPatrolMode.AlmacenZone)
            {
                if (PatrolWaypoints == null || PatrolWaypoints.Length == 0)
                {
                    AutoDetectPatrolPoints();
                }

                if (PatrolWaypoints != null && PatrolWaypoints.Length > 0)
                {
                    int count = PatrolWaypoints.Length;
                    for (int attempt = 0; attempt < count; attempt++)
                    {
                        int idx = (currentWaypointIndex + attempt) % count;
                        Transform wp = PatrolWaypoints[idx];
                        if (wp == null) continue;

                        Vector3 targetPos;
                        if (!IsPatrolNodeReachable(wp.position, out targetPos))
                        {
                            if (!_warnedInvalidWaypoints)
                            {
                                _warnedInvalidWaypoints = true;
                                Debug.LogWarning($"[RealidadEnemy] Waypoint '{wp.name}' sin ruta válida en NavMesh; omitiendo.");
                            }
                            continue;
                        }

                        if (count <= 1)
                        {
                            currentWaypointIndex = 0;
                        }
                        else if (count == 2)
                        {
                            currentWaypointIndex = (idx + 1) % 2;
                        }
                        else
                        {
                            // Patrullaje ida y vuelta (ej. Punto1 -> Punto2 -> Punto3 -> Punto2 -> Punto1)
                            // para que el guardia no corte diagonalmente por la Oficina entre Punto3 y Punto1
                            int nextIdx = idx + _patrolDirection;
                            if (nextIdx >= count)
                            {
                                _patrolDirection = -1;
                                nextIdx = count - 2;
                            }
                            else if (nextIdx < 0)
                            {
                                _patrolDirection = 1;
                                nextIdx = 1;
                            }
                            currentWaypointIndex = nextIdx;
                        }
                        waypointWaitTimer = 0f;
                        RouteTo(targetPos, true);
                        return;
                    }

                    // Si todos los waypoints configurados son inválidos, permanecer en espera segura sin ir hacia el jugador
                    if (!_warnedInvalidWaypoints)
                    {
                        _warnedInvalidWaypoints = true;
                        Debug.LogWarning("[RealidadEnemy] Ningún waypoint de patrulla tiene ruta válida en NavMesh. Espera segura activada.");
                    }
                    if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
                    {
                        Agent.ResetPath();
                        Agent.isStopped = true;
                    }
                    waypointWaitTimer = Mathf.Max(patrolWaitMin, 1.0f);
                    return;
                }
            }

            // 4. Modo grafo: Patrulla_0..8 (Realidad < 50%) o Patrulla_1..9 (4 anomalías completadas)
            if (navigator == null && (Agent == null || !Agent.isOnNavMesh)) return;
            if (destinations == null || destinations.Length == 0) return;

            if (HasActiveEvent && EventTimer > 0)
            {
                RouteTo(EventTargetPos, true);
                return;
            }

            int minNode = ActivePatrolMode == EnemyPatrolMode.AllAnomaliesPatrol1To9 ? 1 : 0;
            int maxNode = ActivePatrolMode == EnemyPatrolMode.AllAnomaliesPatrol1To9
                ? Mathf.Min(9, destinations.Length - 1)
                : Mathf.Min(8, destinations.Length - 1);

            var candidates = new List<int>();
            if (neighbors != null && location >= 0 && location < neighbors.Length && neighbors[location] != null)
            {
                foreach (int n in neighbors[location])
                {
                    if (n < minNode || n > maxNode) continue;
                    if (n == 7 && !_falseDoorOpened) continue;
                    if (n != location) candidates.Add(n);
                }
            }

            // Si los vecinos directos no tienen nodos válidos en el rango actual, usar todos los nodos permitidos del rango
            if (candidates.Count == 0)
            {
                for (int i = minNode; i <= maxNode; i++)
                {
                    if (i == 7 && !_falseDoorOpened) continue;
                    if (i != location) candidates.Add(i);
                }
            }

            // Elegir un candidato alcanzable en NavMesh
            while (candidates.Count > 0)
            {
                int pick = UnityEngine.Random.Range(0, candidates.Count);
                int nodeIdx = candidates[pick];
                candidates.RemoveAt(pick);

                Vector3 targetPos;
                if (IsPatrolNodeReachable(destinations[nodeIdx], out targetPos))
                {
                    destination = nodeIdx;
                    waypointWaitTimer = 0f;
                    RouteTo(targetPos, true);
                    return;
                }
            }
        }

        public void RouteTo(Vector3 goal, bool force = false)
        {
            if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
            {
                if (!isPaused && startupDelayTimer <= 0f)
                {
                    Agent.isStopped = false;
                }

                // Throttling: evitar calcular ruta cada frame. Solo si la meta cambió > 0.5m o cada 0.35s
                if (!force && (goal - _lastRouteGoal).sqrMagnitude < 0.25f && (clock - _lastRouteTime) < 0.35f)
                {
                    return;
                }

                _lastRouteGoal = goal;
                _lastRouteTime = clock;

                NavMeshHit hit;
                if (NavMesh.SamplePosition(goal, out hit, 2.0f, NavMesh.AllAreas))
                {
                    Agent.SetDestination(hit.position);
                }
                else
                {
                    Agent.SetDestination(goal);
                }
                return;
            }

            // Solo usar el navegador CPU legado si NO hay NavMeshAgent activo
            if (navigator != null)
            {
                navigator.SetDestination(goal, Position, force);
            }
        }

        static readonly RaycastHit[] _sightHitBuffer = new RaycastHit[32];

        bool IsSameFloorAndHeight(Vector3 worldPos)
        {
            bool enemyFloor12 = (Game != null && Game.World != null) ? Game.World.IsFloor12(Position) : (Position.x > 20f);
            bool targetFloor12 = (Game != null && Game.World != null) ? Game.World.IsFloor12(worldPos) : (worldPos.x > 20f);
            if (enemyFloor12 != targetFloor12) return false;
            return Mathf.Abs(worldPos.y - Position.y) <= 2.2f;
        }

        static readonly Collider[] _sightOverlapBuffer = new Collider[32];

        bool IsOwnSightCollider(Collider col)
        {
            if (col == null || col.isTrigger) return true;
            Transform ht = col.transform;
            if (ht == transform || ht.IsChildOf(transform)) return true;
            if (Root != null && (ht == Root || ht.IsChildOf(Root))) return true;
            // No ignorar una pared solo porque alguien le asignó el tag Player.
            return Game != null && Game.View != null &&
                (ht == Game.View.transform || ht.IsChildOf(Game.View.transform));
        }

        bool IsSightEndpointClear(Vector3 point)
        {
            int count = Physics.OverlapSphereNonAlloc(point, 0.001f, _sightOverlapBuffer, ~0, QueryTriggerInteraction.Ignore);
            Collider[] overlaps = _sightOverlapBuffer;
            if (count == overlaps.Length)
            {
                overlaps = Physics.OverlapSphere(point, 0.001f, ~0, QueryTriggerInteraction.Ignore);
                count = overlaps.Length;
            }
            for (int i = 0; i < count; i++)
            {
                var col = overlaps[i];
                if (IsOwnSightCollider(col)) continue;
                // Concave MeshCollider no admite ClosestPoint; sus caras se prueban con rayos en ambos sentidos.
                var mesh = col as MeshCollider;
                if (mesh != null && !mesh.convex) continue;
                if ((col.ClosestPoint(point) - point).sqrMagnitude <= 0.00000001f)
                {
                    SightBlocker = col;
                    return false;
                }
            }
            return true;
        }

        bool IsSightRayClear(Vector3 from, Vector3 direction, float distance)
        {
            int count = Physics.RaycastNonAlloc(from, direction, _sightHitBuffer, distance, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit[] hits = _sightHitBuffer;
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(from, direction, distance, ~0, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            for (int i = 0; i < count; i++)
            {
                if (IsOwnSightCollider(hits[i].collider)) continue;
                SightBlocker = hits[i].collider;
                return false;
            }
            return true;
        }

        bool IsPhysicalSegmentClear(Vector3 from, Vector3 to)
        {
            if (!IsSightEndpointClear(from) || !IsSightEndpointClear(to)) return false;
            Vector3 delta = to - from;
            float dist = delta.magnitude;
            if (dist <= 0.00001f) return true;
            Vector3 dir = delta / dist;
            // Sin recortar 15 cm frente al jugador; rayos inversos cubren caras de mallas orientadas al otro lado.
            return IsSightRayClear(from, dir, dist) && IsSightRayClear(to, -dir, dist);
        }

        public bool HasLineOfSightToPlayer(bool forceRefresh = false)
        {
            if (Game == null) return false;

            // Si el jugador está escondido en un casillero o zona de escondite, no hay línea de visión
            if (P13HidingSpot.IsPlayerHidden || Game.IsInLocker)
            {
                _cachedLineOfSight = false;
                return false;
            }

            if (!IsSameFloorAndHeight(Game.PlayerPosition))
            {
                _cachedLineOfSight = false;
                return false;
            }

            // Siempre fresca: una puerta dinámica o el jugador pueden tapar el rayo sin avanzar clock.
            // forceRefresh se conserva por compatibilidad con llamadas y pruebas existentes.
            SightBlocker = null;
            SightHeadClear = false;
            SightTorsoClear = false;

            // EyeHeight es altura MUNDIAL en Game.UpdateCamera, incluso en CCTV.
            // PlayerPosition.y es una coordenada lógica: no se suma a los ojos.
            float enemyFloorY = Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh
                ? Agent.transform.position.y : Position.y - 0.8f;
            Vector3 eye = new Vector3(Position.x, enemyFloorY + 1.55f, Position.z);
            Vector3 targetHead = new Vector3(Game.PlayerPosition.x, Mathf.Max(0.35f, Game.EyeHeight - 0.1f), Game.PlayerPosition.z);
            Vector3 targetTorso = new Vector3(Game.PlayerPosition.x, Game.Crouched ? 0.55f : 0.95f, Game.PlayerPosition.z);
            SightEye = eye;
            SightHead = targetHead;
            SightTorso = targetTorso;

            bool physicalHeadClear = IsPhysicalSegmentClear(eye, targetHead);
            bool physicalTorsoClear = IsPhysicalSegmentClear(eye, targetTorso);
            bool headClear = physicalHeadClear && (Game.World == null || Game.World.Clear(eye, targetHead));
            bool torsoClear = physicalTorsoClear && (Game.World == null || Game.World.Clear(eye, targetTorso));
            SightHeadClear = headClear;
            SightTorsoClear = torsoClear;

            _cachedLineOfSight = headClear || torsoClear;
            return _cachedLineOfSight;
        }

        // =====================================================================
        // ACTUALIZACIÓN PRINCIPAL
        // =====================================================================

        public void Tick(float dt)
        {
            var destinations = _patrolDestinations ?? P13RealidadEnemy.destinations;
            walking = false; // se vuelve a marcar abajo si se mueve en este tick

            // Gate duro: pausa, modal de advertencia, llamada activa o fase distinta de Playing
            if (isPaused || (Game != null && (Game.ShowModal || Game.IsPhoneCallActive || Game.Phase != P13RealidadGame.GamePhase.Playing)))
            {
                if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
                {
                    Agent.isStopped = true;
                    Agent.velocity = Vector3.zero;
                }
                Speed = 0f;
                UpdateAudio(dt);
                return;
            }

            // Si el NavMeshAgent está activo pero no colocado en el NavMesh, posicionarlo
            if (Agent != null && Agent.isActiveAndEnabled && !Agent.isOnNavMesh)
            {
                NavMeshHit hit;
                if (NavMesh.SamplePosition(Position, out hit, 4.0f, NavMesh.AllAreas))
                {
                    Agent.Warp(hit.position);
                    Position = hit.position;
                    if (Root != null) Root.rotation = Quaternion.Euler(0f, Yaw, 0f);
                }
            }

            // Sincronizar Position y Yaw reales desde Root ANTES de evaluar visión, distancia y captura
            if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh && Root != null)
            {
                Position = Root.position;
                Yaw = Root.eulerAngles.y;
            }

            // Espera inicial efectiva tras aparición (p. ej. 1.5s tras cerrar el modal de advertencia)
            if (startupDelayTimer > 0f)
            {
                startupDelayTimer -= dt;
                SeesPlayer = false;
                Speed = 0f;
                if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
                {
                    Agent.isStopped = true;
                    Agent.velocity = Vector3.zero;
                }
                if (startupDelayTimer > 0f)
                {
                    PlayAnimation("idle");
                    UpdateAudio(dt);
                    Publish();
                    return;
                }

                startupDelayTimer = 0f;
                if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
                {
                    Agent.isStopped = false;
                }
                if (State == RealidadEnemyState.Patrolling)
                {
                    PickNextDestination();
                }
            }

            // Si está dormido o inactivo (excepto retirada pacífica al almacén)
            bool peacefulRetreat = DisableProximityCapture && State == RealidadEnemyState.Retreating;
            if (State == RealidadEnemyState.Dormant || (!IsHunting && !peacefulRetreat))
            {
                SeesPlayer = false;
                Speed = 0f;
                if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
                {
                    Agent.isStopped = true;
                    Agent.velocity = Vector3.zero;
                }
                PlayAnimation("idle");
                UpdateAudio(dt);
                Publish();
                return;
            }

            clock += dt;
            UpdateAudio(dt);

            // Inicialización tardía de percepción si no existía
            if (perception == null && Game != null && navigation != null)
            {
                perception = new P13EnemyPerception(Game, navigation);
            }

            Vector3 playerPos = Game != null ? Game.PlayerPosition : Position;
            var flat = new Vector3(playerPos.x - Position.x, 0f, playerPos.z - Position.z);
            float distance = flat.magnitude;
            Vector3 forward = Root != null ? new Vector3(Root.forward.x, 0f, Root.forward.z) : (Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward);
            if (forward.sqrMagnitude > 0.0001f) forward.Normalize();
            else forward = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;

            // Si está en retirada pacífica tras completar todas las anomalías, solo navegar al almacén sin percibir ni atacar
            if (peacefulRetreat)
            {
                SeesPlayer = false;
            }

            // Expiración de eventos temporales
            if (HasActiveEvent)
            {
                EventTimer -= dt;
                if (EventTimer <= 0) ClearMapEvent();
            }

            // 1. Evaluación de percepción según la barra de Realidad
            Vector3? perceptionTarget = null;
            bool forcePermanentHunt = false;
            float realitySpeedMultiplier = 1.0f;
            if (!peacefulRetreat && IsHunting && perception != null)
            {
                perception.Tick(dt, out perceptionTarget, out forcePermanentHunt, out realitySpeedMultiplier);
            }

            // 2. Visión del jugador (cono frontal estricto + alcance acotado por sala + linterna direccional + oclusión 3D)
            bool isCrouched;
            bool flashlightTowardsEnemy;
            float maxVisionDist;
            float visionAngleCos;
            ComputeVisionParameters(flat, distance, out isCrouched, out flashlightTowardsEnemy, out maxVisionDist, out visionAngleCos);

            bool inAngle = distance > 0.0001f && Vector3.Dot(forward, flat / distance) >= visionAngleCos;
            bool clearSight = !peacefulRetreat && IsHunting && distance < maxVisionDist && inAngle && HasLineOfSightToPlayer();

            SeesPlayer = clearSight && !P13HidingSpot.IsPlayerHidden && (Game == null || !Game.IsInLocker);

            if (SeesPlayer)
            {
                // Acumulación de confianza progresiva según distancia (inmediata de cerca, gradual a media/larga distancia)
                bool crouchedInDark = isCrouched && (Game == null || !Game.Flashlight || Game.CCTV);
                float distFactor = Mathf.InverseLerp(crouchedInDark ? 1.5f : 3.5f, Mathf.Max(crouchedInDark ? 1.6f : 3.6f, maxVisionDist), distance);
                float crouchFactor = crouchedInDark ? 0.35f : (isCrouched && distance > 3.0f ? 0.55f : 1.0f);
                float confidenceRate = Mathf.Lerp(4.2f, 1.1f, distFactor) * crouchFactor;
                confidence = Mathf.Min(1f, confidence + dt * confidenceRate);
                Alert = Mathf.Min(100f, Alert + dt * (crouchedInDark ? 25f : (isCrouched ? 45f : 95f)));

                bool closeImmediate = distance < (crouchedInDark ? crouchedDarkImmediateDistance : 4.0f);
                float huntThreshold = flashlightTowardsEnemy ? 0.35f : 0.50f;
                float investigateThreshold = 0.22f;

                if (State == RealidadEnemyState.Hunting || closeImmediate || confidence >= investigateThreshold)
                {
                    lastSeen = clock;
                    lastHuntStimulusTime = -999f;
                    memory = Game != null ? Game.PlayerPosition : Position;
                    _targetSource = "Vision";
                }

                if (!DisableProximityCapture && State != RealidadEnemyState.AtDoor && State != RealidadEnemyState.Retreating)
                {
                    if (closeImmediate || confidence >= huntThreshold)
                    {
                        if (State != RealidadEnemyState.Hunting)
                        {
                            LastTransitionReason = "Vision";
                            Debug.Log($"[RealidadEnemy] ¡Jugador avistado! Iniciando Cacería (dist={distance:F1}m, conf={confidence:F2}, hazLinterna={flashlightTowardsEnemy})");
                        }
                        State = RealidadEnemyState.Hunting;
                    }
                    else if (State != RealidadEnemyState.Hunting && confidence >= investigateThreshold)
                    {
                        State = RealidadEnemyState.Investigating;
                        LastTransitionReason = "VisionGlimpse";
                        investigateWaitTimer = 2.0f;
                    }
                }
            }
            else if (!peacefulRetreat)
            {
                if (!forcePermanentHunt)
                {
                    confidence = Mathf.Max(0f, confidence - dt * 1.0f);
                    Alert = Mathf.Max(0f, Alert - dt * 3.5f);
                    bool visualGraceExpired = (clock - lastSeen) > 3.5f;
                    bool stimulusGraceExpired = (clock - lastHuntStimulusTime) > StimulusHuntDuration;
                    if (State == RealidadEnemyState.Hunting && visualGraceExpired && stimulusGraceExpired)
                    {
                        State = RealidadEnemyState.Investigating;
                        LastTransitionReason = "LostSight";
                        investigateWaitTimer = 2.0f;
                    }
                }
            }

            // Si la barra llega a 0: cacería permanente implacable
            if (!peacefulRetreat && forcePermanentHunt)
            {
                if (State != RealidadEnemyState.AtDoor && State != RealidadEnemyState.Retreating)
                {
                    if (State != RealidadEnemyState.Hunting) LastTransitionReason = "RealidadCero";
                    State = RealidadEnemyState.Hunting;
                }
                memory = Game != null ? Game.PlayerPosition : Position;
                _targetSource = "RealidadCero";
            }
            // O si hay ping de percepción (realidad < 50%) y no ve al jugador directamente
            else if (!peacefulRetreat && perceptionTarget.HasValue && !SeesPlayer && State != RealidadEnemyState.AtDoor && State != RealidadEnemyState.Retreating)
            {
                memory = perceptionTarget.Value;
                _targetSource = "PerceptionPing";
                if (State != RealidadEnemyState.Hunting)
                {
                    State = RealidadEnemyState.Investigating;
                    LastTransitionReason = "PerceptionPing";
                    investigateWaitTimer = 2.0f;
                    RouteTo(perceptionTarget.Value);
                }
            }

            // Captura por proximidad física: requiere IA habilitada, estado Hunting activo, mismo piso/altura y ausencia de oclusión 3D
            if (IsHunting && !DisableProximityCapture && State == RealidadEnemyState.Hunting && Game != null && Game.Phase == P13RealidadGame.GamePhase.Playing)
            {
                if (!P13HidingSpot.IsPlayerHidden && !Game.IsInLocker)
                {
                    if (distance < 1.6f && IsSameFloorAndHeight(Game.PlayerPosition) && HasLineOfSightToPlayer(true))
                    {
                        var toPlayer = Game.PlayerPosition - Position;
                        toPlayer.y = 0f;
                        if (toPlayer.sqrMagnitude > 0.001f)
                        {
                            Yaw = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
                            Publish();
                        }

                        Game.TriggerCapture();
                        return;
                    }
                }
                else if (forcePermanentHunt && Game.IsInLocker)
                {
                    var occLocker = P13LockerHidingSpot.CurrentOccupiedLocker;
                    Vector3 lockerPoint = (occLocker != null) ? occLocker.transform.position : Game.PlayerPosition;
                    Vector3 flatLocker = new Vector3(lockerPoint.x - Position.x, 0f, lockerPoint.z - Position.z);
                    if (flatLocker.magnitude < 1.8f && IsSameFloorAndHeight(lockerPoint))
                    {
                        Game.TriggerCapture();
                        return;
                    }
                }
            }

            // =================================================================
            // ESTADO: En la puerta cerrada golpeando (AtDoor)
            // =================================================================
            if (State == RealidadEnemyState.AtDoor)
            {
                doorTimer -= dt;
                PlayAnimation("wall_brace_left");

                // Si el jugador abre la puerta, entra si lo ve o investiga el interior de la oficina sin filtrar escondites
                if (Game != null && Game.World != null && !Game.World.DoorClosed)
                {
                    if (forcePermanentHunt || CheckCurrentlySeesPlayerImmediate())
                    {
                        State = RealidadEnemyState.Hunting;
                        LastTransitionReason = "DoorOpened";
                        memory = Game.PlayerPosition;
                        _targetSource = forcePermanentHunt ? "RealidadCero" : "Vision";
                        RouteTo(Game.PlayerPosition, true);
                    }
                    else
                    {
                        State = RealidadEnemyState.Investigating;
                        LastTransitionReason = "DoorOpenedInvestigate";
                        investigateWaitTimer = 2.5f;
                        memory = destinations[0];
                        _targetSource = "DoorOpenedInvestigate";
                        RouteTo(destinations[0], true);
                    }
                    return;
                }

                // Golpes rítmicos a la puerta
                if (Mathf.FloorToInt(doorTimer + dt) != Mathf.FloorToInt(doorTimer) && doorTimer > 1f)
                {
                    if (Game != null && Game.Audio != null)
                    {
                        Game.Audio.Spatial("knock", Position, 0.8f);
                    }
                    if (Game != null)
                    {
                        Game.DoorShake = 0.12f;
                    }
                }

                // Termina de golpear y se retira
                if (doorTimer <= 0f)
                {
                    State = RealidadEnemyState.Retreating;
                    destination = 3; // Pasillo
                    RouteTo(destinations[3]);
                    decisionTimer = 8f;
                }

                Publish();
                return;
            }

            // Promover reportes de anomalías cuyo retraso de 5s ya venció
            if (!peacefulRetreat && IsHunting && _delayedReports.Count > 0)
            {
                for (int i = 0; i < _delayedReports.Count;)
                {
                    if (clock >= _delayedReports[i].ReadyTime)
                    {
                        _readyReportQueue.Enqueue(_delayedReports[i].Position);
                        _delayedReports.RemoveAt(i);
                    }
                    else
                    {
                        i++;
                    }
                }
            }

            // Si hay reportes listos y el guardia no está persiguiendo ni ya revisando un reporte, atender el siguiente en cola
            if (!peacefulRetreat && IsHunting && !forcePermanentHunt && !SeesPlayer &&
                State != RealidadEnemyState.Hunting && State != RealidadEnemyState.AtDoor && State != RealidadEnemyState.Retreating &&
                !(State == RealidadEnemyState.Investigating && _isInvestigatingReport) &&
                _readyReportQueue.Count > 0)
            {
                StartReportInvestigation(_readyReportQueue.Dequeue());
            }

            // Sincronizar modo de patrullaje activo con el estado actual (Realidad < 50% / 4 anomalías)
            EnemyPatrolMode desiredPatrolMode = EvaluateDesiredPatrolMode();
            bool patrolModeChanged = desiredPatrolMode != ActivePatrolMode;
            ActivePatrolMode = desiredPatrolMode;

            // =================================================================
            // LÓGICA DE DESTINO SEGÚN ESTADO
            // =================================================================
            if (State == RealidadEnemyState.Hunting)
            {
                // Si perdió de vista al jugador y no hay memoria de su posición, regresa a patrullar
                if (!forcePermanentHunt && !SeesPlayer && !memory.HasValue)
                {
                    State = RealidadEnemyState.Patrolling;
                    LastTransitionReason = "NoMemoryReturnPatrol";
                    waypointWaitTimer = UnityEngine.Random.Range(patrolWaitMin, patrolWaitMax);
                    PickNextDestination();
                    Publish();
                    return;
                }

                // Seleccionar objetivo sin filtrar nunca escondites no observados (P13HidingSpot.LastKnownPosition)
                Vector3 target;
                if (forcePermanentHunt)
                {
                    if (Game != null && Game.IsInLocker && P13LockerHidingSpot.CurrentOccupiedLocker != null)
                    {
                        target = P13LockerHidingSpot.CurrentOccupiedLocker.transform.position;
                    }
                    else
                    {
                        target = Game != null ? Game.PlayerPosition : Position;
                    }
                    memory = target;
                    _targetSource = "RealidadCero";
                }
                else if (SeesPlayer)
                {
                    target = Game != null ? Game.PlayerPosition : Position;
                    memory = target;
                    _targetSource = "Vision";
                }
                else
                {
                    target = memory.Value;
                }

                bool office = P13RealidadRules.Room(target) == 1;
                bool outsideOffice = P13RealidadRules.Room(Position) != 1;
                bool approachDoor = Game != null && Game.World != null && Game.World.DoorClosed && office && outsideOffice;

                if (approachDoor)
                {
                    destination = 9;
                    if (Vector3.Distance(Position, destinations[9]) < 0.6f)
                    {
                        State = RealidadEnemyState.AtDoor;
                        LastTransitionReason = "ClosedOfficeDoor";
                        doorTimer = 5.0f;
                        if (Agent != null && Agent.isOnNavMesh) Agent.ResetPath();
                        if (navigator != null) navigator.ClearPath();
                        if (Game != null && Game.Audio != null) Game.Audio.Spatial("knock", Position, 0.8f);
                        if (Game != null) Game.DoorShake = 0.12f;
                        return;
                    }
                    else
                    {
                        RouteTo(destinations[9]);
                    }
                }
                else
                {
                    destination = -1;
                    RouteTo(target);
                }

                bool reachedMemoryPoint = false;
                bool stalledAtObstacle = false;
                float flatToTarget = Vector2.Distance(new Vector2(Position.x, Position.z), new Vector2(target.x, target.z));
                if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
                {
                    bool routeMatchesTarget = Vector2.Distance(new Vector2(_lastRouteGoal.x, _lastRouteGoal.z), new Vector2(target.x, target.z)) < 0.6f;
                    reachedMemoryPoint = flatToTarget <= (Agent.stoppingDistance + 0.55f) ||
                                         (routeMatchesTarget && !Agent.pathPending && Agent.hasPath && Agent.remainingDistance <= (Agent.stoppingDistance + 0.4f));

                    // Si el objetivo quedó dentro de un casillero u obstáculo fuera del NavMesh, evitar quedarse atascado afuera
                    if (!SeesPlayer && !forcePermanentHunt && !Agent.pathPending)
                    {
                        bool partialOrBlocked = Agent.pathStatus != NavMeshPathStatus.PathComplete || !Agent.hasPath ||
                                                Agent.remainingDistance <= (Agent.stoppingDistance + 0.45f);
                        if (partialOrBlocked && Agent.velocity.sqrMagnitude < 0.04f && flatToTarget < 2.2f)
                        {
                            _stuckNearTargetTimer += dt;
                            stalledAtObstacle = _stuckNearTargetTimer >= 1.0f;
                        }
                        else
                        {
                            _stuckNearTargetTimer = 0f;
                        }
                    }
                    else
                    {
                        _stuckNearTargetTimer = 0f;
                    }
                }
                else if (navigator != null)
                {
                    reachedMemoryPoint = flatToTarget <= 0.65f || navigator.ReachedDestination;
                }

                // Si llegó al último punto válido conocido (o al borde de un casillero) y ya no ve al jugador, investiga brevemente y limpia el rastro
                if (!SeesPlayer && !forcePermanentHunt && memory.HasValue && (reachedMemoryPoint || stalledAtObstacle))
                {
                    State = RealidadEnemyState.Investigating;
                    LastTransitionReason = stalledAtObstacle ? "BlockedAtLockerOrObstacle" : "ReachedMemory";
                    lastHuntStimulusTime = -999f;
                    investigateWaitTimer = stalledAtObstacle ? 2.0f : 3.0f;
                    _isInvestigatingReport = false;
                    _stuckNearTargetTimer = 0f;
                    memory = null;
                    if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
                    {
                        Agent.ResetPath();
                        Agent.isStopped = true;
                        Agent.velocity = Vector3.zero;
                    }
                }
            }
            else if (State == RealidadEnemyState.Investigating)
            {
                if (memory.HasValue)
                {
                    Vector3 invTarget = memory.Value;
                    RouteTo(invTarget);

                    bool reachedInvestigate = false;
                    bool stalledAtInv = false;
                    float flatToInv = Vector2.Distance(new Vector2(Position.x, Position.z), new Vector2(invTarget.x, invTarget.z));
                    if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
                    {
                        bool routeMatchesInv = Vector2.Distance(new Vector2(_lastRouteGoal.x, _lastRouteGoal.z), new Vector2(invTarget.x, invTarget.z)) < 0.6f;
                        reachedInvestigate = flatToInv <= (Agent.stoppingDistance + 0.55f) ||
                                             (routeMatchesInv && !Agent.pathPending && (!Agent.hasPath || Agent.remainingDistance <= (Agent.stoppingDistance + 0.4f)));

                        if (!Agent.pathPending)
                        {
                            bool partialOrBlocked = Agent.pathStatus != NavMeshPathStatus.PathComplete || !Agent.hasPath ||
                                                    Agent.remainingDistance <= (Agent.stoppingDistance + 0.45f);
                            if (partialOrBlocked && Agent.velocity.sqrMagnitude < 0.04f && flatToInv < 2.2f)
                            {
                                _stuckNearTargetTimer += dt;
                                stalledAtInv = _stuckNearTargetTimer >= 1.0f;
                            }
                            else
                            {
                                _stuckNearTargetTimer = 0f;
                            }
                        }
                    }
                    else if (navigator != null)
                    {
                        reachedInvestigate = flatToInv <= 0.65f || navigator.ReachedDestination;
                    }

                    if (reachedInvestigate || stalledAtInv)
                    {
                        if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
                        {
                            Agent.isStopped = true;
                            Agent.velocity = Vector3.zero;
                        }
                        investigateWaitTimer -= dt;
                        if (investigateWaitTimer <= 0f)
                        {
                            _stuckNearTargetTimer = 0f;
                            if (_readyReportQueue.Count > 0)
                            {
                                StartReportInvestigation(_readyReportQueue.Dequeue());
                            }
                            else
                            {
                                _isInvestigatingReport = false;
                                memory = null;
                                State = RealidadEnemyState.Patrolling;
                                LastTransitionReason = "InvestigateFinishedReturnPatrol";
                                PickNextDestination();
                            }
                        }
                    }
                }
                else
                {
                    if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
                    {
                        Agent.isStopped = true;
                        Agent.velocity = Vector3.zero;
                    }
                    investigateWaitTimer -= dt;
                    if (investigateWaitTimer <= 0f)
                    {
                        _stuckNearTargetTimer = 0f;
                        if (_readyReportQueue.Count > 0)
                        {
                            StartReportInvestigation(_readyReportQueue.Dequeue());
                        }
                        else
                        {
                            _isInvestigatingReport = false;
                            State = RealidadEnemyState.Patrolling;
                            LastTransitionReason = "InvestigateFinishedReturnPatrol";
                            PickNextDestination();
                        }
                    }
                }
            }
            else if (State == RealidadEnemyState.Patrolling)
            {
                if (patrolModeChanged)
                {
                    waypointWaitTimer = 0f;
                    PickNextDestination();
                }

                if (waypointWaitTimer > 0f)
                {
                    if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
                    {
                        Agent.isStopped = true;
                        Agent.velocity = Vector3.zero;
                    }
                    waypointWaitTimer -= dt;
                    if (waypointWaitTimer <= 0f)
                    {
                        waypointWaitTimer = 0f;
                        location = destination >= 0 ? destination : location;
                        PickNextDestination();
                    }
                }
                else
                {
                    bool reachedPatrol = false;
                    bool needsImmediateDestination = false;
                    if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
                    {
                        if (!Agent.pathPending)
                        {
                            if (Agent.hasPath)
                            {
                                if (Agent.pathStatus == NavMeshPathStatus.PathInvalid)
                                {
                                    needsImmediateDestination = true;
                                }
                                else
                                {
                                    reachedPatrol = Agent.remainingDistance <= (Agent.stoppingDistance + 0.35f);
                                }
                            }
                            else
                            {
                                needsImmediateDestination = true;
                            }
                        }
                    }
                    else if (navigator != null)
                    {
                        if (!navigator.HasPath) needsImmediateDestination = true;
                        else reachedPatrol = navigator.ReachedDestination;
                    }

                    if (needsImmediateDestination)
                    {
                        PickNextDestination();
                    }
                    else if (reachedPatrol)
                    {
                        waypointWaitTimer = UnityEngine.Random.Range(patrolWaitMin, patrolWaitMax);
                        if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
                        {
                            Agent.ResetPath();
                            Agent.isStopped = true;
                            Agent.velocity = Vector3.zero;
                        }
                    }
                }
            }
            else if (State == RealidadEnemyState.Retreating)
            {
                bool reachedRetreat = false;
                if (Agent != null && Agent.isOnNavMesh)
                {
                    reachedRetreat = !Agent.pathPending && Agent.remainingDistance <= (Agent.stoppingDistance + 0.4f);
                }
                else if (navigator != null)
                {
                    reachedRetreat = navigator.ReachedDestination || Vector3.Distance(Position, destinations[8]) < 1.0f;
                }

                if (reachedRetreat)
                {
                    if (DisableProximityCapture)
                    {
                        State = RealidadEnemyState.Dormant;
                        Speed = 0f;
                        PlayAnimation("idle");
                        return;
                    }
                    State = RealidadEnemyState.Patrolling;
                    decisionTimer = UnityEngine.Random.Range(patrolWaitMin, patrolWaitMax);
                    PickNextDestination();
                }
            }

            // =================================================================
            // CÁLCULO DE VELOCIDAD Y MOVIMIENTO
            // =================================================================
            // Factor inicial suave (mínimo 90% en lugar del 80% previo para no ralentizar tanto el patrullaje)
            float sleepNorm = Game != null ? Mathf.Clamp01(Game.Sleep / 100f) : 1f;
            float initialSpeedFactor = (clock < 180f || sleepNorm >= 0.5f) ? 0.90f : Mathf.Lerp(1.0f, 0.90f, sleepNorm);

            float baseSpeed = State == RealidadEnemyState.Hunting ? Mathf.Lerp(2.2f, 1.6f, sleepNorm) :
                              State == RealidadEnemyState.Investigating ? (investigateBaseSpeed * initialSpeedFactor) : (patrolBaseSpeed * initialSpeedFactor);

            float desiredSpeed = baseSpeed;
            if (realitySpeedMultiplier > 1.0f)
            {
                desiredSpeed *= realitySpeedMultiplier; // +50% en realidad 0
            }
            if (HasActiveEvent)
            {
                desiredSpeed *= EventSpeedMultiplier;
            }
            if (SlowTimer > 0f)
            {
                SlowTimer -= dt;
                desiredSpeed *= SlowMultiplier; // -10% de velocidad (x0.9) tras reporte correcto
            }
            if (SpeedBoostTimer > 0f)
            {
                SpeedBoostTimer -= dt;
                desiredSpeed *= SpeedBoostMultiplier; // +25% de velocidad (x1.25) por 5s tras reporte incorrecto
            }
            if (PuzzleErrorBoostTimer > 0f)
            {
                PuzzleErrorBoostTimer = Mathf.Max(0f, PuzzleErrorBoostTimer - dt);
                bool exactModeNow = forcePermanentHunt || (Game != null && Game.Sleep <= 0f) || (perception != null && perception.IsExactTracking);
                if (PuzzleErrorBoostTimer > 0f && !exactModeNow)
                {
                    desiredSpeed *= PuzzleErrorBoostMultiplier; // +10% de velocidad (x1.10) por 5s tras error en puzzle de luces
                }
            }
            LastCalculatedDesiredSpeed = desiredSpeed;

            if (Agent != null && Agent.isOnNavMesh)
            {
                Agent.speed = desiredSpeed;
                Position = Root != null ? Root.position : transform.position;
                Yaw = Root != null ? Root.eulerAngles.y : transform.eulerAngles.y;
                walking = Agent.velocity.sqrMagnitude > 0.04f;
                Speed = Agent.velocity.magnitude;

                if (walking)
                {
                    string animName = State == RealidadEnemyState.Hunting ? "run" : State == RealidadEnemyState.Investigating ? "walk" : "patrol";
                    PlayAnimation(animName, Mathf.Clamp(Speed / (State == RealidadEnemyState.Hunting ? 2.2f : 0.95f), 0.7f, 1.5f));
                }
                else
                {
                    PlayAnimation("idle");
                }
            }
            else
            {
                Speed = Mathf.MoveTowards(Speed, desiredSpeed, dt * 2.8f);

                bool moving = navigator != null && navigator.HasPath && Speed > 0.05f;
                if (moving)
                {
                    float newYaw;
                    float travelled;
                    Position = navigator.TickMovement(Position, Speed, dt, Yaw, out newYaw, out travelled);
                    Yaw = newYaw;
                    walking = travelled > 0.001f;

                    string animName = State == RealidadEnemyState.Hunting ? "run" : State == RealidadEnemyState.Investigating ? "walk" : "patrol";
                    PlayAnimation(animName, Mathf.Clamp(Speed / (State == RealidadEnemyState.Hunting ? 2.2f : 0.95f), 0.7f, 1.5f));
                }
                else
                {
                    Speed = 0f;
                    PlayAnimation("idle");
                }

                Publish();
            }
        }

        public void PlayAnimation(string name, float speed = 1f, bool loop = true)
        {
            if (Anim == null) return;

            if (Anim[name] == null)
            {
                if (Anim["idle"] == null) return;
                name = "idle";
            }

            if (currentAnimPlaying != name)
            {
                Anim.CrossFade(name, 0.22f);
                currentAnimPlaying = name;
            }

            Anim[name].wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;
            Anim[name].speed = speed;
        }

        public void Pause(bool p)
        {
            isPaused = p;
            if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
            {
                Agent.isStopped = p || startupDelayTimer > 0f || waypointWaitTimer > 0f || State == RealidadEnemyState.Dormant;
                if (p) Agent.velocity = Vector3.zero;
            }
            if (Anim != null)
            {
                foreach (AnimationState s in Anim)
                {
                    s.speed = p ? 0f : 1f;
                }
            }
            if (breathingSource != null)
            {
                if (p && breathingSource.isPlaying) breathingSource.Pause();
                else if (!p && breathingSource.volume > 0.01f) breathingSource.UnPause();
            }
            // Al reanudar, UpdateStepLoops los vuelve a sonar si sigue caminando
            if (p)
            {
                if (stepSource != null && stepSource.isPlaying) stepSource.Pause();
                if (dragSource != null && dragSource.isPlaying) dragSource.Pause();
            }
        }

        void UpdateAudio(float dt)
        {
            if (breathingSource == null) SetupAudio();
            if (breathingSource == null || Game == null) return;

            // Si el juego está pausado, en captura o la advertencia está activa, pausar audio
            if (Game.ShowModal || Game.Phase != P13RealidadGame.GamePhase.Playing)
            {
                if (breathingSource.isPlaying) breathingSource.Pause();
                if (stepSource != null && stepSource.isPlaying) stepSource.Pause();
                if (dragSource != null && dragSource.isPlaying) dragSource.Pause();
                return;
            }
            else
            {
                if (!breathingSource.isPlaying && State != RealidadEnemyState.Dormant && BreathingClip != null)
                {
                    breathingSource.UnPause();
                    if (!breathingSource.isPlaying) breathingSource.Play();
                }
            }

            UpdateStepLoops(dt);

            // En reposo inicial (Dormant), la respiración está silenciada
            if (State == RealidadEnemyState.Dormant)
            {
                breathingSource.volume = 0f;
                return;
            }

            // Distancia al jugador
            float dist = Vector3.Distance(Position, Game.PlayerPosition);

            // Factor de cercanía (1 en contacto directo, 0 a MaxHearingDistance)
            float proximity = Mathf.Clamp01(1f - (dist / MaxHearingDistance));

            // Curva exponencial cuadrática para que la cercanía (< 5m) se sienta muy intensa
            float volFactor = Mathf.Pow(proximity, 1.35f);

            // En persecución (Hunting) la respiración es más intensa y agitada
            bool hunting = State == RealidadEnemyState.Hunting;
            float targetVolume = volFactor * MaxBreathingVolume * (hunting ? 1.0f : 0.75f);
            float targetPitch = hunting ? 1.12f : 0.95f;

            breathingSource.volume = Mathf.MoveTowards(breathingSource.volume, targetVolume, dt * 1.5f);
            breathingSource.pitch = Mathf.MoveTowards(breathingSource.pitch, targetPitch, dt * 0.8f);

            if (breathingSource.volume > 0.01f && !breathingSource.isPlaying && BreathingClip != null)
            {
                breathingSource.Play();
            }
        }

        // Pasos: las pisadas (90 s) y el arrastre (12 s) son grabaciones continuas, así que suenan en bucle
        // mientras camina y se apagan al detenerse. Lanzar el clip entero en cada paso acumulaba decenas de copias.
        void UpdateStepLoops(float dt)
        {
            float target = 0f;
            if (walking)
            {
                float dist = Vector3.Distance(Position, Game.PlayerPosition);
                float proximity = Mathf.Clamp01(1f - (dist / (MaxHearingDistance + 2f)));
                target = Mathf.Pow(proximity, 1.25f) * MaxFootstepVolume * (State == RealidadEnemyState.Hunting ? 1.0f : 0.85f);
            }
            float pitch = State == RealidadEnemyState.Hunting ? 1.15f : 1f;
            FadeLoop(stepSource, target, pitch, FeetLoopStart, dt);
            FadeLoop(dragSource, target * 0.6f, pitch, 0f, dt);
        }

        static void FadeLoop(AudioSource source, float target, float pitch, float loopStart, float dt)
        {
            if (source == null || source.clip == null) return;
            source.volume = Mathf.MoveTowards(source.volume, target, dt * 3f);
            source.pitch = pitch;
            if (source.volume > 0.01f)
            {
                if (!source.isPlaying)
                {
                    source.UnPause();
                    if (!source.isPlaying)
                    {
                        source.Play();
                        source.time = UnityEngine.Random.Range(loopStart, source.clip.length * 0.9f);
                    }
                }
                // Al dar la vuelta, saltar el fundido de entrada del clip
                if (source.time < loopStart) source.time = loopStart;
            }
            else if (source.isPlaying)
            {
                source.Pause();
            }
        }

        void OnDestroy()
        {
            if (breathingSource != null)
            {
                breathingSource.Stop();
            }
            if (stepSource != null)
            {
                stepSource.Stop();
            }
            if (dragSource != null)
            {
                dragSource.Stop();
            }
        }

        public float Interference(Vector3 cameraPos)
        {
            float d = Vector3.Distance(Position + Vector3.up * 1.2f, cameraPos);
            return d < 6f ? (1f - d / 6f) * 0.7f : 0f;
        }

        /// <summary>
        /// Prepara y bloquea al enemigo en posición de captura cara a cara con el jugador a distancia de agarre (0.85m).
        /// </summary>
        public void PrepareForCapture(Vector3 playerPos, float playerEyeHeight)
        {
            // Detener y pausar el agente de navegación para control directo de cinemática
            if (Agent != null && Agent.isOnNavMesh)
            {
                Agent.isStopped = true;
                Agent.ResetPath();
            }

            // Calcular posición a 0.85m exactos frente al jugador
            Vector3 toEnemy = Position - playerPos;
            toEnemy.y = 0f;
            if (toEnemy.sqrMagnitude < 0.01f)
            {
                toEnemy = Quaternion.Euler(0, Yaw, 0) * Vector3.back;
            }
            Vector3 grabPos = playerPos + toEnemy.normalized * 0.85f;

            Position = grabPos;
            Vector3 facePlayer = (playerPos - Position);
            facePlayer.y = 0f;
            if (facePlayer.sqrMagnitude > 0.001f)
            {
                Yaw = Mathf.Atan2(facePlayer.x, facePlayer.z) * Mathf.Rad2Deg;
            }

            if (Agent != null && Agent.isOnNavMesh)
            {
                Agent.Warp(grabPos);
            }

            if (Root != null)
            {
                Root.position = grabPos;
                Root.rotation = Quaternion.Euler(0, Yaw, 0);
            }

            State = RealidadEnemyState.Hunting;
            Speed = 0f;
            PlayAnimation("grab", 1.2f, false);
        }

        public void Publish()
        {
            if (Game != null && Game.Phase == P13RealidadGame.GamePhase.Capture)
            {
                if (Root != null)
                {
                    Root.position = Position;
                    Root.rotation = Quaternion.Euler(0, Yaw, 0);
                }
                return;
            }

            if (Agent != null && Agent.isOnNavMesh)
            {
                if (Root != null)
                {
                    Position = Root.position;
                    Yaw = Root.eulerAngles.y;
                }
                return;
            }

            if (Root != null)
            {
                Root.position = Position;
                Root.rotation = Quaternion.Euler(0, Yaw, 0);
            }
        }
    }
}
