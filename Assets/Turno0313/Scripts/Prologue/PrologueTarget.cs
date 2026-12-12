using UnityEngine;
namespace Turno0313 {
 public sealed class PrologueTarget : MonoBehaviour {
  public enum Kind { Keys, Phone, Notebook, Chair, Exit, Flashlight, OfficeDoor }
  public Kind kind;
  void Awake(){
   if(kind!=Kind.Keys && kind!=Kind.Phone && kind!=Kind.Notebook && kind!=Kind.Flashlight)return;
   // Replace the authored pickup boxes with geometry and an envelope covering the entire visible object.
   foreach(var box in GetComponentsInChildren<BoxCollider>(true))box.enabled=false;
   Bounds objectBounds=default;bool hasBounds=false;
   foreach(var filter in GetComponentsInChildren<MeshFilter>(true)){
    if(!filter.sharedMesh)continue;
    var collider=filter.GetComponent<MeshCollider>();
    if(!collider)collider=filter.gameObject.AddComponent<MeshCollider>();
    collider.sharedMesh=filter.sharedMesh;collider.convex=false;collider.isTrigger=false;
    {
     var bounds=filter.sharedMesh.bounds;
     for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2){
      var point=transform.InverseTransformPoint(filter.transform.TransformPoint(bounds.center+Vector3.Scale(bounds.extents,new Vector3(x,y,z))));
      if(!hasBounds){objectBounds=new Bounds(point,Vector3.zero);hasBounds=true;}else objectBounds.Encapsulate(point);
     }
    }
   }
   if(hasBounds){
    // Cover gaps between keys, the phone receiver and the notebook binding.
    // Fit to the actual mesh bounds rather than oversized authored pickup boxes.
    var box=GetComponent<BoxCollider>();if(!box)box=gameObject.AddComponent<BoxCollider>();
    box.center=objectBounds.center;box.size=objectBounds.size;box.isTrigger=false;box.enabled=true;
   }
  }
 }

}
