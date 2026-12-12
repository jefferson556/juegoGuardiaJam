using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace Turno0313 {
 // Extra silhouette passes preserve the original surface and textures.
 [DefaultExecutionOrder(100)]
 public sealed class PrologueHighlight : MonoBehaviour {
  readonly List<Renderer> outlines=new List<Renderer>();
  Material mask,outline;
  public bool IsHighlighted {get;private set;}
  void Awake(){
   mask=new Material(Resources.Load<Shader>("PrologueOutlineMask"));
   outline=new Material(Resources.Load<Shader>("PrologueOutline"));
   foreach(var source in GetComponentsInChildren<MeshRenderer>(true)){
    var filter=source.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;
    var go=new GameObject("Contorno objetivo");go.transform.SetParent(source.transform,false);
    go.layer=source.gameObject.layer;
    go.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
    var r=go.AddComponent<MeshRenderer>();
    // Repeat each pass for every submesh, including imported multi-material objects.
    // A separate renderer per pass ensures all submeshes use the matching pass.
    r.sharedMaterials=System.Array.ConvertAll(source.sharedMaterials,_=>mask);
    var shell=new GameObject("Borde");shell.transform.SetParent(go.transform,false);shell.layer=go.layer;
    shell.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
    var edge=shell.AddComponent<MeshRenderer>();edge.sharedMaterials=System.Array.ConvertAll(source.sharedMaterials,_=>outline);
    foreach(var part in new[]{r,edge}){part.shadowCastingMode=ShadowCastingMode.Off;part.receiveShadows=false;part.enabled=false;outlines.Add(part);}
   }
  }
  public void SetHighlighted(bool value){IsHighlighted=value;foreach(var r in outlines)if(r)r.enabled=value;}
  void OnDestroy(){if(mask)Destroy(mask);if(outline)Destroy(outline);}
 }
}
