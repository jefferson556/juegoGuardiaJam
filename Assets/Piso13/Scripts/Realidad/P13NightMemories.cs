using Turno0313;
using UnityEngine;

namespace Piso13.Realidad
{
    // Evidence lives on the actual furnishings of floor 12. Only the current
    // fragment is interactive. The notebook keeps the text for later reading.
    public sealed class P13NightMemories
    {
        readonly P13RealidadGame game;
        readonly P13NightJournal journal;
        readonly BoxCollider[] objects;
        readonly Transform slip;
        readonly Vector3 paperStart;
        static readonly string[] objectives = {
            "Recepción · Revisa la impresora",
            "Archivo · Ilumina el archivador",
            "Clausurado · Busca la silla y apaga la linterna"
        };
        static readonly string[] titles = { "Registro de entrada", "La letra de Esteban", "El otro Gabriel" };
        static readonly string[] lines = {
            "La impresora escupió mi ficha. Entré a las 03:13. La firma de salida también es mía, a la misma hora.",
            "Reconocí la letra de Esteban al dorso. «Gabriel se quedó dormido. Voy a seguir al que acaba de salir con sus llaves».",
            "Desde esta silla vi a Esteban seguirme hacia el ascensor. Pero yo seguía sentado. El otro llevaba mi cara."
        };
        static readonly string[] sounds = { "P13_Door_Latch", "P13_Player_Recovery", "freesound_community-dragging-on-floor-82114" };
        public int Count { get; private set; }
        public bool Complete => game.FifthAnomalyReported && game.Gdd.BlackoutCompleted && Count == objects.Length;
        public bool Exploring => game.FifthAnomalyReported && game.Gdd.BlackoutCompleted && game.Access.Floor == 12;
        float lightTime, reading;
        const float RevealTime = 1.6f, ReadTime = 8;
        GUIStyle objective, caption, stamp;
        bool Available => game.Phase == P13RealidadGame.GamePhase.Playing && !game.Access.Travelling &&
            !game.Menus.Paused && !game.Menus.OnTitle && !game.IsPlayerMovementFrozen && !game.IsInLocker &&
            !game.IsPhoneCallActive && !game.CCTV && !game.ShowModal && !game.Gdd.CircuitOpen && (!journal || !journal.Open);

        internal P13NightMemories(P13RealidadGame game, BoxCollider printer, BoxCollider archive, BoxCollider chair)
        {
            this.game = game;
            journal = game.GetComponent<P13NightJournal>();
            objects = new[] { printer, archive, chair };
            slip = printer.transform.Find("Papel");
            if (slip) paperStart = slip.localPosition;
        }

        internal void Reset()
        {
            Count = 0;
            if (slip) slip.localPosition = paperStart;
            lightTime = reading = 0;
        }

        // Stop just short of the prop's solid bounds. Walls and door leaves still occlude it.
        bool Visible(out Vector3 point)
        {
            point = default;
            if (!Exploring || Complete || !objects[Count]) return false;
            var eye = game.View.transform.position;
            var bounds = objects[Count].bounds;
            point = bounds.center;
            var ray = new Ray(eye, point - eye);
            if (!bounds.IntersectRay(ray, out float distance)) return false;
            return game.World.Clear(eye, ray.GetPoint(Mathf.Max(0, distance - .04f)));
        }

        bool Targeted()
        {
            if (!Available || !Visible(out var point)) return false;
            var delta = point - game.View.transform.position;
            return delta.sqrMagnitude < 2.65f * 2.65f && Vector3.Dot(game.View.transform.forward, delta.normalized) > .90f;
        }

        public string Prompt()
        {
            if (!Targeted()) return null;
            if (Count == 0) return "[E] Imprimir ficha de turno";
            if (Count == 1) return game.Flashlight ? "Mantén la luz sobre la firma" : "[F] Iluminar la firma";
            return game.Flashlight ? "[F] Apaga la linterna" : "[E] Recordar las 03:13";
        }

