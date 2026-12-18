using System;
using System.IO;
using System.Linq;
using Piso13.Realidad;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Piso13.Editor
{
    // Unity -batchmode -executeMethod Piso13.Editor.EstebanAudioChecks.Run
    [InitializeOnLoad]
    public static class EstebanAudioChecks
    {
        const string Key = "Piso13.EstebanAudioChecks";
        const string Report = "BuildChecks/Esteban/PlayMode.txt";
        static int stage, frame;
        static double started;
        static float since, fullVolume, lightBase, lowest = 1, beforeLocker, pausedAt;
        static Light lamp;
        static AudioSource entrance, track;
        static AudioLowPassFilter filter;
        static P13LockerHidingSpot locker;
        static string error;

        static EstebanAudioChecks()
        {
            EditorApplication.delayCall += () => {
                if (!SessionState.GetBool(Key, false)) return;
                started = EditorApplication.timeSinceStartup;
                EditorApplication.update += Tick;
                Application.logMessageReceived += Log;
            };
        }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Sólo en batchmode");
            Directory.CreateDirectory("BuildChecks/Esteban");
            File.WriteAllText(Report, "Unity " + Application.unityVersion + " · Piso13 Realidad\n");
            EditorSceneManager.OpenScene("Assets/Piso13/Scenes/Piso13 Realidad.unity");
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }

        static void Log(string message, string trace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                error ??= message + "\n" + trace;
        }

        static void Check(bool ok, string label)
        {
            if (!ok) throw new Exception(label);
            File.AppendAllText(Report, "PASS " + label + "\n");
        }

        static void Tick()
        {
            try
            {
                if (error != null) throw new Exception(error);
                if (EditorApplication.timeSinceStartup - started > 180) throw new TimeoutException();
                if (!EditorApplication.isPlaying || frame == Time.frameCount) return;
                frame = Time.frameCount;
                var g = P13RealidadGame.Instance;
                if (!g || g.GetComponent<Turno0313.WakeUpFade>()) return;
                float elapsed = Time.unscaledTime - since;
                var e = g.Enemy;
                switch (stage)
                {
                    case 0:
                        var sources = g.Audio.GetComponentsInChildren<AudioSource>();
                        entrance = sources.Single(a=>a.clip && a.clip.name=="Esteban_Muestra_pasillo");
                        track = sources.Single(a=>a.clip && a.clip.name=="ItsTimeToRun");
                        filter = track.GetComponent<AudioLowPassFilter>();
                        Check(!entrance.loop && Mathf.Abs(entrance.clip.length-9.9f)<.01f && entrance.clip.channels==1,"Muestra mono completa");
                        Check(track.loop && track.clip.channels==2 && track.clip.length>10 && filter,"Música estéreo en bucle con filtro propio");
                        Check(entrance.outputAudioMixerGroup.name=="Effects" && track.outputAudioMixerGroup.name=="Music","Canales de efectos y música");
                        Check(!track.isPlaying && !entrance.isPlaying,"Inicio silencioso");
                        lamp = g.World.Lights.First(l=>l && l.isActiveAndEnabled && l.intensity>.01f);
                        lightBase = lamp.intensity;
                        g.DisableEnemyForTesting = false;
                        g.DismissModal();
                        // Fijar los estados del guardia para aislar la mezcla de la aleatoriedad de la patrulla.
                        e.Pause(true);
                        break;
                    case 1:
                        lowest = Mathf.Min(lowest, lamp.intensity/lightBase);
                        if (elapsed<1.1f) return;
                        Check(entrance.isPlaying && entrance.time>.1f && !track.isPlaying,"Aparición con patrulla sin música");
                        Check(lowest<.8f && Mathf.Approximately(lamp.intensity,lightBase),$"Luz ambiental recuperada (mínimo {lowest:P0})");
                        lowest = 1;
                        e.State = RealidadEnemyState.Hunting;
                        e.SeesPlayer = true;
                        break;
                    case 2:
                        if (elapsed<.6f) return;
                        fullVolume = track.volume;
                        Check(track.isPlaying && fullVolume>.1f && !filter.enabled,"Persecución a volumen normal");
                        locker = UnityEngine.Object.FindObjectsByType<P13LockerHidingSpot>(FindObjectsInactive.Exclude)
                            .OrderBy(l=>(l.transform.position-g.PlayerPosition).sqrMagnitude).First();
                        beforeLocker = track.time;
                        e.SeesPlayer = false;
                        locker.ToggleLocker(g);
                        break;
                    case 3:
                        if (locker.IsTransitioning) return;
                        Check(g.IsInLocker && locker.IsOccupied,"Entrada real en "+locker.name);
                        e.State = RealidadEnemyState.Investigating;
                        break;
                    case 4:
                        if (elapsed<.6f) return;
                        Check(track.isPlaying && track.time>beforeLocker && track.volume<fullVolume*.31f && track.volume>0,
                            $"Continúa amortiguada ({track.volume/fullVolume:P0}) al perder de vista a Gabriel");
                        Check(filter.enabled && filter.cutoffFrequency<900 && filter.cutoffFrequency>800,"Paso bajo de 850 Hz");
                        pausedAt = track.time;
                        g.Menus.SetPaused(true);
                        break;
                    case 5:
                        if (elapsed<.35f) return;
                        Check(Mathf.Abs(track.time-pausedAt)<.15f,"Pausa sin avance de pista");
                        g.Menus.SetPaused(false);
                        e.Pause(true);
                        break;
                    case 6:
                        lowest = Mathf.Min(lowest,lamp.intensity/lightBase);
                        if (entrance.isPlaying && entrance.time<7.7f) return;
                        Check(lowest<.85f,"Parpadeo sincronizado con golpes de la muestra");
                        Check(track.isPlaying && filter.enabled,"El casillero sigue amortiguando tras la pausa");
                        locker.ToggleLocker(g);
                        e.State = RealidadEnemyState.Hunting;
                        break;
                    case 7:
                        if (locker.IsTransitioning) return;
                        Check(!g.IsInLocker,"Salida del casillero");
                        e.SeesPlayer = true;
                        break;
                    case 8:
                        if (elapsed<.6f) return;
                        Check(!filter.enabled && Mathf.Approximately(track.volume,fullVolume) && track.time>pausedAt,"Recupera la mezcla sin reiniciar");
                        e.State = RealidadEnemyState.Patrolling;
                        e.SeesPlayer = false;
                        break;
                    case 9:
                        if (elapsed<.32f) return;
                        Check(track.volume>0 && track.volume<fullVolume,"Fundido al dejar la persecución");
                        break;
                    case 10:
                        if (elapsed<1.2f) return;
                        Check(!track.isPlaying && !entrance.isPlaying,"Patrulla sin música residual");
                        e.State = RealidadEnemyState.Hunting;
                        break;
                    case 11:
                        if (elapsed<.5f) return;
                        Check(track.isPlaying,"Segunda persecución");
                        g.DisableEnemyForTesting = true;
                        break;
                    case 12:
                        if (elapsed<.2f) return;
                        Check(!e.gameObject.activeSelf && !track.isPlaying && !entrance.isPlaying,"Desaparición sin sonido residual");
                        g.DisableEnemyForTesting = false;
                        g.SpawnEnemy();
                        e.Pause(true);
                        e.State = RealidadEnemyState.Hunting;
                        break;
                    case 13:
                        if (elapsed<.45f) return;
                        Check(entrance.isPlaying && track.isPlaying,"Reaparición y persecución");
                        g.PlayerPosition = new Vector3(30,.8f,-5);
                        break;
                    case 14:
                        if (elapsed<.2f) return;
                        Check(!entrance.isPlaying && !track.isPlaying,"Sin persecución en piso 12");
                        g.RestartSession();
                        break;
                    case 15:
                        if (elapsed<.2f) return;
                        Check(!track.isPlaying && !filter.enabled && !entrance.isPlaying &&
                            g.Audio.GetComponentsInChildren<AudioSource>().Count(a=>a.clip==track.clip)==1,"Reinicio sin duplicados");
                        Finish("PASS · Esteban",0);
                        return;
                }
                since = Time.unscaledTime;
                stage++;
            }
            catch(Exception ex) { Finish("FAIL etapa "+stage+" "+ex,1); }
        }

        static void Finish(string result, int code)
        {
            SessionState.SetBool(Key, false);
            EditorApplication.update -= Tick;
            Application.logMessageReceived -= Log;
            File.AppendAllText(Report, result + "\n");
            EditorApplication.Exit(code);
        }
    }
}
