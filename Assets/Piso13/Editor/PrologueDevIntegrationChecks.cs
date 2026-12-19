using System;
using System.IO;
using System.Linq;
using Piso13.Realidad;
using Turno0313;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Piso13.Editor
{
    [InitializeOnLoad]
    public static class PrologueDevIntegrationChecks
    {
        const string Request = "Temp/PrologueDev.integration-test", Key = "PrologueDevIntegrationChecks";
        static int stage, frame = -1, checks, dragFrame;
        static double started, since;
        static string errors = "";
        static InputSettings original, settings;
        static Mouse mouse;
        static bool background;
        static P13RealidadGame game;
        static P13GddDirector puzzle;
        static P13ElectricalBox box;
        static Light ordinaryLight;
        static bool ordinaryEnabled;
        static void Need(bool ok, string message) { if (!ok) throw new Exception(message); checks++; }
        static void Next() { stage++; since = EditorApplication.timeSinceStartup; }
        static PrologueDevIntegrationChecks() { EditorApplication.update += Tick; Application.logMessageReceived += Log; }
        static void Log(string message, string trace, LogType type) { if (trace.Contains("UnityEditor.Search.SearchDatabase")) { File.AppendAllText("BuildChecks/Unity-editor-index-warnings.txt", message + "\n" + trace + "\n"); return; } if (SessionState.GetBool(Key, false) && (type == LogType.Error || type == LogType.Exception)) errors += message + "\n"; }
        [MenuItem("Piso 13/Pruebas/Integración prólogo y cajetín con Dev")]
        public static void Run() { Directory.CreateDirectory("Temp"); File.WriteAllText(Request, ""); }
        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!EditorApplication.isPlaying)
            {
                if (!File.Exists(Request)) return;
                File.Delete(Request); Directory.CreateDirectory("BuildChecks");
                EditorSceneManager.OpenScene("Assets/Piso13/Scenes/Piso13 Realidad.unity");
                stage = checks = 0; frame = -1; started = 0; errors = "";
                SessionState.SetBool(Key, true); EditorApplication.isPlaying = true; return;
            }
            if (!SessionState.GetBool(Key, false) || frame == Time.frameCount) return;
            frame = Time.frameCount;
            try
            {
                var now = EditorApplication.timeSinceStartup;
                if (started == 0) { started = since = now; }
                Need(now - started < 180 && now - since < 75, "Timeout stage " + stage);
                File.WriteAllText("BuildChecks/integration-progress.txt", "stage " + stage + " errors " + errors);
                switch (stage)
                {
                    case 0:
                        game = P13RealidadGame.Instance; if (!game || !game.SceneBindings || !game.Gdd) return;
                        background = Application.runInBackground; Application.runInBackground = true;
                        original = InputSystem.settings; settings = UnityEngine.Object.Instantiate(original);
                        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                        InputSystem.settings = settings;
                        Need(game.SceneBindings.ValidateScene().Count == 0, "Dev scene bindings invalid");
                        P13GuardVisionTests.ValidateRuntime();
                        game.StartGameSession();
                        P13EmergencyLightPuzzleTests.SetupRuntime(); Next(); break;
                    case 1:
                        if (!P13EmergencyLightPuzzleTests.TickRuntime((float)(now - since))) return;
                        P13EmergencyLightPuzzleTests.CleanupRuntime();
                        game.StartGameSession(); game.ShowModal = false; game.ModalDismissed = true; game.Enemy.Pause(true);
                        puzzle = game.Gdd; box = puzzle.ElectricalBox;
                        Need(box && box.Sockets.Length == 6, "Missing authored cable box/sockets");
                        Need(UnityEngine.Object.FindObjectsByType<P13ElectricalBox>(FindObjectsSortMode.None).Length == 1, "Duplicate boxes after restarting");
                        Need(!box.Viewing && !puzzle.Blackout, "Puzzle starts active");
                        Need(box.GetComponentsInChildren<LineRenderer>().All(l => !l.enabled), "Cables visible through closed box");
                        var emergency = UnityEngine.Object.FindObjectsByType<P13PuzzleLightGroup>(FindObjectsSortMode.None).SelectMany(g => g.Lights).ToArray();
                        ordinaryLight = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).First(l => l != game.PuzzleFlashlight && !emergency.Contains(l) && l.enabled);
                        ordinaryEnabled = ordinaryLight.enabled;
                        game.OnFourAnomaliesCompleted(); game.ReportFifthAnomaly();
                        Need(puzzle.Blackout && !game.EndingSequenceTriggered && !ordinaryLight.enabled, "Ending bypasses cable blackout");
                        var first = game.SceneBindings.EmergencyPuzzle.Colors.Single(c => c.Number == 1);
                        game.SceneBindings.EmergencyPuzzle.PressColor(first.ColorId);
                        Need(first.EmergencyLight.Lights.All(l => l.enabled), "Blackout breaks existing emergency lights");
                        AimBox(); mouse = InputSystem.AddDevice<Mouse>(); Next(); break;
                    case 2:
                        Need(puzzle.TryInteract() && puzzle.CircuitOpen, "E interaction cannot open accessible box: " + AimDiagnostics()); Next(); break;
                    case 3:
                        if (!box.Ready) return;
                        Need(Time.timeScale == 0 && !game.Menus.Paused, "Cable view failed to pause gameplay exclusively");
                        ScreenCapture.CaptureScreenshot("BuildChecks/Dev-cajetin-open.png");
                        dragFrame = 0; Next(); break;
                    case 4:
                        if (!Drag(0, 4)) return;
                        Need(puzzle.Circuit.Connections == 1, "Mouse drag did not connect first cable");
                        Need(puzzle.Connect(1, 5) == CableCircuit.Result.Wrong && puzzle.Circuit.Connections == 1, "Error discards cable progress");
                        puzzle.CloseModal(); Next(); break;
                    case 5:
                        if (box.Viewing) return;
                        Need(!puzzle.CircuitOpen && Time.timeScale == 1 && !AudioListener.pause, "Closing leaves gameplay paused");
                        AimBox(); Next(); break;
                    case 6:
                        Need(puzzle.TryInteract(), "Cannot reopen cabinet"); Next(); break;
                    case 7:
                        if (!box.Ready) return;
                        Need(puzzle.Circuit.Connections == 1, "Reopening loses progress"); dragFrame = 0; Next(); break;
                    case 8:
                        if (!Drag(1, 3)) return;
                        Need(puzzle.Circuit.Connections == 2, "Second mouse cable failed"); dragFrame = 0; Next(); break;
                    case 9:
                        if (!Drag(2, 5)) return;
                        Need(puzzle.Circuit.Solved && puzzle.BlackoutCompleted && !puzzle.Blackout, "Third cable did not restore power"); Next(); break;
                    case 10:
                        if (box.Viewing) return;
                        Need(ordinaryLight.enabled == ordinaryEnabled, "Ordinary lighting not restored");
                        var group = game.SceneBindings.EmergencyPuzzle.Colors.Single(c => c.Number == 1).EmergencyLight;
                        Need(group.IsLit && group.Lights.All(l => l.enabled), "Restoring power overwrites light-puzzle progress");
                        game.Menus.Ending.EvaluateProgress(); Need(!game.EndingSequenceTriggered, "La reparación omitió los recuerdos");
                        Need(!puzzle.StartBlackout(), "Blackout repeats");
                        Need(Time.timeScale == 1 && !AudioListener.pause && !game.Menus.Paused, "Modal state leaked");
                        Need(errors == "", errors);
                        Finish("PASS", "Existing guard checks: " + P13GuardVisionTests.Checks + "; light/AI checks: " + P13EmergencyLightPuzzleTests.Checks + "; cable checks: " + checks + "\nThree real mouse drags; error/progress persistence; light-puzzle coexistence; memory gate; scene restarts."); break;
                }
            }
            catch (Exception e) { Finish("FAIL", "stage " + stage + "\n" + e + "\n" + errors); }
        }
        static string AimDiagnostics()
        {
            var view = game.View.transform;
            var hits = Physics.RaycastAll(view.position, view.forward, 3);
            return $"phase={game.Phase} frozen={game.IsPlayerMovementFrozen} call={game.IsPhoneCallActive} modal={game.ShowModal} CCTV={game.CCTV} locker={game.IsInLocker} pause={game.Menus.Paused} title={game.Menus.OnTitle} eye={view.position} anchor={box.CameraAnchor.position} target={box.CameraTarget.position} hits=" + string.Join(",", hits.Select(h => h.collider.name + ":" + h.distance));
        }
        static void AimBox()
        {
            var eye = box.CameraAnchor.position; var target = box.CameraTarget.position;
            var direction = (target - eye).normalized;
            game.PlayerPosition = new Vector3(eye.x, .8f, eye.z); game.EyeHeight = eye.y;
            game.Yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg; game.Pitch = -Mathf.Asin(direction.y) * Mathf.Rad2Deg;
            game.View.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(direction)); Physics.SyncTransforms();
        }
        static bool Drag(int start, int end)
        {
            var point = game.View.WorldToScreenPoint(box.Sockets[dragFrame == 0 ? start : end].position);
            if (dragFrame == 0) InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
            else if (dragFrame == 1) InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
            else if (dragFrame == 2) InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
            return dragFrame++ >= 4;
        }
        static void Finish(string status, string detail)
        {
            P13EmergencyLightPuzzleTests.CleanupRuntime();
            if (mouse != null) { InputSystem.RemoveDevice(mouse); mouse = null; }
            if (original) { InputSystem.settings = original; UnityEngine.Object.DestroyImmediate(settings); }
            File.WriteAllText("BuildChecks/Dev-integration-playmode.txt", status + "\n" + DateTime.UtcNow.ToString("O") + "\n" + detail);
            SessionState.SetBool(Key, false); EditorApplication.isPlaying = false; Application.runInBackground = background;
        }
    }
}
