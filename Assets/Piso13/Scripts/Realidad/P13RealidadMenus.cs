using Turno0313;
using UnityEngine;

namespace Piso13.Realidad
{
    /// <summary>
    /// Menús de la escena Realidad con el mismo estilo que el resto del juego (MenuKit):
    /// - Pausa con Esc / Start (no mientras están las cámaras o la advertencia en pantalla).
    /// - Pantalla de "Fin del turno" cuando el guardia te atrapa.
    /// También agrega el despertar al empezar (WakeUpFade) y el final con créditos (P13RealidadEnding).
    /// Corre antes que P13RealidadGame, para que el Esc que abre la pausa no llegue también al juego.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public sealed class P13RealidadMenus : MonoBehaviour
    {
        public P13RealidadGame Game;
        public bool Paused { get; private set; }
        // Créditos al reportar todas las anomalías reales.
        public P13RealidadEnding Ending { get; private set; }

        MenuKit kit;
        bool wasLost, resumeNextFrame, onTitle, confirmNew;
        public bool OnTitle => onTitle;
        public MenuKit Kit => kit;

        bool Lost => Game != null && Game.Phase == P13RealidadGame.GamePhase.Lost;

        void Awake()
        {
            kit = new MenuKit(gameObject);
            // El guardia despierta: la escena empieza con los ojos cerrados y se abren (viene del final del acto 2).
            gameObject.AddComponent<WakeUpFade>();
        }

        // En Start, porque P13RealidadGame asigna Game después de crear este componente.
        void Start()
        {
            Ending = gameObject.AddComponent<P13RealidadEnding>();
            Ending.Game = Game;
        }

        void OnDestroy()
        {
            kit.Dispose();
            if (Paused)
            {
                Time.timeScale = 1;
                AudioListener.pause = false;
            }
        }

        void Update()
        {
            if (Game && Game.Gdd && Game.Gdd.ConsumedInput) return;
            kit.Tick();
            if (kit.HandleOptionsBack()) return;
            if (onTitle)
            {
                if (confirmNew && MenuKit.BackPressed()) { confirmNew = false; kit.Reset(); }
                else kit.Navigate();
                return;
            }
            if (Game == null || (Ending != null && Ending.Running))
                return;

            // El juego vuelve un frame después de cerrar la pausa, para que la A / Enter que eligió "Continuar"
            // no abra también una puerta.
            if (resumeNextFrame)
            {
                resumeNextFrame = false;
                Game.enabled = true;
            }

            if (Lost != wasLost)
            {
                wasLost = Lost;
                kit.Reset();
            }

            if (Lost)
            {
                kit.Navigate();
                return;
            }

            if (Paused)
            {
                if (MenuKit.BackPressed())
                    SetPaused(false);
                else
                    kit.Navigate();
                return;
            }

            if (MenuKit.PausePressed() && Game.Phase == P13RealidadGame.GamePhase.Playing && !Game.CCTV && !Game.ShowModal)
                SetPaused(true);
        }

        public void SetPaused(bool paused)
        {
            if (Paused == paused || Game == null)
                return;
            Paused = paused;
            kit.Reset();
            Time.timeScale = paused ? 0 : 1;
            AudioListener.pause = paused;
            // Sin Update el juego no lee el ratón, el teclado ni el mando mientras está en pausa.
            if (paused)
                Game.enabled = false;
            else
                resumeNextFrame = true;
            if (Game.Enemy != null)
                Game.Enemy.Pause(paused);
            Game.CursorLock(!paused);
        }

        void MainMenu() => ShowTitle();
        public void ShowTitle()
        {
            SetPaused(true); onTitle = true; resumeNextFrame = false;
            Game.enabled = false; Game.CursorLock(false); kit.Reset(); kit.Music(true);
        }
        public void ContinueDemo()
        {
            if (!onTitle || Lost) return;
            onTitle = false; kit.Music(false); SetPaused(false);
        }
        void NewDemo()
        {
            GameMenus.StartOnNextLoad = true; Time.timeScale = 1; AudioListener.pause = false;
            UnityEngine.SceneManagement.SceneManager.LoadScene(MenuKit.TitleScene);
        }

        void OnGUI()
        {
            if (Game == null || (!Paused && !Lost && !onTitle))
                return;
            GUI.depth = -40;
            kit.Begin();
            if (kit.OptionsOpen) kit.OptionsScreen();
            else if (onTitle)
            {
                if (confirmNew)
                {
                    kit.Shade(1); float x = (kit.Width - 500) / 2;
                    kit.Heading(new Rect(x, 230, 500, 80), "¿Iniciar de nuevo la demo?");
                    kit.Text(new Rect(x, 310, 500, 60), "Se perderá el progreso de esta sesión.");
                    kit.Button(new Rect(x, 405, 240, 48), "Cancelar", () => { confirmNew = false; kit.Reset(); });
                    kit.Button(new Rect(x + 260, 405, 240, 48), "Iniciar demo", NewDemo, selected: true);
                }
                else kit.DemoTitle(!Lost, () => { confirmNew = true; kit.Reset(); }, ContinueDemo);
            }
            else if (Lost) EndScreen();
            else
                kit.PauseScreen(() => SetPaused(false), MainMenu);
            kit.End();
        }

        void EndScreen()
        {
            kit.Shade(.94f);
            float x = (kit.Width - 840) / 2;
            kit.Title(new Rect(x, 160, 840, 130), "FIN DEL TURNO");
            kit.Text(new Rect(x + 5, 335, 800, 75), "El guardia te ha encontrado.");
            kit.Button(new Rect(x + 5, 430, 420, 50), "Reintentar", Game.RestartSession);
            kit.Button(new Rect(x + 5, 495, 420, 50), "Menú principal", Game.LoadMainMenu);
        }
    }
}
