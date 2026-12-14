using System;
using System.Collections.Generic;
using UnityEngine;

namespace Turno0313
{
    // Session history survives scene changes and night resets. Only a new game clears it.
    public static class NightJournal
    {
        public sealed class Entry
        {
            public readonly int Night;
            public readonly string Id, Chapter, Time, Title, Text, Source;
            internal Entry(int night, string id, string chapter, string time, string title, string text, string source)
            { Night = night; Id = id; Chapter = chapter; Time = time; Title = title; Text = text; Source = source; }
        }

        static readonly List<Entry> entries = new List<Entry>();
        static readonly HashSet<string> recorded = new HashSet<string>();
        static readonly IReadOnlyList<Entry> view = entries.AsReadOnly();
        public static IReadOnlyList<Entry> Entries => view;
        public static int CurrentNight { get; private set; } = 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void NewGame() { entries.Clear(); recorded.Clear(); CurrentNight = 1; }
        public static void SetNight(int night) => CurrentNight = Mathf.Max(CurrentNight, night);

        public static bool Record(string id, string title, string chapter, string source, string description = null)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            if (NightCycle.Instance) SetNight(NightCycle.Instance.Night);
            string key = CurrentNight + "|" + chapter + "|" + id;
            if (!recorded.Add(key)) return false;
            entries.Add(new Entry(CurrentNight, id, chapter, NightClock.Instance ? NightClock.Instance.Display : "Turno nocturno",
                title, Describe(title, description), source));
            return true;
        }

        public static void Record(Anomaly anomaly, ReportSource source, GameAct act)
        {
            if (!anomaly) return;
            // The hierarchy path separates distinct objects that happen to share a display name.
            string id = anomaly.name;
            for (var p = anomaly.transform.parent; p; p = p.parent) id = p.name + "/" + id;
            Record(id, anomaly.DisplayName, act == GameAct.Dream ? "Sueño" : "Vigilancia",
                source == ReportSource.Camera ? "Cámara de seguridad" : "Observación directa");
        }

        public static bool RecordReality(string id, string description = null) =>
            Record(id, id, "Realidad", "Observación directa", description);

        static string Describe(string title, string fallback)
        {
            string key = title.ToLowerInvariant();
            if (key.Contains("silla")) return "La silla cambió de sitio sin que nadie la tocara. Dejé constancia de su movimiento.";
            if (key.Contains("pentagrama")) return "El reloj mostraba un pentagrama. Reporté la alteración antes de continuar la ronda.";
            if (key.Contains("reloj")) return "El reloj permanecía detenido en las 03:13. Su hora no coincidía con el paso del tiempo.";
            if (key.Contains("taza")) return "La taza seguía llena. Registré el comportamiento extraño del café.";
            if (key.Contains("retrato")) return "La figura del retrato cambió de pose. El cuadro ya no era como lo había visto antes.";
            if (key.Contains("ascensor")) return "El indicador del ascensor mostraba un piso que no correspondía. Anoté la alteración del número.";
            if (key.Contains("salida")) return "El cartel de SALIDA apuntaba hacia una pared. La señal no conducía a una salida.";
            if (key.Contains("puerta")) return "Apareció una puerta donde antes había una pared. Reporté el cambio en el pasillo.";
            if (key.Contains("máscara") || key.Contains("mascara")) return "Encontré la máscara Diablo Huma. Apagué la linterna y pude reportar su aparición.";
            if (key.Contains("elegante")) return "Un sujeto apareció en la sala de servidores. Reporté su presencia antes de que desapareciera.";
            if (key.Contains("químico") || key.Contains("quimico") || key.Contains("maniquí") || key.Contains("maniqui")) return "El maniquí químico comenzó a emitir un humo verde anómalo tras colocar los objetos. Reporté la 5.ª anomalía.";
            if (key.Contains("persona") && key.Contains("mara")) return "Una persona aparecía en una cámara de seguridad. Registré su presencia en el monitor.";
            return string.IsNullOrWhiteSpace(fallback) ? "Observé una alteración en este objeto y la reporté durante la ronda." : fallback;
        }
    }
}
