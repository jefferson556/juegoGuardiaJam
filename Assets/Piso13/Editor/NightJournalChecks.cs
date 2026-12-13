using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Turno0313;
using Piso13.Realidad;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Piso13.Editor
{
    [InitializeOnLoad]
    public static class NightJournalChecks
    {
        const string Request = "Temp/NightJournal.test", Key = "NightJournalChecks", Report = "BuildChecks/NightJournal.txt";
        static int stage, frame = -1, count, index, beforeReality;
        static double started, since;
        static float lastReportTime;
        static string results = "", errors = "";
        static Keyboard keyboard;
        static InputSettings original, settings;
        static Anomaly[] anomalies;
        static bool background;
        static NightJournalChecks() { EditorApplication.update += Tick; Application.logMessageReceived += Log; }
        [MenuItem("Piso 13/Pruebas/Libreta de siguientes noches")]
        public static void Run() { Directory.CreateDirectory("Temp"); File.WriteAllText(Request, ""); }
        static void Need(bool ok, string text) { if (!ok) throw new Exception(text); count++; results += "PASS " + text + "\n"; }
        static void Next() { stage++; since = EditorApplication.timeSinceStartup; }
        static void Log(string text, string trace, LogType type)
        {
            if (trace.Contains("UnityEditor.Search.SearchDatabase")) return;
            if (SessionState.GetBool(Key, false) && (type == LogType.Error || type == LogType.Exception)) errors += text + "\n";
        }
        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!EditorApplication.isPlaying)
            {
                if (!File.Exists(Request)) return;
                File.Delete(Request); Directory.CreateDirectory("BuildChecks");
                EditorSceneManager.OpenScene("Assets/Turno0313/Scenes/Turno_Piso13.unity");
                stage = count = index = 0; lastReportTime = -10; frame = -1; started = 0; errors = results = "";
                SessionState.SetBool(Key, true); EditorApplication.isPlaying = true; return;
            }
            if (!SessionState.GetBool(Key, false) || frame == Time.frameCount) return;
            frame = Time.frameCount;
            try
            {
                double now = EditorApplication.timeSinceStartup;
                if (started == 0) started = since = now;
                if (now - started > 180) throw new Exception("Timeout stage " + stage);
                File.WriteAllText("BuildChecks/journal-progress.txt", "Stage " + stage + "\n" + errors);
                switch (stage)
                {
                    case 0:
                        if (!Logbook.Instance || !GameMenus.Instance) return;
                        background = Application.runInBackground; Application.runInBackground = true;
                        original = InputSystem.settings; settings = UnityEngine.Object.Instantiate(original);
                        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                        InputSystem.settings = settings; keyboard = InputSystem.AddDevice<Keyboard>();
                        GameMenus.Instance.StartGame(); AnomalyManager.Instance.AutoActivate = false;
                        Need(NightJournal.Entries.Count == 0, "New game has no undiscovered notes");
                        anomalies = AnomalyManager.Instance.Anomalies.Where(a => a.AvailableIn(GameAct.Dream)).ToArray();
                        Need(anomalies.Length >= 4, "Scene anomaly catalogue available");
                        Next(); break;
                    case 1:
                        if (Time.time - lastReportTime < 1) return;
                        if (index >= anomalies.Length) { Next(); break; }
                        var a = anomalies[index]; AnomalyManager.Instance.Activate(a);
                        if (a is PortraitAnomaly)
                        {
                            var tick = typeof(PortraitAnomaly).GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic);
                            tick.Invoke(a, new object[] { true, 1f }); tick.Invoke(a, new object[] { false, .1f });
                        }
                        Need(NightJournal.Entries.Count == index, "Activation alone does not write: " + a.DisplayName);
                        var result = AnomalyManager.Instance.ReportAnomaly(a, ReportSource.Player);
                        Need(result == ReportResult.Correct, "Report accepted: " + a.DisplayName + " (" + result + ")");
                        Need(NightJournal.Entries.Count == index + 1, "Report creates one note: " + a.DisplayName);
                        Need(AnomalyManager.Instance.ReportAnomaly(a, ReportSource.Player) != ReportResult.Correct && NightJournal.Entries.Count == index + 1, "Repeat report cannot duplicate note");
                        index++; since = now; lastReportTime = Time.time; break;
                    case 2:
                        Need(Logbook.Instance.Digits.Any(d => d != '\0'), "Alarm digits still collected");
                        NightJournal.Record(anomalies[0], ReportSource.Player, GameAct.Dream);
                        Need(NightJournal.Entries.Count == anomalies.Length, "Repeated successful callback is deduplicated");
                        AnomalyManager.Instance.ResetNight();
                        Need(NightJournal.Entries.Count == anomalies.Length, "Night reset preserves historical notes");
                        NightCycle.Instance.Restart(); Next(); break;
                    case 3:
                        if (NightCycle.Instance.Restarting || now - since < 6) return;
                        Need(NightCycle.Instance.Night == 2 && NightJournal.CurrentNight == 2, "Actual night transition advances journal chapter");
                        var secondNightAnomaly = anomalies.OfType<ClockAnomaly>().First();
                        AnomalyManager.Instance.Activate(secondNightAnomaly);
                        Need(AnomalyManager.Instance.ReportAnomaly(secondNightAnomaly, ReportSource.Camera) == ReportResult.Correct, "Second-night camera report accepted");
                        Need(NightJournal.Entries.Last().Night == 2 && NightJournal.Entries.Last().Source == "Cámara de seguridad", "Second-night entry preserves source and previous night");
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState(UnityEngine.InputSystem.Key.Tab)); Next(); break;
                    case 4:
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        Need(Logbook.Instance.Open, "Tab opens notebook through InputSystem");
                        ScreenCapture.CaptureScreenshot(Path.GetFullPath("BuildChecks/NightJournal-dream.png")); Next(); break;
                    case 5:
                        if (now - since < .4) return;
                        var reader = new NightJournalView(); reader.Latest(); int last = reader.Page; reader.Turn(-1);
                        Need(reader.Page == last - 1, "Reader navigates older records");
                        reader.Turn(-1000); Need(reader.Page == 0, "Reader clamps at first page");
                        reader.Turn(1000); Need(reader.Page == last, "Reader clamps at latest page");
                        Logbook.Instance.SetOpen(false); Logbook.Instance.SetOpen(true);
                        beforeReality = NightJournal.Entries.Count;
                        Need(beforeReality == anomalies.Length + 1, "Reopening never rewrites or adds entries");
                        SceneManager.LoadScene("Piso13 Realidad"); Next(); break;
                    case 6:
                        var game = P13RealidadGame.Instance; if (!game || !game.SceneBindings || Time.timeSinceLevelLoad < 4f) return;
                        game.ShowModal = false; game.ModalDismissed = true; game.Enemy.Pause(true);
                        if (game.Menus.Ending) game.Menus.Ending.enabled = false;
                        Need(NightJournal.Entries.Count == beforeReality, "Scene transition preserves every night");
                        foreach (var anomaly in game.World.Root.GetComponentsInChildren<P13Anomaly>(true))
                        {
                            Need(anomaly.Report(), "Reality report accepted: " + anomaly.AnomalyId);
                            Need(!anomaly.Report(), "Reality duplicate report rejected");
                        }
                        game.PersonaAnomaly.Spawn(); Need(game.PersonaAnomaly.Report(game), "Server-room subject recorded");
                        game.HumanMaskAnomaly.HasSpawned = true; game.Flashlight = true;
                        int beforeMask = NightJournal.Entries.Count;
                        Need(!game.HumanMaskAnomaly.Report(game) && NightJournal.Entries.Count == beforeMask, "Rejected mask report does not write");
                        game.Flashlight = false;
                        Need(game.HumanMaskAnomaly.Report(game), "Successful mask report recorded");
                        Need(NightJournal.Entries.Count == beforeReality + 4, "All four Reality anomalies recorded exactly once");
                        game.EndingSequenceTriggered = false; game.enabled = false;
                        lastReportTime = Time.time;
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState(UnityEngine.InputSystem.Key.Tab)); Next(); break;
                    case 7:
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        var g = P13RealidadGame.Instance;
                        if (Time.time - lastReportTime < .5f) return;
                        Need(g.GetComponent<P13NightJournal>().Open, "Notebook opens in Reality");
                        ScreenCapture.CaptureScreenshot(Path.GetFullPath("BuildChecks/NightJournal-reality.png")); Next(); break;
                    case 8:
                        if (now - since < .5) return;
                        Need(!NightJournal.Entries.Any(e => e.Title.Contains("Vintage")), "False telephone report is not listed as a confirmed anomaly");
                        NightJournal.NewGame(); Need(NightJournal.Entries.Count == 0 && NightJournal.CurrentNight == 1, "New session clears history and night counter");
                        Need(errors.Length == 0, "No runtime errors: " + errors); Finish("PASS"); break;
                }
            }
            catch (Exception e) { Finish("FAIL " + e); }
        }
        static void Finish(string status)
        {
            File.WriteAllText(Report, status + "\n" + count + " checks\n" + results + errors);
            SessionState.SetBool(Key, false);
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (original != null) InputSystem.settings = original;
            if (settings != null) UnityEngine.Object.Destroy(settings);
            Application.runInBackground = background; EditorApplication.isPlaying = false;
        }
    }
}
