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

        [Header("Penalización por Reporte Incorrecto")]
        public float SpeedBoostTimer = 0f;
        public float SpeedBoostMultiplier = 1.25f;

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
        float decisionTimer = 5f;
        float doorTimer = 0f;
        float confidence = 0f;
        float lastSeen = -999f;
        float lastHeard = -999f;
        float investigateWaitTimer = 0f;

        // Optimizaciones de rendimiento (Caché de visión e intervalos)
        float _lastSightCheckTime = -999f;
        bool _cachedLineOfSight = false;
        const float SightCheckInterval = 0.08f; // 12 chequeos por segundo en vez de 60+, ahorrando 85% de CPU

        void Awake()
        {
            SetupCharacter();
            ApplySpawnPosition();
        }

        public void AutoDetectPatrolPoints()
        {
            var zone = GameObject.Find("Zona_Almacen_Patrol");
            if (zone != null)
            {
                var list = new List<Transform>();
                foreach (Transform child in zone.transform)
                {
                    list.Add(child);
                }
                if (list.Count > 0)
                {
                    PatrolWaypoints = list.ToArray();
                    Debug.Log($"[RealidadEnemy] Se cargaron {PatrolWaypoints.Length} waypoints de 'Zona_Almacen_Patrol'.");
                    return;
                }
            }

            // Si por alguna razón no existe el GameObject o no tiene hijos, usar puntos de respaldo
            if (PatrolWaypoints == null || PatrolWaypoints.Length == 0)
            {
                var fallbackParent = new GameObject("Zona_Almacen_Patrol_Fallback");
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
                if (Agent == null) Agent = GetComponentInChildren<NavMeshAgent>();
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
                if (Agent == null) Agent = GetComponentInChildren<NavMeshAgent>();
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
                if (Agent.isOnNavMesh)
                {
                    Agent.ResetPath();
                }
            }

            clock = 0f; confidence = 0f; Alert = 0f; Speed = 0f; SeesPlayer = false;
            lastSeen = -999f; lastHeard = -999f; doorTimer = 0f; investigateWaitTimer = 0f;
            DisableProximityCapture = false; ClearMapEvent(); currentAnimPlaying = "";
            location = 8;
            destination = 8;
            State = RealidadEnemyState.Dormant;
            IsHunting = false;
            memory = null;
            SlowTimer = 0f;
            SpeedBoostTimer = 0f;
            walking = false;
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
            State = RealidadEnemyState.Retreating;
            destination = 8; // Almacén
            memory = null;
            confidence = 0f;
            SeesPlayer = false;
            Alert = 0f;
            if (navigator != null)
            {
                navigator.SetDestination(destinations[8], Position, true);
            }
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
            decisionTimer = delayBeforeMoving;
            memory = null;
            confidence = 0f;
            Alert = 0f;
            SeesPlayer = false;
            Speed = 0f;
            PlayAnimation("idle");
            if (Agent != null && Agent.isOnNavMesh)
            {
                Agent.ResetPath();
            }
            if (navigator != null) navigator.ClearPath();

            // Asignar primer destino de inmediato
            PickNextDestination();
            Debug.Log($"[RealidadEnemy] Enemigo iniciado en estado Patrolling con espera de {delayBeforeMoving:F1}s.");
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
                RouteTo(eventPosition);
            }
        }

        public void AlertNoise(Vector3 noisePos, float intensity = 1f)
        {
            if (Game != null && (Game.IsPhoneCallActive || Game.IsInLocker)) return;
            if (P13HidingSpot.IsPlayerHidden) return;
            if (!IsHunting || State == RealidadEnemyState.AtDoor) return;

            float dist = Vector3.Distance(Position, noisePos);
            if (dist < 18f * intensity)
            {
                lastHeard = clock;
                memory = noisePos;
                if (State != RealidadEnemyState.Hunting)
                {
                    State = RealidadEnemyState.Investigating;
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
            ApplySlow(15f, 0.9f);
            Vector3 reportPos = Game != null ? Game.PlayerPosition : Position;
            TriggerHuntOnReport(reportPos);
        }

        public void TriggerHuntOnReport(Vector3 reportPosition)
        {
            if (State != RealidadEnemyState.AtDoor && State != RealidadEnemyState.Retreating)
            {
                State = RealidadEnemyState.Hunting;
                memory = reportPosition;
                RouteTo(reportPosition);
                Debug.Log($"[RealidadEnemy] ¡Anomalía reportada en {reportPosition}! El enemigo inicia persecución.");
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

        void PickNextDestination()
        {
            if (PatrolWaypoints == null || PatrolWaypoints.Length == 0)
            {
                AutoDetectPatrolPoints();
            }

            if (PatrolWaypoints != null && PatrolWaypoints.Length > 0)
            {
                Transform wp = PatrolWaypoints[currentWaypointIndex];
                currentWaypointIndex = (currentWaypointIndex + 1) % PatrolWaypoints.Length;
                if (wp != null)
                {
                    Debug.Log($"[RealidadEnemy] Patrullando hacia waypoint '{wp.name}' en {wp.position}");
                    RouteTo(wp.position, true);
                    return;
                }
            }

            var destinations = _patrolDestinations ?? P13RealidadEnemy.destinations;
            var neighbors = _patrolNeighbors ?? P13RealidadEnemy.neighbors;
            if (navigator == null && (Agent == null || !Agent.isOnNavMesh)) return;

            if (HasActiveEvent && EventTimer > 0)
            {
                RouteTo(EventTargetPos, true);
                return;
            }

            int next = -1;
            if (neighbors != null && location >= 0 && location < neighbors.Length)
            {
                var choices = new List<int>(neighbors[location]);
                if (choices.Count > 0)
                {
                    next = choices[UnityEngine.Random.Range(0, choices.Count)];
                }
            }

            if (next < 0)
            {
                next = UnityEngine.Random.Range(0, destinations.Length);
            }

            destination = next;
            RouteTo(destinations[destination], true);
        }

        public void RouteTo(Vector3 goal, bool force = false)
        {
            if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
            {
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

        public bool HasLineOfSightToPlayer()
        {
            if (Game == null) return false;

            // Si el jugador está escondido en un casillero o zona de escondite, no hay línea de visión
            if (P13HidingSpot.IsPlayerHidden || Game.IsInLocker)
            {
                _cachedLineOfSight = false;
                return false;
            }

            // Retornar valor en caché si no ha pasado el intervalo mínimo
            if (clock - _lastSightCheckTime < SightCheckInterval)
            {
                return _cachedLineOfSight;
            }

            _lastSightCheckTime = clock;

            Vector3 eye = Position + Vector3.up * 1.5f;
            Vector3 targetHead = Game.PlayerPosition + Vector3.up * Mathf.Max(0.5f, Game.EyeHeight - 0.2f);
            Vector3 targetTorso = Game.PlayerPosition + Vector3.up * 0.9f;

            // 1. Comprobación geométrica autorizada con los obstáculos de paredes del mundo (World.Clear)
            if (Game.World != null)
            {
                bool clearHead = Game.World.Clear(eye, targetHead);
                bool clearTorso = Game.World.Clear(eye, targetTorso);
                if (!clearHead || !clearTorso)
                {
                    _cachedLineOfSight = false;
                    return false;
                }
            }

            // 2. Raycast físico nativo contra colliders 3D (paredes, casilleros, puertas)
            Vector3 delta = targetHead - eye;
            float dist = delta.magnitude;
            if (dist > 0.3f)
            {
                RaycastHit hit;
                if (Physics.Raycast(eye, delta.normalized, out hit, dist - 0.2f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform != transform && !hit.transform.IsChildOf(transform) && (Root == null || (hit.transform != Root && !hit.transform.IsChildOf(Root))))
                    {
                        _cachedLineOfSight = false;
                        return false;
                    }
                }
            }

            // 3. Comprobación complementaria con NavMesh para verificar si el corte del mapa bloquea la visión
            if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
            {
                NavMeshHit navHit;
                if (NavMesh.Raycast(Position, Game.PlayerPosition, out navHit, NavMesh.AllAreas))
                {
                    _cachedLineOfSight = false;
                    return false;
                }
            }

            _cachedLineOfSight = true;
            return true;
        }

        // =====================================================================
        // ACTUALIZACIÓN PRINCIPAL
        // =====================================================================

        public void Tick(float dt)
        {
            var destinations = _patrolDestinations ?? P13RealidadEnemy.destinations;
            clock += dt;
            UpdateAudio(dt);
            walking = false; // se vuelve a marcar abajo si se mueve en este tick

            // Si el NavMeshAgent está activo pero no colocado en el NavMesh, posicionarlo
            if (Agent != null && Agent.isActiveAndEnabled && !Agent.isOnNavMesh)
            {
                NavMeshHit hit;
                if (NavMesh.SamplePosition(Position, out hit, 4.0f, NavMesh.AllAreas))
                {
                    Agent.Warp(hit.position);
                }
            }

            // Inicialización tardía de percepción si no existía
            if (perception == null && Game != null && navigation != null)
            {
                perception = new P13EnemyPerception(Game, navigation);
            }

            var eye = Position + Vector3.up * 1.5f;
            var playerTarget = Game != null ? (Game.PlayerPosition + Vector3.up * Mathf.Max(0.5f, Game.EyeHeight - 0.2f)) : Position;
            var delta = playerTarget - eye;
            var flat = new Vector3(delta.x, 0, delta.z);
            float distance = flat.magnitude;
            var forward = Quaternion.Euler(0, Yaw, 0) * Vector3.forward;

            // Detección de visión directa al jugador (NavMesh raycast + cajas lógicas + colliders físicos)
            Vector3 playerTorso = Game != null ? (Game.PlayerPosition + Vector3.up * 0.9f) : playerTarget;
            bool clearSight = HasLineOfSightToPlayer();

            // Captura por proximidad física (contacto directo)
            if (!DisableProximityCapture && distance < 1.6f && clearSight && !P13HidingSpot.IsPlayerHidden && (Game == null || !Game.IsInLocker))
            {
                if (Game != null && Game.Phase == P13RealidadGame.GamePhase.Playing)
                {
                    var toPlayer = (Game.PlayerPosition - Position);
                    toPlayer.y = 0;
                    if (toPlayer.sqrMagnitude > 0.001f)
                    {
                        Yaw = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
                        Publish();
                    }

                    Game.TriggerCapture();
                    return;
                }
            }

            // Si está dormido (primeros segundos antes de cerrar la advertencia)
            if (!IsHunting || State == RealidadEnemyState.Dormant)
            {
                Speed = 0f;
                PlayAnimation("idle");
                Publish();
                return;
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
            if (perception != null)
            {
                perception.Tick(dt, out perceptionTarget, out forcePermanentHunt, out realitySpeedMultiplier);
            }

            // 2. Visión del jugador
            bool flashlightOn = Game != null && Game.Flashlight;
            bool isCrouched = Game != null && Game.Crouched;

            int playerRoom = Game != null ? P13RealidadRules.Room(Game.PlayerPosition) : 0;
            int enemyRoom = P13RealidadRules.Room(Position);
            bool sameRoom = playerRoom == enemyRoom;

            // Rango de visión reactivo y natural:
            // - De pie: hasta 12.5m (o 18m con linterna o 15m en la misma sala)
            // - Agachado: hasta 6.5m (o 11m con linterna)
            float maxVisionDist = isCrouched
                ? (flashlightOn ? 11.0f : 6.5f)
                : (flashlightOn ? 18.0f : (sameRoom ? 15.0f : 12.5f));

            // Cono de visión: 60° a cada lado (120° en total). A menos de 1.8m tiene visión periférica total
            float visionAngleCos = Mathf.Cos((isCrouched ? 50f : 60f) * Mathf.Deg2Rad);
            bool inAngle = distance < 1.8f || Vector3.Dot(forward, flat.normalized) >= visionAngleCos;

            SeesPlayer = distance < maxVisionDist && inAngle && clearSight && !P13HidingSpot.IsPlayerHidden && (Game == null || !Game.IsInLocker);

            if (SeesPlayer)
            {
                // Al detectar al jugador con línea de visión despejada
                float confidenceRate = (isCrouched && distance > 3.0f) ? 1.8f : 4.0f;
                confidence = Mathf.Min(1f, confidence + dt * confidenceRate);
                lastSeen = clock;
                Alert = Mathf.Min(100f, Alert + dt * (isCrouched ? 45f : 95f));

                // Guardar la posición en memoria de inmediato para perseguirlo
                memory = Game != null ? Game.PlayerPosition : Position;

                if (!DisableProximityCapture && State != RealidadEnemyState.AtDoor && State != RealidadEnemyState.Retreating)
                {
                    // Si lo ve de cerca (< 4.0m) o acumula suficiente confianza visual: inicia cacería directa
                    // Si lleva linterna a mayor distancia, acumula confianza rápidamente antes de pasar a Hunting
                    if (confidence >= 0.35f || distance < 4.0f || (flashlightOn && confidence >= 0.15f))
                    {
                        if (State != RealidadEnemyState.Hunting)
                        {
                            Debug.Log($"[RealidadEnemy] ¡Jugador avistado! Iniciando Cacería (dist={distance:F1}m, conf={confidence:F2}, linterna={flashlightOn})");
                        }
                        State = RealidadEnemyState.Hunting;
                    }
                    else if (State != RealidadEnemyState.Hunting)
                    {
                        State = RealidadEnemyState.Investigating;
                        investigateWaitTimer = 2.0f;
                    }
                }
            }
            else
            {
                if (!forcePermanentHunt)
                {
                    confidence = Mathf.Max(0f, confidence - dt * 1.0f);
                    Alert = Mathf.Max(0f, Alert - dt * 3.5f);
                    // Mantiene la cacería hacia la última posición conocida durante 3.5 segundos antes de pasar a investigar
                    if (State == RealidadEnemyState.Hunting && clock - lastSeen > 3.5f)
                    {
                        State = RealidadEnemyState.Investigating;
                        investigateWaitTimer = 2.0f;
                    }
                }
            }

            // Si la barra llega a 0: cacería permanente implacable
            if (forcePermanentHunt)
            {
                if (State != RealidadEnemyState.AtDoor && State != RealidadEnemyState.Retreating)
                {
                    State = RealidadEnemyState.Hunting;
                }
                memory = Game != null ? Game.PlayerPosition : Position;
            }
            // O si hay ping de percepción (realidad < 50%) y no ve al jugador directamente
            else if (perceptionTarget.HasValue && !SeesPlayer && State != RealidadEnemyState.AtDoor && State != RealidadEnemyState.Retreating)
            {
                memory = perceptionTarget.Value;
                if (State != RealidadEnemyState.Hunting)
                {
                    State = RealidadEnemyState.Investigating;
                    investigateWaitTimer = 2.0f;
                    RouteTo(perceptionTarget.Value);
                }
            }

            // =================================================================
            // ESTADO: En la puerta cerrada golpeando (AtDoor)
            // =================================================================
            if (State == RealidadEnemyState.AtDoor)
            {
                doorTimer -= dt;
                PlayAnimation("wall_brace_left");

                // Si el jugador abre la puerta, entra y caza
                if (Game != null && Game.World != null && !Game.World.DoorClosed)
                {
                    State = RealidadEnemyState.Hunting;
                    memory = Game.PlayerPosition;
                    RouteTo(Game.PlayerPosition);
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

            // =================================================================
            // LÓGICA DE DESTINO SEGÚN ESTADO
            // =================================================================
            if (State == RealidadEnemyState.Hunting)
            {
                // Si perdió de vista al jugador y no hay memoria de su posición, regresa a patrullar
                if (!forcePermanentHunt && !SeesPlayer && !memory.HasValue)
                {
                    State = RealidadEnemyState.Patrolling;
                    decisionTimer = 2.0f;
                    PickNextDestination();
                    Publish();
                    return;
                }

                // Si el jugador entra a un escondite, perseguir sólo hasta el último punto conocido (la entrada)
                Vector3 target;
                if (P13HidingSpot.IsPlayerHidden)
                {
                    target = P13HidingSpot.LastKnownPosition;
                    memory = target;
                }
                else if (forcePermanentHunt || SeesPlayer)
                {
                    target = Game != null ? Game.PlayerPosition : Position;
                }
                else
                {
                    target = memory.Value;
                }

                bool reachedMemoryPoint = false;
                if (Agent != null && Agent.isOnNavMesh)
                {
                    reachedMemoryPoint = !Agent.pathPending && Agent.remainingDistance <= (Agent.stoppingDistance + 0.4f);
                }
                else if (navigator != null)
                {
                    reachedMemoryPoint = navigator.ReachedDestination;
                }

                // Si llegó al punto de memoria y ya no ve al jugador (por ejemplo porque se escondió), investiga y pierde el rastro
                if (!SeesPlayer && !forcePermanentHunt && memory.HasValue && reachedMemoryPoint)
                {
                    State = RealidadEnemyState.Investigating;
                    investigateWaitTimer = 3.0f;
                    memory = null;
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
            }
            else if (State == RealidadEnemyState.Investigating)
            {
                if (memory.HasValue)
                {
                    RouteTo(memory.Value);

                    bool reachedInvestigate = false;
                    if (Agent != null && Agent.isOnNavMesh)
                    {
                        reachedInvestigate = !Agent.pathPending && Agent.remainingDistance <= (Agent.stoppingDistance + 0.4f);
                    }
                    else if (navigator != null)
                    {
                        reachedInvestigate = navigator.ReachedDestination;
                    }

                    if (reachedInvestigate)
                    {
                        investigateWaitTimer -= dt;
                        if (investigateWaitTimer <= 0f)
                        {
                            memory = null;
                            State = RealidadEnemyState.Patrolling;
                            decisionTimer = 1.0f;
                            PickNextDestination();
                        }
                    }
                }
                else
                {
                    investigateWaitTimer -= dt;
                    if (investigateWaitTimer <= 0f)
                    {
                        State = RealidadEnemyState.Patrolling;
                        decisionTimer = 1.0f;
                        PickNextDestination();
                    }
                }
            }
            else if (State == RealidadEnemyState.Patrolling)
            {
                bool reachedPatrol = false;
                if (Agent != null && Agent.isActiveAndEnabled && Agent.isOnNavMesh)
                {
                    if (!Agent.pathPending)
                    {
                        if (Agent.hasPath)
                        {
                            reachedPatrol = Agent.remainingDistance <= (Agent.stoppingDistance + 0.35f);
                        }
                        else
                        {
                            // Si no tiene ruta ni está pendiente, necesita elegir destino inmediatamente
                            reachedPatrol = true;
                        }
                    }
                }
                else if (navigator != null)
                {
                    reachedPatrol = navigator.ReachedDestination || !navigator.HasPath;
                }

                if (reachedPatrol)
                {
                    decisionTimer -= dt;
                    if (decisionTimer <= 0f)
                    {
                        location = destination >= 0 ? destination : location;
                        decisionTimer = UnityEngine.Random.Range(patrolWaitMin, patrolWaitMax);
                        PickNextDestination();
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
