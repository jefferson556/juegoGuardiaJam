using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Piso13.Realidad
{
    public sealed class P13RealidadGame : MonoBehaviour
    {
        public static P13RealidadGame Instance;
        [Header("Autoría de escena")]
        [SerializeField] private P13RealidadSceneBindings _sceneBindings;
        public P13RealidadSceneBindings SceneBindings => _sceneBindings;

        public enum GamePhase
        {
            Playing,
            Capture,
            Lost,
            DemoEnded
        }

        [Header("Mundo")]
        public WorldData Data;
        public P13RealidadWorld World;
        public P13RealidadEnemy Enemy;
        public P13RealidadUI UI;
        public P13RealidadMenus Menus { get; private set; }
        public P13RealidadAudio Audio;

        [Header("Jugador")]
        public Camera View;
        public Vector3 PlayerPosition;
        public float Yaw = 180f; // Mirando hacia la puerta y el pasillo
        public float Pitch = 0f;
        public float EyeHeight = 1.65f;
        public bool Flashlight = true;
        public bool Crouched = false;
        public bool IsSprinting = false;
        [Tooltip("Radio de colisión física del jugador (ajusta para entrar en huecos o pasillos estrechos)")]
        [Range(0.05f, 0.40f)]
        public float PlayerCollisionRadius = 0.18f;
        [Tooltip("Capas sólidas que bloquean el paso del jugador")]
        public LayerMask SolidCollisionLayers = ~((1 << 2) | (1 << 4) | (1 << 5) | (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11)); // Ignora IgnoreRaycast, Water, UI y CamaraSolo

        [Header("Estado de Juego")]
        public GamePhase Phase = GamePhase.Playing;
        public float GameTime = 0f;
        public int Minute = 0;
        public float Energy = 100f;
        public float Sleep = 100f; // Barra de Sueño
        public float Reality { get { return Sleep; } set { Sleep = value; } } // Retrocompatibilidad
        public bool ShowModal = false;
        public bool ModalDismissed = false;
        public bool CCTV = false;
        public int CameraIndex = 0;
        public bool Captured => Phase == GamePhase.Capture || Phase == GamePhase.Lost || Phase == GamePhase.DemoEnded;
        public string NotificationMessage = "";
        public string CurrentInteractionPrompt = "";
        public float DoorShake = 0f;

        [Header("Secuencia Final de la Demo")]
        public bool EndingSequenceTriggered = false;
        public bool EndingPhoneRinging = false;
        public bool IsRealityFrozen = false;
        private float endingPhoneTimer = 5.0f;
        private bool isEndingCinematicActive = false;
        private AudioSource endingZombieAudio;

        [Header("Referencias a Elementos del Mapa")]
        public P13CoffeeCup CoffeeCup;
        public P13PersonaEleganteAnomaly PersonaAnomaly;
        public P13HumanMaskAnomaly HumanMaskAnomaly;
        public P13CCTVStation CCTVStation;

        [Header("Estado de CCTV")]
        public bool HasOpenedCCTVBefore = false;

        [Header("Progresión de Anomalías")]
        public bool CoffeeAnomalyReported = false;
        public bool ClockPentagramReported = false;
        public bool FourAnomaliesCompleted = false;
        public bool FifthAnomalyReported = false;
        float coffeeDrinkTimer = 0f;
        bool coffeeTimerActive = false;
        bool coffeeHintShown = false;

        [Header("Modo Prueba / QA")]
        [Tooltip("Actívalo para desactivar al guardia enemigo y probar todos los puzzles y el fin de juego sin interrupciones. Puedes activarlo o desactivarlo incluso en Play Mode.")]
        public bool DisableEnemyForTesting = false;

        [Header("Configuración de Anomalía (Reloj Pentagrama)")]
        [Tooltip("Posición del reloj en el mundo (X=2.66, Y=2.05, Z=-1.60 )")]
        public Vector3 ClockAnomalyPosition = new Vector3(2.66f, 2.05f, -1.60f);
        [Tooltip("Rotación en grados Euler del reloj (Euler 0, -90, 0 para mirar hacia adentro desde pared derecha)")]
        public Vector3 ClockAnomalyRotation = new Vector3(0f, -90f, 0f);
        [Tooltip("Escala del modelo")]
        public Vector3 ClockAnomalyScale = Vector3.one;

        [Header("Configuración Teléfono Vintage Rojo")]
        [Tooltip("Posición del teléfono")]
        public Vector3 PhonePosition = new Vector3(1.216f, 0.677f, 0.081f);
        [Tooltip("Rotación en grados Euler del teléfono")]
        public Vector3 PhoneRotation = new Vector3(0f, 139.907f, 0f);
        [Tooltip("Escala del modelo de teléfono")]
        public Vector3 PhoneScale = new Vector3(0.5f, 0.5f, 0.5f);
        [Tooltip("Distancia en metros para que el teléfono empiece a timbrar")]
        public float PhoneTriggerDistance = 1.35f;
        [Tooltip("Distancia en metros para que el teléfono deje de timbrar si te alejas")]
        public float PhoneExitDistance = 1.9f;
        public P13VintagePhone VintagePhone { get; private set; }
        public bool IsPhoneCallActive { get; private set; }
        public bool IsPlayerMovementFrozen { get; set; }
        public bool IsInLocker { get; private set; }
        private float lockerBaseYaw;

        /// <summary>
        /// Activa o desactiva el estado de escondite dentro de un casillero (Locker).
        /// </summary>
        public void SetLockerHidden(bool hidden)
        {
            IsInLocker = hidden;
            IsPlayerMovementFrozen = hidden;
            if (hidden)
            {
                lockerBaseYaw = Yaw;
                HideFlashlightAndHand();
                P13HidingSpot.SetPlayerHidden(true, PlayerPosition);
            }
            else
            {
                RestoreFlashlightAndHand();
                P13HidingSpot.SetPlayerHidden(false, PlayerPosition);
            }
        }

        public void HideFlashlightAndHand()
        {
            if (flashlight) flashlight.enabled = false;
            if (hand) hand.gameObject.SetActive(false);
        }

        public bool HasFlashlight { get; private set; } = true;
        public static bool HasLostOnce { get; set; } = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStaticFlags() { HasLostOnce = false; }

        const float PostFlashlightModalDelay = 30.0f;
        float _postFlashlightTimer = 0f;
        float _noFlashlightWarningCooldown = 0f;

        public void RestoreFlashlightAndHand()
        {
            bool holdingItem = _sceneBindings != null && _sceneBindings.MannequinPuzzle != null && _sceneBindings.MannequinPuzzle.IsHoldingItem;
            if (flashlight) flashlight.enabled = HasFlashlight && Flashlight && !holdingItem;
            if (hand) hand.gameObject.SetActive((HasFlashlight && Flashlight) || holdingItem);
        }

        public bool TryToggleFlashlight()
        {
            bool holdingMannequinItem = _sceneBindings != null && _sceneBindings.MannequinPuzzle != null && _sceneBindings.MannequinPuzzle.IsHoldingItem;
            if (!HasFlashlight || IsPlayerMovementFrozen || IsInLocker || holdingMannequinItem) return false;
            Flashlight = !Flashlight;
            if (flashlight) flashlight.enabled = Flashlight;
            if (hand) hand.gameObject.SetActive(Flashlight);
            if (Audio != null) Audio.Spatial("P13_UI_Hover", PlayerPosition, 0.4f);
            return true;
        }

        public bool IsLookingAtFlashlightPickup()
        {
            if (HasFlashlight || View == null || _sceneBindings == null || _sceneBindings.FlashlightPickup == null) return false;
            var pickup = _sceneBindings.FlashlightPickup;
            if (!pickup.activeInHierarchy) return false;

            Ray ray = new Ray(View.transform.position, View.transform.forward);
            RaycastHit hit;
            if (Physics.Raycast(ray, out hit, 2.2f) || Physics.SphereCast(ray, 0.22f, out hit, 2.2f))
            {
                if (hit.collider != null && (hit.collider.gameObject == pickup || hit.collider.transform.IsChildOf(pickup.transform)))
                {
                    return true;
                }
            }
            return false;
        }

        public bool TryPickupFlashlight()
        {
            if (HasFlashlight) return false;
            HasFlashlight = true;
            Flashlight = true;
            _postFlashlightTimer = 0f;
            if (_sceneBindings != null && _sceneBindings.FlashlightPickup != null)
            {
                _sceneBindings.FlashlightPickup.SetActive(false);
            }
            RestoreFlashlightAndHand();
            if (Audio != null) Audio.Spatial("P13_UI_Hover", PlayerPosition, 0.55f);
            return true;
        }

        // Componentes internos
        public P13GddDirector Gdd { get; private set; }
        public P13NightAccess Access { get; private set; }
        public Light PuzzleFlashlight => flashlight;
        public Transform FirstPersonHand => hand;
        Light flashlight;
        Light officeDoorLight;
        Transform hand;
        float headPhase = 0f;
        float noiseDistance = 0f;
        float realityTimer = 0f;
        float minuteTimer = 0f;
        float messageTimer = 0f;
        float captureTime = 0f;
        bool modalTriggered = false;
        bool pendingAlertModal = false;
        Vector2 cctvLook = Vector2.zero;

        void Awake()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Piso13 Realidad")
            {
                Destroy(gameObject);
                return;
            }

            if (Instance && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (_sceneBindings == null) _sceneBindings = GetComponent<P13RealidadSceneBindings>();
            Audio = GetComponent<P13RealidadAudio>() ?? gameObject.AddComponent<P13RealidadAudio>();
            var settings = new P13RealidadSettings();
            Audio.Setup(settings);
            Audio.SetGameplay(true);

            UI = GetComponent<P13RealidadUI>() ?? gameObject.AddComponent<P13RealidadUI>();
            UI.Game = this;

            // Pausa y pantalla de fin, con el mismo estilo que los menús del resto del juego
            Menus = GetComponent<P13RealidadMenus>() ?? gameObject.AddComponent<P13RealidadMenus>();
            Menus.Game = this;
            var journal = GetComponent<P13NightJournal>() ?? gameObject.AddComponent<P13NightJournal>();
            journal.Game = this;

            StartGameSession();
        }

        public void StartGameSession()
        {
            if (Audio == null)
            {
                Audio = GetComponent<P13RealidadAudio>() ?? gameObject.AddComponent<P13RealidadAudio>();
                var settings = new P13RealidadSettings();
                Audio.Setup(settings);
                Audio.SetGameplay(true);
            }
            if (UI == null)
            {
                UI = GetComponent<P13RealidadUI>() ?? gameObject.AddComponent<P13RealidadUI>();
                UI.Game = this;
            }

            // Optimización de tasa de refresco y VSync para eliminar tirones (Frame Pacing consistente)
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = 60;

            if (_sceneBindings != null)
            {
                if (!InitializeEditableScene()) return;
            }
            else
            {
                // Compatibilidad con escenas procedurales aún no convertidas.
                CleanupSceneObjects();
                BuildWorld();
                SetupPlayer();
                SetupEnemy();
                SetupAnomalies();
            }

            Phase = GamePhase.Playing;
            GameTime = 0f;
            Minute = 0;
            Energy = 100f;
            Sleep = 100f;
            ShowModal = false;
            ModalDismissed = false;
            modalTriggered = false;
            pendingAlertModal = false;
            IsPhoneCallActive = false;
            CCTV = false;
            CameraIndex = 0;
            HasOpenedCCTVBefore = false;
            minuteTimer = 0f;
            realityTimer = 0f;
            captureTime = 0f;
            DoorShake = 0f;
            CoffeeAnomalyReported = false;
            ClockPentagramReported = false;
            FourAnomaliesCompleted = false;
            FifthAnomalyReported = false;
            coffeeDrinkTimer = 0f;
            coffeeTimerActive = false;
            coffeeHintShown = false;
            _postFlashlightTimer = 0f;
            _noFlashlightWarningCooldown = 0f;

            Gdd = GetComponent<P13GddDirector>() ?? gameObject.AddComponent<P13GddDirector>();
            Gdd.ResetSession(this);
            if (Access == null || Access.World != World)
            {
                Access?.Dispose();
                Access = new P13NightAccess(this);
            }
            Access.Reset();
            Turno0313.NightJournal.SetNight(3);
            CurrentInteractionPrompt = "";
            CursorLock(true);

            ShowNotification("Noche 3 · Busca la linterna. El ascensor de CAM 03 lleva al piso 12.", 5f);
        }

        bool InitializeEditableScene()
        {
            var errors = _sceneBindings.ValidateScene();
            if (errors.Count > 0)
            {
                Debug.LogError("Escena editable inválida: " + string.Join("; ", errors), this);
                enabled = false;
                return false;
            }
            StopAllCoroutines();
            _sceneBindings.CaptureInitialState();
            foreach (var behaviour in _sceneBindings.WorldRoot.GetComponentsInChildren<MonoBehaviour>(true))
                behaviour.StopAllCoroutines();
            _sceneBindings.RestoreInitialState();
            if (World == null) World = new P13RealidadWorld(_sceneBindings);
            Data = World.Data;
            World.DoorClosed = false; World.Revision++;
            World.SnapOfficeDoor();
            View = _sceneBindings.View; flashlight = _sceneBindings.Flashlight; hand = _sceneBindings.Hand;
            PlayerPosition = _sceneBindings.PlayerSpawn.position;
            Yaw = _sceneBindings.PlayerSpawn.eulerAngles.y; Pitch = 0f; EyeHeight = 1.65f;
            bool requiresPickup = _sceneBindings.FlashlightPickup != null;
            HasFlashlight = !requiresPickup;
            Flashlight = HasFlashlight;
            if (requiresPickup) _sceneBindings.FlashlightPickup.SetActive(true);
            if (flashlight) flashlight.enabled = Flashlight;
            if (hand) hand.gameObject.SetActive(Flashlight);
            Crouched = false; IsSprinting = false;
            Enemy = _sceneBindings.Enemy; Enemy.Game = this;
            Enemy.SetupCharacter(); Enemy.ApplySpawnPosition(); Enemy.InitNavigation(World);
            Enemy.Pause(false); Enemy.gameObject.SetActive(false);
            VintagePhone = _sceneBindings.Phone; VintagePhone.Game = this; VintagePhone.ResetSession();
            CoffeeCup = _sceneBindings.Coffee; CoffeeCup.ResetSession();
            PersonaAnomaly = _sceneBindings.Persona; PersonaAnomaly.ResetSession();
            HumanMaskAnomaly = _sceneBindings.Mask; HumanMaskAnomaly.Game = this;
            HumanMaskAnomaly.RoomSpawnPoints = new List<RoomMaskSpawnPoint>();
            foreach (var marker in _sceneBindings.OfKind(P13RealidadSpatialAuthoring.SpatialKind.MaskSpawn))
                HumanMaskAnomaly.RoomSpawnPoints.Add(new RoomMaskSpawnPoint(marker.Id, marker.Label, marker.transform.position, marker.transform.eulerAngles, marker.gameObject.activeSelf));
            HumanMaskAnomaly.ResetSession();
            CCTVStation = _sceneBindings.Station; CCTVStation.Game = this; CCTVStation.SetupCollider();
            foreach (var anomaly in World.Root.GetComponentsInChildren<P13Anomaly>(true))
            {
                anomaly.IsReported = false; anomaly.IsActive = true;
            }
            _sceneBindings.Clock.gameObject.SetActive(false);
            _sceneBindings.Bed.SetActive(true); _sceneBindings.SleepingGuard.SetActive(false);
            if (endingZombieAudio != null) endingZombieAudio.Stop();
            EndingSequenceTriggered = false; EndingPhoneRinging = false; IsRealityFrozen = false;
            isEndingCinematicActive = false; endingPhoneTimer = 5f; IsPlayerMovementFrozen = false;
            IsInLocker = false;
            P13HidingSpot.SetPlayerHidden(false, Vector3.zero);
            AutoSetupLockers();
            headPhase = 0f; noiseDistance = 0f; cctvLook = Vector2.zero;
            Audio.ResetSession(); Time.timeScale = 1f; AudioListener.pause = false;
            if (_sceneBindings.EmergencyPuzzle != null) _sceneBindings.EmergencyPuzzle.ResetSession();
            if (_sceneBindings.MannequinPuzzle != null) _sceneBindings.MannequinPuzzle.ResetSession();
            UpdateCameraView(0f);
            return true;
        }

        void AutoSetupLockers()
        {
            // Detectar todos los lockers en la escena que contengan "Locker" en el nombre
            var allObjects = UnityEngine.Object.FindObjectsOfType<GameObject>();
            foreach (var go in allObjects)
            {
                if (go.name.ToLower().Contains("locker") && !go.name.Contains("LockerHidingSpot"))
                {
                    // Si no tiene el componente de escondite, agregarlo
                    var spot = go.GetComponent<P13LockerHidingSpot>();
                    if (spot == null)
                    {
                        spot = go.AddComponent<P13LockerHidingSpot>();
                    }

                    // Asegurar que tenga un BoxCollider para ser detectado por raycast e interacción
                    var col = go.GetComponent<BoxCollider>();
                    if (col == null)
                    {
                        col = go.AddComponent<BoxCollider>();
                        col.size = new Vector3(0.85f, 1.9f, 0.75f);
                        col.center = new Vector3(0f, 0.95f, 0f);
                    }
                }
            }
        }

        void OnDestroy()
        {
            Access?.Dispose();
            if (Instance == this) Instance = null;
        }

        static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        static void StripBlenderJunk(GameObject go)
        {
            if (go == null) return;
            foreach (var cam in go.GetComponentsInChildren<Camera>(true))
                SafeDestroy(cam.gameObject);
            foreach (var l in go.GetComponentsInChildren<Light>(true))
                SafeDestroy(l.gameObject);
            var junkCam = go.transform.Find("Camera");
            if (junkCam != null) SafeDestroy(junkCam.gameObject);
            var junkLight = go.transform.Find("Light");
            if (junkLight != null) SafeDestroy(junkLight.gameObject);
        }

        static void ApplyModelMaterial(GameObject go, string matName)
        {
            if (go == null) return;
            var mat = Resources.Load<Material>("Models/Materials/" + matName);
            if (mat != null)
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++)
                    {
                        mats[i] = mat;
                    }
                    r.sharedMaterials = mats;
                }
            }
        }

        void CleanupSceneObjects()
        {
            if (View != null)
            {
                SafeDestroy(View.gameObject);
                View = null;
            }
            var oldCam = GameObject.Find("PlayerCamera");
            if (oldCam != null) SafeDestroy(oldCam);

            if (World != null && World.Root != null)
            {
                SafeDestroy(World.Root.gameObject);
                World = null;
            }

            // Destruir cualquier Piso13_Realidad_World o Piso13_World o clones residuales
            GameObject oldObj;
            while ((oldObj = GameObject.Find("Piso13_Realidad_World")) != null)
            {
                SafeDestroy(oldObj);
            }
            while ((oldObj = GameObject.Find("Piso13_World")) != null)
            {
                SafeDestroy(oldObj);
            }
            while ((oldObj = GameObject.Find("taza(Clone)")) != null)
            {
                SafeDestroy(oldObj);
            }
            while ((oldObj = GameObject.Find("cafetera(Clone)")) != null)
            {
                SafeDestroy(oldObj);
            }

            if (Enemy != null)
            {
                SafeDestroy(Enemy.gameObject);
                Enemy = null;
            }
            foreach (var e in UnityEngine.Object.FindObjectsByType<P13RealidadEnemy>(FindObjectsInactive.Include))
            {
                SafeDestroy(e.gameObject);
            }
            var oldEnemy = GameObject.Find("RealidadEnemy");
            if (oldEnemy != null) SafeDestroy(oldEnemy);
            var testEnemy = GameObject.Find("TestEnemy");
            if (testEnemy != null) SafeDestroy(testEnemy);

            if (CCTVStation != null)
            {
                SafeDestroy(CCTVStation.gameObject);
                CCTVStation = null;
            }

            foreach (var n in new[] { "Clock_Pentagram", "Cafetera", "Taza_Cafe", "Persona_Elegante_CAM06", "Cama_Sola", "Telefono_Vintage_Rojo", "Mascara_Diablo_Huma", "Mascara_Humana", "huma-mask", "camarasComputador", "P13_CCTV_Station" })
            {
                GameObject obj;
                while ((obj = GameObject.Find(n)) != null) SafeDestroy(obj);
            }

            if (officeDoorLight != null)
            {
                SafeDestroy(officeDoorLight.gameObject);
                officeDoorLight = null;
            }
        }

        void BuildWorld()
        {
            try
            {
                var dataAsset = Resources.Load<TextAsset>("Data/World");
                if (!dataAsset)
                {
                    Debug.LogError("Falta Resources/Data/World.json");
                    return;
                }
                Data = JsonUtility.FromJson<WorldData>(dataAsset.text);
                World = new P13RealidadWorld(Data);
                World.Build();
                World.DoorClosed = false;

                // Luz cenital de la puerta de oficina
                officeDoorLight = new GameObject("LuzPuertaOficina").AddComponent<Light>();
                officeDoorLight.transform.SetParent(World.Root);
                officeDoorLight.transform.position = P13RealidadRules.RK(0, 2.7f, 3.6f);
                officeDoorLight.range = 8.5f;
                officeDoorLight.intensity = .65f;
                officeDoorLight.type = LightType.Point;
                officeDoorLight.color = new Color(1f, 0.96f, 0.9f);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        void SetupPlayer()
        {
            // Spawn de pie frente a la cama sola (Cama en: X: -6.712, Y: -0.014, Z: -6.003)
            PlayerPosition = new Vector3(-5.60f, 0.80f, -6.00f);
            Yaw = 90f;
            Pitch = 0f;
            EyeHeight = 1.65f;

            var camGo = new GameObject("PlayerCamera");
            View = camGo.AddComponent<Camera>();
            View.tag = "MainCamera";
            View.nearClipPlane = 0.035f;
            View.farClipPlane = 50f;
            View.fieldOfView = 72f;
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = Color.black;
            camGo.AddComponent<AudioListener>();

            // Linterna
            var flashGo = new GameObject("Linterna");
            flashGo.transform.SetParent(View.transform, false);
            flashGo.transform.localPosition = new Vector3(0.18f, -0.16f, 0.55f);
            flashlight = flashGo.AddComponent<Light>();
            flashlight.type = LightType.Spot;
            flashlight.range = 24f;
            flashlight.spotAngle = 62f;
            flashlight.innerSpotAngle = 32f;
            flashlight.intensity = 12f;
            flashlight.color = new Color(1f, 0.95f, 0.87f);
            flashlight.shadows = LightShadows.Soft;
            flashlight.shadowBias = .025f;
            flashlight.shadowNormalBias = .08f;
            flashlight.enabled = Flashlight;

            // Mano con linterna
            try
            {
                var handObj = P13RealidadWorld.Model("Piso13_HandFlashlight", View.transform);
                if (handObj != null)
                {
                    hand = handObj.transform;
                    hand.localPosition = Vector3.zero;
                    hand.localRotation = Quaternion.identity;
                    // The first-person mesh surrounds the light; it must not block its beam.
                    foreach (var renderer in hand.GetComponentsInChildren<Renderer>(true))
                        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("No se pudo cargar modelo de mano: " + ex.Message);
            }

            UpdateCameraView(0.016f);
        }

        public bool ModalTriggered => modalTriggered;

        void SetupEnemy()
        {
            var enemyGo = new GameObject("RealidadEnemy");
            Enemy = enemyGo.AddComponent<P13RealidadEnemy>();
            Enemy.Game = this;
            Enemy.ApplySpawnPosition();
            Enemy.SetupCharacter();
            // El guardia NO hace spawn al inicio; permanece inactivo hasta después de la advertencia
            enemyGo.SetActive(false);
        }

        public void TriggerRoundStartOrModal()
        {
            if (modalTriggered) return;

            if (IsPhoneCallActive)
            {
                pendingAlertModal = true;
                return;
            }

            // Si ya perdió antes y pulsó Reintentar, omite el panel "Ronda del piso 13" e inicia la ronda directo
            if (HasLostOnce)
            {
                modalTriggered = true;
                pendingAlertModal = false;
                ShowModal = false;
                ModalDismissed = true;
                CursorLock(true);
                if (HumanMaskAnomaly != null)
                {
                    HumanMaskAnomaly.OnAlertModalDismissed();
                }
                SpawnEnemy();
                return;
            }

            TriggerAlertModal();
        }

        public void TriggerAlertModal()
        {
            if (modalTriggered) return;

            // Si la llamada está en curso, posponer el cartel hasta que finalice todo el proceso
            if (IsPhoneCallActive)
            {
                pendingAlertModal = true;
                return;
            }

            modalTriggered = true;
            pendingAlertModal = false;
            ShowModal = true;
            CursorLock(false);

            // El guardia hace spawn después de la advertencia (al cerrarse con DismissModal)
        }

        public void SpawnEnemy()
        {
            if (DisableEnemyForTesting)
            {
                if (Enemy != null && Enemy.gameObject.activeSelf) Enemy.gameObject.SetActive(false);
                Debug.Log("[P13RealidadGame] Modo prueba activo: guardia enemigo desactivado.");
                return;
            }
            if (Enemy != null)
            {
                bool appearing = !Enemy.gameObject.activeSelf;
                if (appearing) Enemy.gameObject.SetActive(true);
                Enemy.ApplySpawnPosition();
                if (World != null)
                {
                    Enemy.InitNavigation(World);
                }
                // Iniciar patrullaje de inmediato con una breve pausa natural de 1.5s en lugar de 10s de parálisis
                Enemy.StartHunting(1.5f);
                if (appearing && Access.Floor == 13) Audio.PlayEstebanArrival(Enemy.Position);
                Debug.Log("[P13RealidadGame] Guardia spawneado tras la advertencia. Iniciando patrullaje.");
            }
        }

        void SetupAnomalies()
        {
            try
            {
                // 1. Teléfono Vintage Rojo (no es hijo de nada, posición global PhonePosition: 1.216, 0.677, 0.081)
                var phonePrefab = Resources.Load<GameObject>("Models/telefono vintage rojo");
                if (phonePrefab != null)
                {
                    var phoneGo = Instantiate(phonePrefab);
                    phoneGo.name = "Telefono_Vintage_Rojo";
                    StripBlenderJunk(phoneGo);
                    ApplyModelMaterial(phoneGo, "M_TelefonoVintage");

                    phoneGo.transform.parent = null; // No es hijo de nada
                    phoneGo.transform.position = PhonePosition;
                    phoneGo.transform.rotation = Quaternion.Euler(PhoneRotation);
                    phoneGo.transform.localScale = PhoneScale;

                    var col = phoneGo.GetComponent<BoxCollider>();
                    if (col == null) col = phoneGo.AddComponent<BoxCollider>();
                    col.center = new Vector3(0f, 0.4f, 0f);
                    col.size = new Vector3(1.6f, 1.0f, 1.6f); // Tamaño duplicado para fácil detección

                    VintagePhone = phoneGo.AddComponent<P13VintagePhone>();
                    VintagePhone.Game = this;
                    VintagePhone.ProximityDistance = PhoneTriggerDistance;
                    VintagePhone.ExitDistance = PhoneExitDistance;
                    VintagePhone.SetupAudioSources();
                }

                // 2. Cafetera (Mesa Recepción junto a la taza) - Reportable como falsa anomalía (-10% Barra)
                var cafePrefab = Resources.Load<GameObject>("Models/cafetera");
                if (cafePrefab != null)
                {
                    var cafeGo = Instantiate(cafePrefab);
                    cafeGo.name = "Cafetera";
                    StripBlenderJunk(cafeGo);
                    ApplyModelMaterial(cafeGo, "M_Cafetera");

                    if (World != null && World.Root != null) cafeGo.transform.SetParent(World.Root, false);
                    cafeGo.transform.localPosition = new Vector3(-7.287f, 1.111f, 1.3164f);
                    cafeGo.transform.localRotation = Quaternion.Euler(0f, 100.82f, 0f);
                    cafeGo.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f);

                    var col = cafeGo.GetComponent<BoxCollider>();
                    if (col == null) col = cafeGo.AddComponent<BoxCollider>();
                    col.center = new Vector3(0f, 0.45f, 0f);
                    col.size = new Vector3(1.1f, 1.0f, 1.1f);

                    var prop = cafeGo.GetComponent<P13ReportableProp>();
                    if (prop == null) prop = cafeGo.AddComponent<P13ReportableProp>();
                    prop.PropId = "Cafetera";
                    prop.IsFakeAnomaly = true;
                    prop.PenaltyPercent = 10f;
                    prop.MaxDistance = 2.2f;
                    prop.CustomPrompt = "Cafetera: ¿Deseas reportar que encontraste una anomalía? [R]";
                    prop.FakeMessage = "FALSA ALARMA: La cafetera no es una anomalía (-10% Realidad)";
                }

                // 3. Taza de Café (Mesa Recepción) - Líquido dinámico, [E] beber, [R] reportar
                var tazaPrefab = Resources.Load<GameObject>("Models/taza");
                if (tazaPrefab != null)
                {
                    var tazaGo = Instantiate(tazaPrefab);
                    tazaGo.name = "Taza_Cafe";
                    StripBlenderJunk(tazaGo);
                    ApplyModelMaterial(tazaGo, "M_Taza");

                    if (World != null && World.Root != null) tazaGo.transform.SetParent(World.Root, false);
                    tazaGo.transform.localPosition = new Vector3(-7.287f, 1.111f, 1.038f);
                    tazaGo.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
                    tazaGo.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);

                    var col = tazaGo.GetComponent<BoxCollider>();
                    if (col == null) col = tazaGo.AddComponent<BoxCollider>();
                    col.center = new Vector3(0f, 0.35f, 0f);
                    col.size = new Vector3(0.9f, 0.75f, 0.8f);

                    CoffeeCup = tazaGo.GetComponent<P13CoffeeCup>();
                    if (CoffeeCup == null) CoffeeCup = tazaGo.AddComponent<P13CoffeeCup>();
                    CoffeeCup.InitLiquid();

                    var anomaly = tazaGo.GetComponent<P13Anomaly>();
                    if (anomaly == null) anomaly = tazaGo.AddComponent<P13Anomaly>();
                    anomaly.AnomalyId = "Taza de Café";
                    anomaly.Description = "Taza con líquido misterioso que se autorrellena";
                    anomaly.DisappearOnReport = true;
                    anomaly.MaxReportDistance = 2.2f;
                    anomaly.EnemySpeedMultiplier = 1.0f;
                    anomaly.AlertDuration = 10f;
                    anomaly.CustomPrompt = "Taza de Café: ¿Deseas reportar que encontraste una anomalía? [R]";
                    anomaly.OnAnomalyReported += () =>
                    {
                        CoffeeAnomalyReported = true;
                    };
                }

                // 4. Persona Elegante (Servidores CAM 06) - Visible solo en CAM 06, oscilación en Z
                var personaPrefab = Resources.Load<GameObject>("Models/persona elegante");
                if (personaPrefab != null)
                {
                    var personaGo = Instantiate(personaPrefab);
                    personaGo.name = "Persona_Elegante_CAM06";
                    StripBlenderJunk(personaGo);
                    ApplyModelMaterial(personaGo, "M_PersonaElegante");

                    if (World != null && World.Root != null) personaGo.transform.SetParent(World.Root, false);
                    personaGo.transform.localPosition = new Vector3(5.89f, 0.08f, -5.13f);
                    personaGo.transform.localRotation = Quaternion.Euler(0f, -18.5f, 0f);
                    personaGo.transform.localScale = new Vector3(2f, 2f, 2f);

                    var col = personaGo.GetComponent<BoxCollider>();
                    if (col == null) col = personaGo.AddComponent<BoxCollider>();
                    col.center = new Vector3(0f, 0.9f, 0f);
                    col.size = new Vector3(0.7f, 1.8f, 0.7f);

                    PersonaAnomaly = personaGo.GetComponent<P13PersonaEleganteAnomaly>();
                    if (PersonaAnomaly == null) PersonaAnomaly = personaGo.AddComponent<P13PersonaEleganteAnomaly>();
                    PersonaAnomaly.MaxDistance = 2.5f;
                    PersonaAnomaly.BaseRotation = personaGo.transform.localRotation;
                    personaGo.SetActive(false);
                }

                // 5. Cama Sola (Archivo / Habitación)
                var camaPrefab = Resources.Load<GameObject>("Models/Cama sola");
                if (camaPrefab != null)
                {
                    var camaGo = Instantiate(camaPrefab);
                    camaGo.name = "Cama_Sola";
                    StripBlenderJunk(camaGo);

                    var matEstructura = Resources.Load<Material>("Models/Materials/M_CamaSola");
                    var matRopa = Resources.Load<Material>("Models/Materials/M_CamaSola_Part2");

                    foreach (var r in camaGo.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r.gameObject.name.Contains("Colchon") || r.gameObject.name.Contains("Almohada") || r.gameObject.name.Contains("Manta"))
                        {
                            if (matRopa != null) r.sharedMaterial = matRopa;
                        }
                        else
                        {
                            if (matEstructura != null)
                            {
                                var mats = new Material[r.sharedMaterials.Length];
                                for (int i = 0; i < mats.Length; i++) mats[i] = matEstructura;
                                r.sharedMaterials = mats;
                            }
                        }
                    }

                    if (World != null && World.Root != null) camaGo.transform.SetParent(World.Root, false);
                    camaGo.transform.localPosition = new Vector3(-6.712f, -0.014f, -6.003f);
                    camaGo.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
                    camaGo.transform.localScale = new Vector3(2f, 2f, 2f);

                    var col = camaGo.GetComponent<BoxCollider>();
                    if (col == null) col = camaGo.AddComponent<BoxCollider>();
                    col.center = new Vector3(0f, 0.20f, 0.02f);
                    col.size = new Vector3(0.55f, 0.40f, 1.05f);
                }

                // 6. Máscara Humana (Anomalía que aparece en habitación, desaparece con linterna)
                var maskPrefab = Resources.Load<GameObject>("Models/huma-mask");
                if (maskPrefab != null)
                {
                    var maskGo = Instantiate(maskPrefab);
                    maskGo.name = "Mascara_Diablo_Huma";
                    StripBlenderJunk(maskGo);
                    ApplyModelMaterial(maskGo, "M_MascaraDiabloHuma");

                    if (World != null && World.Root != null) maskGo.transform.SetParent(World.Root, false);
                    maskGo.transform.localScale = Vector3.one * 0.9f;

                    var col = maskGo.GetComponent<BoxCollider>();
                    if (col == null) col = maskGo.AddComponent<BoxCollider>();
                    col.center = new Vector3(0f, 0f, 0f);
                    col.size = new Vector3(0.9f, 1.0f, 0.8f);

                    HumanMaskAnomaly = maskGo.GetComponent<P13HumanMaskAnomaly>();
                    if (HumanMaskAnomaly == null) HumanMaskAnomaly = maskGo.AddComponent<P13HumanMaskAnomaly>();
                    HumanMaskAnomaly.Game = this;
                    HumanMaskAnomaly.RespawnCooldown = 15f;
                    HumanMaskAnomaly.SpawnBehindDistance = 1.95f;
                    HumanMaskAnomaly.MaxReportDistance = 3.0f;
                    HumanMaskAnomaly.InitDefaultSpawnPoints();
                    HumanMaskAnomaly.SetVisuals(false);
                }

                // 7. Objeto vacío camarasComputador en el Escritorio / Televisor (0.18, -0.16, 0.55)
                var cctvGo = new GameObject("camarasComputador");
                if (World != null && World.Root != null) cctvGo.transform.SetParent(World.Root, false);
                cctvGo.transform.position = new Vector3(0.18f, -0.16f, 0.55f);
                CCTVStation = cctvGo.AddComponent<P13CCTVStation>();
                CCTVStation.Game = this;
                CCTVStation.DeskCoordinates = new Vector3(0.18f, -0.16f, 0.55f);
                CCTVStation.ActivationDistance = 1.15f;
                CCTVStation.SetupCollider();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        void Update()
        {
            if (Gdd && Gdd.ConsumedInput) return;
            float dt = Mathf.Min(0.05f, Time.deltaTime);

            // =================================================================
            // SECUENCIA DE CAPTURA JUMPSCARE (Tal cual en Piso 13)
            // =================================================================
            if (Phase == GamePhase.Capture)
            {
                captureTime += dt;

                // Mantener al enemigo cara a cara con el jugador y reproducir animación progresiva
                if (Enemy != null)
                {
                    var toPlayer = PlayerPosition - Enemy.Position;
                    toPlayer.y = 0;
                    if (toPlayer.sqrMagnitude > 0.001f)
                    {
                        Enemy.Yaw = Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg;
                        Enemy.Publish();
                    }

                    // 0.0s a 0.5s: Grab (estira los brazos y engancha)
                    // 0.5s a 2.4s: Lift (levanta al jugador en vilo hacia su rostro)
                    // 2.4s a 3.4s: Kill (golpe mortal / remate)
                    string captureAnim = captureTime < 0.5f ? "grab" : captureTime < 2.4f ? "lift" : "kill";
                    float animSpeed = captureAnim == "lift" ? 0.95f : 1.0f;
                    Enemy.PlayAnimation(captureAnim, animSpeed, false);
                }

                // Cámara (perspectiva en primera persona del jugador siendo alzado):
                // 1) 0.0s - 0.5s (Grab): sacudida brusca al ser atrapado por el cuello / hombros
                // 2) 0.5s - 2.4s (Lift): la cámara SE LEVANTA 1.45m en vilo, enfocando de cerca al rostro del enemigo
                // 3) 2.4s - 3.4s (Kill): la cámara cae desplomada al suelo
                if (View != null)
                {
                    Vector3 baseEye = new Vector3(PlayerPosition.x, EyeHeight, PlayerPosition.z);
                    Vector3 monsterHead = (Enemy != null ? Enemy.Position : PlayerPosition + Vector3.forward) + Vector3.up * 1.95f;
                    Vector3 monsterChest = (Enemy != null ? Enemy.Position : PlayerPosition + Vector3.forward) + Vector3.up * 1.40f;

                    // El levantamiento empieza en 0.5s y asciende con fuerza y realismo
                    float liftProgress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((captureTime - 0.5f) / 1.5f));
                    float liftOffset = liftProgress * 1.45f;

                    // Bamboleo y forcejeo de las piernas suspendidas en el aire
                    float struggleRoll = 0f;
                    float strugglePitch = 0f;
                    if (captureTime >= 0.5f && captureTime < 2.4f)
                    {
                        float struggleTime = captureTime - 0.5f;
                        struggleRoll = Mathf.Sin(struggleTime * 14f) * 5.0f * liftProgress;
                        strugglePitch = Mathf.Cos(struggleTime * 9f) * 3.5f * liftProgress;
                    }
                    else if (captureTime < 0.5f)
                    {
                        // Sacudida de agarre súbito
                        strugglePitch = Mathf.Sin(captureTime * 40f) * 4.0f;
                        struggleRoll = Mathf.Cos(captureTime * 35f) * 3.0f;
                    }

                    // Caída al suelo tras el golpe mortal (kill) a partir de los 2.4s
                    if (captureTime >= 2.4f)
                    {
                        float fallT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((captureTime - 2.4f) / 0.45f));
                        liftOffset = Mathf.Lerp(1.45f, -0.95f, fallT); // Cae desplomado cerca del piso
                        struggleRoll = Mathf.Lerp(struggleRoll, 25f, fallT); // Cabeza de lado en el suelo
                    }

                    Vector3 currentCameraPos = baseEye + Vector3.up * liftOffset;
                    View.transform.position = currentCameraPos;

                    // Mirar al rostro del monstruo mientras es alzado desde la perspectiva del jugador
                    Vector3 lookTarget = captureTime < 2.4f ? monsterHead : (monsterChest + Vector3.down * 0.5f);
                    Vector3 lookDir = (lookTarget - currentCameraPos).normalized;
                    if (lookDir.sqrMagnitude > 0.001f)
                    {
                        Quaternion lookRot = Quaternion.LookRotation(lookDir);
                        View.transform.rotation = lookRot * Quaternion.Euler(strugglePitch, 0f, struggleRoll);
                    }
                }

                // Sonido de impacto mortal a los 2.4s
                if (captureTime >= 2.4f && captureTime - dt < 2.4f)
                {
                    if (Audio != null) Audio.Spatial("impact", Enemy != null ? Enemy.Position : PlayerPosition, 1f);
                    DoorShake = 0.45f;
                }

                // Final de la secuencia de captura: pasar a pantalla de fin de turno
                if (captureTime >= 3.4f)
                {
                    Phase = GamePhase.Lost;
                    if (Audio != null) Audio.SetGameplay(false);
                    if (Enemy != null) Enemy.Pause(true);
                    CursorLock(false);
                }

                if (hand) hand.gameObject.SetActive(false);
                return;
            }

            if (Phase == GamePhase.Lost || Phase == GamePhase.DemoEnded)
            {
                if (hand) hand.gameObject.SetActive(false);
                if (Phase == GamePhase.DemoEnded)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                return;
            }

            // =================================================================
            // FASE DE JUEGO ACTIVO (GamePhase.Playing)
            // =================================================================
            // Mientras la advertencia esté en pantalla, TODO el juego se pausa por completo
            if (ShowModal)
            {
                CheckModalCloseInput();
                return;
            }

            if (Access.Travelling)
            {
                Access.TickLift(dt);
                World.UpdateLights(PlayerPosition, 6, 1, 1f, dt);
                return;
            }
            Access.TickDoors(dt);
            Access.Memories.Tick(dt);
            GameTime += dt;

            // Avance del reloj: 1 segundo real = 1 minuto de juego
            minuteTimer += dt;
            if (minuteTimer >= 1.0f)
            {
                minuteTimer -= 1.0f;
                Minute = (Minute + 1) % 1440;
            }

            // Temblor de puerta cuando el enemigo golpea desde afuera
            DoorShake = Mathf.MoveTowards(DoorShake, 0f, dt);
            if (World != null && World.OfficeDoor != null && DoorShake > 0f)
            {
                World.OfficeDoor.position += Vector3.right * Mathf.Sin(Time.unscaledTime * 61f) * DoorShake;
            }

            // Control de salida del cuarto sin linterna (retroceso) y disparo de ronda (al salir o a los 30s tras recoger linterna)
            if (_noFlashlightWarningCooldown > 0f) _noFlashlightWarningCooldown -= dt;
            if (_sceneBindings != null && _sceneBindings.RoomExitTrigger != null && !IsInLocker && !CCTV)
            {
                Bounds exitBounds = _sceneBindings.RoomExitTrigger.bounds;
                bool inZ = PlayerPosition.z >= exitBounds.min.z - 0.30f && PlayerPosition.z <= exitBounds.max.z + 0.30f;
                bool insideOrPastX = PlayerPosition.x >= exitBounds.min.x - 0.25f && PlayerPosition.x <= exitBounds.max.x + 0.35f;
                if (inZ && insideOrPastX)
                {
                    if (!HasFlashlight)
                    {
                        float pushBackX = exitBounds.min.x - 0.55f;
                        PlayerPosition = new Vector3(Mathf.Min(PlayerPosition.x, pushBackX), PlayerPosition.y, PlayerPosition.z);
                        if (_noFlashlightWarningCooldown <= 0f)
                        {
                            ShowNotification("Debo recoger mi linterna para empezar el turno", 3.0f);
                            _noFlashlightWarningCooldown = 2.5f;
                        }
                    }
                    else if (!modalTriggered)
                    {
                        TriggerRoundStartOrModal();
                        if (ShowModal)
                        {
                            CheckModalCloseInput();
                            return;
                        }
                    }
                }
            }

            // Si ya recogió la linterna pero no salió del cuarto en 30 segundos, iniciar la ronda automáticamente
            if (HasFlashlight && !modalTriggered)
            {
                _postFlashlightTimer += dt;
                if (_postFlashlightTimer >= PostFlashlightModalDelay)
                {
                    TriggerRoundStartOrModal();
                    if (ShowModal)
                    {
                        CheckModalCloseInput();
                        return;
                    }
                }
            }

            // Secuencia final: Conteo de 5 segundos tras volver con los tres recuerdos
            if (EndingSequenceTriggered && !EndingPhoneRinging && !IsPhoneCallActive && Phase == GamePhase.Playing)
            {
                endingPhoneTimer -= dt;
                if (endingPhoneTimer <= 0f)
                {
                    EndingPhoneRinging = true;
                    ShowNotification("¡Escapa! La realidad ha empezado a deformarse... Contesta el teléfono", 15.0f);
                    if (VintagePhone != null)
                    {
                        VintagePhone.StartEndingRinging();
                    }
                }
            }

            // Barra de Realidad: descenso equilibrado (el triple de rápido si suena la alarma final de escape; se congela al contestar)
            if (ModalDismissed && !IsPhoneCallActive && !IsRealityFrozen && !Access.Memories.Exploring)
            {
                float interval = EndingPhoneRinging ? (2.5f / 3.0f) : 2.5f;
                realityTimer += dt;
                if (realityTimer >= interval)
                {
                    realityTimer -= interval;
                    Sleep = Mathf.Max(0f, Sleep - 1.0f);
                }
            }

            // Mensajes temporales
            if (!string.IsNullOrEmpty(NotificationMessage))
            {
                messageTimer -= dt;
                if (messageTimer <= 0) NotificationMessage = "";
            }

            // Pista tras 1 minuto de haber tomado café si no se ha encontrado a la persona elegante
            if (coffeeTimerActive && !coffeeHintShown)
            {
                coffeeDrinkTimer += dt;
                if (coffeeDrinkTimer >= 60f)
                {
                    bool personaFound = (PersonaAnomaly != null && (PersonaAnomaly.HasSpawned || PersonaAnomaly.IsReported));
                    if (!personaFound)
                    {
                        ShowNotification("Creo que debería revisar las cámaras, tal vez encuentre algo.", 4.5f);
                        coffeeHintShown = true;
                    }
                }
            }

            if (_sceneBindings != null && _sceneBindings.EmergencyPuzzle != null)
            {
                _sceneBindings.EmergencyPuzzle.Tick(dt, this);
            }

            // Detección de prompt interactivo / reporte
            UpdateInteractionPrompt();

            // Manejo de controles
            HandleInput(dt);
            if (Access.Travelling) return;

            // Tick del enemigo (solo si no está desactivado en modo prueba, está activo y no hay llamada activa)
            if (DisableEnemyForTesting)
            {
                if (Enemy != null && Enemy.gameObject.activeSelf)
                {
                    Enemy.gameObject.SetActive(false);
                }
            }
            else if (Enemy != null && ModalDismissed && !Enemy.gameObject.activeSelf && Phase == GamePhase.Playing && !EndingSequenceTriggered)
            {
                SpawnEnemy();
            }
            else if (Enemy != null && Enemy.gameObject.activeInHierarchy && !IsPhoneCallActive)
            {
                Enemy.Tick(dt);
            }

            if (HumanMaskAnomaly != null)
            {
                HumanMaskAnomaly.Tick(dt);
            }

            // Actualizar luces dinámicas y deslizamiento suave de la puerta corrediza de oficina
            if (World != null && View != null)
            {
                float lighting = Gdd.Blackout || Access.Floor != 13 ? 1f : Audio.ArrivalLightLevel();
                World.UpdateLights(View.transform.position, 6, lighting, 1f, dt);
            }
        }

        void LateUpdate()
        {
            if (Audio) Audio.UpdateEsteban(this, Time.deltaTime);
            UpdateCameraView(Mathf.Min(0.05f, Time.deltaTime));
        }

        void CheckModalCloseInput()
        {
            bool close = false;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                close = kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame;
            }
            // Mando: A / ✕, B / ○ o Start / Options
            var pad = Gamepad.current;
            if (pad != null)
            {
                close |= pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame;
            }
