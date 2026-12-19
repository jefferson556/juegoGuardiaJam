using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Piso13.Realidad;
using Turno0313;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Piso13.Editor
{
    // Unity -p13LanguageQA -executeMethod Piso13.Editor.DemoLanguageChecks.Run
    [InitializeOnLoad]
    public static class DemoLanguageChecks
    {
        const string Key = "Piso13.LanguageQA", Report = "BuildChecks/Idiomas/PlayMode.txt";
        static double started;
        static int stage, frame, sceneFrame;
        static bool background;
        static string failure;
        static P13VintagePhone phone;
        static MenuKit menu;

        static DemoLanguageChecks()
        {
            EditorApplication.delayCall += () => {
                if (!SessionState.GetBool(Key, false)) return;
                background = Application.runInBackground;
                Application.runInBackground = true;
                started = EditorApplication.timeSinceStartup;
                EditorApplication.update += Tick;
                Application.logMessageReceived += Log;
            };
        }

        public static void Run()
        {
            if (!Environment.GetCommandLineArgs().Contains("-p13LanguageQA")) throw new InvalidOperationException("Dedicated QA session only");
            Directory.CreateDirectory("BuildChecks/Idiomas");
            File.WriteAllText(Report, "Unity " + Application.unityVersion + "\n");
            EditorSceneManager.OpenScene("Assets/Turno0313/Prologue/Prologo.unity");
            SessionState.SetBool(Key + "exists", PlayerPrefs.HasKey(DemoSettings.SaveKey));
            SessionState.SetString(Key + "prefs", PlayerPrefs.GetString(DemoSettings.SaveKey));
            SessionState.SetBool(Key, true);
            PlayerPrefs.SetString(DemoSettings.SaveKey, "{\"master\":0.47,\"sensitivity\":1.3,\"brightness\":0.04}");
            EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor")).Focus();
            EditorApplication.EnterPlaymode();
        }

        static void Log(string message, string trace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) failure ??= message + "\n" + trace;
        }
        static void Check(bool pass, string name)
        {
            if (!pass) throw new Exception(name);
            File.AppendAllText(Report, "PASS " + name + "\n");
        }
        static T Field<T>(object obj, string name) => (T)obj.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(obj);
        static void Click(string label)
        {
            int i = menu.VisibleLabels.IndexOf(label);
            if (i < 0) throw new Exception("Missing " + label + " in " + string.Join(", ", menu.VisibleLabels));
            Field<List<Action>>(menu, "commands")[i]();
        }
        static void CheckResources()
        {
            var font = DemoLanguage.Font;
            Check(font && font.dynamic, "Bundled dynamic font");
            var characters = new HashSet<char>(string.Concat(DemoLanguage.Names));
            foreach (var file in new[] { "Strings", "Dialogue" })
            {
                var rows = Resources.Load<TextAsset>("Localization/" + file).text.Trim().Split('\n');
                int offset = file == "Dialogue" ? 2 : 0;
                foreach (var line in rows)
                {
                    string[] cells = line.TrimEnd('\r').Replace("\\n", "\n").Split('|');
                    if (cells.Length != offset + 8) throw new Exception(line);
                    for (int i = 0; i < 8; i++)
                    {
                        string text = cells[i + offset];
                        if (string.IsNullOrWhiteSpace(text) || DemoLanguage.Translate(cells[offset], i) != text) throw new Exception(line);
                        characters.UnionWith(text);
                        characters.UnionWith(text.ToUpperInvariant());
                    }
                }
                Check(offset == 0 || rows.Length == 30, rows.Length + " " + file + " entries in all 8 languages");
            }
            var missing = characters.Where(c => !char.IsWhiteSpace(c) && !font.HasCharacter(c)).ToArray();
            Check(missing.Length == 0, "Glyph coverage, missing [" + new string(missing) + "]");
            Check(DemoLanguage.Line("contractor", 5.13f).StartsWith("Salcedo") &&
                  DemoLanguage.Line("contractor", 5.14f).StartsWith("Mira") &&
                  DemoLanguage.Line("elena", 37.5f).StartsWith("Que tenga") &&
                  DemoLanguage.Line("final", 13.3f).StartsWith("¿quién"), "Cue transitions");
            Check(DemoSettingsRuntime.Profile(0, AudioSpeakerMode.Mono) == 3 &&
                  DemoSettingsRuntime.Profile(0, AudioSpeakerMode.Stereo) == 2 &&
                  DemoSettingsRuntime.Profile(0, AudioSpeakerMode.Mode5point1) == 4 &&
                  DemoSettingsRuntime.Profile(1, AudioSpeakerMode.Mode7point1) == 1, "Auto and manual mix selection");
        }
        static void Tick()
        {
            try
            {
                if (failure != null) throw new Exception(failure);
                if (EditorApplication.timeSinceStartup - started > 180) throw new TimeoutException("Stage " + stage);
                if (!EditorApplication.isPlaying || frame == Time.frameCount || Time.frameCount < 5) return;
                frame = Time.frameCount;
                if (frame == 5) File.AppendAllText(Report, "Play mode active\n");
                var s = DemoSettings.Current;
                var d = UnityEngine.Object.FindAnyObjectByType<PrologueDirector>();
                switch (stage)
                {
                    case 0:
                        if (!d) return;
                        menu = Field<MenuKit>(d, "menu");
                        if (menu == null || menu.VisibleLabels.Count == 0) return;
                        Check(!s.setupCompleted && s.subtitles && s.subtitleLanguage == -1 && Mathf.Approximately(s.master, .47f) &&
                            Mathf.Approximately(s.sensitivity, 1.3f), "Legacy preferences preserved");
                        CheckResources();
                        Check(d.title && DemoLanguage.Names.All(menu.VisibleLabels.Contains), "First run lists eight native names before gameplay");
                        ScreenCapture.CaptureScreenshot(Path.GetFullPath("BuildChecks/Idiomas/Setup.png"));
                        break;
                    case 1:
                        DemoSettingsRuntime.Preview();
                        Check(UnityEngine.Object.FindObjectsByType<AudioSource>().Any(a => a.isPlaying && a.clip && a.clip.name == "P13_RainLoop"), "Audio preview plays");
                        Click(menu.VisibleLabels[0]);
                        break;
                    case 2:
                        Check(s.language == 1 && DemoLanguage.SubtitleIndex == 1, "Language change follows until explicit override");
                        Click("日本語");
                        break;
                    case 3:
                        Check(DemoLanguage.T("Opciones") == "Options" && DemoLanguage.Sub("Elena") == "エレナ", "Independent languages");
                        Click("Save and continue");
                        break;
                    case 4:
                        var saved = (DemoSettings)typeof(DemoSettings).GetMethod("Load", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
                        Check(saved.setupCompleted && saved.language == 1 && saved.subtitleLanguage == 7 && saved.subtitles &&
                            Mathf.Approximately(saved.brightness, .04f), "Preferences persisted");
                        Check(!menu.VisibleLabels.Contains("Save and continue"), "Setup dismissed after confirmation");
                        Click("Options");
                        break;
                    case 5: Click("Language"); break;
                    case 6:
                        ScreenCapture.CaptureScreenshot(Path.GetFullPath("BuildChecks/Idiomas/Language.png"));
                        Check(DemoLanguage.Names.All(menu.VisibleLabels.Contains), "Options lists all eight languages");
                        Click("한국어");
                        break;
                    case 7:
                        Check(DemoLanguage.Sub("Elena") == "엘레나", "Korean selected");
                        Click("Back");
                        break;
                    case 8: Click("Start"); break;
                    case 9:
                        Check(!d.title && !menu.OptionsOpen, "Prologue starts");
                        d.SetPaused(true);
                        break;
                    case 10: Click("Options"); break;
                    case 11: Click("Audio"); break;
                    case 12:
                        Click(menu.VisibleLabels[4]);
                        Check(s.audioProfile == 1 && DemoSettingsRuntime.Mixer.GetFloat("Effects", out float db) &&
                            Mathf.Abs(db - DemoSettingsRuntime.Decibels(s.effects * .75f)) < .05f, "Headphone mix applied during pause");
                        menu.CloseOptions();
                        d.SetPaused(false);
                        phone = new GameObject("QA phone").AddComponent<P13VintagePhone>();
                        phone.SendMessage("StartRinging");
                        Check(phone.AnswerCall(), "Answer Elena");
                        break;
                    case 13:
                        Check(phone.ActiveCaption.StartsWith("엘레나"), "First recording follows selected language");
                        s.subtitles = false;
                        Check(phone.ActiveCaption == "", "Subtitles off");
                        s.subtitles = true;
                        Time.timeScale = 0;
                        Check(phone.ActiveCaption == "", "No caption over pause");
                        Time.timeScale = 1;
                        UnityEngine.Object.Destroy(phone.gameObject);
                        phone = new GameObject("QA final call").AddComponent<P13VintagePhone>();
                        phone.StartEndingRinging();
                        Check(phone.AnswerCall(), "Answer final call");
                        break;
                    case 14:
                        s.subtitleLanguage = 1;
                        Check(phone.ActiveCaption.Contains("Sorry to call"), "Final recording shows its own dialogue");
                        var voice = Field<AudioSource>(phone, "callSource");
                        voice.time = 13.5f;
                        break;
                    case 15:
                        Check(phone.ActiveCaption.Contains("thirteenth floor"), "Seeking audio advances caption");
                        Field<AudioSource>(phone, "callSource").Stop();
                        Check(phone.ActiveCaption == "", "Stopped voice leaves no caption");
                        s.RestoreTab(3);
                        Check(s.language == 0 && s.subtitles && s.subtitleLanguage == -1 && s.setupCompleted && s.audioProfile == 1, "Independent tab reset");
                        UnityEngine.Object.Destroy(phone.gameObject);
                        s.language = 5;
                        s.subtitleLanguage = 7;
                        d.SendMessage("FinishArrival");
                        var receiver = UnityEngine.Object.FindObjectsByType<PrologueTarget>().First(t => t.kind == PrologueTarget.Kind.Phone);
                        Check(d.Interact(receiver), "Prologue phone interaction");
                        break;
                    case 16:
                        var contractor = Field<AudioSource>(d, "contractorVoice");
                        Check(contractor.isPlaying && Field<string>(d, "subtitle").Contains("Centrum"), "Contractor audio and caption start together");
                        ScreenCapture.CaptureScreenshot(Path.GetFullPath("BuildChecks/Idiomas/Contractor.png"));
                        break;
                    case 17:
                        d.SetPaused(true);
                        Check(!Field<AudioSource>(d, "contractorVoice").isPlaying, "Pause during contractor call");
                        d.SetPaused(false);
                        UnityEngine.SceneManagement.SceneManager.LoadScene("Piso13 Realidad");
                        sceneFrame = frame;
                        break;
                    case 18:
                        var game = P13RealidadGame.Instance;
                        if (!game || frame < sceneFrame + 2) return;
                        if (frame == sceneFrame + 2)
                            File.AppendAllText(Report, $"Realidad loaded. Time scale {Time.timeScale}, phone {game.VintagePhone}\n");
                        if (game.GetComponent<WakeUpFade>()) return;
                        Check(game.VintagePhone != null, "Realidad has a phone");
                        var hud = UnityEngine.Object.FindAnyObjectByType<Piso13.Realidad.UI.HUDController>();
                        Check(hud != null, "Realidad has an active HUD");
                        var labels = hud.GetComponentsInChildren<TMPro.TMP_Text>(true);
                        Check(labels.Any(t => t.text == DemoLanguage.T("Omitir llamada") && t.font.HasCharacter('话', true, true)),
                            "Chinese labels and glyphs in Realidad scene");
                        phone = game.VintagePhone;
                        phone.SendMessage("StartRinging");
                        Check(phone.AnswerCall(), "Answer scene phone");
                        break;
                    case 19:
                        Check(phone.ActiveCaption.StartsWith("エレナ"), "Japanese caption on scene phone with Chinese interface");
                        ScreenCapture.CaptureScreenshot(Path.GetFullPath("BuildChecks/Idiomas/Elena.png"));
                        break;
                    case 20:
                        Finish("PASS", 0);
                        return;
                }
                stage++;
            }
            catch (Exception ex) { Finish("FAIL stage " + stage + " " + ex, 1); }
        }
        static void Finish(string result, int code)
        {
            if (SessionState.GetBool(Key + "exists", false)) PlayerPrefs.SetString(DemoSettings.SaveKey, SessionState.GetString(Key + "prefs", ""));
            else PlayerPrefs.DeleteKey(DemoSettings.SaveKey);
            PlayerPrefs.Save();
            Application.runInBackground = background;
            SessionState.SetBool(Key, false);
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= Log;
            File.AppendAllText(Report, result + "\n");
            EditorApplication.Exit(code);
        }
    }
}
