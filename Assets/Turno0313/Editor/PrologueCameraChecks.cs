using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Turno0313.EditorTools {
 [InitializeOnLoad] public static class PrologueCameraChecks {
  const string Request="Temp/Prologue.cameras-test",Report="BuildChecks/Prologue-cameras-playmode.txt";
  static bool running=SessionState.GetBool("PrologueCameraChecks",false),background,pausedOnce;static int frame=-1,stage,pauseFrames,handoffFrames,settledShot=-1;
  static double started;static Vector3 pausedPosition;static Quaternion pausedRotation;
  static readonly bool[] captured=new bool[5];static string checks="",errors="";
  static Keyboard keyboard;static InputSettings original,settings;
  static PrologueDirector previous;
  static PrologueCameraChecks(){EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}
  [MenuItem("Turno 03:13/Pruebas/Prólogo cámaras cinematográficas")]
  public static void Run(){File.WriteAllText(Request,"");}
  static void Log(string message,string trace,LogType type){if(trace.Contains("UnityEditor.Search.SearchDatabase")){File.AppendAllText("BuildChecks/Unity-editor-index-warnings.txt",message+"\n"+trace+"\n");return;}if(running&&(type==LogType.Error||type==LogType.Exception||type==LogType.Assert))errors+=message+"\n";}
  static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
  static void Tick(){
   if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
   if(File.Exists(Request)&&EditorApplication.isPlaying){EditorApplication.isPlaying=false;return;}
   if(!EditorApplication.isPlaying){
    if(!File.Exists(Request))return;File.Delete(Request);
    if(EditorSceneManager.GetActiveScene().isDirty){File.WriteAllText(Report,"FAIL Save scene first");return;}
    EditorSceneManager.OpenScene("Assets/Turno0313/Prologue/Prologo.unity");SessionState.SetBool("PrologueCameraChecks",true);running=true;stage=0;started=0;frame=-1;checks=errors="";pausedOnce=false;pauseFrames=0;handoffFrames=0;settledShot=-1;
    Array.Clear(captured,0,captured.Length);EditorApplication.isPaused=false;EditorApplication.isPlaying=true;return;
   }
   if(!running||frame==Time.frameCount)return;frame=Time.frameCount;
   try{
    if(started==0)started=EditorApplication.timeSinceStartup;
    Need(EditorApplication.timeSinceStartup-started<100,"Cinematic check timed out");
    var d=UnityEngine.Object.FindAnyObjectByType<PrologueDirector>();if(!d)return;
    var rig=d.cinematics;Need(rig&&rig.shots.Length==5,"Missing five Cinemachine cameras");
    File.WriteAllText("BuildChecks/cameras-progress.txt",$"stage {stage}; shot {rig.CurrentShot}; phase {d.Current}");
    if(stage==0){
     if(d.player.enabled)return;
     var fovs=new[]{60f,30f,45f,35f,60f};
     for(int i=0;i<5;i++)Need(Mathf.Approximately(rig.shots[i].Lens.FieldOfView,fovs[i]),"Incorrect vertical FOV "+i);
     Need(UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude).Count(l=>l.enabled)==1,"Multiple listeners");
     background=Application.runInBackground;Application.runInBackground=true;
     original=InputSystem.settings;settings=UnityEngine.Object.Instantiate(original);settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;InputSystem.settings=settings;keyboard=InputSystem.AddDevice<Keyboard>();
     d.Begin();stage=1;return;
    }
    if(stage==1){
     var ring=UnityEngine.Object.FindObjectsByType<PrologueTarget>(FindObjectsInactive.Exclude).First(t=>t.kind==PrologueTarget.Kind.Phone).GetComponent<AudioSource>();
     Need(ring&&ring.dopplerLevel==0&&ring.spatialBlend==0&&Mathf.Approximately(ring.pitch,1)&&Mathf.Approximately(ring.volume,.85f),"Ringtone changes with cinematic camera motion");
     if(!d.Paused)Need(ring.isPlaying,"Ringtone stopped during cinematic");
     if(d.Paused){
      Need(Vector3.Distance(pausedPosition,d.player.View.transform.position)<.001f&&Quaternion.Angle(pausedRotation,d.player.View.transform.rotation)<.01f,"Camera moves during pause");
      if(++pauseFrames>=4){d.SetPaused(false);checks+="PASS Camera and cinematic timing pause/resume\n";}return;
     }
     if(d.Current==PrologueDirector.Phase.Arrival){
      Need(!d.player.ControlEnabled,"Player control active during introduction");
      int shot=rig.CurrentShot;
      if(shot>=0&&rig.brain.ActiveVirtualCamera==rig.shots[shot]&&!rig.brain.IsBlending&&!captured[shot]){
       if(settledShot!=shot){settledShot=shot;return;}
       Need(Mathf.Abs(d.player.View.fieldOfView-rig.shots[shot].Lens.FieldOfView)<.1f,"Output FOV mismatch: shot "+shot+" output "+d.player.View.fieldOfView+" expected "+rig.shots[shot].Lens.FieldOfView);
       ScreenCapture.CaptureScreenshot(Path.GetFullPath("BuildChecks/Prologue-camera-"+(shot+1)+".png"));captured[shot]=true;
       checks+="PASS Shot "+(shot+1)+" at "+d.player.View.fieldOfView+" degrees\n";
       return;
      }
      if(shot==1&&captured[shot]&&!pausedOnce){pausedOnce=true;pausedPosition=d.player.View.transform.position;pausedRotation=d.player.View.transform.rotation;d.SetPaused(true);}
      return;
     }
     Need(captured.All(x=>x)&&d.Current==PrologueDirector.Phase.Phone,"Introduction did not visit all five shots and hand off to phone");
     stage=4;return;
    }
    if(stage==4){
     if(++handoffFrames<4)return;
     CheckHandoff(d);checks+="PASS First-person pose and FOV remain correct after the controller resumes updates\n";
     previous=d;SceneManager.LoadScene(SceneManager.GetActiveScene().name);stage=2;return;
    }
    if(stage==2){
     if(d==previous||!d.title)return;
     d.Begin();InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.E));stage=3;return;
    }
    if(stage==3){
     if(d.Current==PrologueDirector.Phase.Arrival)return;
     InputSystem.QueueStateEvent(keyboard,new KeyboardState());CheckHandoff(d);
     Need(d.Current==PrologueDirector.Phase.Phone&&!d.HasKeys,"Skip bypasses phone objective");
     Need(errors=="",errors);checks+="PASS Uniform ringtone without Doppler across all five camera shots\nPASS E skips intro and preserves gameplay / no runtime errors\n";Finish("PASS");
    }
   }catch(Exception e){Finish("FAIL "+e);}
  }
  static void CheckHandoff(PrologueDirector d){
   Need(!d.cinematics.brain.enabled&&d.cinematics.shots.All(c=>!c.enabled),"Cinemachine still drives gameplay camera");
   Need(d.player.enabled&&d.player.ControlEnabled&&!d.gabriel.activeSelf,"Player handoff failed");
   Need(Vector3.Distance(d.player.View.transform.localPosition,Vector3.up*1.62f)<.02f&&Mathf.Approximately(d.player.View.fieldOfView,60),"Wrong first-person pose/FOV");
  }
  static void Finish(string status){
   File.WriteAllText(Report,status+" / Unity Play Mode\n"+DateTime.UtcNow.ToString("O")+"\n"+checks+errors);
   if(keyboard!=null)InputSystem.RemoveDevice(keyboard);if(original){InputSystem.settings=original;UnityEngine.Object.DestroyImmediate(settings);}
   running=false;SessionState.SetBool("PrologueCameraChecks",false);EditorApplication.isPlaying=false;Application.runInBackground=background;
  }
 }
}
