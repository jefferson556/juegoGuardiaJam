using Turno0313;
using UnityEngine;

namespace Piso13.Realidad
{
    // Reader only. Reports are recorded at their successful report methods, never by detection.
    public sealed class P13NightJournal : MonoBehaviour
    {
        public P13RealidadGame Game;
        public bool Open { get; private set; }
        readonly NightJournalView view = new NightJournalView();
        bool Available => Game && Game.Phase == P13RealidadGame.GamePhase.Playing &&
            Game.Access?.Travelling != true && !Game.CCTV && !Game.ShowModal && !Game.IsPhoneCallActive && !Game.EndingSequenceTriggered &&
            !(Game.Gdd && Game.Gdd.CircuitOpen) &&
            !(Game.Menus && (Game.Menus.Paused || Game.Menus.OnTitle));
        void Update()
        {
            if (!Available) { Open = false; return; }
            if (GameInput.Notes.WasPressedThisFrame()) { Open = !Open; if (Open) view.Latest(); }
            if (Open) view.Tick();
        }
        void OnGUI() { if (Open && Available) view.Draw(); }
    }
}
