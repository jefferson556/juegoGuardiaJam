using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Piso13.Realidad;
namespace Piso13.Editor
{
    public static class P13GuardVisionTests
    {
        public static int Checks { get; private set; }
        public static readonly Vector3 Reported = new Vector3(-1.120394f,.8f,-4.677587f);
        static void Check(bool value,string message) { if(!value) throw new InvalidOperationException(message); Checks++; }
        public static void Prepare(P13RealidadGame g,Vector3 player)
        {
            g.StartGameSession(); g.ShowModal=false; g.ModalDismissed=true; g.CCTV=false;
            g.IsPlayerMovementFrozen=true; g.IsRealityFrozen=true; g.Sleep=100;
            g.Flashlight=false; g.Crouched=false; g.PlayerPosition=player; g.EyeHeight=1.65f;
            P13HidingSpot.SetPlayerHidden(false,Vector3.zero);
            g.Enemy.gameObject.SetActive(true); g.Enemy.ApplySpawnPosition(); g.Enemy.Pause(false);
        }
        public static void Place(P13RealidadEnemy e,Vector3 pos,Vector3 target)
        {
            NavMeshHit h; Check(NavMesh.SamplePosition(pos,out h,1,NavMesh.AllAreas),"Fuera de NavMesh "+pos);
            Check(e.Agent.Warp(h.position),"Warp rechazado"); e.Position=h.position;
            var d=target-h.position; d.y=0; e.Root.rotation=Quaternion.LookRotation(d); e.Yaw=e.Root.eulerAngles.y;
            Physics.SyncTransforms();
        }
        static void ValidateGeometry(P13RealidadGame g)
        {
            var e=g.Enemy; var world=g.World; var agent=e.Agent;
            var wall=new GameObject("Test_OcclusionWall");
            try
            {
                g.World=null; e.Agent=null; e.Position=new Vector3(1000,.86f,1000);
                g.PlayerPosition=new Vector3(1000,.8f,1004);
                Check(e.HasLineOfSightToPlayer(),"Segmento libre bloqueado");
                var box=wall.AddComponent<BoxCollider>(); box.size=new Vector3(2,3,.08f);
                wall.transform.position=new Vector3(1000,1.5f,1003.95f); Physics.SyncTransforms();
                Check(!e.HasLineOfSightToPlayer(),"Caché o margen final saltó pared cercana");
                g.PlayerPosition=new Vector3(1000,1.65f,1004);
                Check(!e.HasLineOfSightToPlayer()&&Mathf.Abs(e.SightHead.y-1.55f)<.001f,"Y lógico elevó ojos");
                wall.transform.position=new Vector3(1000,1.5f,1004); Physics.SyncTransforms();
                Check(!e.HasLineOfSightToPlayer(),"Destino dentro de pared permitido");
                wall.transform.position=new Vector3(1000,1.5f,1000); box.size=new Vector3(2,3,1); Physics.SyncTransforms();
                Check(!e.HasLineOfSightToPlayer(),"Origen dentro de pared permitido");
                wall.transform.position=new Vector3(1000,.7f,1002); box.size=new Vector3(2,1.4f,.08f); Physics.SyncTransforms();
                bool visible=e.HasLineOfSightToPlayer();
                Check(visible&&e.SightHeadClear&&!e.SightTorsoClear,"Cobertura parcial: visible="+visible+" head="+e.SightHeadClear+" torso="+e.SightTorsoClear+" eye="+e.SightEye+" target="+e.SightTorso+" wall="+box.bounds);
            }
            finally { UnityEngine.Object.DestroyImmediate(wall); g.World=world; e.Agent=agent; }
            Prepare(g,Reported);
        }
        [MenuItem("Piso 13/Pruebas/Validar oclusión guardia (Play Mode)")]
        public static void ValidateRuntime()
        {
            Checks=0; Check(EditorApplication.isPlaying,"Requiere Play Mode");
            var g=P13RealidadGame.Instance; Check(g!=null&&g.Enemy!=null,"Juego no inicializado");
            Prepare(g,Reported);
            ValidateGeometry(g);
            var e=g.Enemy;
            var p3=e.PatrolWaypoints.Single(p=>p!=null&&p.name=="Punto3");
            foreach(float y in new[]{.8f,1.65f})
            {
                e.ApplySpawnPosition(); e.StartHunting();
                g.PlayerPosition=new Vector3(Reported.x,y,Reported.z);
                Place(e,p3.position,g.PlayerPosition); e.Tick(.25f);
                Check(!e.SeesPlayer&&!e.CurrentTargetPosition.HasValue,"Visión a través de pared Punto3 Y="+y);
                Check(!e.HasLineOfSightToPlayer()&&e.SightBlocker!=null,"Sin bloqueante Punto3");
                Debug.Log("[Test] Punto3 Y="+y+" Sees="+e.SeesPlayer+" blocker="+e.SightBlocker.name);
            }
            Prepare(g,Reported);
        }
    }
}
