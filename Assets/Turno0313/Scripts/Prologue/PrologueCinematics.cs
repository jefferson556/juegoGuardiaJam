using UnityEngine;
using Unity.Cinemachine;

namespace Turno0313 {
 public sealed class PrologueCinematics : MonoBehaviour {
  public CinemachineBrain brain;
  public CinemachineCamera[] shots;
  public Transform clock;
  public float[] shotDurations={2.2f,2f,2.2f,2f,2.4f};
  public int CurrentShot {get;private set;}=-1;
  public float Duration {get {float total=0;foreach(var value in shotDurations)total+=value;return total;}}
  public void Begin(){
   CurrentShot=-1;
   foreach(var shot in shots){shot.Priority=0;shot.enabled=true;shot.PreviousStateIsValid=false;}
   brain.enabled=true;Sample(0);
  }
  // The director owns the clock, including pause and skip. No second input controller.
  public void Sample(float elapsed){
   int index=0;float boundary=shotDurations[0];
   while(index<shots.Length-1&&elapsed>=boundary)boundary+=shotDurations[++index];
   if(index!=CurrentShot){
    CurrentShot=index;
    for(int i=0;i<shots.Length;i++)shots[i].Priority=i==index?20:0;
   }
   brain.ManualUpdate();
  }
  public void End(){
   brain.enabled=false;
   foreach(var shot in shots)shot.enabled=false;
   brain.GetComponent<Camera>().fieldOfView=shots[shots.Length-1].Lens.FieldOfView;
  }
 }
}
