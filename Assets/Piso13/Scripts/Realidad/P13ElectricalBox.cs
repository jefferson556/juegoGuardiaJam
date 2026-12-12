using System;
using System.Collections.Generic;
using Turno0313;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Piso13.Realidad
{
    // Presentation of the authored Blender model. CableCircuit remains the single rules model.
    [DefaultExecutionOrder(100)]
    public sealed class P13ElectricalBox : MonoBehaviour
    {
        public P13GddDirector Director { get; private set; }
        public bool Viewing { get; private set; }
        public bool Closing { get; private set; }
        public bool Ready => Viewing && !Closing && blend >= 1;
        public Transform[] Sockets { get; private set; }
        public Transform CameraAnchor { get; private set; }
        public Transform CameraTarget { get; private set; }
        public Transform Door { get; private set; }
        public event Action PowerRestored;
        readonly Dictionary<Renderer, bool> hands = new Dictionary<Renderer, bool>();
        static readonly Color[] colors = { new Color(1,.18f,.12f), new Color(.12f,.5f,1), new Color(1,.8f,.08f) };
        static readonly string[] symbols = { "A", "B", "C" };
        static readonly int[] mate = { 4,3,5 };
        readonly LineRenderer[] cables = new LineRenderer[3];
        readonly List<Material> materials = new List<Material>();
        AnimationClip doorClip; GameObject animationRoot;
        Camera camera; Vector3 previousPosition; Quaternion previousRotation; float previousFov, blend;
        Light lamp; Transform lampParent; Vector3 lampPosition; Quaternion lampRotation; bool lampEnabled;
        int dragging = -1; Vector2 pointer; bool padPointer, released;
        string feedback = "Arrastra cada cable hasta el terminal con el mismo color y letra.";
        Action onClosed; GUIStyle text; float errorUntil;

        Transform Find(string name)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            throw new InvalidOperationException("Cajetín: falta el marcador " + name);
        }
        public void Initialize(P13GddDirector director)
        {
            Director = director; Door = Find("Door"); CameraAnchor = Find("CameraPosition"); CameraTarget = Find("CameraTarget");
            Sockets = new Transform[6];
            for (int i=0;i<3;i++) { Sockets[i]=Find("Socket_Left_"+i); Sockets[i+3]=Find("Socket_Right_"+i); }
            animationRoot = gameObject;
            // Importer extracts the Blender action into a separate Resources asset.
            doorClip = Resources.Load<AnimationClip>("Models/ElectricalBox/DoorOpen");
            if (!doorClip)
                foreach (var clip in Resources.LoadAll<AnimationClip>("Models/ElectricalBox/ElectricalBox"))
                    if (!clip.name.StartsWith("__preview__")) { doorClip = clip; break; }
            if (!doorClip) throw new InvalidOperationException("El FBX del cajetín no importó su animación de Blender.");
            if (!GetComponent<BoxCollider>()) PrepareImportedModel();
            foreach (var animator in GetComponentsInChildren<Animator>()) animator.enabled = false;
            foreach (var animation in GetComponentsInChildren<Animation>()) animation.enabled = false;
            for (int i=0;i<3;i++)
            {
                var go=new GameObject("Cable_"+symbols[i]);go.transform.SetParent(transform,false);
                var line=go.AddComponent<LineRenderer>();cables[i]=line;line.positionCount=20;line.startWidth=line.endWidth=.009f;
                line.numCapVertices=5;line.numCornerVertices=4;line.useWorldSpace=true;line.generateLightingData=true;
                var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));material.color=colors[i];materials.Add(material);line.sharedMaterial=material;
                line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            SampleDoor(0);UpdateCables();
        }
        void PrepareImportedModel()
        {
            // Unity imports an FBX as a model prefab; this path uses the same real asset before editor baking.
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));materials.Add(material);
            material.SetTexture("_BaseMap",Resources.Load<Texture2D>("Models/ElectricalBox/Texture_0"));material.SetColor("_BaseColor",Color.white);
            material.SetTexture("_BumpMap",Resources.Load<Texture2D>("Models/ElectricalBox/Texture_2"));material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_MetallicGlossMap",Resources.Load<Texture2D>("Models/ElectricalBox/MetallicSmoothness"));material.EnableKeyword("_METALLICSPECGLOSSMAP");material.SetFloat("_Smoothness",1);
            foreach(var renderer in GetComponentsInChildren<Renderer>()) renderer.sharedMaterial=material;
            var housing=Find("Housing").GetComponent<MeshFilter>();
            var source=housing.sharedMesh.bounds;var bounds=new Bounds();
            for(int i=0;i<8;i++)
            {
                var point=source.center+Vector3.Scale(source.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                point=transform.InverseTransformPoint(housing.transform.TransformPoint(point));
                if(i==0) bounds=new Bounds(point,Vector3.zero);else bounds.Encapsulate(point);
            }
            var collider=gameObject.AddComponent<BoxCollider>();collider.center=bounds.center;collider.size=bounds.size;
        }
        void SampleDoor(float amount)
        {
            if(!doorClip) return;
            // Raw FBX clips can contain constant root curves; never let them move the placed cabinet.
            var position=transform.localPosition;var rotation=transform.localRotation;var scale=transform.localScale;
            // Blender action: frame 1 to 22 at 24 fps. The exported take may include a held tail.
            doorClip.SampleAnimation(animationRoot,Mathf.Min(doorClip.length, 21f / 24f)*amount);
            transform.localPosition=position;transform.localRotation=rotation;transform.localScale=scale;
        }
        public void Open(Action closed)
        {
            if (Viewing) return;
            camera=Director.Game.View;previousPosition=camera.transform.position;previousRotation=camera.transform.rotation;previousFov=camera.fieldOfView;
            hands.Clear();var hand=Director.Game.FirstPersonHand;
            if (hand) foreach(var renderer in hand.GetComponentsInChildren<Renderer>(true)) {hands[renderer]=renderer.enabled;renderer.enabled=false;}
            lamp=Director.Game.PuzzleFlashlight;
            if(lamp) {lampParent=lamp.transform.parent;lampPosition=lamp.transform.localPosition;lampRotation=lamp.transform.localRotation;lampEnabled=lamp.enabled;lamp.transform.SetParent(camera.transform,false);lamp.transform.localPosition=new Vector3(.07f,-.06f,.02f);lamp.transform.localRotation=Quaternion.identity;lamp.enabled=true;}
            pointer=new Vector2(Screen.width*.5f,Screen.height*.5f);padPointer=false;dragging=-1;blend=0;Closing=false;Viewing=true;onClosed=closed;
        }
        public void Close() { if(Viewing) {Closing=true;dragging=-1;} }
        public void CloseImmediately()
        {
            if (!Viewing) return;
            blend=0;ApplyView();RestoreView();
        }
        void RestoreView()
        {
            if(camera) {camera.transform.SetPositionAndRotation(previousPosition,previousRotation);camera.fieldOfView=previousFov;}
            foreach(var pair in hands) if(pair.Key) pair.Key.enabled=pair.Value;hands.Clear();
            if(lamp) {lamp.transform.SetParent(lampParent,false);lamp.transform.localPosition=lampPosition;lamp.transform.localRotation=lampRotation;lamp.enabled=lampEnabled;}
            Viewing=Closing=false;dragging=-1;var callback=onClosed;onClosed=null;callback?.Invoke();
        }
        void LateUpdate()
        {
            if(!Director) return;
            if(Viewing)
            {
                blend=Mathf.MoveTowards(blend,Closing?0:1,Time.unscaledDeltaTime/ .65f);ApplyView();
                if(Closing && blend<=0) RestoreView();
                else if(Ready) HandleDrag();
            }
            UpdateCables();
        }
        void ApplyView()
        {
            float t=Mathf.SmoothStep(0,1,blend);
            if(camera) {camera.transform.position=Vector3.Lerp(previousPosition,CameraAnchor.position,t);camera.transform.rotation=Quaternion.Slerp(previousRotation,Quaternion.LookRotation(CameraTarget.position-CameraAnchor.position,transform.up),t);camera.fieldOfView=Mathf.Lerp(previousFov,42,t);}
            SampleDoor(t);
            if(lamp) lamp.enabled=true;
        }
        void HandleDrag()
        {
            bool down=false,up=false;
            var mouse=Mouse.current;var pad=Gamepad.current;
            if(mouse!=null && (mouse.delta.ReadValue().sqrMagnitude>0 || mouse.leftButton.wasPressedThisFrame)) padPointer=false;
            if(pad!=null && (pad.leftStick.ReadValue().sqrMagnitude>.04f || pad.buttonSouth.wasPressedThisFrame)) padPointer=true;
            if(padPointer && pad!=null) {var delta=pad.leftStick.ReadValue();pointer+=delta*Time.unscaledDeltaTime*Mathf.Min(Screen.width,Screen.height)*.8f;down=pad.buttonSouth.wasPressedThisFrame;up=pad.buttonSouth.wasReleasedThisFrame;}
            else if(mouse!=null) {pointer=mouse.position.ReadValue();down=mouse.leftButton.wasPressedThisFrame;up=mouse.leftButton.wasReleasedThisFrame;}
            pointer.x=Mathf.Clamp(pointer.x,0,Screen.width);pointer.y=Mathf.Clamp(pointer.y,0,Screen.height);
            if(down) dragging=Pick(pointer,0,3);
            if(up && dragging>=0)
            {
                int end=Pick(pointer,3,6);if(end>=0) FinishDrag(dragging,end);dragging=-1;
            }
        }
        int Pick(Vector2 position,int start,int end)
        {
            float radius=Mathf.Max(20,Screen.height*.035f),best=radius*radius;int found=-1;
            for(int i=start;i<end;i++)
            {
                if(Director.Circuit.IsConnected(i)) continue;
                var screen=camera.WorldToScreenPoint(Sockets[i].position);if(screen.z<=0) continue;
                float distance=((Vector2)screen-position).sqrMagnitude;if(distance<best) {best=distance;found=i;}
            }
            return found;
        }
        public CableCircuit.Result FinishDrag(int start,int end)
        {
            if(!Ready || start<0 || start>=3 || end<3 || end>=6) return CableCircuit.Result.Ignored;
            var result=Director.Connect(start,end);
            if(result==CableCircuit.Result.Wrong) {errorUntil=Time.unscaledTime+.6f;feedback="No coincide. Busca el mismo color y letra; tus conexiones se conservan.";}
            if(result==CableCircuit.Result.Connected) feedback="Conexión fijada. Continúa con el siguiente cable.";
            return result;
        }
        public void NotifyPowerRestored() { if(released) return; released=true;PowerRestored?.Invoke(); }
        public void ResetPuzzle() {CloseImmediately();released=false;feedback="Arrastra cada cable hasta el terminal con el mismo color y letra.";UpdateCables();}
        void UpdateCables()
        {
            if(Sockets==null) return;
            for(int i=0;i<3;i++)
            {
                // The cable sockets sit in front of the interior; hide their visuals behind a closed lid.
                cables[i].enabled = Ready;
                if (!Ready) continue;
                Vector3 from=Sockets[i].position,to=from-transform.up*.07f;
                if(Director.Circuit.IsConnected(i)) to=Sockets[mate[i]].position;
                else if(Viewing && dragging==i && camera)
                {
                    var plane=new Plane((CameraAnchor.position-CameraTarget.position).normalized,from);
                    var ray=camera.ScreenPointToRay(pointer);if(plane.Raycast(ray,out float distance)) to=ray.GetPoint(distance);
                }
                for(int j=0;j<20;j++) {float t=j/19f;cables[i].SetPosition(j,Vector3.Lerp(from,to,t)-transform.up*Mathf.Sin(t*Mathf.PI)*.035f);}
            }
        }
        public void Draw()
        {
            if(!Viewing || !camera) return;
            var old=GUI.matrix;GUI.matrix=Matrix4x4.identity;
            if(text==null) text=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,wordWrap=true};
            text.fontSize=Mathf.Clamp(Mathf.RoundToInt(Screen.height*.023f),14,28);
            if(Ready)
            {
                for(int i=0;i<6;i++)
                {
                    int color=i<3?i:i==3?1:i==4?0:2;var point=camera.WorldToScreenPoint(Sockets[i].position);
                    if(point.z<=0) continue;
                    GUI.color=Time.unscaledTime<errorUntil?Color.white:colors[color];
                    var rect=new Rect(point.x-23,Screen.height-point.y-18,46,36);
                    GUI.Label(rect,(Director.Circuit.IsConnected(i)?"✓ ":"")+symbols[color],text);
                }
                GUI.color=Color.white;
                GUI.Label(new Rect(Screen.width*.12f,Screen.height*.78f,Screen.width*.76f,60),feedback,text);
                GUI.Label(new Rect(Screen.width*.12f,Screen.height*.87f,Screen.width*.76f,45),"Cables "+Director.Circuit.Connections+"/3 · Ratón: arrastrar · Mando: stick + mantener A · Esc/B: salir",text);
                if(GUI.Button(new Rect(Screen.width*.5f-80,Screen.height-48,160,34),"Cerrar panel")) Director.CloseModal();
                if(padPointer) GUI.Label(new Rect(pointer.x-12,Screen.height-pointer.y-15,24,30),"+",text);
            }
            GUI.color=Color.white;GUI.matrix=old;
        }
        void OnDisable() {CloseImmediately();}
        void OnDestroy() {CloseImmediately();foreach(var material in materials) if(material) Destroy(material);}
    }
}
