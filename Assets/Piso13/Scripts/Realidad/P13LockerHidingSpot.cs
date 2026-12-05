using System.Collections;
using UnityEngine;

namespace Piso13.Realidad
{
    /// <summary>
    /// Componente de escondite en casillero (Locker) para Piso 13 Realidad.
    /// Permite al jugador interactuar con [E], abrir la puerta, entrar, cerrarla
    /// y quedar completamente oculto de la IA enemiga.
    /// </summary>
    public sealed class P13LockerHidingSpot : MonoBehaviour
    {
        [Header("Referencias de Puerta")]
        [Tooltip("Transform de la submalla de la puerta que rotará")]
        [SerializeField] private Transform doorTransform;

        [Header("Puntos de Jugador")]
        [Tooltip("Posición y rotación exacta donde quedará el jugador dentro")]
        [SerializeField] private Transform insidePoint;

        [Tooltip("Posición frente al casillero donde saldrá el jugador")]
        [SerializeField] private Transform outsidePoint;

        [Header("Distancias de Interacción")]
        [Tooltip("Distancia máxima al centro del casillero para activar [E]. Redúcelo para exigir que esté más cerca o auméntalo si deseas más alcance.")]
        [SerializeField] private float maxInteractionDistance = 1.40f;

        [Tooltip("Distancia mínima al centro del casillero para poder interactuar.")]
        [SerializeField] private float minInteractionDistance = 0.45f;

        [Header("Alineación para Evitar Traspaso")]
        [Tooltip("Si está activo, acomoda al jugador suavemente fuera del arco de barrido de la puerta mientras se abre.")]
        [SerializeField] private bool autoAlignBeforeOpen = true;

        [Tooltip("Desplazamiento hacia el lado de la manija para esquivar la puerta al abrir.")]
        [SerializeField] private float doorSwingClearance = 0.22f;

        [Header("Configuración de Rotación y Bisagra")]
        [Tooltip("Si es verdadero, la bisagra se coloca en la esquina derecha de la puerta. Si es falso, en la esquina izquierda.")]
        [SerializeField] private bool hingeOnRightCorner = true;
        [SerializeField] private float openAngle = 85f;
        [SerializeField] private float closedAngle = 0f;
        [SerializeField] private float doorDuration = 0.45f;

        [Header("Audio")]
        [SerializeField] private AudioClip openClip;
        [SerializeField] private AudioClip closeClip;
        [SerializeField] private float audioPitchMultiplier = 1.35f;

        private AudioSource audioSource;
        private Transform hingePivot;
        private Quaternion closedRotation;
        private Quaternion openRotation;
        private Coroutine activeRoutine;

        public float MaxInteractionDistance => maxInteractionDistance;
        public float MinInteractionDistance => minInteractionDistance;

        public bool IsOccupied { get; private set; }
        public bool IsTransitioning { get; private set; }
        public bool IsBreaching { get; private set; }

        public static P13LockerHidingSpot CurrentOccupiedLocker { get; private set; }

        void Awake()
        {
            SetupAudio();
            SetupDoorReferences();
            SetupPoints();
        }

        void SetupAudio()
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }
            audioSource.spatialBlend = 1f;
            audioSource.minDistance = 1f;
            audioSource.maxDistance = 15f;
            audioSource.playOnAwake = false;

