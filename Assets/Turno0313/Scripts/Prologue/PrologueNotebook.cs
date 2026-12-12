using System;
using System.Collections.Generic;
using UnityEngine;
namespace Turno0313 {
 // Reuses the Blender cover and ink; presents the page and pen in the reader's frame.
 public sealed class PrologueNotebook : MonoBehaviour {
  public GameObject model;
  public AnimationClip clip;
  public float openingSeconds=31f/30f;
  public bool Visible {get;private set;}
  public bool ReadyToRecord => Visible && recorded;
  public bool HasRecordedEntry => recorded;
  public float WritingProgress => writeElapsed;
  public float WritingDuration => openingSeconds+(clip.length-openingSeconds)/.55f;
  public float Elapsed => elapsed;
  bool writing,recorded,initialized;
  float elapsed,writeElapsed;
  Transform pen,page;
  Vector3 penScale,penTip,penAxis,restPosition;
  Quaternion restRotation;
  readonly List<Glyph> glyphs=new List<Glyph>();
  sealed class Glyph { public Transform transform;public Mesh mesh;public Vector3 scale,ink;public float start; }
  public void Show(bool write,bool alreadyRecorded){
   Initialize();recorded|=alreadyRecorded;writing=write&&!recorded;elapsed=0;Visible=true;gameObject.SetActive(true);Sample();
  }
  public void Hide(){Visible=false;gameObject.SetActive(false);}
  void Initialize(){
   if(initialized||!model||!clip)return;initialized=true;
   clip.SampleAnimation(model,clip.length);
   var parts=model.GetComponentsInChildren<Transform>(true);
   Transform first=null,second=null,below=null;
   string[] lines={"03:13 - Sala de reuniones","La silla se movio sola.","No habia nadie cerca.","Gabriel Salcedo"};
   foreach(var t in parts){
    if(t.name=="Esfero_Original")pen=t;
    if(t.name=="Pagina_escritura")page=t;
    if(t.name=="Tinta_00_01")first=t;
    if(t.name=="Tinta_00_02")second=t;
    if(t.name=="Tinta_01_01")below=t;
    if(!t.name.StartsWith("Tinta_"))continue;
    var pieces=t.name.Split('_');int row=int.Parse(pieces[1]),col=int.Parse(pieces[2]);
    float frame=39+col*1.35f;for(int i=0;i<row;i++)frame+=lines[i].Length*1.35f+6;
    glyphs.Add(new Glyph{transform=t,mesh=t.GetComponent<MeshFilter>().sharedMesh,scale=t.localScale,start=frame/30f});
   }
   glyphs.Sort((a,b)=>a.start.CompareTo(b.start));
   // Derive orientation from actual text positions, including FBX axis conversion.
   // This keeps left-to-right writing upright instead of guessing model Euler angles.
   transform.localRotation=Quaternion.identity;transform.localScale=Vector3.one;
   var right=transform.InverseTransformVector(second.position-first.position).normalized;
   var up=transform.InverseTransformVector(first.position-below.position).normalized;
   var readerUp=new Vector3(0,Mathf.Cos(25*Mathf.Deg2Rad),Mathf.Sin(25*Mathf.Deg2Rad));
   transform.localRotation=Quaternion.LookRotation(Vector3.Cross(Vector3.right,readerUp),readerUp)*Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(right,up),up));
   float rowSpacing=Vector3.Distance(first.position,below.position);
   transform.localScale=Vector3.one*(.045f/rowSpacing);
   var pageCentre=transform.parent.InverseTransformPoint(page.position);
   transform.localPosition+=new Vector3(.06f,-.055f,.48f)-pageCentre;
   clip.SampleAnimation(model,0);
   penScale=pen.localScale*.62f;
   var bounds=pen.GetComponent<MeshFilter>().sharedMesh.bounds;
   int axis=bounds.size.x>bounds.size.y?0:1;if(bounds.size.z>bounds.size[axis])axis=2;
   penAxis=Vector3.zero;penAxis[axis]=1;
   penTip=bounds.center;penTip[axis]=bounds.min[axis]+bounds.size[axis]*.048f;
   restPosition=pen.localPosition;restRotation=pen.localRotation;
  }
  void Update(){
   if(!Visible)return;
   float previous=elapsed;elapsed+=Time.deltaTime;
   if(writing){
    // Cover opening is replayable; writing progress belongs to the entry and
    // survives closing the notebook, without adding time while it is hidden.
    writeElapsed+=Mathf.Max(0,elapsed-openingSeconds)-Mathf.Max(0,previous-openingSeconds);
    if(openingSeconds+writeElapsed*.55f>=clip.length){recorded=true;writing=false;}
   }
   Sample();
  }
  Vector3 GlyphPoint(Glyph glyph,Vector3 local){
   var t=glyph.transform;
   return t.parent.TransformPoint(t.localPosition+t.localRotation*Vector3.Scale(glyph.scale,local));
  }
  void Sample(){
   if(!clip||!model)return;
   float inkTime=recorded?clip.length:writeElapsed>0?Mathf.Min(openingSeconds+writeElapsed*.55f,clip.length):0;
   // Sample persistent ink separately so reopening the cover cannot erase it.
   clip.SampleAnimation(model,inkTime);
   foreach(var glyph in glyphs)glyph.ink=glyph.transform.localScale;
   float time=elapsed<openingSeconds?elapsed:writing?inkTime:openingSeconds;
   clip.SampleAnimation(model,time);
   foreach(var glyph in glyphs)glyph.transform.localScale=glyph.ink;
   pen.localScale=penScale;
   // Park the pen beside the page whenever the player is only reading.
   if(!writing||time<openingSeconds){pen.localPosition=restPosition;pen.localRotation=restRotation;return;}
   Glyph current=glyphs[0];int index=0;
   for(int i=0;i<glyphs.Count;i++){if(time>=glyphs[i].start){current=glyphs[i];index=i;}else break;}
   float duration=1.35f/30f;
   float phase=Mathf.Clamp01((time-current.start)/duration);
   var b=current.mesh.bounds;
   // Small strokes follow each letter; the tip lifts during spaces and line returns.
   var local=new Vector3(Mathf.Lerp(b.min.x,b.max.x,phase),b.center.y+Mathf.Sin(phase*Mathf.PI*2)*b.extents.y*.65f,b.center.z);
   Vector3 tip=GlyphPoint(current,local);
   var cam=transform.parent;
   if(index+1<glyphs.Count && time>current.start+duration){
    var next=glyphs[index+1];float t=Mathf.InverseLerp(current.start+duration,next.start,time);
    tip=Vector3.Lerp(tip,GlyphPoint(next,next.mesh.bounds.min),Mathf.SmoothStep(0,1,t))-cam.forward*(Mathf.Sin(t*Mathf.PI)*.018f);
   }
   var barrel=(cam.right*.42f+cam.up*.62f-cam.forward*.65f).normalized;
   float pickup=Mathf.SmoothStep(0,1,Mathf.InverseLerp(openingSeconds,glyphs[0].start,time));
   pen.rotation=Quaternion.Slerp(pen.parent.rotation*restRotation,Quaternion.FromToRotation(penAxis,barrel),pickup);
   pen.position+=tip-cam.forward*.001f-pen.TransformPoint(penTip);
   pen.position=Vector3.Lerp(pen.parent.TransformPoint(restPosition),pen.position,pickup)-cam.forward*(Mathf.Sin(pickup*Mathf.PI)*.015f);
   if(time>=clip.length-.22f){
    float t=Mathf.InverseLerp(clip.length-.22f,clip.length,time);
    pen.localPosition=Vector3.Lerp(pen.localPosition,restPosition,t);
    pen.localRotation=Quaternion.Slerp(pen.localRotation,restRotation,t);
   }
  }
 }
}
