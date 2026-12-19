using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Turno0313 {
 public sealed class PrologueDirector : MonoBehaviour {
  public enum Phase { Arrival, Keys, Phone, Notebook, Patrol, Report, Exit, Complete, Flashlight }
  public PlayerController player;
  public Transform chair;
  public GameObject chairAnimationRoot;
  public AnimationClip chairClip;
  public PrologueNotebook carriedNotebook;
  public GameObject gabriel;
  public ProloguePower power;
  public PrologueCinematics cinematics;
  public PrologueDoor officeDoor,exitDoor;
  public bool HasKeys {get;private set;}
  public Phase Current { get; private set; }=Phase.Arrival;
  public bool title=true;
  public bool HasNotebook {get;private set;}
  public bool NotesOpen => notes;
  public bool ChairStarted {get;private set;}
  public bool Paused=>paused;
  bool paused,notes,busy,recorded,interactionHandled;
  float arrival,chairTime,viewFovBeforeNotes;
  string subtitle="";
  PrologueTarget target;
  PrologueTarget[] objects;
  [SerializeField,HideInInspector] AudioSource phoneRing,contractorVoice;
  readonly RaycastHit[] interactionHits=new RaycastHit[32];
  Vector3 eyes;
  Vector3 previousPlayerPosition;
  // Opening between the two Separador walls in Prologo / PrologueBuilder.
  const float OfficeDoorZ=3f,OfficeDoorHalfWidth=1.2f;
  MenuKit menu;
  GUIStyle heading,body,small;
  readonly string[] goals={"Llegada al turno","Recoge las llaves del escritorio","Atiende el teléfono","Recoge la libreta del escritorio","Revisa la sala de reuniones","Abre tu libreta [Tab] y registra lo que viste","Vuelve a la puerta de entrada","Prólogo completado","Recoge la linterna del escritorio [E]"};
  public bool CrosshairVisible => !title && !paused && !notes && Current!=Phase.Arrival && Current!=Phase.Complete;
  public PrologueTarget AimedTarget => target;
  public Ray AimRay => player.View.ViewportPointToRay(new Vector3(.5f,.5f,0));
  public float ArrivalDuration=>cinematics?cinematics.Duration:5f;
  void Start(){
   menu=new MenuKit(gameObject);GameInput.Enable();objects=FindObjectsByType<PrologueTarget>(FindObjectsInactive.Include);
   foreach(var item in objects)if(item.kind==PrologueTarget.Kind.Phone){
    phoneRing=item.gameObject.AddComponent<AudioSource>();
    phoneRing.playOnAwake=false;phoneRing.loop=true;
    phoneRing.clip=Resources.Load<AudioClip>("Audio/sonido-llamada");
    // Keep the ringtone steady through camera moves and cuts.
    phoneRing.spatialBlend=0;phoneRing.dopplerLevel=0;phoneRing.pitch=1;phoneRing.volume=.85f;
    DemoSettingsRuntime.Route(phoneRing,"Effects");
    contractorVoice=item.gameObject.AddComponent<AudioSource>();
    contractorVoice.playOnAwake=false;contractorVoice.loop=false;
    contractorVoice.clip=Resources.Load<AudioClip>(PrologueContractorDialogue.ResourcePath);
    contractorVoice.spatialBlend=0;contractorVoice.dopplerLevel=0;contractorVoice.pitch=1;contractorVoice.volume=1;
    DemoSettingsRuntime.Route(contractorVoice,"Voices");break;
   }
   eyes=gabriel.transform.position+Vector3.up*1.62f;
   previousPlayerPosition=player.transform.position;
   player.SetControl(false);player.enabled=false;carriedNotebook.Hide();
   if(cinematics){
    var first=cinematics.shots[0];
    player.View.transform.SetPositionAndRotation(first.transform.position,first.transform.rotation);
    player.View.fieldOfView=first.Lens.FieldOfView;
   }else player.View.transform.SetPositionAndRotation(eyes+Vector3.back*2.5f,Quaternion.identity);
   RefreshHighlights();
  }
  public void Begin(){AudioListener.pause=false;title=false;arrival=0;SetPaused(false);player.SetControl(false);player.enabled=false;if(cinematics)cinematics.Begin();if(phoneRing)phoneRing.Play();}
  void LateUpdate(){
   if(Current!=Phase.Arrival){
    CheckOfficeDoorCrossing();
    // PlayerController finishes its mouse-look in Update. Resolve the centre ray afterwards.
    target=FindAimedTarget();
    if(target && !interactionHandled && GameInput.Interact.WasPressedThisFrame() && Interact(target))target=null;
    return;
   }
   if(cinematics){if(!title){gabriel.SetActive(arrival<ArrivalDuration-cinematics.shotDurations[4]);cinematics.Sample(arrival);}return;}
   float t=Mathf.SmoothStep(0,1,Mathf.Clamp01(arrival/ArrivalDuration));
   player.View.transform.SetPositionAndRotation(Vector3.Lerp(eyes+Vector3.back*2.5f,eyes,t),Quaternion.identity);
   gabriel.SetActive(t<.91f);
  }
  void Update(){
   interactionHandled=false;
   bool wasMenu=title||paused;
   menu.Tick();
   if(wasMenu){
    if(!title&&!paused){interactionHandled=true;return;}
    if(menu.HandleOptionsBack())return;
    if(paused&&MenuKit.BackPressed()){SetPaused(false);interactionHandled=true;return;}
    menu.Navigate();
    return;
   }
   if(Current==Phase.Complete)return;
   if(GameInput.Pause.WasPressedThisFrame()){if(notes)CloseNotes();else SetPaused(!paused);}
   if(paused)return;
   if(Current==Phase.Arrival){
    arrival+=Time.deltaTime;subtitle="Gabriel Salcedo · Primer turno\nEstá sonando el teléfono de recepción.";
    if(arrival>=ArrivalDuration || GameInput.Interact.WasPressedThisFrame())FinishArrival();
    return;
   }
   if(ChairStarted && chairTime<chairClip.length){chairTime+=Time.deltaTime;chairClip.SampleAnimation(chairAnimationRoot,Mathf.Min(chairTime,chairClip.length));}
   SaveCompletedNote();
   if(GameInput.Notes.WasPressedThisFrame() && HasNotebook){if(notes)CloseNotes();else OpenNotes();}
   if(notes){if(GameInput.Interact.WasPressedThisFrame()){interactionHandled=true;CommitNote();}return;}
  }
  public PrologueTarget FindAimedTarget(){
   if(!CrosshairVisible || busy || !player.ControlEnabled)return null;
   // The active desk object stays selectable at arm's reach regardless of
   // cursor direction or editor cursor capture; there is no selection timeout.
   if(Current==Phase.Keys || Current==Phase.Phone || Current==Phase.Notebook || Current==Phase.Flashlight){
    foreach(var item in objects)if(IsObjective(item))return FindReachableObject(item);
    return null;
   }
   if(!player.HasControl)return null;
   if(!FirstWorldHit(AimRay,3.2f,out var hit))return null;
   var aimed=hit.collider.GetComponentInParent<PrologueTarget>();
   return aimed && IsObjective(aimed)?aimed:null;
  }
  PrologueTarget FindReachableObject(PrologueTarget item){
   if(!item || !item.gameObject.activeInHierarchy)return null;
   var bounds=item.GetComponent<BoxCollider>();if(!bounds)return null;
   var origin=player.View.transform.position;
   var point=bounds.bounds.center;
   // Small distance hysteresis prevents flicker when standing at the boundary.
   float reach=target==item?3.2f:3f;
   if((point-origin).sqrMagnitude>reach*reach)return null;
   var delta=point-origin;
   if(FirstWorldHit(new Ray(origin,delta.normalized),delta.magnitude,out var hit)
      && hit.collider.GetComponentInParent<PrologueTarget>()!=item)return null;
   return item;
  }
  internal bool FirstWorldHit(Ray ray,float distance,out RaycastHit nearest){
   // Looking down can enter the top of our CharacterController capsule. It is
   // not an obstacle between the player and a desk object or a door.
   int count=Physics.RaycastNonAlloc(ray,interactionHits,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
   var hits=interactionHits;
   if(count==interactionHits.Length){hits=Physics.RaycastAll(ray,distance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);count=hits.Length;}
   nearest=default;float closest=float.PositiveInfinity;
   for(int i=0;i<count;i++){
    var hit=hits[i];if(hit.collider.transform.IsChildOf(player.transform)||hit.distance>=closest)continue;
    nearest=hit;closest=hit.distance;
   }
   return nearest.collider;
  }
  void FinishArrival(){
   arrival=ArrivalDuration;if(cinematics)cinematics.End();gabriel.SetActive(false);player.View.transform.localPosition=Vector3.up*1.62f;player.View.transform.localRotation=Quaternion.identity;
   player.Teleport(eyes-Vector3.up*1.62f,0);player.enabled=true;Current=Phase.Phone;subtitle="";player.SetControl(true);RefreshHighlights();
   previousPlayerPosition=player.transform.position;
  }
  public void SetPaused(bool value){if(phoneRing){if(value)phoneRing.Pause();else phoneRing.UnPause();}if(contractorVoice){if(value)contractorVoice.Pause();else contractorVoice.UnPause();}menu?.Reset();paused=value;Time.timeScale=value?0:1;player.SetControl(!value&&!notes&&Current!=Phase.Arrival&&Current!=Phase.Complete);}
  void CheckOfficeDoorCrossing(){
   var position=player.transform.position;
   var previous=previousPlayerPosition;
   // Track every frame, even before patrol or while reading, so unlocking the
   // objective inside the room cannot be mistaken for a new doorway crossing.
   previousPlayerPosition=position;
   if(title||paused||notes||Current!=Phase.Patrol||ChairStarted)return;
   if(previous.z>=OfficeDoorZ||position.z<OfficeDoorZ)return;
   var crossing=Vector3.Lerp(previous,position,(OfficeDoorZ-previous.z)/(position.z-previous.z));
   if(Mathf.Abs(crossing.x)<=OfficeDoorHalfWidth&&crossing.y>=-.1f&&crossing.y<=3.4f)TriggerChair();
  }
  void TriggerChair(){
   if(ChairStarted)return;ChairStarted=true;chairTime=0;Current=Phase.Report;subtitle="Gabriel: Esa silla... se movió sola.";RefreshHighlights();
   // Brief procedural scrape to draw attention without requiring another sound asset.
   var src=chair.gameObject.AddComponent<AudioSource>();src.spatialBlend=1;src.minDistance=2;src.maxDistance=12;src.volume=.25f;
   var audio=AudioClip.Create("Arrastre silla",12000,1,24000,false);var data=new float[12000];var random=new System.Random(13);
   for(int i=0;i<data.Length;i++)data[i]=(float)(random.NextDouble()*2-1)*Mathf.Sin(Mathf.PI*i/data.Length)*.45f;
   audio.SetData(data,0);src.clip=audio;src.Play();Destroy(audio,3);
  }
  public bool Interact(PrologueTarget t){
   if(!t||!t.gameObject.activeInHierarchy||busy||notes||title||paused)return false;
   switch(t.kind){
    case PrologueTarget.Kind.Keys:if(Current!=Phase.Keys)return false;t.gameObject.SetActive(false);HasKeys=true;Current=Phase.Notebook;break;
    case PrologueTarget.Kind.Phone:if(Current!=Phase.Phone)return false;StartCoroutine(Call());break;
    case PrologueTarget.Kind.Notebook:if(Current!=Phase.Notebook)return false;t.gameObject.SetActive(false);HasNotebook=true;Current=power?Phase.Flashlight:Phase.Patrol;OpenNotes();break;
    case PrologueTarget.Kind.Flashlight:if(Current!=Phase.Flashlight||!power)return false;t.gameObject.SetActive(false);power.Collect();Current=Phase.Patrol;break;
    case PrologueTarget.Kind.OfficeDoor:if(Current!=Phase.Patrol||!HasKeys||!officeDoor||officeDoor.OpenRequested)return false;officeDoor.Open();subtitle="Gabriel: Estas llaves abren la sala de reuniones.";break;
    case PrologueTarget.Kind.Exit:if(Current!=Phase.Exit)return false;StartCoroutine(Leave());break;
    default:return false;
   }
   RefreshHighlights();return true;
  }
  public void NotifyPowerCut(){subtitle="Gabriel: Se fue la luz... Tengo la linterna. [F] Encender / apagar";}
  IEnumerator Leave(){
   busy=true;target=null;player.SetControl(false);RefreshHighlights();
   if(exitDoor){exitDoor.Open();while(!exitDoor.IsOpen)yield return null;}
   Current=Phase.Complete;busy=false;subtitle="";RefreshHighlights();
   yield return new WaitForSecondsRealtime(1.25f);
   ContinueToMainGame();
  }
  IEnumerator Call(){
   if(phoneRing)phoneRing.Stop();
   busy=true;target=null;RefreshHighlights();
   subtitle=PrologueContractorDialogue.At(0);
   bool hasVoice=contractorVoice&&contractorVoice.clip;
   if(hasVoice){
    contractorVoice.Play();
    // Audio playback is the clock: pause freezes both voice and subtitles.
    // Keep objectives locked until the complete recording has finished.
    while(paused||contractorVoice.isPlaying){
     if(!paused)subtitle=PrologueContractorDialogue.At(contractorVoice.time);
     yield return null;
    }
   }else{
    Debug.LogWarning("Falta la pista del contratista; se mostrará el diálogo completo con subtítulos.");
    float elapsed=0;
    while(elapsed<PrologueContractorDialogue.Duration){
     if(!paused){elapsed+=Time.deltaTime;subtitle=PrologueContractorDialogue.At(elapsed);}
     yield return null;
    }
   }
   subtitle="";busy=false;Current=Phase.Keys;player.SetControl(!paused);RefreshHighlights();
  }
  public void OpenNotes(){
   if(notes||!HasNotebook||title||busy||paused||Current==Phase.Complete)return;
   // Preserve the approved notebook framing independently of the gameplay lens.
   viewFovBeforeNotes=player.View.fieldOfView;player.View.fieldOfView=70;
   notes=true;target=null;subtitle="";player.SetControl(false);carriedNotebook.Show(Current==Phase.Report,recorded);
  }
  public void CloseNotes(){if(notes)player.View.fieldOfView=viewFovBeforeNotes;notes=false;carriedNotebook.Hide();player.SetControl(!paused&&Current!=Phase.Arrival&&Current!=Phase.Complete);}
  public void ContinueToMainGame(){
   if(Current!=Phase.Complete||busy)return;
   busy=true;
   Time.timeScale=1;AudioListener.pause=false;
   GameMenus.FromPrologue=true;
   SceneManager.LoadSceneAsync(MenuKit.TitleScene);
  }
  void SaveCompletedNote(){
   if(Current!=Phase.Report || !carriedNotebook.HasRecordedEntry || chairTime<chairClip.length)return;
   recorded=true;Current=Phase.Exit;RefreshHighlights();
  }
  public bool CommitNote(){
   SaveCompletedNote();
   if(!notes||!recorded||!carriedNotebook.ReadyToRecord)return false;
   CloseNotes();return true;
  }
  public bool IsObjective(PrologueTarget t){
   if(title||busy||Current==Phase.Arrival)return false;
   return Current==Phase.Keys&&t.kind==PrologueTarget.Kind.Keys || Current==Phase.Phone&&t.kind==PrologueTarget.Kind.Phone || Current==Phase.Notebook&&t.kind==PrologueTarget.Kind.Notebook || Current==Phase.Exit&&t.kind==PrologueTarget.Kind.Exit || Current==Phase.Flashlight&&t.kind==PrologueTarget.Kind.Flashlight || Current==Phase.Patrol&&HasKeys&&officeDoor&&!officeDoor.OpenRequested&&t.kind==PrologueTarget.Kind.OfficeDoor;
  }
  void RefreshHighlights(){if(objects==null)return;foreach(var o in objects){var h=o.GetComponent<PrologueHighlight>();if(h)h.SetHighlighted(IsObjective(o));}}
  public string Prompt(PrologueTarget t){
   if(!t||!IsObjective(t))return "";
   switch(t.kind){case PrologueTarget.Kind.Keys:return "[E] Recoger llaves";case PrologueTarget.Kind.Phone:return "[E] Atender al contratista";case PrologueTarget.Kind.Notebook:return "[E] Llevar la libreta";case PrologueTarget.Kind.Exit:return "[E] Abrir puerta y comenzar el turno";case PrologueTarget.Kind.Flashlight:return "[E] Recoger linterna";case PrologueTarget.Kind.OfficeDoor:return "[E] Usar llaves y abrir puerta";}return "";
  }
  void OnGUI(){
   if(heading==null){heading=new GUIStyle(GUI.skin.label){fontSize=36,fontStyle=FontStyle.Bold,wordWrap=true};body=new GUIStyle(GUI.skin.label){fontSize=22,wordWrap=true};small=new GUIStyle(GUI.skin.label){fontSize=16,wordWrap=true};}
   heading.font=body.font=small.font=DemoLanguage.Font;
   heading.normal.textColor=body.normal.textColor=small.normal.textColor=MenuKit.Ink;
   GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,new Vector3(Screen.width/1280f,Screen.height/720f,1));
   if(Current==Phase.Complete){
    GUI.DrawTexture(new Rect(0,0,1280,720),Texture2D.blackTexture);
    GUI.Label(new Rect(435,310,560,110),"03:13  ·  PISO 13",heading);
    return;
   }
   if(title||paused){
    if(menu==null)return;
    menu.Begin();
    if(menu.OptionsOpen)menu.OptionsScreen();
    else if(title&&!DemoSettings.Current.setupCompleted)menu.InitialSetup();
    else{
     menu.Shade(.94f);
     float w=menu.Width-160;
     menu.Heading(new Rect(80,108,w,52),"PISO 13 · PRÓLOGO");
     menu.Text(new Rect(80,177,w,100),paused?"PAUSA":"Gabriel Salcedo comienza su primer turno.\nEscucha al contratista y registra cualquier anomalía.");
     menu.Button(new Rect(80,304,330,52),title?"Comenzar":"Continuar",()=>{if(title)Begin();else SetPaused(false);},selected:true);
     menu.Button(new Rect(80,369,330,52),"Opciones",menu.OpenOptions);
     if(title)menu.Text(new Rect(80,472,w,100),"WASD · moverse     Ratón · mirar     E · interactuar\nTab · libreta     F · linterna     Esc · pausa");
    }
    menu.End();return;
   }
   GUI.Box(new Rect(20,20,790,65),"");GUI.Label(new Rect(38,31,755,55),DemoLanguage.T(Current==Phase.Patrol&&officeDoor&&!officeDoor.OpenRequested?"Usa las llaves para abrir la sala de reuniones [E]":busy&&Current==Phase.Phone?"Escucha al contratista":goals[(int)Current]),body);
   if(power&&power.HasFlashlight)GUI.Label(new Rect(930,30,330,65),"[F] "+DemoLanguage.T("Linterna")+" · "+DemoLanguage.T(power.FlashlightOn?"Sí":"No"),small);
   if(CrosshairVisible){
    // Two pixel bars share the exact centre used by ViewportPointToRay; no font offsets.
    GUI.DrawTexture(new Rect(634,359,12,2),Texture2D.whiteTexture);
    GUI.DrawTexture(new Rect(639,354,2,12),Texture2D.whiteTexture);
    if(target){var centered=new GUIStyle(small){alignment=TextAnchor.MiddleCenter};GUI.Label(new Rect(340,383,600,36),DemoLanguage.T(Prompt(target)),centered);}
   }
   if(subtitle!=""){
    const string prefix="Contratista: ";
    DemoLanguage.DrawCaption(subtitle.StartsWith(prefix) ? DemoLanguage.Speech("Contratista",subtitle.Substring(prefix.Length)) : DemoLanguage.Sub(subtitle));
   }
   if(Current==Phase.Arrival)GUI.Label(new Rect(950,660,300,35),DemoLanguage.T("[E] Omitir llegada"),small);
   if(notes){GUI.Box(new Rect(180,635,920,65),"");GUI.Label(new Rect(205,648,875,45),DemoLanguage.T(recorded?"Anomalía registrada · [E / Tab] Guardar libreta":Current==Phase.Report?"Registrando anomalía... · [Tab] Guardar libreta":"[Tab] Guardar libreta y continuar la ronda"),body);}
   // Conceals the last centimetres through the character mesh during the eye transition.
   if(!cinematics && Current==Phase.Arrival && arrival>4.3f){float a=Mathf.Sin(Mathf.Clamp01((arrival-4.3f)/.7f)*Mathf.PI);var c=GUI.color;GUI.color=new Color(0,0,0,a);GUI.DrawTexture(new Rect(0,0,1280,720),Texture2D.whiteTexture);GUI.color=c;}
  }
  void OnDestroy(){menu?.Dispose();if(phoneRing)phoneRing.Stop();if(contractorVoice)contractorVoice.Stop();AudioListener.pause=false;Time.timeScale=1;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;}
 }
}
