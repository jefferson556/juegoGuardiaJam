using UnityEngine;
using UnityEngine.Rendering;
namespace Turno0313 {
 // Prologue-only ownership and power state. Reuses the full game's hand and beam.
 public sealed class ProloguePower : MonoBehaviour {
  public PrologueDirector director;
  public GameObject hand;
  public Light beam,readingLight;
  public Light[] ceilingLights;
  public Renderer[] bulbs;
  public bool HasFlashlight {get;private set;}
  public bool FlashlightOn {get;private set;}
  public bool PowerCut {get;private set;}
  public int PowerCutCount {get;private set;}
  public float WalkedSincePickup {get;private set;}
  Vector3 previous,pickup,beamHome;
  SphericalHarmonicsL2 ambientProbe;
  MaterialPropertyBlock emission;
  Color ambient;
  float reflection;
  AmbientMode ambientMode;
  void Awake(){
   ambientProbe=RenderSettings.ambientProbe;beamHome=beam.transform.localPosition;
   ambient=RenderSettings.ambientLight;ambientMode=RenderSettings.ambientMode;reflection=RenderSettings.reflectionIntensity;
   emission=new MaterialPropertyBlock();previous=director.player.transform.position;
   hand.SetActive(false);beam.enabled=false;if(readingLight)readingLight.enabled=false;
  }
  public void Collect(){
   if(HasFlashlight)return;
   HasFlashlight=true;FlashlightOn=true;WalkedSincePickup=0;previous=pickup=director.player.transform.position;
   // Equip in the pickup frame, before the next Update or rendered frame.
   hand.SetActive(true);beam.enabled=true;
  }
  void Update(){
   var position=director.player.transform.position;
   var delta=position-previous;delta.y=0;previous=position;
   bool playable=!director.title&&!director.Paused&&!director.NotesOpen&&director.player.ControlEnabled;
   if(HasFlashlight&&playable){
    if(GameInput.Flashlight.WasPressedThisFrame())FlashlightOn=!FlashlightOn;
    // Ignore teleports; a real approach toward the meeting room causes the cut.
    if(delta.magnitude<1f)WalkedSincePickup+=delta.magnitude;
    if(!PowerCut&&WalkedSincePickup>=2.5f&&position.z>=pickup.z+1.8f&&position.z>=.3f)CutPower();
   }
   bool inGame=!director.title&&director.Current!=PrologueDirector.Phase.Complete;
   hand.SetActive(HasFlashlight&&inGame&&!director.NotesOpen);
   beam.enabled=HasFlashlight&&FlashlightOn&&inGame&&!director.NotesOpen;
   // Keep the full game's beam placement, retracting it near walls/doors so
   // its origin cannot cross a closed surface while the camera is still outside.
   var origin=beam.transform.parent.position;
   var desired=beam.transform.parent.TransformPoint(beamHome);var ray=desired-origin;
   beam.transform.position=director.FirstWorldHit(new Ray(origin,ray.normalized),ray.magnitude,out var hit)
    ?origin+ray.normalized*Mathf.Max(.02f,hit.distance-.06f):desired;
   if(readingLight)readingLight.enabled=director.NotesOpen;
  }
  void CutPower(){
   PowerCut=true;PowerCutCount++;
   foreach(var light in ceilingLights)if(light)light.enabled=false;
   foreach(var bulb in bulbs)if(bulb){bulb.GetPropertyBlock(emission);emission.SetColor("_EmissionColor",Color.black);bulb.SetPropertyBlock(emission);}
   // A small explicit diffuse ambient probe keeps the room legible in URP
   // after the real ceiling lights go out; no extra ceiling light stays on.
   var fill=new Color(.045f,.058f,.082f);
   RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=fill.gamma;
   var probe=new SphericalHarmonicsL2();probe.AddAmbientLight(fill);RenderSettings.ambientProbe=probe;
   RenderSettings.reflectionIntensity=.04f;
   director.NotifyPowerCut();
  }
  void OnDestroy(){RenderSettings.ambientProbe=ambientProbe;RenderSettings.ambientMode=ambientMode;RenderSettings.ambientLight=ambient;RenderSettings.reflectionIntensity=reflection;}
 }
}
