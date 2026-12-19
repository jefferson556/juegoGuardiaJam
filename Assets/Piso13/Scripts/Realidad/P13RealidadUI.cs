using System;
using System.Collections.Generic;
using UnityEngine;

namespace Piso13.Realidad
{
    public sealed class P13RealidadUI : MonoBehaviour
    {
        public P13RealidadGame Game;
        [Tooltip("Cuando está activo (gestionado automáticamente por HUDController), oculta HUD/Modal de OnGUI conservando CCTV y Fin de Demo.")]
        public bool UseModernUGUI = false;

        const float Width = 1152f;
        const float Height = 720f;

        GUIStyle title, heading, body, small, button, warningTitle, modalBody, promptStyle, realityLabelStyle;
        Color ink = new Color(0.9f, 0.96f, 0.94f);
        Color warningRed = new Color(1f, 0.28f, 0.28f);
        Color teal = new Color(0.24f, 0.75f, 0.68f);
        Color amber = new Color(0.95f, 0.76f, 0.22f);

        void Styles()
        {
            if (title != null) return;

            title = new GUIStyle(GUI.skin.label)
            {
                fontSize = 44,
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter
            };
            title.normal.textColor = ink;

            warningTitle = new GUIStyle(title)
            {
                fontSize = 32,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            warningTitle.normal.textColor = warningRed;

            heading = new GUIStyle(title)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperLeft
            };
            heading.normal.textColor = ink;

            body = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                wordWrap = true
            };
            body.normal.textColor = ink;

            modalBody = new GUIStyle(body)
            {
                fontSize = 18,
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter
            };
            modalBody.normal.textColor = new Color(0.92f, 0.95f, 0.94f);

            small = new GUIStyle(body)
            {
                fontSize = 14
            };
            small.normal.textColor = new Color(0.72f, 0.82f, 0.8f);

            button = new GUIStyle(GUI.skin.button)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            promptStyle = new GUIStyle(body)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            promptStyle.normal.textColor = ink;

            realityLabelStyle = new GUIStyle(small)
            {
                fontStyle = FontStyle.Bold
            };
        }

        void OnGUI()
        {
            if (Game == null || (Game.Gdd && Game.Gdd.CircuitOpen)) return;
            Styles();

            // Matriz virtual responsiva 1152x720
            GUI.matrix = Matrix4x4.Scale(new Vector3(Screen.width / Width, Screen.height / Height, 1));

            if (Game.Access != null && Game.Access.Travelling)
            {
                Panel(new Rect(0, 0, Width, Height), Game.Access.Fade);
                if (Game.Access.Fade > .9f)
                    GUI.Label(new Rect(0, Height / 2 - 30, Width, 60), "PISO " + Game.Access.Destination, title);
                return;
            }

            if (Game.Phase == P13RealidadGame.GamePhase.DemoEnded)
            {
                DemoEndedScreen();
                return;
            }

            if (Game.Phase == P13RealidadGame.GamePhase.Capture)
            {
                // Velo oscuro sutil durante la animación de captura / jumpscare
                Panel(new Rect(0, 0, Width, Height), 0.08f);
                return;
            }

            if (Game.Phase == P13RealidadGame.GamePhase.Lost)
            {
                // La pantalla de fin de turno la dibuja P13RealidadMenus (mismo estilo que los demás menús)
                return;
            }

            Game.Access?.Memories.Draw();

            if (Game.CCTV)
            {
                CamerasView();
                return;
            }

            // Si la nueva UI uGUI/TextMeshPro está activa, omite HUD y Modal de OnGUI conservando CCTV, Capture y DemoEnded
            if (UseModernUGUI) return;

            // HUD de Juego
            HUD();

            // Ventana Modal a los 30 Segundos
            if (Game.ShowModal)
            {
                ModalWindow();
            }
        }

