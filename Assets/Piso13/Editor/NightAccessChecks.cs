using System;
using System.IO;
using System.Linq;
using Turno0313;
using UnityEngine.SceneManagement;
using Piso13.Realidad;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Piso13.Editor
{
    [InitializeOnLoad]
    public static partial class NightAccessChecks
    {
        const string KeyName = "Piso13.NightAccessChecks";
        const string Output = "BuildChecks/Noche3/";
        static int stage, checks, lastFrame;
        static double start;
        static Keyboard keyboard;
        static InputSettings original, settings;
        static int queuedFrame;
        static bool fallback;
        static string error;

        static NightAccessChecks()
        {
            EditorApplication.delayCall += () => {
                if (!SessionState.GetBool(KeyName, false)) return;
                stage = -3;
                start = EditorApplication.timeSinceStartup;
                EditorApplication.update += Tick;
                Application.logMessageReceived += Log;
            };
        }

        // Unity -batchmode -executeMethod Piso13.Editor.NightAccessChecks.Run
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Ejecutar en modo batch.");
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output+"PlayMode.txt", "Unity " + Application.unityVersion + "\n");
            EditorSceneManager.OpenScene("Assets/Turno0313/Prologue/Prologo.unity");
            SessionState.SetBool(KeyName, true);
            EditorApplication.EnterPlaymode();
        }

        static void Log(string message, string trace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) error ??= message + "\n" + trace;
        }

        static void Check(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
            checks++;
        }

        static void Aim(P13RealidadGame g, Vector3 position, float yaw)
        {
            g.PlayerPosition = position;
            g.Yaw = yaw;
            g.Pitch = 0;
            position.y = g.EyeHeight;
            g.View.transform.SetPositionAndRotation(position, Quaternion.Euler(0,yaw,0));
            g.World.UpdateLights(position,6,1,1);
        }

        static void Capture(Camera view, string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var old = RenderTexture.active;
            var target = RenderTexture.GetTemporary(960,540,24);
            var pixels = new Texture2D(960,540,TextureFormat.RGB24,false);
            view.targetTexture = target;
            view.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0,0,960,540),0,0);
            File.WriteAllBytes(Output+name+".png",pixels.EncodeToPNG());
            view.targetTexture = null;
            RenderTexture.active = old;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(pixels);
        }

        static void InspectProps(P13RealidadGame g)
        {
            Physics.SyncTransforms();
            var root = g.World.Root.Find("Noche 3/Utilería de oficina");
            var items = root.Cast<Transform>().ToArray();
            int lower = items.Count(t=>g.World.IsFloor12(t.position));
            Check(lower>=50 && items.Length-lower==9,"Objetos decorativos incompletos");
            Check(items.Count(t=>t.name=="Impresora multifunción")==3,"Impresoras");
            foreach (var item in items)
            {
                var meshes = item.GetComponentsInChildren<MeshRenderer>();
                Check(meshes.Length>0 && meshes.All(m=>m.sharedMaterial && m.sharedMaterial.shader.isSupported),"Modelo o material ausente "+item.name);
                Check(Mathf.Abs(meshes.Min(m=>m.bounds.min.y))<.01f,"Objeto flotante "+item.name);
                var box = item.GetComponent<BoxCollider>();
                if (item.name.StartsWith("Botella")) { Check(!box,"Basura bloqueando el paso"); continue; }
                Check(box && !box.isTrigger && !g.World.CanStand(item.position,.01f),"Falta obstáculo "+item.name);
                var b = box.bounds;
                b.Expand(-.032f);
                foreach (var other in Physics.OverlapBox(b.center,b.extents,Quaternion.identity,~0,QueryTriggerInteraction.Ignore))
                    Check(other==box || other.transform.IsChildOf(item),
                        $"Cruce de {item.name} {item.position} con {other.name} {other.bounds.center}");
            }
            File.AppendAllText(Output+"PlayMode.txt",$"PASS utilería · 9 prólogo, 9 piso 13 en ambos actos, {lower} piso 12, incluidas 3 impresoras\n");
            var point = new Vector3(30,.8f,-5.4f);
            for(int i=0;i<270;i++)
            {
                var next = point + Vector3.forward*.1f;
                point = g.ResolvePhysicalCollisions(point, next, g.PlayerCollisionRadius);
                Check(Vector3.Distance(next,point)<.01f,"Colisión en pasillo "+point);
            }
        }

        static void Detail(P13RealidadGame g,string shot,float x,float z,float yaw,float pitch)
        {
            Aim(g,new Vector3(x,.8f,z),yaw);
            g.View.transform.rotation = Quaternion.Euler(pitch,yaw,0);
            Capture(g.View,shot);
        }

        static void Rooms(P13RealidadGame g)
        {
            var models = g.World.Root.Find("Geometria");
            var originals = models.Find("Piso13_CAM01").GetComponentsInChildren<MeshRenderer>().Select(r=>r.sharedMaterial).ToHashSet();
            var reused = models.Find("Piso12_Administrativo").GetComponentsInChildren<MeshRenderer>().Where(r=>originals.Contains(r.sharedMaterial)).ToList();
            Check(reused.Count > 300 && reused.Select(r=>r.sharedMaterial).Distinct().Count()==6, "Materiales sin compartir");
            File.AppendAllText(Output+"PlayMode.txt",reused.Count+" superficies del piso 12 con 6 materiales originales\n");
            Check(g.Data.doors.Count(d=>d.floor==12)==12 && g.Data.doors.All(d=>!d.locked),"Reservas bloqueadas");
            for (int i=0;i<270;i++)
            {
                var p = new Vector3(30,.8f,-5.8f+i*.1f);
                Check(g.World.CanStand(p),"Pasillo bloqueado "+p);
            }
            foreach (var door in g.Data.doors.Where(d=>d.floor==12))
            {
                var center = (door.hinge+door.Tip(0))*.5f + Vector3.up*.8f;
                var toward = door.hinge.x < 30 ? Vector3.left : Vector3.right;
                var outside = center - toward * .95f;
                Aim(g,outside,toward.x*90);
                Check(!g.World.CanStand(center) && g.World.CanStand(outside),"Colisión inicial "+door.id);
                if (door.id=="recepcion") Capture(g.View,"Puerta");
                Check(g.Access.TryInteract(),"No abre "+door.id);
                var pivot=g.World.Root.Find("Noche 3/Puerta "+door.id);
                var leaf=pivot.GetComponent<BoxCollider>();
                var decor=g.World.Root.Find("Noche 3/Utilería de oficina");
                for (int i=0;i<25;i++)
                {
                    g.Access.TickDoors(.05f);
                    var hits=Physics.OverlapBox(pivot.TransformPoint(leaf.center),leaf.size*.5f,pivot.rotation,
                        ~0,QueryTriggerInteraction.Ignore);
                    Check(!hits.Any(hit=>hit.transform.IsChildOf(decor)),"Mueble en el giro de "+door.id);
                }
                Physics.SyncTransforms();
                Vector3 p = outside;
                for (int i=0;i<20;i++) p = g.ResolvePhysicalCollisions(p,p+toward*.1f,g.PlayerCollisionRadius);
                Check(Vector3.Dot(p-center,toward)>.8f,"No se puede entrar en "+door.id+" "+p);
                if (door.id=="recepcion") Capture(g.View,"Recepcion");
                Aim(g,p,-toward.x*90);
                Check(g.Access.TryInteract(),"No cierra desde dentro "+door.id);
                for (int i=0;i<25;i++) g.Access.TickDoors(.05f);
                Check(g.World.CanStand(p),"La hoja atrapó al jugador en "+door.id);
                Check(Mathf.Abs(Mathf.DeltaAngle(pivot.eulerAngles.y,door.yaw))>1,"Cierre sobre el jugador "+door.id);
                Physics.SyncTransforms();
                for (int i=0;i<12;i++) p = g.ResolvePhysicalCollisions(p,p+toward*.1f,g.PlayerCollisionRadius);
                Aim(g,p,-toward.x*90);
                for (int i=0;i<25;i++) g.Access.TickDoors(.05f);
                Check(!g.World.CanStand(center) && Mathf.Abs(Mathf.DeltaAngle(pivot.eulerAngles.y,door.yaw))<.1f,"Cierre incompleto "+door.id);
                Check(g.Access.TryInteract(),"No reabre desde dentro "+door.id);
                for (int i=0;i<25;i++) g.Access.TickDoors(.05f);
                Physics.SyncTransforms();
                for (int i=0;i<32;i++) p = g.ResolvePhysicalCollisions(p,p-toward*.1f,g.PlayerCollisionRadius);
                Check(Vector3.Distance(p,outside)<.01f,"Sin salida "+door.id);
                File.AppendAllText(Output+"PlayMode.txt","PASS giro libre, entrada, cierre, reapertura y salida · "+door.id+"\n");
            }
        }

        static void Tick()
        {
            try
            {
                if (error!=null) throw new Exception(error);
                if (EditorApplication.timeSinceStartup-start>360) throw new TimeoutException();
                if (!EditorApplication.isPlaying || lastFrame==Time.frameCount) return;
                lastFrame=Time.frameCount;
                if (stage==-3)
                {
                    var director=UnityEngine.Object.FindAnyObjectByType<PrologueDirector>();
                    if (!director || Time.frameCount<5) return;
                    Check(GameObject.Find("Utilería de oficina").transform.childCount==9,"Utilería del prólogo");
                    director.Begin();
                    // Empezar en el último objetivo para probar la puerta y la carga automática.
                    typeof(PrologueDirector).GetProperty("Current").SetValue(director,PrologueDirector.Phase.Exit);
                    var exit=UnityEngine.Object.FindObjectsByType<PrologueTarget>(FindObjectsInactive.Exclude).Single(t=>t.kind==PrologueTarget.Kind.Exit);
                    Check(director.Interact(exit),"Puerta del prólogo inaccesible");
                    stage++; return;
                }
                if (stage==-2)
                {
                    if (SceneManager.GetActiveScene().name!=MenuKit.TitleScene || !GameMenus.Instance || !GameMenus.Instance.HasSession) return;
                    Check(!GameMenus.Instance.OnTitle && PlayerController.Instance.ControlEnabled,"Control de Sueño");
                    Check(NightJournal.Entries.Any(x=>x.Id=="prologo-silla"),"Falta nota del prólogo");
                    File.AppendAllText(Output+"PlayMode.txt","PASS salida automática del prólogo, control y libreta en Sueño\n");
                    Check(GameObject.Find("Utilería de oficina").transform.childCount==9,"Utilería de Sueño");
                    Act2Director.Instance.SkipToAct2();
                    stage++; return;
                }
                if (stage==-1)
                {
                    Check(Act2Director.Instance.Running && SecurityCamera.All.Count==9,"Cámaras");
                    FinalSequence.Instance.Play();
                    stage++; return;
                }
                var g=P13RealidadGame.Instance;
                if (!g || g.GetComponent<Turno0313.WakeUpFade>()) return;
                switch (stage)
                {
                    case 0:
                        Check(NightJournal.Entries.Any(x=>x.Id=="prologo-silla"),"Libreta perdida en Realidad");
                        Check(UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude).Count(l=>l.enabled)==1,"Oyentes duplicados");
                        File.AppendAllText(Output+"PlayMode.txt","PASS acto de cámaras, secuencia final y llegada a Realidad con libreta y un oyente\n");
                        if (!g.HasFlashlight) g.TryPickupFlashlight();
                        if (!g.Flashlight) g.TryToggleFlashlight();
                        Aim(g,new Vector3(0,.8f,-5.9f),180);
                        Check(g.World.CanStand(g.PlayerPosition) && g.Access.Prompt()?.Contains("12")==true,"Acceso CAM 03");
                        g.CCTV=true;
                        Check(!g.Access.TryInteract(),"Ascensor desde CCTV");
                        g.CCTV=false;
                        original = InputSystem.settings;
                        settings = UnityEngine.Object.Instantiate(original);
                        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                        settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                        InputSystem.settings = settings;
                        keyboard=InputSystem.AddDevice<Keyboard>();
                        File.AppendAllText(Output+"PlayMode.txt","PASS acceso inicial en CAM 03 y bloqueo en CCTV\n");
                        queuedFrame=Time.frameCount;
                        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.E));
                        stage++; break;
                    case 1:
                        if (!g.Access.Travelling && Time.frameCount-queuedFrame<10) return;
                        if (!g.Access.Travelling)
                        {
                            fallback=true;
                            Check(g.Access.TryInteract() && g.Access.Travelling,"Sin acceso al ascensor");
                        }
                        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                        stage++; break;
                    case 2:
                        if (g.Access.Floor==13) return;
                        Check(g.Access.Fade>.99f,"Cambio visible");
                        File.AppendAllText(Output+"PlayMode.txt","PASS descenso con fundido completo\n");
                        stage++; break;
                    case 3:
                        if (g.Access.Travelling) return;
                        Check(g.World.CanStand(g.PlayerPosition) && g.Access.Floor==12,"Llegada piso 12");
                        Capture(g.View,"Ascensor");
                        Aim(g,new Vector3(30,.8f,-4.96f),180);
                        Capture(g.View,"Planta12");
                        Aim(g,new Vector3(30,.8f,-5.8f),0);
                        Capture(g.View,"Pasillo");
                        InspectProps(g);
                        Detail(g,"Impresora",29.32f,3.28f,42,29);
                        Detail(g,"Pasillo12",30.15f,-1.96f,-7,16);
                        Detail(g,"Reserva",33.13f,20.65f,129,22);
                        Detail(g,"Mantenimiento",32.44f,-3.32f,148,19);
                        Detail(g,"Espera",27.85f,8.23f,219,18);
                        Rooms(g);
                        Aim(g,new Vector3(30,.8f,-5.8f),180);
                        Check(g.Access.Prompt()?.Contains("13")==true,"Regreso");
                        queuedFrame=Time.frameCount;
                        InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.E));
                        stage++; break;
                    case 4:
                        if (!g.Access.Travelling && Time.frameCount-queuedFrame<10) return;
                        if (!g.Access.Travelling)
                        {
                            fallback=true;
                            Check(g.Access.TryInteract() && g.Access.Travelling,"Sin acceso al ascensor");
                        }
                        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                        stage++; break;
                    case 5:
                        if (g.Access.Travelling) return;
                        Check(g.Access.Floor==13 && g.World.CanStand(g.PlayerPosition),"Llegada piso 13");
                        Detail(g,"Piso13",5.56f,-.04f,-31,24);
                        Aim(g,new Vector3(5.125f,.8f,.1f),180);
                        Check(g.Access.TryInteract(),"Sala técnica del piso 13");
                        for (int i=0;i<25;i++) g.Access.TickDoors(.05f);
                        Check(!g.World.CanStand(new Vector3(5.125f,.8f,-1)),"Colisión de sala técnica");
                        Check(g.Access.TryInteract(),"Reapertura de sala técnica");
                        for (int i=0;i<25;i++) g.Access.TickDoors(.05f);
                        Check(g.World.CanStand(new Vector3(5.125f,.8f,-1)),"Paso de sala técnica");
                        File.AppendAllText(Output+"PlayMode.txt","PASS cierre y reapertura de la sala técnica del piso 13\n");
                        var count = g.World.Leaves.Count;
                        var rootCount = g.World.Root.GetComponentsInChildren<Transform>(true).Length;
                        g.RestartSession();
                        Check(count==g.World.Leaves.Count && rootCount==g.World.Root.GetComponentsInChildren<Transform>(true).Length,"Duplicados al reiniciar");
                        Check(!g.World.CanStand(new Vector3(28.925f,.8f,19.9f)),"Reserva abierta tras reiniciar");
                        Check(!fallback,"El viaje funcionó por API pero falló la tecla E simulada");
                        File.AppendAllText(Output+"PlayMode.txt","PASS viaje con E simulada 13 → 12 → 13, fundido, CCTV, pasillo y reinicio\n");
                        stage++; break;
                    default:
                        Finale(g);
                        break;
                }
            }
            catch(Exception ex) { Finish("FAIL etapa "+stage+" "+ex,1); }
        }

        static void Finish(string message,int code)
        {
            SessionState.SetBool(KeyName,false);
            EditorApplication.update-=Tick;
            Application.logMessageReceived-=Log;
            if (keyboard!=null) InputSystem.RemoveDevice(keyboard);
            if (original)
            {
                InputSystem.settings = original;
                UnityEngine.Object.DestroyImmediate(settings);
            }
            File.AppendAllText(Output+"PlayMode.txt",message+"\n");
            EditorApplication.Exit(code);
        }
    }
}
