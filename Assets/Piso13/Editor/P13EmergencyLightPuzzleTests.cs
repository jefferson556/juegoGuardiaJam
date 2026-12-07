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
            Debug.Log("[Test] Editor: " + _checks + " comprobaciones correctas.");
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
