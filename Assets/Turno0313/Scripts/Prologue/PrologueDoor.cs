using UnityEngine;
namespace Turno0313 {
 // Samples the Blender-authored hinge clip, including the leaf's collider.
 public sealed class PrologueDoor : MonoBehaviour {
  public GameObject model;
  public AnimationClip openingClip;
  public AudioSource source;
  public AudioClip openingSound;
  public bool OpenRequested {get;private set;}
  public bool IsOpen {get;private set;}
  public int OpenCount {get;private set;}
  float elapsed;
  PrologueDirector director;
  void Start(){director=FindAnyObjectByType<PrologueDirector>();if(openingClip&&model)openingClip.SampleAnimation(model,0);}
  public bool Open(){
   if(OpenRequested||!openingClip||!model)return false;
   OpenRequested=true;OpenCount++;elapsed=0;
   if(source&&openingSound)source.PlayOneShot(openingSound);
   return true;
  }
  void Update(){
   if(!OpenRequested||IsOpen||(director&&director.Paused))return;
   elapsed=Mathf.Min(elapsed+Time.deltaTime,openingClip.length);
   openingClip.SampleAnimation(model,elapsed);
   IsOpen=elapsed>=openingClip.length;
  }
 }
}
