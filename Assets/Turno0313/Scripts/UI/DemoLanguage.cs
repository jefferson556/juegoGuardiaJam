using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Turno0313
{
    // The column order in both UTF-8 resources is also the save-file order.
    public static class DemoLanguage
    {
        public static readonly string[] Names = { "Español", "English", "Français", "Deutsch", "Português", "简体中文", "한국어", "日本語" };
        static readonly Dictionary<string, string[]> strings = new Dictionary<string, string[]>();
        static readonly Dictionary<string, List<Cue>> tracks = new Dictionary<string, List<Cue>>();
        struct Cue { public float time; public string key; }
        static Font font;
        static GUIStyle caption;
        public static Font Font => font ? font : (font = Resources.Load<Font>("Localization/CentrumUI"));
        public static int SubtitleIndex => DemoSettings.Current.subtitleLanguage < 0 ? DemoSettings.Current.language : DemoSettings.Current.subtitleLanguage;

        static void Load(string resource, bool timed)
        {
            var file = Resources.Load<TextAsset>("Localization/" + resource);
            if (!file) { Debug.LogError("Missing localization resource: " + resource); return; }
            foreach (var line in file.text.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] columns = line.TrimEnd('\r').Replace("\\n", "\n").Split('|');
                int offset = timed ? 2 : 0;
                if (columns.Length != Names.Length + offset) { Debug.LogError("Invalid translation: " + line); continue; }
                if (timed)
                {
                    if (!tracks.TryGetValue(columns[0], out var cues)) tracks[columns[0]] = cues = new List<Cue>();
                    cues.Add(new Cue { time = float.Parse(columns[1], CultureInfo.InvariantCulture), key = columns[2] });
                    columns = columns[2..];
                }
                strings.Add(columns[0], columns);
            }
        }
        static void EnsureLoaded()
        {
            if (strings.Count > 0) return;
            Load("Strings", false);
            Load("Dialogue", true);
        }
        public static string Translate(string key, int language)
        {
            if (string.IsNullOrEmpty(key) || language == 0) return key;
            EnsureLoaded();
            return strings.TryGetValue(key, out var row) && !string.IsNullOrEmpty(row[language]) ? row[language] : key;
        }
        public static string T(string key) => Translate(key, DemoSettings.Current.language);
        public static string Sub(string key) => DemoSettings.Current.subtitles ? Translate(key, SubtitleIndex) : "";
        // Text-only story beats also carry clues. Keep them readable without voice captions.
        public static string Narrative(string key) => DemoSettings.Current.subtitles ? Sub(key) : T(key);
        public static string Line(string track, float seconds)
        {
            EnsureLoaded();
            if (!tracks.TryGetValue(track, out var cues)) return "";
            for (int i = cues.Count - 1; i >= 0; i--)
                if (seconds >= cues[i].time) return cues[i].key;
            return "";
        }
        public static string Speech(string speaker, string key)
        {
            if (!DemoSettings.Current.subtitles || string.IsNullOrEmpty(key)) return "";
            return Sub(speaker) + (SubtitleIndex == 5 || SubtitleIndex == 7 ? "：" : ": ") + Sub(key);
        }
        // Virtual 720p canvas. Leave the lower strip free for skip and interaction prompts.
        public static void DrawCaption(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            if (caption == null) caption = new GUIStyle(GUI.skin.label) {
                font = Font, fontSize = 21, alignment = TextAnchor.MiddleCenter, wordWrap = true,
                normal = { textColor = Color.white }
            };
            var matrix = GUI.matrix;
            var color = GUI.color;
            int depth = GUI.depth;
            float scale = Screen.height / 720f, width = Screen.width / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            GUI.depth = -50;
            float w = Mathf.Min(930, width - 90);
            float h = caption.CalcHeight(new GUIContent(line), w);
            var box = new Rect((width - w) / 2, 618 - h, w, h);
            MenuKit.Panel(new Rect(box.x - 18, box.y - 9, w + 36, h + 18), .91f);
            GUI.Label(box, line, caption);
            GUI.depth = depth;
            GUI.color = color;
            GUI.matrix = matrix;
        }
    }
}