#else
            close = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Escape);
#endif
            if (close)
            {
                DismissModal();
            }
        }

        public void DismissModal()
        {
            ShowModal = false;
            ModalDismissed = true;
            CursorLock(true);

            // Iniciar la cuenta regresiva de 10 segundos para la Máscara Diablo Huma al desaparecer la advertencia
            if (HumanMaskAnomaly != null)
            {
                HumanMaskAnomaly.OnAlertModalDismissed();
            }

            // Hacer spawn del guardia tras la advertencia (esperará 10s antes de moverse)
            SpawnEnemy();
        }

        void HandleInput(float dt)
        {
            bool toggleEsc = false;
            bool toggleFlash = false;
            bool toggleCCTV = false;
            bool toggleInteract = false;
            bool toggleReport = false;
            bool toggleCrouch = false;
            bool sprint = false;
            bool clickToLock = false;
            float h = 0f;
            float v = 0f;
            Vector2 mouseDelta = Vector2.zero;
            int camStep = 0; // CCTV: una cámara por pulsación

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            Turno0313.GameInput.Enable();
            toggleEsc = Turno0313.GameInput.Pause.WasPressedThisFrame();
            toggleFlash = Turno0313.GameInput.Flashlight.WasPressedThisFrame();
            toggleCCTV = Turno0313.GameInput.Cameras.WasPressedThisFrame();
            toggleInteract = Turno0313.GameInput.Interact.WasPressedThisFrame();
            toggleReport = Turno0313.GameInput.Report.WasPressedThisFrame();
            if (toggleReport && mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) && (kb == null || !kb.rKey.wasPressedThisFrame))
            {
                toggleReport = false;
            }
            toggleCrouch = Turno0313.GameInput.Crouch.WasPressedThisFrame();
            sprint = Turno0313.GameInput.Run.IsPressed();
            var movement = Turno0313.GameInput.Move.ReadValue<Vector2>();
            h = movement.x; v = movement.y;

            if (mouse != null)
            {
                mouseDelta = mouse.delta.ReadValue() * 0.12f;
                clickToLock = mouse.leftButton.wasPressedThisFrame;
            }

            if (kb != null)
            {
                if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) camStep++;
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) camStep--;
            }

            // Mando (Xbox / PlayStation), los mismos botones que en el resto del juego:
            // stick izq. moverse, stick der. mirar, L3 correr, A/✕ interactuar, Y/△ reportar, RB/R1 linterna,
            // X/□ cámaras, R3 agacharse, B/○ salir de las cámaras, LB/RB o cruceta cambiar de cámara.
            var pad = Gamepad.current;
            if (pad != null)
            {
                var look = pad.rightStick.ReadValue();
                // Mismas unidades que el ratón: unos 150°/s en horizontal y 110°/s en vertical
                mouseDelta += new Vector2(look.x * 75f, look.y * 55f) * dt;
                toggleEsc |= CCTV && pad.buttonEast.wasPressedThisFrame;
                clickToLock |= pad.buttonSouth.wasPressedThisFrame;
                if (CCTV)
                {
                    // RB / R1 cambia de cámara aquí; fuera de las cámaras es la linterna
                    if (pad.rightShoulder.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame) camStep++;
                    if (pad.leftShoulder.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame) camStep--;
                }
                if (CCTV) toggleFlash = false;
            }

