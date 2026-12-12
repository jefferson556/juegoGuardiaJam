using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
namespace Turno0313.EditorTools {
 [InitializeOnLoad] public static class ProloguePowerChecks {
  const string Request="Temp/Prologue.power-test",Key="ProloguePowerChecks",Report="BuildChecks/Prologue-power-playmode.txt";
  static int step,frame=-1;
  static double started,stepStarted,last;
  static bool background,voiceStarted,voicePauseDone,voiceHistorySeen,voiceEndingSeen;
  static double voicePauseStarted;static int pausedVoiceSample;static float maxVoiceTime;static string pausedSubtitle;
  static string checks="",errors="";
  static Keyboard keyboard;static InputSettings original,settings;
  static Vector3 chairEnd;
  static ProloguePowerChecks(){EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}
  static void Log(string text,string trace,LogType type){if(trace.Contains("UnityEditor.Search.SearchDatabase")){File.AppendAllText("BuildChecks/Unity-editor-index-warnings.txt",text+"\n"+trace+"\n");return;}if(SessionState.GetBool(Key,false)&&(type==LogType.Error||type==LogType.Exception||type==LogType.Assert))errors+=text+"\n";}
  static void Need(bool ok,string why){if(!ok)throw new Exception(why);}
  static void Pass(string message){checks+="PASS "+message+"\n";}
  static void Next(){step++;stepStarted=EditorApplication.timeSinceStartup;}
  static PrologueTarget Get(PrologueTarget.Kind kind)=>UnityEngine.Object.FindObjectsByType<PrologueTarget>(FindObjectsInactive.Include).First(t=>t.kind==kind&&t.gameObject.activeInHierarchy);
  static void Press(UnityEngine.InputSystem.Key key)=>InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));
  static void Release()=>InputSystem.QueueStateEvent(keyboard,new KeyboardState());
  static bool Walk(PrologueDirector d,Vector3 point,float dt){
   var delta=point-d.player.transform.position;delta.y=0;if(delta.magnitude<.05f)return true;
   Need(d.player.ControlEnabled,"Movement disabled");d.player.GetComponent<CharacterController>().Move(Vector3.ClampMagnitude(delta,2.2f*dt));Physics.SyncTransforms();return false;
  }
  static void Aim(PrologueDirector d,Vector3 point){var q=Quaternion.LookRotation(point-d.player.View.transform.position);d.player.SetLook(q.eulerAngles.y,Mathf.DeltaAngle(0,q.eulerAngles.x));}
  static string ReachInfo(PrologueDirector d){
   var t=Get(PrologueTarget.Kind.Flashlight);var box=t.GetComponent<BoxCollider>();
   string info=$"visible={d.CrosshairVisible} control={d.player.ControlEnabled} target={d.FindAimedTarget()} box={box} enabled={(box?box.enabled:false)}";
   if(box){info+=$" bounds={box.bounds} origin={d.player.View.transform.position}";foreach(var h in Physics.RaycastAll(d.player.View.transform.position,(box.bounds.center-d.player.View.transform.position).normalized,Vector3.Distance(box.bounds.center,d.player.View.transform.position),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))info+=$" hit={h.collider.name} distance={h.distance} parentTarget={h.collider.GetComponentInParent<PrologueTarget>()}";}
   return info;
  }
  static AudioSource Voice(PrologueDirector d)=>(AudioSource)new SerializedObject(d).FindProperty("contractorVoice").objectReferenceValue;
  static string Subtitle(PrologueDirector d)=>(string)typeof(PrologueDirector).GetField("subtitle",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(d);
  static void Shot(string name)=>ScreenCapture.CaptureScreenshot(Path.GetFullPath("BuildChecks/Prologue-power-"+name+".png"));
  [MenuItem("Turno 03:13/Pruebas/Prólogo puerta y apagón")]
  public static void Run(){Directory.CreateDirectory("Temp");File.WriteAllText(Request,"");}
  static void Tick(){
   if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
   if(!EditorApplication.isPlaying){
    if(!File.Exists(Request))return;File.Delete(Request);Directory.CreateDirectory("BuildChecks");
    if(EditorSceneManager.GetActiveScene().isDirty){File.WriteAllText(Report,"FAIL: save scene first");return;}
    EditorSceneManager.OpenScene("Assets/Turno0313/Prologue/Prologo.unity");SessionState.SetBool(Key,true);step=0;frame=-1;started=0;checks=errors="";voiceStarted=voicePauseDone=voiceHistorySeen=voiceEndingSeen=false;maxVoiceTime=0;
    EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor")).Focus();EditorApplication.isPlaying=true;return;
   }
   if(!SessionState.GetBool(Key,false)||frame==Time.frameCount)return;frame=Time.frameCount;
   try{
    if(step==37){
     Need(EditorApplication.timeSinceStartup-stepStarted<45,"Main game handoff timed out");
     if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!=MenuKit.TitleScene)return;
     if(UnityEngine.Object.FindAnyObjectByType<PrologueDirector>())return;
     if(!GameMenus.Instance||!GameMenus.Instance.HasSession)return;
     Need(!GameMenus.Instance.OnTitle&&Time.timeScale==1&&!AudioListener.pause,"Prologue left game paused");
     Need(PlayerController.Instance&&PlayerController.Instance.ControlEnabled,"Main game control not granted");
     Need(UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude).Count(l=>l.enabled)==1,"Handoff duplicates listener");
     Need(errors=="",errors);Pass("Continue loads existing main-game scene with one listener and restored time/audio");Finish("PASS",null);return;
    }
    var d=UnityEngine.Object.FindAnyObjectByType<PrologueDirector>();if(!d)return;var p=d.power;Need(p,"Missing power integration");
    var now=EditorApplication.timeSinceStartup;if(started==0)started=stepStarted=last=now;float dt=Mathf.Clamp((float)(now-last),.001f,.05f);last=now;
    File.WriteAllText("BuildChecks/power-progress.txt",$"step {step}; phase {d.Current}; position {d.player.transform.position}; cut {p.PowerCut}; door {d.officeDoor.IsOpen}");
    Need(now-started<300&&now-stepStarted<(step==4?65:45),"Timeout at step "+step);
    switch(step){
     case 0:
      if(d.player.enabled)return;background=Application.runInBackground;Application.runInBackground=true;
      original=InputSystem.settings;settings=UnityEngine.Object.Instantiate(original);settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;InputSystem.settings=settings;keyboard=InputSystem.AddDevice<Keyboard>();
      Need(!p.hand.activeSelf&&!p.beam.enabled&&!p.HasFlashlight,"Flashlight present before pickup");Need(p.bulbs.Length==4&&p.ceilingLights.All(l=>l.enabled),"Ceiling fixtures missing");
      var pipeline=new SerializedObject(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline);
      Need(pipeline.FindProperty("m_AdditionalLightsRenderingMode").intValue==1,"Flashlight needs per-pixel lighting");
      Need(!Get(PrologueTarget.Kind.Flashlight).GetComponent<PrologueHighlight>().IsHighlighted,"Flashlight highlighted too early");
      Need(!d.Interact(Get(PrologueTarget.Kind.OfficeDoor)),"Door opens before keys");d.Begin();Next();break;
     case 1:if(d.Current!=PrologueDirector.Phase.Phone)return;if(!Walk(d,new Vector3(-2.65f,0,-2.25f),dt))return;Press(UnityEngine.InputSystem.Key.F);Next();break;
     case 2:Need(!p.FlashlightOn&&!p.beam.enabled,"F grants uncollected flashlight");Release();Next();break;
     case 3:
      var ring=Get(PrologueTarget.Kind.Phone).GetComponent<AudioSource>();
      Need(ring&&ring.clip==Resources.Load<AudioClip>("Audio/sonido-llamada")&&ring.loop&&ring.isPlaying,"Downloaded ringtone is not looping before pickup");
      Need(ring.dopplerLevel==0&&ring.spatialBlend==0&&Mathf.Approximately(ring.pitch,1),"Ringtone is not uniform");
      Need(!d.HasKeys&&!d.Interact(Get(PrologueTarget.Kind.Keys))&&!d.Interact(Get(PrologueTarget.Kind.Notebook))&&!d.Interact(Get(PrologueTarget.Kind.Flashlight)),"Items unlocked before contractor instructions");
      d.SetPaused(true);Need(!ring.isPlaying,"Ringtone continues during pause");d.SetPaused(false);Need(ring.isPlaying,"Ringtone does not resume");
      var readyVoice=Voice(d);
      Need(readyVoice&&readyVoice.clip&&readyVoice.clip.length>39&&readyVoice.clip.length<40&&!readyVoice.isPlaying,"Missing original 39-second voice or it starts before E");
      Need(readyVoice.spatialBlend==0&&readyVoice.dopplerLevel==0&&readyVoice.pitch==1&&!readyVoice.loop&&readyVoice.outputAudioMixerGroup&&readyVoice.outputAudioMixerGroup.name=="Voices","Voice is not uniform or not routed to Voices");
      Need(d.FindAimedTarget()==Get(PrologueTarget.Kind.Phone),"Phone inaccessible");Press(UnityEngine.InputSystem.Key.E);Next();break;
     case 4:
      Release();Need(!Get(PrologueTarget.Kind.Phone).GetComponent<AudioSource>().isPlaying,"Ringtone continues after answering");
      var voice=Voice(d);
      if(!voiceStarted){
       Need(voice.isPlaying&&Subtitle(d).Contains("Centrum"),"Voice and welcome subtitle did not start on E");
       Need(!d.Interact(Get(PrologueTarget.Kind.Phone)),"Repeated E restarted call");voiceStarted=true;
      }
      if(d.Paused){
       Need(!voice.isPlaying&&Mathf.Abs(voice.timeSamples-pausedVoiceSample)<1024&&Subtitle(d)==pausedSubtitle,"Paused voice/subtitles kept advancing");
       Need(d.Current==PrologueDirector.Phase.Phone&&!d.HasKeys,"Pause unlocked objectives");
       if(now-voicePauseStarted<.5)return;
       d.SetPaused(false);Need(voice.isPlaying,"Voice did not resume");voicePauseDone=true;return;
      }
      if(!voicePauseDone&&voice.time>=3){
       d.SetPaused(true);pausedVoiceSample=voice.timeSamples;pausedSubtitle=Subtitle(d);voicePauseStarted=now;return;
      }
      maxVoiceTime=Mathf.Max(maxVoiceTime,voice.time);
      if(Subtitle(d).Contains("anterior dueño")&&!voiceHistorySeen){voiceHistorySeen=true;Shot("call-history");}
      voiceEndingSeen|=Subtitle(d).Contains("Estaré en contacto contigo");
      if(d.Current!=PrologueDirector.Phase.Keys){
       Need(!d.HasKeys&&!d.Interact(Get(PrologueTarget.Kind.Keys)),"Items unlocked during call");return;
      }
      Need(!voice.isPlaying&&maxVoiceTime>voice.clip.length-.35f&&voicePauseDone&&voiceHistorySeen&&voiceEndingSeen,"Call ended before the complete voiced dialogue/subtitles");
      Need(!d.Interact(Get(PrologueTarget.Kind.Phone)),"Completed call can restart");
      Pass("Original Centrum voice starts on E after ringtone stops; uniform 2D voice on Voices mixer; repeated E ignored");
      Pass("39-second recording and complete dialogue finish before keys unlock; pause freezes voice/subtitles and resumes without restarting");Next();break;
     case 5:Need(d.FindAimedTarget()==Get(PrologueTarget.Kind.Keys),"Keys inaccessible after instructions");Press(UnityEngine.InputSystem.Key.E);Next();break;
     case 6:Release();if(d.Current!=PrologueDirector.Phase.Notebook)return;Need(d.HasKeys,"Keys not retained");Next();break;
     case 7:Press(UnityEngine.InputSystem.Key.E);Next();break;
     case 8:if(!d.NotesOpen)return;Release();Need(d.Current==PrologueDirector.Phase.Flashlight,"Missing flashlight objective");Need(Mathf.Approximately(d.player.View.fieldOfView,70),"Notebook framing changed");d.CloseNotes();Need(Mathf.Approximately(d.player.View.fieldOfView,60),"Gameplay FOV not restored");Next();break;
     case 9:
      Need(Get(PrologueTarget.Kind.Flashlight).GetComponent<PrologueHighlight>().IsHighlighted,"Flashlight not highlighted on order");
      Need(d.FindAimedTarget()==Get(PrologueTarget.Kind.Flashlight),"Flashlight unreachable: "+ReachInfo(d));Aim(d,Get(PrologueTarget.Kind.Flashlight).transform.position);Shot("pickup");Next();break;
     case 10:if(now-stepStarted<.3)return;Press(UnityEngine.InputSystem.Key.E);Next();break;
     case 11:
      if(!p.HasFlashlight)return;Release();Need(d.Current==PrologueDirector.Phase.Patrol&&p.hand.activeSelf&&p.beam.enabled,"Pickup did not equip original hand and light");
      Need(!p.PowerCut,"Power cuts at pickup before walking");Pass("Phone, keys, notebook and flashlight acquired with E; yellow border only on active objective");Next();break;
     case 12:if(now-stepStarted<2)return;Need(!p.PowerCut,"Power cut while stationary");Press(UnityEngine.InputSystem.Key.F);Next();break;
     case 13:if(p.FlashlightOn)return;Need(!p.beam.enabled&&p.hand.activeSelf,"F off should keep held mesh");Release();Next();break;
     case 14:if(now-stepStarted<.3)return;Press(UnityEngine.InputSystem.Key.F);Next();break;
     case 15:if(!p.FlashlightOn)return;Release();Pass("F toggles beam off/on; no flashlight before pickup, no blackout while stationary");Next();break;
     case 16:if(!Walk(d,new Vector3(0,0,-2.25f),dt))return;Need(!p.PowerCut,"Walking sideways caused blackout");d.player.SetLook(0,-25);Shot("focos");Next();break;
     case 17:
      if(!Walk(d,new Vector3(0,0,2.4f),dt))return;
      Need(p.PowerCut&&p.PowerCutCount==1&&p.ceilingLights.All(l=>!l.enabled),"Approach did not shut down ceiling lights");
      Need(RenderSettings.ambientLight.maxColorComponent>.2f&&RenderSettings.ambientLight.maxColorComponent<.5f,"Blackout must be semi-dark");
      foreach(var bulb in p.bulbs){var block=new MaterialPropertyBlock();bulb.GetPropertyBlock(block);Need(block.GetColor("_EmissionColor").maxColorComponent==0,"Bulb still emissive");}
      d.player.GetComponent<CharacterController>().Move(Vector3.forward*1.2f);Physics.SyncTransforms();Next();break;
     case 18:
      Need(d.player.transform.position.z<2.8f&&!d.ChairStarted,"Closed door did not block passage");
      Aim(d,new Vector3(0,1.25f,3));Shot("blackout-on");Pass("Few steps toward room cut power once; all bulbs and ceiling lights off; closed door blocks passage");Next();break;
     case 19:if(now-stepStarted<.3)return;Need(p.beam.transform.position.z<2.95f,"Beam origin crossed closed door");Need(d.FindAimedTarget()==Get(PrologueTarget.Kind.OfficeDoor),"Door not selectable");Press(UnityEngine.InputSystem.Key.F);Next();break;
     case 20:if(p.FlashlightOn)return;Release();Shot("blackout-off");Next();break;
     case 21:if(now-stepStarted<.3)return;Press(UnityEngine.InputSystem.Key.F);Next();break;
     case 22:if(!p.FlashlightOn)return;Release();Next();break;
     case 23:Press(UnityEngine.InputSystem.Key.E);Next();break;
     case 24:
      if(!d.officeDoor.OpenRequested)return;Release();Need(d.officeDoor.OpenCount==1,"Door repeated");Need(d.officeDoor.source.isPlaying,"Door opening sound did not play");Need(!d.Interact(Get(PrologueTarget.Kind.OfficeDoor)),"Repeated door activation accepted");Next();break;
     case 25:if(!d.officeDoor.IsOpen)return;Shot("door-open");Pass("Keys open Blender-animated door and play downloaded opening sound once");Next();break;
     case 26:if(!Walk(d,new Vector3(0,0,3.6f),dt))return;Next();break;
     case 27:Need(d.ChairStarted&&d.Current==PrologueDirector.Phase.Report,"Door crossing did not trigger chair");if(now-stepStarted<d.chairClip.length+.2)return;chairEnd=d.chair.position;d.OpenNotes();Next();break;
     case 28:if(!d.carriedNotebook.HasRecordedEntry||d.Current!=PrologueDirector.Phase.Exit)return;Need(!p.hand.activeSelf,"Hand overlaps notebook");d.CloseNotes();d.OpenNotes();Next();break;
     case 29:if(d.carriedNotebook.Elapsed<1.3f)return;Need(d.carriedNotebook.HasRecordedEntry,"Saved note lost");Need(Mathf.Approximately(d.player.View.fieldOfView,70),"Reopened notebook framing changed");Shot("notebook");Next();break;
     case 30:if(now-stepStarted<.3)return;d.CloseNotes();Need(Mathf.Approximately(d.player.View.fieldOfView,60),"Gameplay FOV not restored after rereading");Pass("Notebook keeps approved 70-degree reading view and restores 60-degree gameplay view");Next();break;
     case 31:if(!Walk(d,new Vector3(0,0,2.4f),dt))return;Next();break;
     case 32:if(!Walk(d,new Vector3(0,0,3.6f),dt))return;Need(Vector3.Distance(chairEnd,d.chair.position)<.001f&&p.PowerCutCount==1&&d.officeDoor.OpenCount==1,"Reentry repeated event");Pass("Chair, notebook persistence and reentry preserved after blackout");Next();break;
     case 33:if(!Walk(d,new Vector3(0,0,-7.4f),dt))return;Aim(d,new Vector3(0,1.2f,-8.85f));Next();break;
     case 34:if(now-stepStarted<.3)return;Need(d.FindAimedTarget()==Get(PrologueTarget.Kind.Exit),"Exit not selectable");Press(UnityEngine.InputSystem.Key.E);Next();break;
     case 35:Release();if(d.Current!=PrologueDirector.Phase.Complete)return;Need(d.exitDoor.IsOpen&&d.exitDoor.OpenCount==1,"Exit finishes before opening");Need(errors=="",errors);Pass("Full route completes through animated exit without runtime errors");Shot("complete");Next();break;
     case 36:if(now-stepStarted<.3)return;d.ContinueToMainGame();Next();break;
    }
   }catch(Exception e){Finish("FAIL",e.ToString());}
  }
  static void Finish(string status,string error){
   File.WriteAllText(Report,status+" / Unity Play Mode\n"+DateTime.UtcNow.ToString("O")+"\n"+checks+(error==null?"":"Step "+step+"\n"+error+"\n"+errors)+"\nMovement: CharacterController.Move with scene collisions. E/F: queued Input System events. Audio playback state checked, not a listening test.\n");
   if(keyboard!=null){InputSystem.RemoveDevice(keyboard);keyboard=null;}if(original){InputSystem.settings=original;UnityEngine.Object.DestroyImmediate(settings);}
   SessionState.SetBool(Key,false);EditorApplication.isPlaying=false;Application.runInBackground=background;
  }
 }
}