        static void Panel(Rect r, float alpha, Color? tint = null)
        {
            var old = GUI.color;
            GUI.color = tint ?? new Color(0.015f, 0.025f, 0.03f, alpha);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        void HUD()
        {
            // Retícula central
            GUI.Label(new Rect(Width / 2 - 4, Height / 2 - 10, 20, 20), "·", body);

            // Prompt de interacción / reporte en pantalla (centrado bajo la retícula)
            if (!string.IsNullOrEmpty(Game.CurrentInteractionPrompt))
            {
                var promptRect = new Rect(Width / 2 - 425, Height / 2 + 25, 850, 38);
                Panel(promptRect, 0.90f, new Color(0.04f, 0.08f, 0.10f, 0.92f));
                // [E] / [R] se muestran como la tecla o el botón del mando en uso (InputPrompts)
                Turno0313.InputPrompts.Label(promptRect, Turno0313.InputPrompts.FromKeys(Game.CurrentInteractionPrompt), promptStyle);
            }

            // 1. Panel Superior Izquierdo: Reloj y Estado
            var ending = Game.Menus != null ? Game.Menus.Ending : null;
            bool showAnomalies = ending != null;
            Panel(new Rect(22, 18, 300, showAnomalies ? 75 : 55), 0.78f);
            int hour = (Game.Minute / 60) % 24;
            int minute = Game.Minute % 60;
            GUI.Label(new Rect(37, 26, 280, 28), string.Format("{0:00}:{1:00} AM  ·  PISO {2}", hour, minute, Game.Access.Floor), heading);
            if (showAnomalies)
            {
                GUI.Label(new Rect(37, 57, 280, 26), "Anomalías " + ending.Found + "/" + ending.Total, small);
            }

            // 2. Barra de Realidad (Aparece únicamente tras cerrar la ventana emergente de alerta)
            if (Game.ModalDismissed)
            {
                Panel(new Rect(340, 18, 580, 75), 0.85f);
                float r = Mathf.Clamp(Game.Reality, 0, 100);
                Color barColor = r > 50f ? teal : r > 25f ? amber : warningRed;

                string realityStatus;
                if (r > 50f)
                {
                    realityStatus = $"REALIDAD:  {Mathf.CeilToInt(r)}%";
                }
                else if (r > 25f)
                {
                    realityStatus = $"REALIDAD DISTORSIONÁNDOSE PELIGRO:  {Mathf.CeilToInt(r)}%";
                }
                else
                {
                    realityStatus = $"LA DISTORSIÓN DE LA REALIDAD ES INMINENTE:  {Mathf.CeilToInt(r)}%";
                }

                realityLabelStyle.normal.textColor = barColor;
                GUI.Label(new Rect(355, 26, 550, 26), realityStatus, realityLabelStyle);

                // Barra de fondo
                Panel(new Rect(355, 54, 550, 22), 0.9f, new Color(0.08f, 0.12f, 0.14f, 1f));
                // Barra de progreso rellena
                Panel(new Rect(357, 56, (546 * (r / 100f)), 18), 1f, barColor);
            }

            // 3. Panel Inferior: Objetivos e Instrucciones
            Panel(new Rect(22, 598, 980, 102), 0.78f);

            // Texto de Objetivo Dinámico
            string objectiveText = !Game.ModalDismissed 
                ? "Algo no parece normal, busca lo que no encaja. Recuerda revisar las cámaras de vez en cuando si no encuentras nada raro."
                : "Busca lo que no encaja, él se ha empezado a mover, si no te das prisa te encontrará.";

            GUI.Label(new Rect(37, 608, 950, 44), objectiveText, body);

            // Controles: teclas o botones del mando en uso (InputPrompts)
            string controlsText = Game.IsPlayerAtCCTVStation()
                ? "{Interact} puerta  ·  {Report} reportar anomalía  ·  {Cameras} CCTV  ·  {Flashlight} linterna  ·  {Crouch} agacharse  ·  {Pause} pausa"
                : "{Interact} puerta  ·  {Report} reportar anomalía  ·  {Flashlight} linterna  ·  {Crouch} agacharse  ·  {Pause} pausa";
            Turno0313.InputPrompts.Label(new Rect(37, 660, 950, 28), controlsText, small);

            // Mensajes temporales si los hay (Toast centrado y destacado)
            if (!string.IsNullOrEmpty(Game.NotificationMessage))
            {
                bool isSuccess = Game.NotificationMessage.Contains("ANOMALÍA ENCONTRADA");
                bool isWarning = Game.NotificationMessage.Contains("FALSA ALARMA") || Game.NotificationMessage.Contains("demasiado lejos");
                Color bannerTint = isSuccess 
                    ? new Color(0.12f, 0.45f, 0.35f, 0.94f) 
                    : isWarning 
                        ? new Color(0.50f, 0.14f, 0.14f, 0.94f) 
                        : new Color(0.15f, 0.22f, 0.28f, 0.94f);

                Rect notifRect = new Rect(Width / 2 - 330, 108, 660, 42);
                Panel(notifRect, 0.94f, bannerTint);
                Turno0313.InputPrompts.Label(new Rect(notifRect.x + 10, notifRect.y + 7, notifRect.width - 20, 28), Turno0313.InputPrompts.FromKeys(Game.NotificationMessage), modalBody);
            }
        }

        void ModalWindow()
        {
            // Fondo oscuro atenuado
            Panel(new Rect(0, 0, Width, Height), 0.78f);

            // Cuadro de diálogo central
            Rect dialogRect = new Rect(176, 135, 800, 440);
            Panel(dialogRect, 0.97f, new Color(0.03f, 0.05f, 0.06f, 0.98f));

            // Borde superior decorativo rojo
            Panel(new Rect(dialogRect.x, dialogRect.y, dialogRect.width, 4), 1f, warningRed);

            // Título
            GUI.Label(new Rect(dialogRect.x + 20, dialogRect.y + 24, dialogRect.width - 40, 40), "ADVERTENCIA", warningTitle);

            // Mensaje requerido
            string msg = "Algo no encaja en este piso...\n" +
                         "Recorre las habitaciones, observa cada detalle y reporta cualquier objeto, cambio o presencia que te parezca sospechosa.\n\n" +
                         "Pero ten cuidado... no todo lo extraño es una anomalía.\n" +
                         "Encuentra lo que está fuera de lugar antes de que eso te encuentre a ti.";
            GUI.Label(new Rect(dialogRect.x + 40, dialogRect.y + 75, dialogRect.width - 80, 240), msg, modalBody);

            // Botón interactivo de cierre
            var oldBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.25f, 0.45f, 0.42f);
            if (GUI.Button(new Rect(Width / 2 - 130, dialogRect.y + 330, 260, 48), "CONTINUAR", button))
            {
                Game.DismissModal();
            }
            GUI.backgroundColor = oldBg;

            Turno0313.InputPrompts.Label(new Rect(Width / 2 - 250, dialogRect.y + 390, 500, 25),
                Turno0313.InputPrompts.Pick("Pulsa CONTINUAR, {Interact} o [Espacio] para seguir", "Pulsa {Confirm} para seguir"), small);
        }