        public bool TryInteract()
        {
            if (!Targeted()) return false;
            if (Count == 0 || (Count == 2 && !game.Flashlight)) Recall();
            return true;
        }

        internal void Tick(float dt)
        {
            if (!Available) { lightTime = 0; return; }
            if (Count == 1 && slip)
                slip.localPosition = Vector3.MoveTowards(slip.localPosition, paperStart + Vector3.back * .17f, .22f * dt);
            reading = Mathf.Max(0, reading - dt);
            if (Count == 1 && game.Flashlight && Targeted())
            {
                lightTime += dt;
                if (lightTime >= RevealTime) Recall();
            }
            else lightTime = 0;
        }

        void Recall()
        {
            int index = Count++;
            lightTime = 0;
            reading = ReadTime;
            game.Audio.Spatial(sounds[index], objects[index].bounds.center, .75f);
            NightJournal.Record("recuerdo-12-" + index, titles[index], "Recuerdos", "Piso 12", lines[index]);
        }

        string Objective()
        {
            if (game.Gdd.Blackout) return P13GddDirector.PowerObjective;
            if (game.EndingSequenceTriggered) return game.EndingPhoneRinging
                ? "Contesta el teléfono de la oficina" : "¡Esteban viene! Corre a la oficina";
            if (!Exploring) return "CAM 03 · Baja al piso 12";
            return Complete ? "Vuelve al piso 13 en el ascensor" : objectives[Count];
        }

        // Same 1152 x 720 canvas as P13RealidadUI. Keep the lower interaction prompt free.
        internal void Draw()
        {
            if (!game.FifthAnomalyReported || !Available) return;
            if (objective == null)
            {
                objective = new GUIStyle(GUI.skin.label) { font = DemoLanguage.Font, fontSize = 16,
                    wordWrap = true, alignment = TextAnchor.MiddleCenter, normal = { textColor = MenuKit.Ink } };
                caption = new GUIStyle(objective) { fontSize = 20 };
                stamp = new GUIStyle(objective) { fontSize = 15, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1,.74f,.44f) } };
            }
            var previous = GUI.color;
            MenuKit.Panel(new Rect(311, 21, 530, 58), .86f);
            string status = game.Gdd.Blackout || game.EndingSequenceTriggered ? "03:13" : DemoLanguage.T("Recuerdos") + "   " + Count + " / 3";
            GUI.Label(new Rect(320, 23, 512, 22), status, stamp);
            GUI.Label(new Rect(318, 42, 516, 34), DemoLanguage.T(Objective()), objective);
            if (Visible(out var point))
            {
                var pos = game.View.WorldToViewportPoint(point);
                if (pos.z > 0 && pos.x > 0 && pos.x < 1 && pos.y > 0 && pos.y < 1)
                {
                    float x = pos.x * 1152, y = (1 - pos.y) * 720;
                    GUI.color = new Color(1,.68f,.26f, .72f + .25f * Mathf.Sin(game.GameTime * 4));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        GUI.DrawTexture(new Rect(x + side * 17, y - 10, 2, 20), Texture2D.whiteTexture);
                        for (int edge = -1; edge <= 1; edge += 2)
                            GUI.DrawTexture(new Rect(x + side * 14 - 3, y + edge * 10, 8, 2), Texture2D.whiteTexture);
                    }
                    if (lightTime > 0) GUI.DrawTexture(new Rect(x - 20, y + 16, 40 * lightTime / RevealTime, 3), Texture2D.whiteTexture);
                }
            }
            if (Exploring && reading > 0)
            {
                int i = Count - 1;
                MenuKit.Panel(new Rect(182, 448, 788, 132), .92f);
                GUI.Label(new Rect(198, 455, 756, 25), "03:13    /    " + DemoLanguage.T(titles[i]), stamp);
                GUI.Label(new Rect(204, 482, 744, 90), DemoLanguage.Narrative(lines[i]), caption);
            }
            GUI.color = previous;
        }
    }
}
