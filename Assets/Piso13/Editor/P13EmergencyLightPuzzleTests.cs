using System;
using System.Linq;
using Piso13.Realidad;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace Piso13.Editor
{
    public static class P13EmergencyLightPuzzleTests
    {
        private static int _checks, _stage, _frame;
        private static P13RealidadGame _game;
        private static P13EmergencyLightPuzzle _puzzle;
        private static Quaternion _closed;
        private static float _openedAt = -1f;
        private static Keyboard _keyboard;
        private static bool _addedKeyboard;
        private static void Assert(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            _checks++;
        }
        [MenuItem("Piso 13/Pruebas/Validar puzzle de luces (Editor)")]
        public static void ValidateEditor()
        {
            _checks = 0;
            for (int a = 1; a <= 4; a++) for (int b = 1; b <= 4; b++) for (int c = 1; c <= 4; c++) for (int d = 1; d <= 4; d++)
            {
                var ns = new[] { a, b, c, d };
                bool valid = ns.Distinct().Count() == 4;
                Assert(P13PuzzleSequence.IsPermutation(ns) == valid, "Validación de permutación incorrecta");
                if (!valid) continue;
                var state = new P13PuzzleSequence();
                for (int number = 1; number <= 4; number++)
                {
                    var r = state.Press(ns.Single(n => n == number));
                    Assert(r == (number == 4 ? P13PuzzlePressResult.Complete : P13PuzzlePressResult.Accepted), "Paso numérico incorrecto");
                }
                Assert(state.IsComplete && state.Press(1) == P13PuzzlePressResult.Ignored, "Completado no persistente");
            }
            for (int next = 1; next <= 4; next++) for (int wrong = 1; wrong <= 4; wrong++)
            {
                if (next == wrong) continue;
                var state = new P13PuzzleSequence();
                for (int i = 1; i < next; i++) state.Press(i);
                Assert(state.Press(wrong) == P13PuzzlePressResult.Reset && state.NextRequiredNumber == 1, "Error no reinicia secuencia");
            }
            Assert(!P13PuzzleSequence.IsPermutation(new[] { 0, 2, 3, 4 }) && !P13PuzzleSequence.IsPermutation(new[] { 1, 2, 3, 5 }), "Número fuera de rango aceptado");
            var puzzle = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<P13EmergencyLightPuzzle>(true)).Single();
            Assert(puzzle.ValidateConfiguration().Count == 0, string.Join(";", puzzle.ValidateConfiguration()));
            var bindings = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<P13RealidadSceneBindings>(true)).Single();
            Assert(bindings.EmergencyPuzzle == puzzle, "SceneBindings sin puzzle");
            Assert(!bindings.Lights.Intersect(puzzle.Colors.SelectMany(b => b.EmergencyLight.Lights.Concat(b.ButtonLight.Lights))).Any(), "Luces incluidas en presupuesto del mundo");
            Assert(bindings.ValidateScene().Count == 0, "SceneBindings inválido: " + string.Join("; ", bindings.ValidateScene()));
            Assert(bindings.Enemy != null && Mathf.Approximately(bindings.Enemy.hearingRadiusMultiplier, 0.70f), "Multiplicador auditivo por defecto debe ser 0.70");
            Assert(Mathf.Approximately(bindings.Enemy.PuzzleErrorBoostMultiplier, 1.10f), "Multiplicador de boost por error de luces debe ser 1.10");
            Assert(Mathf.Approximately(bindings.Enemy.MaxHearingDistance, 16f), "MaxHearingDistance de audio del enemigo no debe alterarse");
            Assert(bindings.Clock != null && bindings.Clock.transform.Find("Clock_Pentagram_v2_Visual") != null, "Falta Clock_Pentagram_v2_Visual en Clock_Pentagram");
            Assert(bindings.Clock.GetComponent<P13ClockHandsRotator>() != null, "Falta P13ClockHandsRotator en Clock_Pentagram");
            Assert(bindings.Hand != null && bindings.Hand.name == "ManoLinterna_Root", "SceneBindings.Hand debe apuntar a ManoLinterna_Root");
            var mp = bindings.MannequinPuzzle;
            Assert(mp != null && mp.Items.Count == 6 && mp.Sockets.Count == 9 && mp.Mannequins.Count == 3, "PuzzleManiquies incompleto en escena");
            Assert(mp.FlashlightMesh != null && mp.ItemHoldAnchor != null, "Falta FlashlightMesh o ItemHoldAnchor en PuzzleManiquies");
            Assert(Mathf.Abs(mp.InteractionDistance - 1.35f) < 0.01f, "InteractionDistance debe ser 1.35");
            var lataItem = mp.Items.Single(it => it.ItemId == P13MannequinItemId.LataCoka);
            Assert(Mathf.Abs(lataItem.HoldLocalEuler.x - 74.959f) < 0.01f && lataItem.OverrideHoldScale && Mathf.Abs(lataItem.HoldLocalScale.x - 1.8f) < 0.01f, "Pose/escala de LataCOKA incorrecta");
            Assert(Mathf.Abs(mp.Items.Single(it => it.ItemId == P13MannequinItemId.RadioPoli).HoldLocalEuler.x - 328.409f) < 0.01f, "Pose de mano de RadioPoli incorrecta");
            Assert(Mathf.Abs(mp.Items.Single(it => it.ItemId == P13MannequinItemId.Pinza).HoldLocalEuler.x - 338.577f) < 0.01f, "Pose de mano de Pinza incorrecta");
            Assert(Mathf.Abs(mp.Items.Single(it => it.ItemId == P13MannequinItemId.MascaraGas).HoldLocalEuler.x - 307.599f) < 0.01f, "Pose de mano de MascaraGas incorrecta");
            Assert(mp.Mannequins.Single(m => m.Role == P13MannequinRole.Quimico).IsAnomaly, "Quimico debe ser la anomalía");
            Assert(!mp.Mannequins.Single(m => m.Role == P13MannequinRole.Policia).IsAnomaly && !mp.Mannequins.Single(m => m.Role == P13MannequinRole.Electrico).IsAnomaly, "Policia y Electrico no deben ser anomalías");
            Assert(mp.Mannequins.All(m => m.SmokeEffect != null && m.SmokeEffect.main.loop && m.SmokeEffect.emission.rateOverTime.constant > 0f), "Humo_Maniqui debe estar en bucle continuo");
            Debug.Log("[Test] Editor: " + _checks + " comprobaciones correctas.");
        }

        [MenuItem("Piso 13/Pruebas/Validar IA guardia y puzzle (Play Mode)")]
        public static void ValidateGuardAndPuzzleAIRuntime()
        {
            if (!EditorApplication.isPlaying)
                throw new InvalidOperationException("Ejecuta esta validación dentro de Play Mode.");

            var game = P13RealidadGame.Instance;
            Assert(game != null && game.SceneBindings != null && game.Enemy != null, "Game/Enemy no inicializados en Play Mode");
            _game = game;
            var enemy = game.Enemy;
            var puzzle = game.SceneBindings.EmergencyPuzzle;

            // Reinicio limpio de base
            game.StartGameSession();
            game.ShowModal = false;
            game.ModalDismissed = true;
            game.IsPlayerMovementFrozen = false;
            game.IsRealityFrozen = false;
            game.CCTV = false;
            game.Sleep = 85f;
            P13HidingSpot.SetPlayerHidden(false, Vector3.zero);

            // 1. Espera inicial real de 1.5s al aparecer y patrulla hacia waypoints
            enemy.gameObject.SetActive(true);
            enemy.ApplySpawnPosition();
            enemy.StartHunting(1.5f);
            Assert(enemy.StartupDelayRemaining > 1.49f, "StartupDelay no inicializado a 1.5s");

            // Colocar jugador a 1.0m justo frente al guardia durante la espera inicial: no debe moverse, ver ni capturar
            Vector3 spawnPos = enemy.Position;
            Vector3 spawnFwd = enemy.Root != null ? new Vector3(enemy.Root.forward.x, 0f, enemy.Root.forward.z).normalized : (Quaternion.Euler(0f, enemy.Yaw, 0f) * Vector3.forward);
            game.PlayerPosition = new Vector3(spawnPos.x + spawnFwd.x * 1.0f, 0.8f, spawnPos.z + spawnFwd.z * 1.0f);
            enemy.Tick(0.8f);
            Assert(enemy.StartupDelayRemaining > 0.6f, "StartupDelay no descontó correctamente");
            Assert(enemy.Speed == 0f && !enemy.SeesPlayer && game.Phase == P13RealidadGame.GamePhase.Playing, "Guardia actuó o capturó durante la espera inicial de 1.5s");
            Assert(enemy.Agent != null && enemy.Agent.isOnNavMesh && enemy.Agent.isStopped, "NavMeshAgent no estuvo detenido en espera de 1.5s");

            // Alejar al jugador fuera de vista antes de terminar el 1.5s para validar inicio de patrulla
            game.PlayerPosition = new Vector3(0f, 0.8f, 0.5f);
            enemy.Tick(0.8f);
            Assert(enemy.StartupDelayRemaining == 0f && enemy.State == RealidadEnemyState.Patrolling, "No inició patrulla tras 1.5s");
            Assert(!enemy.Agent.isStopped, "NavMeshAgent siguió detenido tras vencer los 1.5s");

            // 2. Cono frontal estricto: a 1.0m detrás (< 1.8m) NO ve ni captura; delante en línea despejada SÍ detecta
            PlaceEnemy(enemy, new Vector3(6.2f, 0.06f, 5.8f), 180f); // Mirando hacia -Z (0, 0, -1)
            enemy.StartHunting(0f);
            game.Flashlight = false;
            game.Crouched = false;
            game.PlayerPosition = new Vector3(6.2f, 0.8f, 6.8f); // 1.0m detrás (+Z)
            Physics.SyncTransforms();
            enemy.Tick(0.1f);
            Assert(!enemy.SeesPlayer && enemy.State == RealidadEnemyState.Patrolling && game.Phase == P13RealidadGame.GamePhase.Playing,
                "Falso positivo trasero a <1.8m: el guardia detectó o capturó de espaldas");

            game.PlayerPosition = new Vector3(6.2f, 0.8f, 3.8f); // 2.0m delante (-Z) sin pared intermedia
            Physics.SyncTransforms();
            enemy.Tick(0.12f);
            Assert(enemy.SeesPlayer && enemy.State == RealidadEnemyState.Hunting, "No detectó al jugador dentro del cono frontal despejado");

            // Regresión Cafetera (Recepción) y (-1.12, -4.68) desde Técnica (Punto3): NO debe detectar a través de paredes ni cruzar 3 salas
            PlaceEnemy(enemy, new Vector3(5.22f, 0.06f, -1.53f), 240f); // En Punto3 (Técnica)
            enemy.StartHunting(0f);
            game.Flashlight = true;
            game.Crouched = false;
            game.PlayerPosition = new Vector3(-6.45f, 0.80f, 1.25f); // Quieto junto a la Cafetera en Recepción
            game.Yaw = 90f;
            Physics.SyncTransforms();
            enemy.Tick(0.25f);
            Assert(!enemy.SeesPlayer && enemy.State == RealidadEnemyState.Patrolling && !enemy.CurrentTargetPosition.HasValue,
                "Detectó injustamente al jugador parado en la cafetera desde Punto3");

            game.PlayerPosition = new Vector3(-1.120394f, 0.80f, -4.677587f); // Detrás de paredes en Pasillo Sur
            Physics.SyncTransforms();
            enemy.Tick(0.25f);
            Assert(!enemy.SeesPlayer && enemy.State == RealidadEnemyState.Patrolling && !enemy.CurrentTargetPosition.HasValue,
                "Detectó injustamente al jugador detrás de paredes en (-1.12, -4.68) desde Punto3");

            // Ruido detrás de paredes sólidas (Cafetera -> Punto1 a ~7.83m) debe atenuarse y no alertar
            PlaceEnemy(enemy, new Vector3(-0.37f, 0.06f, 6.19f), 180f);
            enemy.StartHunting(0f);
            enemy.AlertNoise(new Vector3(-6.45f, 0.80f, 1.25f), 0.75f);
            Assert(enemy.State == RealidadEnemyState.Patrolling, "Oyó carrera a través de paredes sólidas entre Recepción y Pasillo Norte");

            // 3. Oclusión física 3D multi-impacto (incluso con collider propio en Root) y PuertaFalsa cerrada vs abierta
            puzzle.ResetSession();
            var tempSelfCol = enemy.Root.gameObject.AddComponent<BoxCollider>();
            tempSelfCol.center = new Vector3(0f, 1.5f, 0.15f);
            tempSelfCol.size = new Vector3(0.3f, 0.4f, 0.2f);
            try
            {
                PlaceEnemy(enemy, new Vector3(-5.24f, 0.06f, 1.80f), 0f); // Mirando +Z hacia PuertaFalsa cerrada (z ~ 2.75)
                enemy.StartHunting(0f);
                game.PlayerPosition = new Vector3(-5.24f, 0.8f, 3.70f);
                Physics.SyncTransforms();
                Assert(!enemy.HasLineOfSightToPlayer(true), "Collider propio o raycast simple permitió ver a través de PuertaFalsa cerrada");
                enemy.Tick(0.1f);
                Assert(!enemy.SeesPlayer && enemy.State == RealidadEnemyState.Patrolling, "Detectó al jugador a través de PuertaFalsa cerrada");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempSelfCol);
            }

            // 4. Radio auditivo reducido un 30% (x0.70): caminar 4.41m, correr 9.45m, puerta 7.56m
            PlaceEnemy(enemy, new Vector3(6.2f, 0.06f, 5.8f), 180f);
            enemy.StartHunting(0f);
            game.PlayerPosition = new Vector3(0f, 0.8f, 0f); // Fuera de vista
            enemy.AlertNoise(new Vector3(6.2f - 4.42f, 0.8f, 5.8f), 0.35f);
            Assert(enemy.State == RealidadEnemyState.Patrolling, "Oyó pasos caminando a 4.42m (> 4.41m)");
            enemy.AlertNoise(new Vector3(6.2f - 4.40f, 0.8f, 5.8f), 0.35f);
            Assert(enemy.State == RealidadEnemyState.Investigating && enemy.LastTransitionReason == "Noise" && !enemy.SeesPlayer, "No investigó pasos caminando a 4.40m (< 4.41m)");

            PlaceEnemy(enemy, new Vector3(6.2f, 0.06f, 5.8f), 180f);
            enemy.StartHunting(0f);
            enemy.AlertNoise(new Vector3(6.2f - 9.46f, 0.8f, 5.8f), 0.75f);
            Assert(enemy.State == RealidadEnemyState.Patrolling, "Oyó carrera a 9.46m (> 9.45m)");
            enemy.AlertNoise(new Vector3(6.2f - 9.44f, 0.8f, 5.8f), 0.75f);
            Assert(enemy.State == RealidadEnemyState.Investigating, "No investigó carrera a 9.44m (< 9.45m)");

            PlaceEnemy(enemy, new Vector3(6.2f, 0.06f, 5.8f), 180f);
            enemy.StartHunting(0f);
            enemy.AlertNoise(new Vector3(6.2f - 7.57f, 0.8f, 5.8f), 0.60f);
            Assert(enemy.State == RealidadEnemyState.Patrolling, "Oyó puerta a 7.57m (> 7.56m)");
            enemy.AlertNoise(new Vector3(6.2f - 7.55f, 0.8f, 5.8f), 0.60f);
            Assert(enemy.State == RealidadEnemyState.Investigating, "No investigó puerta a 7.55m (< 7.56m)");

            // 5. Reacción por error en puzzle de luces: solo en TryInteract -> Reset, snapshot fijo, +10% 5s sin apilar y sin borrar SlowTimer
            puzzle.ResetSession();
            PlaceEnemy(enemy, new Vector3(6.2f, 0.06f, 5.8f), 90f); // De espaldas/lejos en Almacén
            enemy.StartHunting(0f);
            enemy.ApplySlow(12f, 0.9f);

            // Acierto (Azul = 1) y botón final prematuro NO deben disparar cacería por error de luces
            Aim(puzzle.Colors.Single(c => c.ColorId == P13PuzzleColor.Azul).Button.InteractionCollider.bounds.center);
            Physics.SyncTransforms();
            Assert(puzzle.TryInteract(game), "TryInteract en botón azul falló");
            Assert(enemy.State == RealidadEnemyState.Patrolling && enemy.PuzzleErrorBoostTimer == 0f, "Acierto en puzzle disparó alerta de error");

            Aim(puzzle.FinalButton.InteractionCollider.bounds.center);
            Physics.SyncTransforms();
            Assert(puzzle.GetPrompt(game) == "Debes resolver el puzzle para entrar", "Prompt del botón final sin resolver incorrecto");
            Assert(puzzle.TryInteract(game), "TryInteract en botón final prematuro falló");
            Assert(game.NotificationMessage == "Debes resolver el puzzle para entrar", "Notificación al pulsar PanelLucesPasillo sin resolver incorrecta");
            Assert(enemy.State == RealidadEnemyState.Patrolling && enemy.PuzzleErrorBoostTimer == 0f, "Botón final prematuro disparó alerta de error");

            // Error real de secuencia (Amarillo cuando tocaba Rojo=2) mediante TryInteract
            Aim(puzzle.Colors.Single(c => c.ColorId == P13PuzzleColor.Amarillo).Button.InteractionCollider.bounds.center);
            Vector3 errorSnapshot = game.PlayerPosition;
            Physics.SyncTransforms();
            Assert(puzzle.TryInteract(game), "TryInteract en botón amarillo erróneo falló");
            Assert(puzzle.NextRequiredNumber == 1, "Error de secuencia no reinició el puzzle");
            Assert(enemy.State == RealidadEnemyState.Hunting && enemy.LastTransitionReason == "ErrorLuces", "Error de luces no activó Hunting (ErrorLuces)");
            Assert(Mathf.Approximately(enemy.PuzzleErrorBoostTimer, 5.0f), "Error de luces no activó boost de 5.0s");
            Assert(enemy.SlowTimer > 11.5f, "Error de luces canceló indebidamente SlowTimer");
            Assert(enemy.CurrentTargetPosition.HasValue && Vector3.Distance(enemy.CurrentTargetPosition.Value, errorSnapshot) < 0.01f, "Snapshot de error de luces incorrecto");

            // Mover al jugador oculto a otro extremo y esconderlo: NO debe actualizarse al movimiento posterior ni a P13HidingSpot.LastKnownPosition
            game.PlayerPosition = new Vector3(-6.5f, 0.8f, -6.0f);
            P13HidingSpot.SetPlayerHidden(true, new Vector3(-6.5f, 0.8f, -6.0f));
            enemy.Tick(0.5f);
            float boostedSpeedOnce = enemy.LastCalculatedDesiredSpeed;
            Assert(enemy.CurrentTargetPosition.HasValue && Vector3.Distance(enemy.CurrentTargetPosition.Value, errorSnapshot) < 0.05f,
                "Fuga de posición o de P13HidingSpot.LastKnownPosition hacia memoria del enemigo");

            // Segundo fallo consecutivo: refresca a 5.0s sin apilar 1.10 x 1.10
            P13HidingSpot.SetPlayerHidden(false, Vector3.zero);
            enemy.OnPuzzleLightError(errorSnapshot);
            Assert(Mathf.Approximately(enemy.PuzzleErrorBoostTimer, 5.0f), "Segundo fallo no refrescó timer a 5.0s");
            enemy.Tick(0.1f);
            Assert(Mathf.Abs(enemy.LastCalculatedDesiredSpeed - boostedSpeedOnce) < 0.02f, "Multiplicador +10% se apiló exponencialmente");

            // Pausa congela timer y detiene agente
            float timerBeforePause = enemy.PuzzleErrorBoostTimer;
            enemy.Pause(true);
            enemy.Tick(1.0f);
            Assert(Mathf.Approximately(enemy.PuzzleErrorBoostTimer, timerBeforePause) && enemy.Agent.isStopped, "Pausa no congeló boost o agente");
            enemy.Pause(false);

            // Expiración exacta tras superar 5.0s
            for (int i = 0; i < 55; i++) enemy.Tick(0.1f);
            Assert(enemy.PuzzleErrorBoostTimer == 0f, "Boost de 5s no expiró");
            Assert(enemy.LastCalculatedDesiredSpeed < boostedSpeedOnce - 0.05f, "Velocidad no volvió a la normalidad tras expirar boost de 5s");

            // Prioridad visual: si ya ve al jugador, un error de luces aplica boost pero NO desvía a snapshot viejo
            PlaceEnemy(enemy, new Vector3(6.2f, 0.06f, 5.8f), 180f);
            enemy.StartHunting(0f);
            Vector3 liveSeenPos = new Vector3(6.2f, 0.8f, 3.6f);
            game.PlayerPosition = liveSeenPos;
            Physics.SyncTransforms();
            enemy.Tick(0.1f);
            Assert(enemy.SeesPlayer, "Precondición de visión directa no cumplida");
            enemy.OnPuzzleLightError(new Vector3(-4.5f, 0.8f, 4.5f));
            Assert(enemy.LastTransitionReason == "Vision+ErrorLucesBoost" && enemy.PuzzleErrorBoostTimer > 4.9f, "No priorizó visión con boost");
            Assert(enemy.CurrentTargetPosition.HasValue && Vector3.Distance(enemy.CurrentTargetPosition.Value, liveSeenPos) < 0.05f, "Desvió objetivo visual hacia snapshot antiguo");

            // 6. Realidad == 0: persecución jugable continua (x1.50), sin derrota automática y sin aplicar boost del puzzle
            game.PlayerPosition = new Vector3(-6.2f, 0.8f, -5.8f); // Lejos del enemigo para que no haya captura física inmediata
            game.IsRealityFrozen = false;
            game.Sleep = 0f;
            enemy.Tick(0.1f);
            Assert(game.Phase == P13RealidadGame.GamePhase.Playing, "Realidad == 0 causó derrota automática sin contacto físico");
            Assert(enemy.State == RealidadEnemyState.Hunting, "Realidad == 0 no activó Hunting permanente");
            float exactSpeed = enemy.LastCalculatedDesiredSpeed;
            float timerBeforeZeroError = enemy.PuzzleErrorBoostTimer;
            enemy.PuzzleErrorBoostTimer = 0f;
            enemy.OnPuzzleLightError(new Vector3(0f, 0.8f, 0f));
            Assert(enemy.PuzzleErrorBoostTimer == 0f, "Realidad == 0 aceptó boost de error de luces");
            enemy.Tick(0.1f);
            Assert(Mathf.Abs(enemy.LastCalculatedDesiredSpeed - exactSpeed) < 0.01f, "Velocidad en Realidad == 0 fue alterada por boost residual");

            // 7. Patrullaje condicional: Zona_Almacen -> Realidad <50% (Patrulla_0..8) -> 4 anomalías (Patrulla_1..9) -> PuertaFalsa (Patrulla_7) -> Anomalía 5 (llamada final)
            game.StartGameSession();
            game.ShowModal = false;
            game.ModalDismissed = true;
            game.IsRealityFrozen = false;
            game.Sleep = 80f;
            enemy.gameObject.SetActive(true);
            enemy.ApplySpawnPosition();
            enemy.InitNavigation(game.World);
            enemy.StartHunting(0f);
            Assert(enemy.ActivePatrolMode == EnemyPatrolMode.AlmacenZone, "Patrulla inicial debe ser AlmacenZone");

            // Realidad < 50% (antes de las 4 anomalías): cambia a Patrulla_0..8 sin Patrulla_7 (puerta cerrada)
            game.Sleep = 45f;
            enemy.Tick(0.1f);
            Assert(enemy.ActivePatrolMode == EnemyPatrolMode.RealityBelow50Graph, "Con Realidad < 50% debe activar RealityBelow50Graph");
            Assert(enemy.CurrentPatrolNodeIndex >= 0 && enemy.CurrentPatrolNodeIndex <= 8 && enemy.CurrentPatrolNodeIndex != 7,
                "RealityBelow50Graph eligió nodo fuera de 0..8 o usó Patrulla_7 cerrada: " + enemy.CurrentPatrolNodeIndex);

            // Al completar las 4 anomalías: notificación + Patrulla_1..9 sin disparar todavía la llamada final
            game.Sleep = 80f;
            game.OnFourAnomaliesCompleted();
            Assert(game.FourAnomaliesCompleted && !game.EndingSequenceTriggered, "4 anomalías no deben disparar todavía la llamada final");
            Assert(game.NotificationMessage.Contains("desbloqueado un nuevo lugar"), "Falta mensaje de nuevo lugar desbloqueado");
            Assert(enemy.ActivePatrolMode == EnemyPatrolMode.AllAnomaliesPatrol1To9, "Tras 4 anomalías debe activar AllAnomaliesPatrol1To9");
            Assert(enemy.CurrentPatrolNodeIndex >= 1 && enemy.CurrentPatrolNodeIndex <= 9 && enemy.CurrentPatrolNodeIndex != 7,
                "AllAnomaliesPatrol1To9 eligió nodo fuera de 1..9 o usó Patrulla_7 cerrada: " + enemy.CurrentPatrolNodeIndex);

            // Resolver puzzle y abrir PuertaFalsa mediante TryInteract: el guardia se redirige a Patrulla_7
            puzzle.ResetSession();
            foreach (var c in new[] { P13PuzzleColor.Azul, P13PuzzleColor.Rojo, P13PuzzleColor.Amarillo, P13PuzzleColor.Verde })
                puzzle.PressColor(c);
            Aim(puzzle.FinalButton.InteractionCollider.bounds.center);
            Physics.SyncTransforms();
            Assert(puzzle.TryInteract(game), "TryInteract para abrir PuertaFalsa falló");
            Assert(enemy.FalseDoorOpened && enemy.CurrentPatrolNodeIndex == 7 && enemy.LastTransitionReason == "FalseDoorPatrol7",
                "Al abrir PuertaFalsa el guardia debe redirigirse a Patrulla_7");

            // La quinta anomalía inicia el apagón antes de la búsqueda de recuerdos.
            game.ReportFifthAnomaly();
            Assert(game.FifthAnomalyReported && game.Gdd.Blackout && !game.EndingSequenceTriggered, "La quinta anomalía debe cortar la luz antes de la llamada");

            // 8. Puzzle de Maniquíes + ManoLinterna + Humo verde + Reporte 5.ª anomalía
            game.StartGameSession();
            game.ShowModal = false;
            game.ModalDismissed = true;
            game.IsRealityFrozen = false;
            game.Sleep = 90f;
            game.OnFourAnomaliesCompleted();
            var mp = game.SceneBindings.MannequinPuzzle;
            Assert(mp != null && !mp.IsHoldingItem && !mp.SmokeActivated && !mp.AreMannequinsReportable, "Estado inicial de PuzzleManiquies incorrecto");
            Assert(mp.FlashlightMesh.activeSelf && game.Flashlight, "Linterna_low debe iniciar activa");

            System.Action<Vector3> aimNear = pt =>
            {
                var dir = Vector3.forward;
                game.PlayerPosition = new Vector3(pt.x, 0.8f, pt.z - 0.9f);
                game.EyeHeight = 1.65f;
                var eye = new Vector3(game.PlayerPosition.x, game.EyeHeight, game.PlayerPosition.z);
                dir = (pt - eye).normalized;
                game.Yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                game.Pitch = -Mathf.Asin(dir.y) * Mathf.Rad2Deg;
                game.View.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(dir));
                Physics.SyncTransforms();
            };

            // Recoger LataCOKA: distancia > 1.35m debe rechazarse; a 0.9m debe recogerse y bloquear [F]
            Assert(Mathf.Abs(mp.InteractionDistance - 1.35f) < 0.01f, "InteractionDistance debe ser 1.35m");
            var lata = mp.Items.Single(i => i.ItemId == P13MannequinItemId.LataCoka);
            var radio = mp.Items.Single(i => i.ItemId == P13MannequinItemId.RadioPoli);
            var lataPos = lata.InteractionCollider.bounds.center;
            game.PlayerPosition = new Vector3(lataPos.x, 0.8f, lataPos.z - 1.85f);
            game.EyeHeight = 1.65f;
            var farEye = new Vector3(game.PlayerPosition.x, game.EyeHeight, game.PlayerPosition.z);
            game.View.transform.SetPositionAndRotation(farEye, Quaternion.LookRotation((lataPos - farEye).normalized));
            Physics.SyncTransforms();
            Assert(!mp.TryInteract(game) && mp.HeldItem == null, "No debe recoger ítems desde más de 1.35m");

            aimNear(lataPos);
            Assert(mp.TryInteract(game) && mp.HeldItem == lata, "No recogió LataCOKA");
            Assert(!mp.FlashlightMesh.activeSelf && !game.Flashlight, "Al sostener ítem debe desactivar Linterna_low y luz Linterna");
            Assert(!game.TryToggleFlashlight() && !game.Flashlight && !mp.FlashlightMesh.activeSelf, "La tecla [F] debe permanecer desactivada mientras se sostiene un ítem");
            Assert(Mathf.Abs(lata.transform.localEulerAngles.x - 74.959f) < 0.2f, "Rotación X al sostener debe ser 74.959");
            Assert(lata.ReturnCollider != null && lata.ReturnCollider.enabled, "ReturnCollider de LataCOKA debe activarse al sostenerla");

            // Intentar tomar otro ítem con mano ocupada -> NO intercambia y muestra mensaje obligatorio
            aimNear(radio.InteractionCollider.bounds.center);
            Assert(mp.TryInteract(game) && mp.HeldItem == lata, "Con mano ocupada no debe intercambiar directamente por otro ítem");
            Assert(game.NotificationMessage == "Tienes que dejar el objeto donde estaba para tomar otro", "Falta mensaje al intentar tomar otro objeto con mano ocupada");

            // Dejar LataCOKA en su lugar original -> libera mano y restaura linterna + [F]
            aimNear(lata.ReturnCollider.bounds.center);
            Assert(mp.GetPrompt(game) == "[E] Dejar " + lata.DisplayName, "Prompt de retorno incorrecto: " + mp.GetPrompt(game));
            Assert(mp.TryInteract(game) && mp.HeldItem == null && !lata.IsHeld && !lata.ReturnCollider.enabled, "No devolvió LataCOKA a su lugar original");
            Assert(mp.FlashlightMesh.activeSelf && game.Flashlight, "Al devolver ítem debe restaurar Linterna_low y luz Linterna");

            // Volver a tomar LataCOKA para probar reglas de sockets
            aimNear(lata.InteractionCollider.bounds.center);
            Assert(mp.TryInteract(game) && mp.HeldItem == lata, "No volvió a recoger LataCOKA");

            // LataCOKA NO puede ir en cara
            var quimCara = mp.Sockets.Single(s => s.MannequinRole == P13MannequinRole.Quimico && s.Slot == P13MannequinSocketSlot.Cara);
            aimNear(quimCara.transform.position);
            Assert(mp.TryInteract(game) && mp.HeldItem == lata && quimCara.PlacedItem == null, "Ítem de mano no debe colocarse en cara");

            // Colocar LataCOKA en mano_derecha de Policia -> incorrecto -> mensaje "El técnico no necesita ese objeto"
            var poliDer = mp.Sockets.Single(s => s.MannequinRole == P13MannequinRole.Policia && s.Slot == P13MannequinSocketSlot.ManoDerecha);
            aimNear(poliDer.transform.position);
            Assert(mp.TryInteract(game) && mp.HeldItem == null && poliDer.PlacedItem == lata, "No colocó LataCOKA en mano_derecha de Policía");
            Assert(game.NotificationMessage == "El técnico no necesita ese objeto", "Falta mensaje 'El técnico no necesita ese objeto'");
            Assert(mp.FlashlightMesh.activeSelf && game.Flashlight, "Al soltar ítem debe restaurar Linterna_low y luz Linterna");

            // Con mano ocupada (RadioPoli), intentar colocar en socket ya ocupado (poliDer) -> NO intercambia
            aimNear(radio.InteractionCollider.bounds.center);
            Assert(mp.TryInteract(game) && mp.HeldItem == radio, "No recogió RadioPoli");
            game.ShowNotification("", 0f);
            aimNear(poliDer.transform.position);
            Assert(mp.TryInteract(game) && mp.HeldItem == radio && poliDer.PlacedItem == lata, "No debe intercambiar en socket ocupado con mano llena");
            Assert(game.NotificationMessage == "Tienes que dejar el objeto donde estaba para tomar otro", "Falta mensaje al intentar ocupar socket ya ocupado");

            // Devolver RadioPoli a su origen, quitar LataCOKA de poliDer y devolver LataCOKA a su origen
            aimNear(radio.ReturnCollider.bounds.center);
            Assert(mp.TryInteract(game) && mp.HeldItem == null, "No devolvió RadioPoli a su lugar original");
            aimNear(poliDer.transform.position);
            Assert(mp.TryInteract(game) && mp.HeldItem == lata && poliDer.PlacedItem == null, "No retiró LataCOKA de poliDer");
            aimNear(lata.ReturnCollider.bounds.center);
            Assert(mp.TryInteract(game) && mp.HeldItem == null, "No devolvió LataCOKA tras retirarla de poliDer");

            // Colocar los 5 objetos correctos (en cualquier orden, dejando mano libre tras cada colocación)
            var pairs = new[]
            {
                new { Item = P13MannequinItemId.RadioPoli, Role = P13MannequinRole.Policia, Slot = P13MannequinSocketSlot.ManoDerecha },
                new { Item = P13MannequinItemId.BotellaV220, Role = P13MannequinRole.Policia, Slot = P13MannequinSocketSlot.ManoIzquierda },
                new { Item = P13MannequinItemId.MascaraGas, Role = P13MannequinRole.Quimico, Slot = P13MannequinSocketSlot.Cara },
                new { Item = P13MannequinItemId.Pinza, Role = P13MannequinRole.Electrico, Slot = P13MannequinSocketSlot.ManoDerecha },
                new { Item = P13MannequinItemId.Papeles, Role = P13MannequinRole.Electrico, Slot = P13MannequinSocketSlot.ManoIzquierda },
            };
            foreach (var p in pairs)
            {
                var desired = mp.Items.Single(i => i.ItemId == p.Item);
                aimNear(desired.InteractionCollider.bounds.center);
                Assert(mp.TryInteract(game) && mp.HeldItem == desired, "No recogió " + p.Item);
                game.ShowNotification("", 0f);
                var sock = mp.Sockets.Single(s => s.MannequinRole == p.Role && s.Slot == p.Slot);
                aimNear(sock.transform.position);
                Assert(mp.TryInteract(game) && mp.HeldItem == null && sock.PlacedItem != null && sock.PlacedItem.ItemId == p.Item, "No colocó " + p.Item + " en " + p.Role + "/" + p.Slot);
                Assert(game.NotificationMessage != "El técnico no necesita ese objeto", "Colocación correcta mostró mensaje de error: " + p.Item);
            }

            // Los 3 humos deben activarse (Quimico verde) y los 3 maniquíes ser reportables
            Assert(mp.SmokeActivated && mp.AreMannequinsReportable, "No se activaron los humos ni el reporte tras colocar los 5 ítems correctos");
            var quimEntry = mp.Mannequins.Single(m => m.Role == P13MannequinRole.Quimico);
            var poliEntry = mp.Mannequins.Single(m => m.Role == P13MannequinRole.Policia);
            Assert(quimEntry.SmokeEffect.gameObject.activeSelf && quimEntry.SmokeEffect.main.startColor.color.g > 0.8f, "Humo verde de Químico no activo");
            Assert(poliEntry.SmokeEffect.gameObject.activeSelf, "Humo normal de Policía no activo");

            // Reportar Policía -> falsa alarma (-10% Realidad, no dispara final)
            float sleepBeforeFalse = game.Sleep;
            aimNear(poliEntry.ReportCollider.bounds.center);
            Assert(mp.TryReport(game) && game.Sleep < sleepBeforeFalse && !game.EndingSequenceTriggered, "Reportar Policía debió ser falsa alarma");

            // Reportar Químico -> 5.ª anomalía correcta -> dispara el apagón
            aimNear(quimEntry.ReportCollider.bounds.center);
            Assert(mp.TryReport(game) && mp.AnomalyReported && game.FifthAnomalyReported && game.Gdd.Blackout && !game.EndingSequenceTriggered, "Reportar Químico no inició el apagón");

            // 9. Tres reinicios consecutivos sin fugas ni duplicados
            for (int r = 0; r < 3; r++)
            {
                P13HidingSpot.SetPlayerHidden(true, new Vector3(1f, 0.8f, 1f));
                game.StartGameSession();
                Assert(!P13HidingSpot.IsPlayerHidden, "StartGameSession no limpió P13HidingSpot.IsPlayerHidden");
                Assert(!game.FourAnomaliesCompleted && !game.FifthAnomalyReported && !game.EndingSequenceTriggered, "StartGameSession no limpió flags de anomalías");
                Assert(!mp.IsHoldingItem && !mp.SmokeActivated && !mp.AreMannequinsReportable && mp.FlashlightMesh.activeSelf, "StartGameSession no reinició PuzzleManiquies");
                Assert(enemy.State == RealidadEnemyState.Dormant && !enemy.IsHunting && enemy.PuzzleErrorBoostTimer == 0f && enemy.ActivePatrolMode == EnemyPatrolMode.AlmacenZone && !enemy.FalseDoorOpened,
                    "StartGameSession dejó estado residual en el enemigo");
                Assert(!enemy.gameObject.activeSelf, "Enemigo debe iniciar inactivo tras StartGameSession");
            }
            int fallbackCount = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Count(go => go.name == "Zona_Almacen_Patrol_Fallback");
            Assert(fallbackCount <= 1, "Se duplicaron objetos Zona_Almacen_Patrol_Fallback");

            Debug.Log("[Test] Validación IA Guardia + Puzzle (Play Mode): " + _checks + " comprobaciones superadas sin errores.");
        }

        private static void PlaceEnemy(P13RealidadEnemy enemy, Vector3 pos, float yaw)
        {
            enemy.Position = pos;
            enemy.Yaw = yaw;
            if (enemy.Root != null)
            {
                enemy.Root.position = pos;
                enemy.Root.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            if (enemy.Agent != null && enemy.Agent.isActiveAndEnabled && enemy.Agent.isOnNavMesh)
            {
                enemy.Agent.Warp(pos);
                enemy.Agent.ResetPath();
            }
        }
        public static void SetupRuntime()
        {
            ValidateEditor();
            _game = P13RealidadGame.Instance;
            Assert(_game != null && _game.SceneBindings != null, "Game/bindings no inicializados");
            _puzzle = _game.SceneBindings.EmergencyPuzzle;
            _game.ShowModal = false; _game.IsPlayerMovementFrozen = false; _game.CCTV = false; _game.IsRealityFrozen = false;
            _closed = _puzzle.Door.Hinge.localRotation;
            Assert(!_puzzle.IsComplete && _puzzle.Colors.All(c => !c.EmergencyLight.IsLit && !c.ButtonLight.IsLit), "Estado inicial no apagado");
            Assert(!_puzzle.TryOpenDoor(_game.Audio), "Botón final prematuro abre");
            _keyboard = Keyboard.current;
            _addedKeyboard = _keyboard == null;
            if (_addedKeyboard) _keyboard = InputSystem.AddDevice<Keyboard>();
            Turno0313.GameInput.Enable();
            Aim(_puzzle.Colors.Single(c => c.ColorId == P13PuzzleColor.Azul).Button.InteractionCollider.bounds.center);
            Physics.SyncTransforms();
            Assert(_puzzle.GetTarget(_game.View) != null, "Raycast no alcanza botón azul");
            QueueE(true);
            _stage = 0; _frame = Time.frameCount;
            Debug.Log("[Test] Setup: input E encolado; inicio número=" + _puzzle.NextRequiredNumber);
        }
        private static void Aim(Vector3 point)
        {
            _game.PlayerPosition = new Vector3(point.x, 0.8f, point.z - 0.9f);
            _game.EyeHeight = 1.65f;
            var eye = new Vector3(_game.PlayerPosition.x, _game.EyeHeight, _game.PlayerPosition.z);
            var dir = (point - eye).normalized;
            _game.Yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            _game.Pitch = -Mathf.Asin(dir.y) * Mathf.Rad2Deg;
            _game.View.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(dir));
        }
        private static void QueueE(bool down)
        {
            using (StateEvent.From(_keyboard, out var e))
            {
                _keyboard.eKey.WriteValueIntoEvent(down ? 1f : 0f, e);
                InputSystem.QueueEvent(e);
            }
        }
        public static bool TickRuntime(float elapsed)
        {
            if (Time.frameCount == _frame) return false;
            _frame = Time.frameCount;
            if (_stage == 0)
            {
                Debug.Log("[Test] Input E: próximo=" + _puzzle.NextRequiredNumber);
                Assert(_puzzle.NextRequiredNumber == 2, "E no acepta exactamente un paso azul");
                QueueE(false);
                Assert(_puzzle.Colors.Single(c => c.ColorId == P13PuzzleColor.Azul).EmergencyLight.Lights.All(l => l.enabled), "Fuentes azules apagadas");
                _stage = 1; return false;
            }
            if (_stage == 1)
            {
                Assert(_puzzle.PressColor(P13PuzzleColor.Amarillo) == P13PuzzlePressResult.Reset, "Amarillo incorrecto no reinicia");
                Assert(_puzzle.Colors.All(c => !c.EmergencyLight.IsLit && c.EmergencyLight.Lights.All(l => !l.enabled)), "Error deja luces encendidas");
                var so = new SerializedObject(_puzzle); var colors = so.FindProperty("_colors");
                colors.GetArrayElementAtIndex(0).FindPropertyRelative("_number").intValue = 3;
                colors.GetArrayElementAtIndex(2).FindPropertyRelative("_number").intValue = 1;
                so.ApplyModifiedPropertiesWithoutUndo(); _puzzle.ResetSession();
                foreach (var color in new[] { P13PuzzleColor.Amarillo, P13PuzzleColor.Rojo, P13PuzzleColor.Azul, P13PuzzleColor.Verde }) _puzzle.PressColor(color);
                Assert(_puzzle.IsComplete && _puzzle.Indicators[0].CurrentColor == _puzzle.Colors[2].LightColor, "Correspondencia editable no aplicada");
                colors.GetArrayElementAtIndex(0).FindPropertyRelative("_number").intValue = 1; // Duplicado con amarillo
                so.ApplyModifiedPropertiesWithoutUndo(); _puzzle.ResetSession();
                Assert(_puzzle.PressColor(P13PuzzleColor.Azul) == P13PuzzlePressResult.Invalid && !_puzzle.TryOpenDoor(_game.Audio), "Tabla inválida no bloqueada");
                colors.GetArrayElementAtIndex(2).FindPropertyRelative("_number").intValue = 3;
                so.ApplyModifiedPropertiesWithoutUndo(); _puzzle.ResetSession();
                foreach (var color in new[] { P13PuzzleColor.Azul, P13PuzzleColor.Rojo, P13PuzzleColor.Amarillo, P13PuzzleColor.Verde }) _puzzle.PressColor(color);
                Assert(_puzzle.IsComplete && _puzzle.CompleteIndicator.IsLit, "Cinco no indica completo");
                Assert(_puzzle.PressColor(P13PuzzleColor.Rojo) == P13PuzzlePressResult.Ignored, "Repetición borra completado");
                foreach (var binding in _puzzle.Colors)
                {
                    Assert(binding.EmergencyLight.Lights.All(l => l.enabled && l.color == binding.LightColor), "Color/fuente inconsistente");
                    var block = new MaterialPropertyBlock(); binding.EmergencyLight.Renderers[0].GetPropertyBlock(block);
                    Assert(block.GetColor("_EmissionColor").maxColorComponent > 1, "Emisión sin HDR");
                }
                var a = new Vector3(-5.24f, 1f, 1.8f); var b = new Vector3(-5.24f, 1f, 3.7f);
                Physics.SyncTransforms();
                Assert(Physics.Linecast(a, b, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.GetComponent<P13FalseDoor>() != null, "Puerta cerrada no bloquea hueco");
                Assert(_puzzle.TryOpenDoor(_game.Audio), "Puerta no inicia apertura");
                Assert(!_puzzle.TryOpenDoor(_game.Audio), "Doble pulsación repite apertura");
                Assert(_game.Audio.GetComponentsInChildren<AudioSource>().Count(s => s.isPlaying && s.clip == _puzzle.Door.OpenClip) == 1, "Audio de puerta no se reproduce una sola vez");
                var rotation = _puzzle.Door.Hinge.localRotation;
                _game.IsPlayerMovementFrozen = true; _puzzle.Tick(1f, _game);
                Assert(Quaternion.Angle(rotation, _puzzle.Door.Hinge.localRotation) < 0.01f, "Puerta avanza con jugador congelado");
                _game.IsPlayerMovementFrozen = false; _game.ShowModal = true; _puzzle.Tick(1f, _game);
                Assert(Quaternion.Angle(rotation, _puzzle.Door.Hinge.localRotation) < 0.01f, "Puerta avanza con modal");
                _game.ShowModal = false;
                _game.Menus.SetPaused(true); _puzzle.Tick(1f, _game);
                Assert(Quaternion.Angle(rotation, _puzzle.Door.Hinge.localRotation) < 0.01f, "Puerta avanza durante pausa");
                _game.Menus.SetPaused(false); _game.enabled = true;
                Aim(_puzzle.FinalButton.InteractionCollider.bounds.center);
                _stage = 2;
                Debug.Log("[Test] Luces completas, error/reset y tabla editable OK. Puerta abriendo.");
                return false;
            }
            if (_stage == 2)
            {
                if (!_puzzle.Door.IsOpen) return false;
                if (_openedAt < 0) _openedAt = elapsed;
                if (elapsed - _openedAt < 0.4f) return false;
                Assert(Quaternion.Angle(_closed, _puzzle.Door.Hinge.localRotation) > 89, "Ángulo abierto incorrecto");
                Physics.SyncTransforms();
                bool hitDoor = Physics.Linecast(new Vector3(-5.24f, 1f, 1.8f), new Vector3(-5.24f, 1f, 3.7f), out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.GetComponent<P13FalseDoor>() != null;
                Assert(!hitDoor, "Hoja abierta sigue bloqueando paso central");
                var path = new UnityEngine.AI.NavMeshPath();
                UnityEngine.AI.NavMesh.CalculatePath(new Vector3(-5.24f, .07f, 1.8f), new Vector3(-5.24f, .07f, 3.7f), UnityEngine.AI.NavMesh.AllAreas, path);
                Debug.Log("[Test] Puerta abierta: NavMesh path=" + path.status);
                Assert(path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete, "NavMesh sigue bloqueado al abrir");
                ScreenCapture.CaptureScreenshot("Assets/Piso13/PuzzleLights_Test.png");
                SessionState.SetString("P13LightTest.ScreenshotPath", "Assets/Piso13/PuzzleLights_Test.png");
                _stage = 3; return false;
            }
            if (_stage == 3)
            {
                var blue = _puzzle.Colors.Single(c => c.ColorId == P13PuzzleColor.Azul).EmergencyLight.Renderers[0].bounds.center;
                _game.PlayerPosition = new Vector3(blue.x, 0.8f, blue.z - 1.7f);
                _game.Yaw = 0; _game.Pitch = -28f;
                _stage = 4; return false;
            }
            if (_stage == 4)
            {
                ScreenCapture.CaptureScreenshot("Assets/Piso13/PuzzleEmergency_Test.png");
                _stage = 5; return false;
            }
            if (_stage == 5)
            {
                for (int i = 0; i < 3; i++)
                {
                    _game.StartGameSession();
                    Assert(!_puzzle.IsComplete && !_puzzle.Door.IsOpen && !_puzzle.Door.IsOpening && _puzzle.Colors.All(c => !c.EmergencyLight.IsLit), "Reset completo falló");
                    Assert(Quaternion.Angle(_closed, _puzzle.Door.Hinge.localRotation) < 0.01f, "Reset no cierra bisagra");
                    if (i < 2) _puzzle.PressColor(P13PuzzleColor.Azul);
                }
                ValidateGuardAndPuzzleAIRuntime();
                Debug.Log("[Test] Runtime: " + _checks + " comprobaciones correctas; reinicios=3.");
                return true;
            }
            return false;
        }
        public static void CleanupRuntime()
        {
            if (_keyboard != null) { QueueE(false); if (_addedKeyboard) InputSystem.RemoveDevice(_keyboard); }
        }
        public static int Checks => _checks;
    }
}