        void CamerasView()
        {
            var cameras = Game.Data?.cameras;
            if (cameras == null || cameras.Length == 0) return;

            int camIdx = Mathf.Clamp(Game.CameraIndex, 0, cameras.Length - 1);
            var currentCam = cameras[camIdx];

            // Líneas de estática
            float interference = Game.Enemy != null && Game.Enemy.gameObject.activeInHierarchy ? Game.Enemy.Interference(currentCam.position) : 0f;
            if (interference > 0.05f)
            {
                var old = GUI.color;
                GUI.color = new Color(0.6f, 0.8f, 0.7f, interference * 0.25f);
                for (int y = 0; y < 720; y += 8)
                {
                    GUI.DrawTexture(new Rect(0, y + (Time.frameCount % 4), Width, 2), Texture2D.whiteTexture);
                }
                GUI.color = old;
            }

            // Nombre de la cámara activa
            Panel(new Rect(30, 25, 520, 50), 0.8f);
            GUI.Label(new Rect(45, 33, 490, 36), "● REC  ·  " + currentCam.name, heading);

            // Botones de selección CAM 01 a CAM 09
            for (int i = 0; i < 9 && i < cameras.Length; i++)
            {
                int index = i;
                bool selected = i == Game.CameraIndex;
                var oldBg = GUI.backgroundColor;
                GUI.backgroundColor = selected ? new Color(0.3f, 0.6f, 0.5f) : new Color(0.1f, 0.15f, 0.16f);

                if (GUI.Button(new Rect(30 + i * 123, 636, 115, 47), "CAM " + (i + 1).ToString("00"), button))
                {
                    Game.SelectCamera(index);
                }
                GUI.backgroundColor = oldBg;
            }

            // Indicador inferior
            Panel(new Rect(30, 590, 800, 36), 0.75f);
            Turno0313.InputPrompts.Label(new Rect(45, 596, 770, 26), "{Shoulders} cambiar cámara  ·  {Look} orientar  ·  {Cameras} o {Back} salir de CCTV", small);

            // Prompt de reporte de anomalía en CCTV (ej. CAM 06 con la Persona Elegante)
            if (!string.IsNullOrEmpty(Game.CurrentInteractionPrompt))
            {
                var promptRect = new Rect(Width / 2 - 275, 530, 550, 42);
                Panel(promptRect, 0.92f, new Color(0.40f, 0.08f, 0.08f, 0.92f));
                Turno0313.InputPrompts.Label(promptRect, Turno0313.InputPrompts.FromKeys(Game.CurrentInteractionPrompt), body);
            }
        }