            // Cargar por defecto los audios existentes con Resources.Load si no fueron asignados
            if (openClip == null)
            {
                openClip = Resources.Load<AudioClip>("Audio/P13_Door_Open");
            }
            if (closeClip == null)
            {
                closeClip = Resources.Load<AudioClip>("Audio/P13_Door_Latch");
            }
        }

        void SetupDoorReferences()
        {
            if (doorTransform == null)
            {
                // Buscar submalla "Puerta" o "door" en los hijos
                foreach (Transform child in GetComponentsInChildren<Transform>(true))
                {
                    if (child.name.ToLower().Contains("puerta") || child.name.ToLower().Contains("door"))
                    {
                        doorTransform = child;
                        break;
                    }
                }
            }

            if (doorTransform != null)
            {
                // Si aún no se creó el pivote en la esquina (bisagra), crearlo dinámicamente
                var existingHinge = transform.Find("DoorHinge");
                if (existingHinge != null)
                {
                    hingePivot = existingHinge;
                }
                else
                {
                    // Encontrar la coordenada X del extremo lateral (esquina) de la puerta
                    float hingeLocalX = 0f;
                    var mf = doorTransform.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        var b = mf.sharedMesh.bounds;
                        hingeLocalX = hingeOnRightCorner ? b.max.x : b.min.x;
                    }
                    else
                    {
                        var r = doorTransform.GetComponent<Renderer>();
                        if (r != null)
                        {
                            Vector3 ext = doorTransform.InverseTransformVector(r.bounds.extents);
                            hingeLocalX = hingeOnRightCorner ? ext.x : -ext.x;
                        }
                    }

                    // Posicionar la bisagra exactamente en la esquina de la puerta
                    Vector3 hingeWorldPos = doorTransform.TransformPoint(new Vector3(hingeLocalX, 0f, 0f));
                    var hingeObj = new GameObject("DoorHinge");
                    hingeObj.transform.SetParent(transform, true);
                    hingeObj.transform.position = hingeWorldPos;
                    hingeObj.transform.rotation = doorTransform.rotation;
                    hingePivot = hingeObj.transform;

                    // Emparentar la puerta a la bisagra preservando posición y escala en el mundo
                    doorTransform.SetParent(hingePivot, true);
                }

                closedRotation = Quaternion.Euler(0, closedAngle, 0);
                openRotation = Quaternion.Euler(0, openAngle, 0);
                if (hingePivot != null)
                {
                    hingePivot.localRotation = closedRotation;
                }
                else
                {
                    doorTransform.localRotation = closedRotation;
                }
            }
        }

        void SetupPoints()
        {
            if (insidePoint == null)
            {
                var inObj = transform.Find("InsidePoint");
                if (inObj == null)
                {
                    var go = new GameObject("InsidePoint");
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = new Vector3(0f, 0f, 0f);
                    go.transform.localRotation = Quaternion.identity;
                    insidePoint = go.transform;
                }
                else insidePoint = inObj;
            }

            if (outsidePoint == null)
            {
                var outObj = transform.Find("OutsidePoint");
                if (outObj == null)
                {
                    var go = new GameObject("OutsidePoint");
                    go.transform.SetParent(transform, false);
                    float localZ = transform.lossyScale.z > 0.001f ? (0.85f / transform.lossyScale.z) : 0.5f;
                    go.transform.localPosition = new Vector3(0f, 0f, localZ);
                    go.transform.localRotation = Quaternion.identity;
                    outsidePoint = go.transform;
                }
                else outsidePoint = outObj;
            }

            if (outsidePoint != null && outsidePoint.localPosition.z > 0.65f)
            {
                float localZ = transform.lossyScale.z > 0.001f ? (0.85f / transform.lossyScale.z) : 0.5f;
                outsidePoint.localPosition = new Vector3(0f, 0f, localZ);
            }
        }

        /// <summary>
        /// Determina si el jugador está en la posición y ángulo correctos para interactuar con el casillero:
        /// 1. Debe estar frente a la puerta del casillero (no detrás ni a los lados).
        /// 2. Debe estar a una distancia cercana (no desde lejos, máx ~0.8-0.9m de la puerta).
        /// 3. Debe estar mirando directamente hacia la puerta del casillero.
        /// </summary>
        public bool CanPlayerInteract(Vector3 playerPos, Vector3 playerLookDir)
        {
            if (IsOccupied || IsTransitioning) return false;

            // Vector horizontal desde el centro del casillero hacia el jugador
            Vector3 toPlayer = playerPos - transform.position;
            toPlayer.y = 0f;
            float distToCenter = toPlayer.magnitude;

            // Distancia configurable desde el Inspector
            if (distToCenter > maxInteractionDistance || distToCenter < minInteractionDistance) return false;

            Vector3 lockerFwd = transform.forward;
            lockerFwd.y = 0f;
            lockerFwd.Normalize();

            Vector3 dirToPlayer = toPlayer.normalized;

            // 1. Debe estar frente a la puerta del casillero (en el cono frontal, dot >= 0.55)
            float dotFront = Vector3.Dot(lockerFwd, dirToPlayer);
            if (dotFront < 0.55f) return false;

            // 2. El jugador debe estar mirando hacia el casillero / puerta (de frente a él)
            Vector3 lookFwd = playerLookDir;
            lookFwd.y = 0f;
            if (lookFwd.sqrMagnitude < 0.001f) return false;
            lookFwd.Normalize();

            float dotFacing = Vector3.Dot(lookFwd, -lockerFwd);
            if (dotFacing < 0.40f) return false;

            Vector3 dirToLocker = (-toPlayer).normalized;
            float dotAiming = Vector3.Dot(lookFwd, dirToLocker);
            if (dotAiming < 0.45f) return false;

            return true;
        }

        /// <summary>
        /// Alterna entre entrar y salir del casillero.
        /// </summary>
        public void ToggleLocker(P13RealidadGame game)
        {
            if (IsTransitioning || IsBreaching || game == null) return;

            if (IsOccupied)
            {
                activeRoutine = StartCoroutine(ExitRoutine(game));
            }
            else
            {
                activeRoutine = StartCoroutine(EnterRoutine(game));
            }
        }

        /// <summary>
        /// Ruptura forzada del casillero cuando la barra de realidad llega a 0.
        /// El enemigo aparece inmediatamente frente a la puerta, revienta la puerta de golpe,
        /// arrastra al jugador hacia afuera y comienza la secuencia de muerte.
        /// </summary>
        public void ForceBreach(P13RealidadGame game, P13RealidadEnemy enemy)
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
            }
            activeRoutine = StartCoroutine(ForceBreachRoutine(game, enemy));
        }

        private IEnumerator ForceBreachRoutine(P13RealidadGame game, P13RealidadEnemy enemy)
        {
            IsBreaching = true;
            IsTransitioning = true;
            IsOccupied = false;
            CurrentOccupiedLocker = null;

            // 1. Posicionar al enemigo justo frente a la puerta del casillero mirando hacia el jugador adentro
            Vector3 doorFrontPos = outsidePoint != null ? outsidePoint.position : (transform.position + transform.forward * 1.0f);
            float enemyYaw = transform.eulerAngles.y + 180f; // Mirando hacia adentro del casillero

            if (enemy != null)
            {
                enemy.Position = doorFrontPos;
                enemy.Yaw = enemyYaw;
                if (enemy.Agent != null && enemy.Agent.isOnNavMesh)
                {
                    enemy.Agent.Warp(doorFrontPos);
                    enemy.Agent.ResetPath();
                }
                enemy.State = RealidadEnemyState.Hunting;
                enemy.Speed = 0f;
                enemy.PlayAnimation("grab", 1.2f, false);
                enemy.Publish();
            }

            // 2. Ruptura violenta de la puerta (estruendo metálico y apertura rápida en 0.16s)
            if (audioSource != null)
            {
                audioSource.pitch = 0.85f;
                if (openClip != null) audioSource.PlayOneShot(openClip, 1.0f);
            }
            if (game != null && game.Audio != null)
            {
                game.Audio.Spatial("impact", transform.position, 1.0f);
                game.DoorShake = 0.35f;
            }

            var targetTransform = hingePivot != null ? hingePivot : doorTransform;
            float breachDuration = 0.16f;
            float elapsed = 0f;
            Quaternion currentDoorRot = targetTransform != null ? targetTransform.localRotation : closedRotation;
            while (elapsed < breachDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / breachDuration);
                if (targetTransform != null)
                {
                    targetTransform.localRotation = Quaternion.Slerp(currentDoorRot, openRotation, t);
                }
                yield return null;
            }
            if (targetTransform != null) targetTransform.localRotation = openRotation;

            // 3. Arrastrar suavemente al jugador hacia afuera de cara al monstruo
            Vector3 startPos = game != null ? game.PlayerPosition : transform.position;
            Vector3 ejectPos = outsidePoint != null ? outsidePoint.position : (transform.position + transform.forward * 0.85f);
            float startYaw = game != null ? game.Yaw : transform.eulerAngles.y;
            float faceMonsterYaw = transform.eulerAngles.y;

            float dragDuration = 0.35f;
            elapsed = 0f;
            while (elapsed < dragDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / dragDuration);
                if (game != null)
                {
                    game.PlayerPosition = Vector3.Lerp(startPos, ejectPos, t);
                    game.Yaw = Mathf.LerpAngle(startYaw, faceMonsterYaw, t);
                }
                yield return null;
            }

            if (game != null)
            {
                game.PlayerPosition = ejectPos;
                game.Yaw = faceMonsterYaw;
                game.SetLockerHidden(false);
            }

            IsBreaching = false;
            IsTransitioning = false;

            // 4. Continuar con la captura y animación de muerte
            if (game != null)
            {
                game.TriggerCapture();
            }
        }

        private IEnumerator EnterRoutine(P13RealidadGame game)
        {
            IsTransitioning = true;
            CurrentOccupiedLocker = this;
            game.IsPlayerMovementFrozen = true;
            game.HideFlashlightAndHand();

            // Calcular posición de aproximación segura (fuera del arco de la puerta)
            Vector3 playerStartPos = game.PlayerPosition;
            Vector3 entryPrepPos = outsidePoint != null ? outsidePoint.position : (transform.position + transform.forward * 0.95f);
            // Si la bisagra está a la derecha, desplazamos al jugador ligeramente a la izquierda (lado de la manija)
            Vector3 lateralClearance = (hingeOnRightCorner ? -transform.right : transform.right) * doorSwingClearance;
            entryPrepPos += lateralClearance;

            float startYaw = game.Yaw;
            float targetYaw = transform.eulerAngles.y;

            // 1. Abrir puerta y reacomodar al jugador suavemente para que la puerta no lo traspase
            PlaySound(openClip);

            var targetTransform = hingePivot != null ? hingePivot : doorTransform;
            float elapsed = 0f;
            while (elapsed < doorDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / doorDuration);

                if (targetTransform != null)
                {
                    targetTransform.localRotation = Quaternion.Slerp(closedRotation, openRotation, t);
                }

                if (autoAlignBeforeOpen)
                {
                    game.PlayerPosition = Vector3.Lerp(playerStartPos, entryPrepPos, t);
                }

                yield return null;
            }
            if (targetTransform != null) targetTransform.localRotation = openRotation;

            // 2. Mover jugador hacia adentro suavemente ahora que la puerta está abierta
            Vector3 walkStartPos = game.PlayerPosition;
            Vector3 targetPos = insidePoint != null ? insidePoint.position : (transform.position + Vector3.up * 0.1f);

            float moveDuration = 0.35f;
            elapsed = 0f;
            while (elapsed < moveDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / moveDuration);
                game.PlayerPosition = Vector3.Lerp(walkStartPos, targetPos, t);
                game.Yaw = Mathf.LerpAngle(startYaw, targetYaw, t);
                yield return null;
            }
            game.PlayerPosition = targetPos;
            game.Yaw = targetYaw;

            // 3. Cerrar la puerta tras entrar
            PlaySound(closeClip);
            yield return StartCoroutine(AnimateDoor(openRotation, closedRotation, doorDuration * 0.85f));

            // 4. Activar estado escondido
            IsOccupied = true;
            IsTransitioning = false;
            game.SetLockerHidden(true);
            game.ShowNotification("Te has escondido en el casillero. [E] Salir", 2.0f);
        }

        private IEnumerator ExitRoutine(P13RealidadGame game)
        {
            IsTransitioning = true;

            // 1. Abrir puerta
            PlaySound(openClip);
            yield return StartCoroutine(AnimateDoor(closedRotation, openRotation, doorDuration));

            // 2. Mover jugador hacia afuera suavemente
            Vector3 startPos = game.PlayerPosition;
            Vector3 targetPos = outsidePoint != null ? outsidePoint.position : (transform.position + transform.forward * 0.85f);
            float startYaw = game.Yaw;
            float targetYaw = transform.eulerAngles.y;

            float moveDuration = 0.35f;
            float elapsed = 0f;
            while (elapsed < moveDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / moveDuration);
                game.PlayerPosition = Vector3.Lerp(startPos, targetPos, t);
                game.Yaw = Mathf.LerpAngle(startYaw, targetYaw, t);
                yield return null;
            }
            game.PlayerPosition = targetPos;
            game.Yaw = targetYaw;

            // 3. Cerrar puerta tras salir
            PlaySound(closeClip);
            yield return StartCoroutine(AnimateDoor(openRotation, closedRotation, doorDuration * 0.85f));

            // 4. Restaurar estado normal del jugador
            IsOccupied = false;
            CurrentOccupiedLocker = null;
            IsTransitioning = false;
            game.SetLockerHidden(false);
            game.RestoreFlashlightAndHand();
            game.ShowNotification("Has salido del casillero.", 1.5f);
        }

        private IEnumerator AnimateDoor(Quaternion from, Quaternion to, float duration)
        {
            var targetTransform = hingePivot != null ? hingePivot : doorTransform;
            if (targetTransform == null) yield break;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                targetTransform.localRotation = Quaternion.Slerp(from, to, t);
                yield return null;
            }
            targetTransform.localRotation = to;
        }

        private void PlaySound(AudioClip clip)
        {
            if (audioSource == null || clip == null) return;
            audioSource.pitch = audioPitchMultiplier;
            audioSource.PlayOneShot(clip, 0.85f);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(Vector3.up * 1f, new Vector3(0.8f, 2f, 0.8f));
            if (insidePoint != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawSphere(insidePoint.position, 0.15f);
            }
            if (outsidePoint != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawSphere(outsidePoint.position, 0.15f);
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.color = new Color(0f, 1f, 0.5f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, maxInteractionDistance);
            Gizmos.color = new Color(1f, 0.3f, 0f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, minInteractionDistance);
        }
    }
}