#else
            toggleEsc = Input.GetKeyDown(KeyCode.Escape);
            toggleFlash = Input.GetKeyDown(KeyCode.F);
            toggleCCTV = Input.GetKeyDown(KeyCode.V);
            toggleInteract = Input.GetKeyDown(KeyCode.E);
            toggleReport = Input.GetKeyDown(KeyCode.R);
            toggleCrouch = Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.C);
            sprint = Input.GetKey(KeyCode.LeftShift);
            h = Input.GetAxisRaw("Horizontal");
            v = Input.GetAxisRaw("Vertical");
            mouseDelta = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            clickToLock = Input.GetMouseButtonDown(0);
            if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) camStep++;
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) camStep--;
#endif

            mouseDelta *= Turno0313.DemoSettings.Current.sensitivity;

            if (clickToLock && Cursor.lockState != CursorLockMode.Locked && !CCTV && !ShowModal)
            {
                CursorLock(true);
            }

            // Inmovilizado (llamada o cinemática final): no se abren ni se cierran las cámaras ni se cambia de cámara,
            // así la cinemática final se queda en la CAM 05 hasta el corte a negro
            if (IsPlayerMovementFrozen)
            {
                toggleEsc = false;
                toggleCCTV = false;
                camStep = 0;
            }

            // Fuera de las cámaras, Esc abre la pausa (P13RealidadMenus)
            if (toggleEsc && CCTV)
            {
                CCTV = false;
                cctvLook = Vector2.zero;
                CursorLock(true);
            }

            if (toggleCCTV)
            {
                if (CCTV)
                {
                    CCTV = false;
                    cctvLook = Vector2.zero;
                    CursorLock(true);
                    if (Audio != null) Audio.Spatial("P13_UI_Hover", PlayerPosition, 0.4f);
                    return;
                }
                else if (IsPlayerAtCCTVStation())
                {
                    if (!HasOpenedCCTVBefore)
                    {
                        CameraIndex = 0;
                        HasOpenedCCTVBefore = true;
                    }
                    CCTV = true;
                    cctvLook = Vector2.zero;
                    CursorLock(false);
                    if (Audio != null) Audio.Spatial("P13_UI_Hover", PlayerPosition, 0.4f);
                    return;
                }
            }

            if (CCTV)
            {
                if (camStep != 0)
                {
                    SelectCamera((CameraIndex + camStep + 9) % 9);
                }
                cctvLook += mouseDelta * 1.5f;
                cctvLook.x = Mathf.Clamp(cctvLook.x, -35f, 35f);
                cctvLook.y = Mathf.Clamp(cctvLook.y, -20f, 20f);
                return;
            }

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                if (IsInLocker)
                {
                    // Mirada restringida dentro del locker (-35° a +35° de yaw, -25° a +25° de pitch)
                    Yaw = Mathf.Clamp(Yaw + mouseDelta.x * 1.5f, lockerBaseYaw - 35f, lockerBaseYaw + 35f);
                    Pitch = Mathf.Clamp(Pitch - mouseDelta.y * 1.5f, -25f, 25f);
                }
                else if (!IsPlayerMovementFrozen)
                {
                    Yaw += mouseDelta.x * 2.0f;
                    Pitch = Mathf.Clamp(Pitch - mouseDelta.y * 2.0f, -65f, 65f);
                }
            }

            if (IsPlayerMovementFrozen)
            {
                h = 0f;
                v = 0f;
                sprint = false;
                toggleCrouch = false;
                toggleReport = false;
                toggleCCTV = false;
                if (!IsInLocker)
                {
                    toggleInteract = false;
                }
            }

            if (toggleFlash)
            {
                TryToggleFlashlight();
            }

            if (toggleCrouch && !IsPlayerMovementFrozen)
            {
                Crouched = !Crouched;
            }
            float targetHeight = Crouched ? 1.0f : 1.65f;
            EyeHeight = Mathf.Lerp(EyeHeight, targetHeight, dt * 10f);

            // Tecla E: interactuar con Locker, teléfono vintage, taza de café o puerta
            if (toggleInteract && !CCTV && !ShowModal)
            {
                if (Access.Memories.TryInteract()) return;
                // Si el jugador está dentro del casillero, [E] le permite salir
                if (IsInLocker)
                {
                    var locker = P13LockerHidingSpot.CurrentOccupiedLocker ?? FindAnyObjectByType<P13LockerHidingSpot>();
                    if (locker != null && !locker.IsTransitioning)
                    {
                        locker.ToggleLocker(this);
                    }
                    return;
                }

                if (!IsPlayerMovementFrozen)
                {
                    bool interacted = false;

                    // -1. Recoger la linterna inicial del cuarto
                    if (!HasFlashlight && IsLookingAtFlashlightPickup())
                    {
                        interacted = TryPickupFlashlight();
                    }

                    // 0. Interactuar con casillero (Locker) apuntando directamente a la puerta de frente
                    if (!interacted && View != null)
                    {
                        Ray ray = new Ray(View.transform.position, View.transform.forward);
                        RaycastHit hit;
                        if (Physics.Raycast(ray, out hit, 1.8f) || Physics.SphereCast(ray, 0.25f, out hit, 1.8f))
                        {
                            var locker = hit.collider.GetComponentInParent<P13LockerHidingSpot>();
                            if (locker != null && locker.CanPlayerInteract(PlayerPosition, View.transform.forward))
                            {
                                locker.ToggleLocker(this);
                                interacted = true;
                            }
                        }
                    }

                    // 1. Contestar teléfono si está timbrando cerca
                    if (!interacted && VintagePhone != null && VintagePhone.CanAnswer)
                    {
                        float distToPhone = Vector3.Distance(PlayerPosition, VintagePhone.transform.position);
                        if (distToPhone <= VintagePhone.ProximityDistance + 0.25f)
                        {
                            if (VintagePhone.AnswerCall())
                            {
                                interacted = true;
                            }
                        }
                    }

                    // 2. O apuntando directamente con la mirada hacia el teléfono
                    if (!interacted && View != null && VintagePhone != null && VintagePhone.CanAnswer)
                    {
                        Ray ray = new Ray(View.transform.position, View.transform.forward);
                        RaycastHit hit;
                        if (Physics.Raycast(ray, out hit, 1.8f))
                        {
                            var phone = hit.collider.GetComponentInParent<P13VintagePhone>();
                            if (phone != null && phone.CanAnswer)
                            {
                                if (phone.AnswerCall()) interacted = true;
                            }
                        }
                    }

                    // 2. Interactuar con la taza de café
                    if (!interacted && View != null)
                    {
                        Ray ray = new Ray(View.transform.position, View.transform.forward);
                        RaycastHit hit;
                        if (Physics.Raycast(ray, out hit, 2.0f))
                        {
                            var cup = hit.collider.GetComponentInParent<P13CoffeeCup>();
                            if (cup != null)
                            {
                                if (cup.Drink())
                                {
                                    ShowNotification("Tomaste un buen café", 3.0f);
                                    coffeeTimerActive = true;
                                    coffeeDrinkTimer = 0f;
                                    coffeeHintShown = false;
                                }
                                interacted = true;
                            }
                        }
                    }

                    if (!interacted && Gdd) interacted = Gdd.TryInteract();

                    // Puzzle de luces: consumir una sola pulsación, incluso ante error o bloqueo.
                    if (!interacted && _sceneBindings != null && _sceneBindings.EmergencyPuzzle != null)
                    {
                        interacted = _sceneBindings.EmergencyPuzzle.TryInteract(this);
                    }

                    // Puzzle de maniquíes (recoger / colocar objetos en manos y cara)
                    if (!interacted && _sceneBindings != null && _sceneBindings.MannequinPuzzle != null)
                    {
                        interacted = _sceneBindings.MannequinPuzzle.TryInteract(this);
                    }

                    if (!interacted && Access.TryInteract()) return;
                    // 3. Interactuar con la puerta
                    if (!interacted)
                    {
                        InteractDoor();
                    }
                }
            }

            // Tecla R: reportar anomalía
            if (toggleReport && !ShowModal && !IsPlayerMovementFrozen)
            {
                if (CCTV)
                {
                    // Por las cámaras no se puede reportar anomalías; se debe acudir en persona
                    ShowNotification("No puedes reportar desde las cámaras. Debes verificar la zona en persona.", 3.0f);
                }
                else
                {
                    ReportAnomaly();
                }
            }

            // Movimiento
            IsSprinting = sprint && !Crouched;
            Vector3 inputDir = new Vector3(h, 0, v).normalized;
            Vector3 before = PlayerPosition;

            if (inputDir.sqrMagnitude > 0.01f)
            {
                float speed = Crouched ? 0.85f : IsSprinting ? 4.2f : 2.0f;
                Vector3 moveDelta = (Quaternion.Euler(0, Yaw, 0) * inputDir) * speed * dt;

                // Movimiento directo con resolución física nativa de colliders (Cero bucles en CPU)
                Vector3 targetDesired = PlayerPosition + moveDelta;
                PlayerPosition = ResolvePhysicalCollisions(before, targetDesired, PlayerCollisionRadius);
            }

            float travelled = Vector3.Distance(before, PlayerPosition);

            if (travelled > 0.0001f)
            {
                headPhase += travelled * Mathf.PI / (IsSprinting ? 0.85f : 0.65f);
                noiseDistance += travelled;
                if (noiseDistance >= (IsSprinting ? 0.85f : 0.65f))
                {
                    noiseDistance = 0f;
                    int stepNum = UnityEngine.Random.Range(0, 5);
                    Audio.Spatial("P13_PlayerStep_" + stepNum, PlayerPosition, Crouched ? 0.2f : IsSprinting ? 0.7f : 0.45f);

                    // Alertas sonoras al enemigo por pisadas
                    if (Enemy != null && !Crouched && Access.Floor == 13)
                    {
                        Enemy.AlertNoise(PlayerPosition, IsSprinting ? 0.75f : 0.35f);
                    }
                }
            }

            View.fieldOfView = Mathf.Lerp(View.fieldOfView, IsSprinting && travelled > 0.001f ? 78f : 72f, dt * 10f);
        }

        static readonly Collider[] _physHitBuffer = new Collider[16];

        public Vector3 ResolvePhysicalCollisions(Vector3 fromPos, Vector3 targetPos, float radius)
        {
            Vector3 delta = targetPos - fromPos;
            if (delta.sqrMagnitude < 0.000001f) return targetPos;

            // Resolver colisión deslizante en X y Z
            Vector3 testX = fromPos + new Vector3(delta.x, 0, 0);
            if (HasSolidPhysicalCollision(testX, radius))
            {
                testX = fromPos; // Bloquear avance en X
            }

            Vector3 testXZ = testX + new Vector3(0, 0, delta.z);
            if (HasSolidPhysicalCollision(testXZ, radius))
            {
                testXZ = testX; // Bloquear avance en Z
            }

            return testXZ;
        }

        bool HasSolidPhysicalCollision(Vector3 checkPos, float radius)
        {
            if (World.IsFloor12(checkPos) && !World.CanStand(checkPos, radius)) return true;
            // PlayerPosition en el juego está a nivel del centro/torso (~0.8m) respecto al suelo (~0m)
            // Para una persona de pie, los centros esféricos de la cápsula van desde ~0.35m hasta ~1.45m de altura mundial
            float bottomY = 0.35f;
            float topY = Crouched ? 0.75f : 1.45f;
            Vector3 p1 = new Vector3(checkPos.x, bottomY, checkPos.z);
            Vector3 p2 = new Vector3(checkPos.x, topY, checkPos.z);

            int mask = SolidCollisionLayers.value != 0 ? SolidCollisionLayers.value : ~((1 << 2) | (1 << 4) | (1 << 5) | (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11));
            int hitCount = Physics.OverlapCapsuleNonAlloc(p1, p2, radius, _physHitBuffer, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                var col = _physHitBuffer[i];
                if (col == null || col.isTrigger) continue;

                // Ignorar colisionadores del propio jugador o del enemigo si tienen
                if (col.CompareTag("Player") || (Enemy != null && col.transform.IsChildOf(Enemy.transform)))
                    continue;

                return true;
            }
            return false;
        }

        bool CanInteractOfficeDoor(out Vector3 doorCenter)
        {
            doorCenter = (_sceneBindings != null && _sceneBindings.DoorClosed != null)
                ? _sceneBindings.DoorClosed.position
                : P13RealidadRules.RK(0, 1.35f, 3f);

            if (World == null || View == null) return false;

            // Distancia horizontal acotada al umbral de la puerta (no desde cualquier lugar de la oficina)
            float flatDist = Vector2.Distance(new Vector2(PlayerPosition.x, PlayerPosition.z), new Vector2(doorCenter.x, doorCenter.z));
            if (flatDist > 2.0f) return false;

            // Exigir que el jugador esté mirando hacia el vano/puerta corrediza
            Vector3 toDoor = doorCenter - View.transform.position;
            if (toDoor.sqrMagnitude < 0.001f) return false;
            return Vector3.Dot(View.transform.forward, toDoor.normalized) >= 0.65f;
        }

        void InteractDoor()
        {
            Vector3 doorCenter;
            if (!CanInteractOfficeDoor(out doorCenter)) return;

            // Evitar cerrar la puerta encima del jugador en medio del marco
            if (!World.DoorClosed && Data != null && Data.officeDoor.Overlaps(PlayerPosition, 0.34f))
            {
                ShowNotification("Apártate del marco para cerrar la puerta.", 2.0f);
                return;
            }

            World.DoorClosed = !World.DoorClosed;
            World.Revision++;
            Audio.Spatial(World.DoorClosed ? "P13_Door_Latch" : "P13_Door_Open", doorCenter, 0.5f);
            ShowNotification(World.DoorClosed ? "Puerta cerrada." : "Puerta abierta.");
            if (Enemy != null)
            {
                Enemy.AlertNoise(doorCenter, 0.6f);
            }
        }

        void UpdateInteractionPrompt()
        {
            if (Phase != GamePhase.Playing || ShowModal)
            {
                CurrentInteractionPrompt = "";
                return;
            }

            if (CCTV)
            {
                bool isCam06 = CameraIndex == 5;
                // La persona elegante solo aparece cuando se mira por la cámara 6 y tras haber reportado el café
                if (isCam06 && CoffeeAnomalyReported && PersonaAnomaly != null && !PersonaAnomaly.HasSpawned && !PersonaAnomaly.IsReported)
                {
                    PersonaAnomaly.Spawn();
                    if (Audio != null) Audio.Spatial("P13_UI_Hover", PersonaAnomaly.transform.position, 0.7f);
                }

                // Por las cámaras no se puede reportar nada
                CurrentInteractionPrompt = "";
                return;
            }

            // Si el jugador está dentro del casillero, mostrar prompt para salir
            if (IsInLocker)
            {
                CurrentInteractionPrompt = "[E] Salir del casillero";
                return;
            }

            // Si la llamada está activa o el jugador congelado, no mostrar prompts
            if (IsPlayerMovementFrozen || IsPhoneCallActive)
            {
                CurrentInteractionPrompt = "";
                return;
            }

            string memoryPrompt = Access.Memories.Prompt();
            if (memoryPrompt != null) { CurrentInteractionPrompt = memoryPrompt; return; }
            var cablePrompt = Gdd ? Gdd.InteractionPrompt() : null;
            if (cablePrompt != null) { CurrentInteractionPrompt = cablePrompt; return; }

            // Oportunidad de contestar el teléfono vintage por proximidad
            if (VintagePhone != null && VintagePhone.CanAnswer)
            {
                float distToPhone = Vector3.Distance(PlayerPosition, VintagePhone.transform.position);
                if (distToPhone <= VintagePhone.ProximityDistance + 0.25f)
                {
                    CurrentInteractionPrompt = "Teléfono: Presiona [E] para contestar";
                    return;
                }
            }

            if (_sceneBindings != null && _sceneBindings.EmergencyPuzzle != null)
            {
                string puzzlePrompt = _sceneBindings.EmergencyPuzzle.GetPrompt(this);
                if (puzzlePrompt != null)
                {
                    CurrentInteractionPrompt = puzzlePrompt;
                    return;
                }
            }

            if (_sceneBindings != null && _sceneBindings.MannequinPuzzle != null)
            {
                string mannequinPrompt = _sceneBindings.MannequinPuzzle.GetPrompt(this);
                if (mannequinPrompt != null)
                {
                    CurrentInteractionPrompt = mannequinPrompt;
                    return;
                }
            }

            // Prompt para recoger la linterna inicial del cuarto
            if (!HasFlashlight && IsLookingAtFlashlightPickup())
            {
                CurrentInteractionPrompt = "[E] Recoger linterna";
                return;
            }

            if (View != null)
            {
                float checkDist = 3.0f;
                Ray ray = new Ray(View.transform.position, View.transform.forward);
                RaycastHit hit;
                bool hasHit = Physics.Raycast(ray, out hit, checkDist);
                if (!hasHit || (hit.collider.GetComponentInParent<P13HumanMaskAnomaly>() == null &&
                                hit.collider.GetComponentInParent<P13PersonaEleganteAnomaly>() == null &&
                                hit.collider.GetComponentInParent<P13ReportableProp>() == null &&
                                hit.collider.GetComponentInParent<P13CoffeeCup>() == null &&
                                hit.collider.GetComponentInParent<P13Anomaly>() == null &&
                                hit.collider.GetComponentInParent<P13LockerHidingSpot>() == null &&
                                hit.collider.GetComponentInParent<P13VintagePhone>() == null))
                {
                    RaycastHit sHit;
                    if (Physics.SphereCast(ray, 0.25f, out sHit, checkDist))
                    {
                        if (sHit.collider.GetComponentInParent<P13HumanMaskAnomaly>() != null ||
                            sHit.collider.GetComponentInParent<P13PersonaEleganteAnomaly>() != null ||
                            sHit.collider.GetComponentInParent<P13ReportableProp>() != null ||
                            sHit.collider.GetComponentInParent<P13CoffeeCup>() != null ||
                            sHit.collider.GetComponentInParent<P13Anomaly>() != null ||
                            sHit.collider.GetComponentInParent<P13LockerHidingSpot>() != null ||
                            sHit.collider.GetComponentInParent<P13VintagePhone>() != null)
                        {
                            hit = sHit;
                            hasHit = true;
                        }
                    }
                }

                if (hasHit && hit.collider != null)
                {
                    var locker = hit.collider.GetComponentInParent<P13LockerHidingSpot>();
                    if (locker != null && locker.CanPlayerInteract(PlayerPosition, View.transform.forward))
                    {
                        CurrentInteractionPrompt = "[E] Esconderse en el casillero";
                        return;
                    }
                    var phone = hit.collider.GetComponentInParent<P13VintagePhone>();
                    if (phone != null)
                    {
                        if (phone.CanAnswer)
                        {
                            CurrentInteractionPrompt = "Teléfono: Presiona [E] para contestar";
                            return;
                        }
                        if (phone.CanReport)
                        {
                            CurrentInteractionPrompt = phone.GetReportPrompt();
                            return;
                        }
                    }
                    var mask = hit.collider.GetComponentInParent<P13HumanMaskAnomaly>();
                    if (mask != null && mask.HasSpawned && !mask.IsReported)
                    {
                        CurrentInteractionPrompt = mask.GetPrompt();
                        return;
                    }

                    var persona = hit.collider.GetComponentInParent<P13PersonaEleganteAnomaly>();
                    if (persona != null && persona.HasSpawned && !persona.IsReported)
                    {
                        CurrentInteractionPrompt = persona.GetPrompt();
                        return;
                    }

                    var prop = hit.collider.GetComponentInParent<P13ReportableProp>();
                    if (prop != null)
                    {
                        CurrentInteractionPrompt = prop.GetPrompt();
                        return;
                    }

                    var cup = hit.collider.GetComponentInParent<P13CoffeeCup>();
                    if (cup != null)
                    {
                        CurrentInteractionPrompt = cup.GetPrompt();
                        return;
                    }

                    var anomaly = hit.collider.GetComponentInParent<P13Anomaly>();
                    if (anomaly != null && anomaly.IsActive && !anomaly.IsReported)
                    {
                        CurrentInteractionPrompt = anomaly.GetPrompt();
                        return;
                    }
                }
            }

            var accessPrompt = Access.Prompt();
            if (accessPrompt != null) { CurrentInteractionPrompt = accessPrompt; return; }
            Vector3 officeDoorCenter;
            if (CanInteractOfficeDoor(out officeDoorCenter))
            {
                CurrentInteractionPrompt = World.DoorClosed ? "[E] Abrir puerta de oficina" : "[E] Cerrar puerta de oficina";
                return;
            }

            CurrentInteractionPrompt = "";
        }

        public bool IsPlayerAtCCTVStation()
        {
            if (CCTVStation != null)
            {
                return CCTVStation.IsPlayerInRange(PlayerPosition);
            }
            Vector2 p = new Vector2(PlayerPosition.x, PlayerPosition.z);
            return Vector2.Distance(p, new Vector2(0.18f, 0.55f)) <= 1.15f;
        }

        void ReportAnomaly()
        {
            if (View == null) return;

            // Restricción: No se pueden reportar anomalías hasta que pasen los 15 segundos y se cierre la advertencia
            if (GameTime < 15.0f || !ModalDismissed)
            {
                int remaining = Mathf.CeilToInt(15.0f - GameTime);
                if (remaining > 0)
                {
                    ShowNotification($"No puedes reportar todavía. Debes inspeccionar la zona ({remaining}s)", 2.5f);
                }
                else
                {
                    ShowNotification("Debes cerrar la advertencia para poder reportar.", 2.5f);
                }
                if (Audio != null) Audio.Spatial("P13_Door_Latch", PlayerPosition, 0.4f);
                return;
            }

            // Reporte de maniquíes (5.ª anomalía en Químico / falsa alarma en Policía y Eléctrico)
            if (_sceneBindings != null && _sceneBindings.MannequinPuzzle != null && _sceneBindings.MannequinPuzzle.TryReport(this))
            {
                return;
            }

            float reportDist = 3.0f;
            Ray ray = new Ray(View.transform.position, View.transform.forward);
            RaycastHit hit;
            bool hitSomething = Physics.Raycast(ray, out hit, reportDist);
            if (!hitSomething || (hit.collider.GetComponentInParent<P13HumanMaskAnomaly>() == null &&
                                 hit.collider.GetComponentInParent<P13PersonaEleganteAnomaly>() == null &&
                                 hit.collider.GetComponentInParent<P13ReportableProp>() == null &&
                                 hit.collider.GetComponentInParent<P13Anomaly>() == null &&
                                 hit.collider.GetComponentInParent<P13VintagePhone>() == null))
            {
                RaycastHit sHit;
                if (Physics.SphereCast(ray, 0.22f, out sHit, reportDist))
                {
                    if (sHit.collider.GetComponentInParent<P13HumanMaskAnomaly>() != null ||
                        sHit.collider.GetComponentInParent<P13PersonaEleganteAnomaly>() != null ||
                        sHit.collider.GetComponentInParent<P13ReportableProp>() != null ||
                        sHit.collider.GetComponentInParent<P13Anomaly>() != null ||
                        sHit.collider.GetComponentInParent<P13VintagePhone>() != null)
                    {
                        hit = sHit;
                        hitSomething = true;
                    }
                }
            }

            if (hitSomething && hit.collider != null)
            {
                // 0. Máscara Diablo Huma (huma-mask)
                var mask = hit.collider.GetComponentInParent<P13HumanMaskAnomaly>();
                if (mask != null && mask.HasSpawned && !mask.IsReported)
                {
                    if (Flashlight)
                    {
                        ShowNotification("Debes apagar la linterna para reportar la Máscara Diablo Huma.", 3.0f);
                        return;
                    }
                    if (hit.distance <= mask.MaxReportDistance)
                    {
                        mask.Report(this);
                        return;
                    }
                    else
                    {
                        if (Audio != null) Audio.Spatial("P13_Door_Latch", PlayerPosition, 0.4f);
                        ShowNotification("Estás demasiado lejos para identificar la anomalía. Acércate más.", 3.0f);
                        return;
                    }
                }
                // 1. Teléfono Vintage Rojo (no se puede reportar si está sonando o en llamada; solo tras contestar y colgar, y aplica penalización)
                var phone = hit.collider.GetComponentInParent<P13VintagePhone>();
                if (phone != null)
                {
                    if (hit.distance <= phone.MaxReportDistance)
                    {
                        if (phone.IsRinging || phone.CanAnswer)
                        {
                            Audio.Spatial("P13_Door_Latch", PlayerPosition, 0.4f);
                            ShowNotification("El teléfono está sonando. Debes contestar la llamada con [E].", 3.0f);
                            return;
                        }
                        else if (phone.IsCallInProgress)
                        {
                            ShowNotification("Llamada en curso...", 2.0f);
                            return;
                        }
                        else if (!phone.HasAnswered)
                        {
                            Audio.Spatial("P13_Door_Latch", PlayerPosition, 0.4f);
                            ShowNotification("No puedes reportar el teléfono antes de contestar.", 3.0f);
                            return;
                        }
                        else if (phone.CanReport)
                        {
                            phone.ReportAsFakeAnomaly(this);
                            return;
                        }
                        else if (phone.IsReported)
                        {
                            ShowNotification("Ya reportaste este objeto.", 2.5f);
                            return;
                        }
                    }
                    else
                    {
                        Audio.Spatial("P13_Door_Latch", PlayerPosition, 0.4f);
                        ShowNotification("Estás demasiado lejos para identificar la anomalía. Acércate más.", 3.0f);
                        return;
                    }
                }

                // 2. Persona Elegante (aparecida en Servidores)
                var persona = hit.collider.GetComponentInParent<P13PersonaEleganteAnomaly>();
                if (persona != null && persona.HasSpawned && !persona.IsReported)
                {
                    if (hit.distance <= persona.MaxDistance)
                    {
                        persona.Report(this);
                        return;
                    }
                    else
                    {
                        Audio.Spatial("P13_Door_Latch", PlayerPosition, 0.4f);
                        ShowNotification("Estás demasiado lejos para identificar la anomalía. Acércate más.", 3.0f);
                        return;
                    }
                }

                // 2. Objeto reportable (ej. Cafetera con penalización del 10%)
                var prop = hit.collider.GetComponentInParent<P13ReportableProp>();
                if (prop != null)
                {
                    if (hit.distance <= prop.MaxDistance)
                    {
                        prop.Report(this);
                        return;
                    }
                    else
                    {
                        Audio.Spatial("P13_Door_Latch", PlayerPosition, 0.4f);
                        ShowNotification("Estás demasiado lejos para identificar la anomalía. Acércate más.", 3.0f);
                        return;
                    }
                }

                // 3. Anomalía real (Reloj Pentagrama, Taza, etc.)
                var anomaly = hit.collider.GetComponentInParent<P13Anomaly>();
                if (anomaly != null && anomaly.IsActive && !anomaly.IsReported)
                {
                    if (hit.distance <= anomaly.MaxReportDistance)
                    {
                        string anomId = anomaly.AnomalyId;
                        anomaly.Report();

                        if (anomId == "Taza de Café")
                        {
                            CoffeeAnomalyReported = true;
                        }
                        if (anomId == "Reloj Pentagrama")
                        {
                            ClockPentagramReported = true;
                            if (HumanMaskAnomaly != null)
                            {
                                HumanMaskAnomaly.OnClockPentagramReported();
                            }
                        }

                        // Aumentar contador de realidad en 10%
                        Reality = Mathf.Min(100f, Reality + 10f);
                        // (anomaly.Report() ya notificó a Enemy.OnAnomalyReported con la posición del objeto reportado)

                        Audio.Spatial("P13_UI_Hover", PlayerPosition, 0.8f);
                        ShowNotification($"¡ANOMALÍA ENCONTRADA!: {anomId} (+10% Realidad)", 3.5f);

                        // Si se encuentra la primera anomalía (reloj o taza) antes de los 30 segundos iniciales
                        if (!modalTriggered && (anomId == "Reloj Pentagrama" || anomId == "Taza de Café"))
                        {
                            TriggerAlertModal();
                        }

                        return;
                    }
                    else
                    {
                        Audio.Spatial("P13_Door_Latch", PlayerPosition, 0.4f);
                        ShowNotification("Estás demasiado lejos para identificar la anomalía. Acércate más.", 3.0f);
                        return;
                    }
                }
            }

            // 3. Falsa alarma genérica
            TriggerFalseAlarm();
        }

        void TriggerFalseAlarm()
        {
            float penalty = 10f; // Penalización del 10%
            Sleep = Mathf.Max(0f, Sleep - penalty);

            Audio.Spatial("P13_Door_Latch", PlayerPosition, 0.6f);
            ShowNotification(string.Format("FALSA ALARMA: No hay anomalía (-10% Realidad: {0}%)", Mathf.CeilToInt(Reality)), 3.2f);

            if (Enemy != null)
            {
                Enemy.OnFalseReport(PlayerPosition);
            }
        }

        public void SelectCamera(int index)
        {
            CameraIndex = index;
            Audio.Spatial("P13_UI_Hover", View.transform.position, 0.3f);
        }

        public void ShowNotification(string msg, float duration = 3.2f)
        {
            NotificationMessage = msg;
            messageTimer = duration;
        }

        public void SetFlashlightForItemHold(bool enabled)
        {
            Flashlight = enabled;
            if (flashlight) flashlight.enabled = enabled;
        }

        void UpdateCameraView(float dt)
        {
            if (View == null) return;

            // Durante la fase de captura, la posición y rotación de la cámara las controla
            // exclusivamente la cinemática de captura (levantamiento en vilo hacia el enemigo).
            if (Phase == GamePhase.Capture)
            {
                if (hand) hand.gameObject.SetActive(false);
                return;
            }

            if (CCTV && Data != null && Data.cameras != null && CameraIndex < Data.cameras.Length)
            {
                var cam = Data.cameras[CameraIndex];
                var endingTarget = _sceneBindings != null ? _sceneBindings.EndingTarget.position : new Vector3(-6.712f, 0.35f, -6.003f);
                Vector3 target = (CameraIndex == 4 && isEndingCinematicActive) ? endingTarget : cam.target;
                View.transform.position = cam.position;
                View.transform.rotation = Quaternion.LookRotation(target - cam.position) * Quaternion.Euler(-cctvLook.y, cctvLook.x, 0);
                if (hand) hand.gameObject.SetActive(false);
                if (flashlight) flashlight.enabled = false;
                return;
            }

            View.transform.position = new Vector3(PlayerPosition.x, EyeHeight, PlayerPosition.z);
            View.transform.rotation = Quaternion.Euler(Pitch, Yaw, 0);

            bool hideHandAndLight = IsPhoneCallActive || IsInLocker || (P13LockerHidingSpot.CurrentOccupiedLocker != null && P13LockerHidingSpot.CurrentOccupiedLocker.IsTransitioning);

            bool holdingItem = _sceneBindings != null && _sceneBindings.MannequinPuzzle != null && _sceneBindings.MannequinPuzzle.IsHoldingItem;

            if (hand)
            {
                if (hideHandAndLight)
                {
                    hand.gameObject.SetActive(false);
                }
                else
                {
                    hand.gameObject.SetActive((HasFlashlight && Flashlight) || holdingItem);
                    float amp = Crouched ? 0.00065f : IsSprinting ? 0.013f : 0.004f;
                    var desired = new Vector3(Mathf.Sin(headPhase) * amp * 0.6f, Mathf.Cos(headPhase * 2) * amp, Mathf.Sin(headPhase * 2) * amp * 0.3f);

                    Vector3 handTarget = View.transform.TransformPoint(new Vector3(0.18f, -0.16f, 0.8f));
                    Vector3 handOrigin = View.transform.position;
                    bool blocked = Physics.Linecast(handOrigin, handTarget, ~0, QueryTriggerInteraction.Ignore);
                    if (blocked) desired += new Vector3(-0.08f, -0.035f, -0.36f);

                    hand.localPosition = blocked ? desired : Vector3.Lerp(hand.localPosition, desired, dt * 14f);
                }
            }

            if (flashlight) flashlight.enabled = HasFlashlight && Flashlight && !holdingItem && !hideHandAndLight;
        }

        public void OnPhoneCallStarted()
        {
            IsPhoneCallActive = true;
            IsPlayerMovementFrozen = true;
            if (hand) hand.gameObject.SetActive(false);
            if (flashlight) flashlight.enabled = false;

            // Si contesta el teléfono, el enemigo hace respawn donde apareció al inicio
            // y no se va a mover hasta que termine la llamada
            if (Enemy != null)
            {
                Enemy.ApplySpawnPosition();
                Enemy.PlayAnimation("idle");
                Enemy.Speed = 0f;
            }
        }

        public void OnPhoneCallEnded()
        {
            IsPhoneCallActive = false;
            IsPlayerMovementFrozen = false;
            RestoreFlashlightAndHand();

            // Si contestó antes de que apareciera el cartel, recién ahí aparece tras terminar la llamada
            if (pendingAlertModal || (!modalTriggered && HasFlashlight && _postFlashlightTimer >= PostFlashlightModalDelay))
            {
                pendingAlertModal = false;
                TriggerRoundStartOrModal();
            }
            else if (ModalDismissed && Enemy != null && Enemy.gameObject.activeSelf)
            {
                // Si el modal ya se había cerrado antes de la llamada, el enemigo reanuda su caza desde el punto de spawn
                Enemy.StartHunting();
            }
        }

        // =====================================================================
        // MÉTODOS DE PROGRESIÓN Y SECUENCIA FINAL DE LA DEMO
        // =====================================================================

        /// <summary>
        /// Se ejecuta al completar las 4 anomalías iniciales: avisa del nuevo acceso
        /// y amplía la patrulla del guardia a Patrulla_1..9 sin activar aún la llamada final.
        /// </summary>
        public void OnFourAnomaliesCompleted()
        {
            if (FourAnomaliesCompleted) return;
            FourAnomaliesCompleted = true;
            ShowNotification("Se ha desbloqueado un nuevo lugar. Las anomalías han aumentado.", 5.0f);

            if (Enemy != null)
            {
                Enemy.OnFourAnomaliesCompleted();
            }

            Debug.Log("[RealidadGame] 4 anomalías completadas: se puede acceder a un nuevo lugar (patrulla ampliada a Patrulla_1..9).");
        }

        /// <summary>
        /// Notifica al guardia cuando PuertaFalsa se abre para redirigir su patrulla a Patrulla_7.
        /// </summary>
        public void OnFalseDoorOpened()
        {
            if (Enemy != null)
            {
                Enemy.OnFalseDoorOpened();
            }
        }

        // The chemical mannequin cuts the power. Only the return trip can start the last call.
        public bool ReportFifthAnomaly()
        {
            if (FifthAnomalyReported || !FourAnomaliesCompleted || Phase != GamePhase.Playing) return false;
            if (!Gdd || !Gdd.StartBlackout())
            {
                Debug.LogError("Noche 3: no se pudo iniciar el apagón del cajetín.");
                return false;
            }
            FifthAnomalyReported = true;
            return true;
        }

        internal void StartFinalChase()
        {
            if (EndingSequenceTriggered || !Access.Memories.Complete || Access.Floor != 13 ||
                Access.Travelling || Gdd.CircuitOpen || Phase != GamePhase.Playing) return;
            EndingSequenceTriggered = true;
            endingPhoneTimer = 5f;
            Reality = Mathf.Max(Reality, 35f);
            if (Enemy && !DisableEnemyForTesting)
            {
                // Reset the previous search so the lift landing is never camped.
                bool alreadyActive = Enemy.gameObject.activeSelf;
                SpawnEnemy();
                Enemy.TriggerHuntOnReport(PlayerPosition);
                if (alreadyActive) Audio.PlayEstebanArrival(Enemy.Position);
            }
        }

        public void OnEndingCallAnswered()
        {
            IsPhoneCallActive = true;
            IsPlayerMovementFrozen = true;
            IsRealityFrozen = true; // La barra de realidad deja de bajar, inmunidad total a Game Over
            EndingPhoneRinging = false;
            if (Enemy != null) { Enemy.DisableProximityCapture = true; Enemy.Pause(true); }

            // Ocultar mano y linterna mientras escucha en el teléfono vintage
            if (hand) hand.gameObject.SetActive(false);
            if (flashlight) flashlight.enabled = false;
        }

        public System.Collections.IEnumerator TransitionToCameraAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);

            if (Phase == GamePhase.Playing)
            {
                isEndingCinematicActive = true;
                CCTV = true;
                CameraIndex = 4;
                cctvLook = Vector2.zero;
                ReplaceBedWithSleepingGuard();
            }
        }

        public void ReplaceBedWithSleepingGuard()
        {
            // Optimización de tasa de refresco y VSync para eliminar tirones (Frame Pacing consistente)
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = 60;

            if (_sceneBindings != null)
            {
                var bed = _sceneBindings.Bed.transform;
                var guard = _sceneBindings.SleepingGuard.transform;
                guard.SetPositionAndRotation(bed.position, bed.rotation);
                guard.localScale = bed.localScale;
                _sceneBindings.Bed.SetActive(false);
                _sceneBindings.SleepingGuard.SetActive(true);
                // The light is only active with the sleeping guard in the last CCTV shot.
                if (!guard.Find("CAM05 · Luz de lectura"))
                {
                    var fill = new GameObject("CAM05 · Luz de lectura").AddComponent<Light>();
                    fill.transform.SetParent(guard, false);
                    fill.transform.position = _sceneBindings.EndingTarget.position + new Vector3(.45f, 1.35f, .15f);
                    fill.type = LightType.Point;
                    fill.shadows = LightShadows.None;
                    fill.color = new Color(.68f, .86f, 1f);
                    fill.range = 3.2f;
                    fill.intensity = 1.35f;
                }
                return;
            }
            var oldBed = GameObject.Find("Cama_Sola");
            Vector3 pos = new Vector3(-6.712f, -0.014f, -6.003f);
            Quaternion rot = Quaternion.Euler(0f, 0f, 0f);
            Vector3 scale = new Vector3(2f, 2f, 2f);
            Transform parent = (World != null && World.Root != null) ? World.Root : null;

            if (oldBed != null)
            {
                pos = oldBed.transform.localPosition;
                rot = oldBed.transform.localRotation;
                scale = oldBed.transform.localScale;
                parent = oldBed.transform.parent;
                SafeDestroy(oldBed);
            }

            var guardPrefab = Resources.Load<GameObject>("Models/Guardia durmiendo");
            if (guardPrefab != null)
            {
                var guardGo = Instantiate(guardPrefab);
                guardGo.name = "Guardia_Durmiendo";
                StripBlenderJunk(guardGo);

                var matPart1 = Resources.Load<Material>("Models/Materials/M_GuardiaDurmiendo_Part1");
                var matPart2 = Resources.Load<Material>("Models/Materials/M_GuardiaDurmiendo_Part2");

                foreach (var r in guardGo.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.sharedMaterials.Length >= 2)
                    {
                        r.sharedMaterials = new Material[] { matPart1, matPart2 };
                    }
                    else if (r.sharedMaterials.Length == 1)
                    {
                        r.sharedMaterial = matPart2 != null ? matPart2 : matPart1;
                    }
                }

                if (parent != null) guardGo.transform.SetParent(parent, false);
                guardGo.transform.localPosition = pos;
                guardGo.transform.localRotation = rot;
                guardGo.transform.localScale = scale;

                Debug.Log("[RealidadGame] Cama_Sola reemplazada por Guardia durmiendo con texturas PBR aplicadas.");
            }
            else
            {
                Debug.LogWarning("[RealidadGame] No se pudo cargar el prefab Models/Guardia durmiendo.");
            }
        }

        public void OnEndingCallCompleted()
        {
            // 1. Corte inmediato a negro
            Phase = GamePhase.DemoEnded;
            CCTV = false;
            IsPlayerMovementFrozen = true;
            CursorLock(false);

            // 2. Detener gameplay y pausar enemigo
            if (Audio != null) Audio.SetGameplay(false);
            if (Enemy != null) Enemy.Pause(true);

            // 3. Reproducir respiración de zombie
            PlayZombieBreathingSound();
        }

        void PlayZombieBreathingSound()
        {
            if (endingZombieAudio == null)
            {
                endingZombieAudio = gameObject.AddComponent<AudioSource>();
                endingZombieAudio.playOnAwake = false;
                endingZombieAudio.loop = true;
                endingZombieAudio.spatialBlend = 0f; // Estéreo 2D directo
                endingZombieAudio.volume = 0.9f;
                endingZombieAudio.ignoreListenerPause = true;
            }

            var clip = Resources.Load<AudioClip>("Audio/freesound_community-zombie-breathing-70682");
            if (clip != null)
            {
                endingZombieAudio.clip = clip;
                endingZombieAudio.Play();
            }
        }

        public void BackToMenuFromEnding()
        {
            if (endingZombieAudio != null)
            {
                endingZombieAudio.Stop();
            }
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SceneManager.LoadScene(Turno0313.MenuKit.TitleScene);
        }

        public void SpawnClockPentagramAnomaly()
        {
            // Optimización de tasa de refresco y VSync para eliminar tirones (Frame Pacing consistente)
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = 60;

            if (_sceneBindings != null)
            {
                _sceneBindings.Clock.gameObject.SetActive(true);
                return;
            }
            try
            {
                if (World != null && World.Root != null)
                {
                    var existing = World.Root.Find("Clock_Pentagram");
                    if (existing != null)
                    {
                        existing.gameObject.SetActive(true);
                        return;
                    }
                }

                var clockPrefab = Resources.Load<GameObject>("Models/Clock_Pentagram_v2");
                if (clockPrefab == null) clockPrefab = Resources.Load<GameObject>("Models/Clock_Pentagram");
                if (clockPrefab != null)
                {
                    var clockGo = Instantiate(clockPrefab);
                    clockGo.name = "Clock_Pentagram";
                    if (World != null && World.Root != null) clockGo.transform.SetParent(World.Root, false);
                    clockGo.transform.localPosition = ClockAnomalyPosition;
                    clockGo.transform.localRotation = Quaternion.Euler(ClockAnomalyRotation);
                    clockGo.transform.localScale = ClockAnomalyScale;

                    var col = clockGo.GetComponent<BoxCollider>();
                    if (col == null) col = clockGo.AddComponent<BoxCollider>();
                    col.center = new Vector3(0f, 0f, 0.02f);
                    col.size = new Vector3(0.35f, 0.35f, 0.12f);

                    var anomaly = clockGo.GetComponent<P13Anomaly>();
                    if (anomaly == null) anomaly = clockGo.AddComponent<P13Anomaly>();
                    anomaly.AnomalyId = "Reloj Pentagrama";
                    anomaly.Description = "Reloj con un pentagrama en la pared derecha de la oficina";
                    anomaly.DisappearOnReport = true;
                    anomaly.MaxReportDistance = 2.2f;
                    anomaly.EnemySpeedMultiplier = 1.0f;
                    anomaly.AlertDuration = 10f;
                    anomaly.CustomPrompt = "Reloj Pentagrama: ¿Deseas reportar que encontraste una anomalía? [R]";

                    var rotator = clockGo.GetComponent<P13ClockHandsRotator>();
                    if (rotator == null) rotator = clockGo.AddComponent<P13ClockHandsRotator>();
                    rotator.FindHands();

                    Debug.Log("[P13RealidadGame] Reloj Pentagrama spawneado tras terminar la llamada.");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("Error al spawnear Reloj Pentagrama: " + ex.Message);
            }
        }

        public void TriggerCapture()
        {
            if (Phase != GamePhase.Playing || (EndingSequenceTriggered && IsPhoneCallActive)) return;

            // Si el jugador está escondido en un casillero, forzar la ruptura y extracción antes de capturar
            if (IsInLocker)
            {
                var locker = P13LockerHidingSpot.CurrentOccupiedLocker ?? FindAnyObjectByType<P13LockerHidingSpot>();
                if (locker != null && !locker.IsBreaching)
                {
                    locker.ForceBreach(this, Enemy);
                    return;
                }
            }

            Phase = GamePhase.Capture;
            HasLostOnce = true;
            CCTV = false;
            captureTime = 0f;
            IsPlayerMovementFrozen = true;

            // Preparar y posicionar al enemigo a 0.85m exactos frente al jugador
            if (Enemy != null)
            {
                Enemy.PrepareForCapture(PlayerPosition, EyeHeight);
            }

            if (Audio != null) Audio.Player(0.016f, 0f, false, false, false);
            CursorLock(false);
        }

        public void RestartSession()
        {
            // Optimización de tasa de refresco y VSync para eliminar tirones (Frame Pacing consistente)
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = 60;

            if (_sceneBindings != null)
            {
                if (Menus != null) Menus.SetPaused(false);
                enabled = true;
                StartGameSession();
                return;
            }
            CursorLock(false);
            if (Audio != null)
            {
                Audio.SetGameplay(false);
            }
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void LoadMainMenu()
        {
            if (Menus != null && Phase == GamePhase.Playing) { Menus.ShowTitle(); return; }
            HasLostOnce = false;
            Time.timeScale = 1; AudioListener.pause = false;
            CursorLock(false);
            if (Audio != null)
            {
                Audio.SetGameplay(false);
            }
            SceneManager.LoadScene(Turno0313.MenuKit.TitleScene);
        }

        public void CursorLock(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            // Optimización de tasa de refresco y VSync para eliminar tirones (Frame Pacing consistente)
            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = 60;

            if (_sceneBindings != null) return;
            if (VintagePhone != null)
            {
                VintagePhone.transform.position = PhonePosition;
                VintagePhone.transform.rotation = Quaternion.Euler(PhoneRotation);
                VintagePhone.transform.localScale = PhoneScale;
                VintagePhone.ProximityDistance = PhoneTriggerDistance;
                VintagePhone.ExitDistance = PhoneExitDistance;
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.9f, 0.2f, 0.2f, 0.75f);
            Gizmos.DrawWireCube(PhonePosition, PhoneScale);
            Gizmos.DrawSphere(PhonePosition, 0.05f);

            // Radio de activación del timbre
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.35f);
            Gizmos.DrawWireSphere(PhonePosition, PhoneTriggerDistance);
        }
#endif
    }
}