        void DemoEndedScreen()
        {
            // Forzar permanentemente el cursor desbloqueado y visible
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // 1. Pantalla total e inmediatamente negra
            var oldColor = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Width, Height), Texture2D.whiteTexture);
            GUI.color = oldColor;

            // 2. Estilos para la tipografía final
            GUIStyle companyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            companyStyle.normal.textColor = new Color(0.68f, 0.72f, 0.74f);

            GUIStyle titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 44,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            titleStyle.normal.textColor = warningRed;

            GUIStyle quoteStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Italic,
                alignment = TextAnchor.MiddleCenter
            };
            quoteStyle.normal.textColor = new Color(0.92f, 0.94f, 0.94f);

            GUIStyle endStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            endStyle.normal.textColor = new Color(0.55f, 0.78f, 0.72f);

            // Textos requeridos
            companyStyle.font = quoteStyle.font = endStyle.font = Turno0313.DemoLanguage.Font;
            GUI.Label(new Rect(0, 160, Width, 32), Turno0313.DemoLanguage.T("NEXORAGAMES PRESENTA"), companyStyle);
            GUI.Label(new Rect(0, 210, Width, 65), "PISO 13", titleStyle);
            GUI.Label(new Rect(0, 310, Width, 40), Turno0313.DemoLanguage.Narrative("«Nunca estuviste despierto o si ?»"), quoteStyle);
            GUI.Label(new Rect(0, 380, Width, 35), Turno0313.DemoLanguage.T("FIN DE LA DEMO"), endStyle);

            var credit = new GUIStyle(endStyle) { fontSize = 15, fontStyle = FontStyle.Normal };
            GUI.Label(new Rect(0, 570, Width, 30), Turno0313.CreditsRoll.ChaseMusic, credit);

            // 3. Botón para volver al menú principal
            GUIStyle btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            bool keyPressed = false;
#if ENABLE_INPUT_SYSTEM
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                keyPressed = true;
#endif
            try
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape))
                    keyPressed = true;
            }
            catch {}

            var oldBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.18f, 0.28f, 0.26f);
            btnStyle.font = Turno0313.DemoLanguage.Font;
            if (GUI.Button(new Rect(Width * 0.5f - 160, 480, 320, 52), Turno0313.DemoLanguage.T("Volver al menú principal"), btnStyle) || keyPressed)
            {
                if (Game != null)
                {
                    Game.BackToMenuFromEnding();
                }
                else
                {
                    AudioListener.pause = false;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    UnityEngine.SceneManagement.SceneManager.LoadScene(Turno0313.MenuKit.TitleScene);
                }
            }
            GUI.backgroundColor = oldBg;
        }
    }
}
