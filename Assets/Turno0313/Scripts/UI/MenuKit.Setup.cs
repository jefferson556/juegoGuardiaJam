using System;
using UnityEngine;

namespace Turno0313
{
    public sealed partial class MenuKit
    {
        static readonly string[] profiles = { "Automático", "Auriculares", "Altavoces", "Portátil / TV", "Envolvente" };

        void Languages(float x, float w, float y)
        {
            var s = DemoSettings.Current;
            var names = DemoLanguage.Names;
            Action<int> language = d => { s.language = (s.language + d + names.Length) % names.Length; s.Save(); };
            Button(new Rect(x, y, w, 41), "‹   " + DemoLanguage.T("Idioma del juego") + "    ·    " + names[s.language] + "   ›",
                () => language(1), language, literal: true);
            Action toggle = () => { s.subtitles = !s.subtitles; s.Save(); };
            Button(new Rect(x, y + 48, w, 36), DemoLanguage.T("Subtítulos") + "    ·    " + DemoLanguage.T(s.subtitles ? "Sí" : "No"), toggle, d => toggle());
            Text(new Rect(x, y + 94, w, 32), "Idioma de los subtítulos");
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                var rect = new Rect(x + (w + 6) / 4 * (i % 4), y + 130 + 43 * (i / 4), (w + 6) / 4 - 6, 37);
                Button(rect, names[i], () => { s.subtitleLanguage = index; s.subtitles = true; s.Save(); },
                    selected: s.subtitles && DemoLanguage.SubtitleIndex == index, literal: true);
            }
            string sample = s.subtitles ? DemoLanguage.Speech("Elena", DemoLanguage.Line("elena", 0)) : DemoLanguage.T("Subtítulos desactivados");
            GUI.Label(new Rect(x, y + 218, w, 38), sample, body);
        }

        void SoundProfile(Rect rect)
        {
            var s = DemoSettings.Current;
            var mode = AudioSettings.driverCapabilities;
            string detected = mode == AudioSpeakerMode.Mode5point1 ? "5.1" : mode == AudioSpeakerMode.Mode7point1 ? "7.1" : mode == AudioSpeakerMode.Stereo ? DemoLanguage.T("Estéreo") : mode.ToString();
            Action<int> adjust = d => { s.audioProfile = (s.audioProfile + profiles.Length + d) % profiles.Length; s.Save(); };
            Button(rect, DemoLanguage.T("Mezcla") + "   ·   " + DemoLanguage.T(profiles[s.audioProfile]) + "   (" + detected + ")", () => adjust(1), adjust);
        }

        void BrightnessGuide(Rect rect)
        {
            float gain = Mathf.Pow(2, DemoSettings.Current.brightness * 4);
            for (int i = 0; i < 10; i++)
            {
                float value = Mathf.Clamp01(i / 9f * gain);
                GUI.color = FillColor(new Color(value, value, value));
                GUI.DrawTexture(new Rect(rect.x + rect.width * i / 10, rect.y, rect.width / 10 - 2, rect.height), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
        }

        public void InitialSetup()
        {
            var s = DemoSettings.Current;
            Shade(.96f);
            float w = Mathf.Min(790, Width - 70), x = (Width - w) / 2;
            Small(new Rect(x, 29, w, 26), "P I S O    1 3     /     C E N T R U M");
            Heading(new Rect(x, 55, w, 45), "Configuración inicial");
            GUI.color = FillColor(Accent);
            GUI.DrawTexture(new Rect(x, 99, w, 2), Texture2D.whiteTexture);
            GUI.color = Color.white;
            Languages(x, w, 119);
            BrightnessGuide(new Rect(x, 383, w, 32));
            Small(new Rect(x, 422, w, 26), "Ajusta el brillo hasta distinguir apenas el segundo recuadro.");
            OptionSlider(new Rect(x, 455, w, 39), "Brillo", s.brightness, -.15f, .15f, v => { s.brightness = v; s.Save(); }, true);
            SoundProfile(new Rect(x, 517, w * .64f, 41));
            Button(new Rect(x + w * .65f, 517, w * .35f, 41), "Probar sonido", DemoSettingsRuntime.Preview);
            Small(new Rect(x, 574, w, 42), "Puedes cambiar estos ajustes en Opciones.");
            Button(new Rect(x, 622, w, 51), "Guardar y continuar", () => {
                s.setupCompleted = true;
                s.Save();
                DemoSettingsRuntime.StopPreview();
                Reset();
            }, selected: true);
        }
    }
}
