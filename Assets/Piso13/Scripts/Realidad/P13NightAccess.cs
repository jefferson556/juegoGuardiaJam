using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Piso13.Realidad
{
    // Sólo existe en Realidad, el turno que se carga al terminar el acto de cámaras.
    public sealed class P13NightAccess
    {
        sealed class Door
        {
            public DoorData Data;
            public Transform Pivot;
            public int ObstacleIndex;
            public float Progress, Target;
            public string Name;
            public bool Blocked;
            public Vector3 Center => (Data.hinge + Data.Tip(0)) * .5f + Vector3.up * 1.35f;
        }

        readonly P13RealidadGame game;
        readonly List<Door> doors = new List<Door>();
        readonly P13NightGeometry geometry;
        public P13RealidadWorld World { get; }
        public int Floor => World.IsFloor12(game.PlayerPosition) ? 12 : 13;
        public P13NightMemories Memories { get; }
        public bool Travelling { get; private set; }
        public int Destination { get; private set; }
        public float Fade { get; private set; }
        float elapsed;

        public P13NightAccess(P13RealidadGame game)
        {
            this.game = game;
            World = game.World;
            geometry = new P13NightGeometry(World);
            Memories = new P13NightMemories(game, geometry.Printer, geometry.Archive, geometry.Chair);
            foreach (var data in game.Data.doors)
            {
                // CreateData entrega una copia privada. Las reservas se habilitan en este turno.
                data.locked = false;
                var door = new Door { Data = data, ObstacleIndex = World.Leaves.Count };
                door.Name = data.floor == 13 ? "Sala técnica" : game.Data.rooms12
                    .OrderBy(room => (room.position - door.Center).sqrMagnitude).First().name;
                door.Name = door.Name.Replace("RECEPCION", "RECEPCIÓN").Replace("ADMINISTRACION", "ADMINISTRACIÓN")
                    .Replace("DIRECCION", "DIRECCIÓN").Replace("ENFERMERIA", "ENFERMERÍA");
                door.Pivot = geometry.CreateDoor(data, door.Name);
                doors.Add(door);
                World.Leaves.Add(default);
            }
        }

        public void Dispose() => geometry.Dispose();

        public void Reset()
        {
            Travelling = false;
            elapsed = Fade = 0;
            Memories.Reset();
            geometry.EnableFloor(World);
            geometry.SetLift(0);
            foreach (var door in doors)
            {
                door.Blocked = false;
                door.Target = door.Data.floor == 13 ? 1 : 0;
                Publish(door, door.Target);
            }
        }

        void Publish(Door door, float progress)
        {
            door.Progress = progress;
            float angle = Mathf.SmoothStep(0, 1, progress);
            door.Pivot.rotation = Quaternion.Euler(0, door.Data.yaw + door.Data.swing * angle, 0);
            World.Leaves[door.ObstacleIndex] = door.Data.Bounds(angle);
            if (door.Data.floor == 13) World.Revision++; // La IA solo navega por el piso 13.
        }

        public void TickDoors(float dt)
        {
            foreach (var door in doors)
            {
                if (door.Target == door.Progress) continue;
                var data = door.Data;
                float next = Mathf.MoveTowards(door.Progress, door.Target, dt / data.duration);
                var area = data.Bounds(Mathf.SmoothStep(0, 1, next));
                bool blocked = area.Overlaps(game.PlayerPosition, .35f) ||
                    (game.Enemy && game.Enemy.gameObject.activeInHierarchy && area.Overlaps(game.Enemy.Position, .48f));
                if (blocked && !door.Blocked && area.Overlaps(game.PlayerPosition, .35f))
                    game.ShowNotification("Apártate de la puerta para que pueda terminar de moverse.", 2f);
                door.Blocked = blocked;
                if (!blocked) Publish(door, next);
                game.Audio.Door(data.id, door.Center, door.Progress, door.Target == 0, !blocked);
            }
        }

        bool LookingAt(Vector3 target)
        {
            Vector3 eye = game.View.transform.position;
            Vector3 delta = target - eye;
            if (delta.sqrMagnitude > 2.6f * 2.6f) return false;
            // Permitir interactuar también pegado a la hoja o agachado.
            delta.y = 0;
            Vector3 forward = game.View.transform.forward;
            forward.y = 0;
            if (Vector3.Dot(forward.normalized, delta.normalized) < .78f) return false;
            foreach (var obstacle in World.Obstacles(Floor == 12, false))
                if (obstacle.Intersects(eye, target)) return false;
            return true;
        }

        bool Target(out Door found)
        {
            found = null;
            if (Travelling || game.Captured || game.CCTV || game.ShowModal || game.IsPhoneCallActive ||
                game.IsPlayerMovementFrozen || game.IsInLocker || game.Gdd.CircuitOpen || game.Menus.Paused) return false;
            int floor = Floor;
            if (LookingAt(geometry.LiftPoint(floor))) return true;
            foreach (var door in doors)
            {
                if (door.Data.floor != floor || !LookingAt(door.Center)) continue;
                found = door;
                return true;
            }
            return false;
        }

        string LiftBlock()
        {
            if (Floor != 13) return null;
            if (game.Gdd.Blackout) return "Ascensor sin energía";
            if (game.EndingSequenceTriggered) return "Vuelve al teléfono de la oficina";
            if (game.FifthAnomalyReported && game.SceneBindings && game.SceneBindings.MannequinPuzzle &&
                game.SceneBindings.MannequinPuzzle.IsHoldingItem) return "Devuelve el objeto antes de bajar";
            return null;
        }

        public string Prompt()
        {
            if (!Target(out var door)) return null;
            if (door == null) return LiftBlock() ?? (Floor == 13 ? "[E] Ascensor · Bajar al piso 12" : "[E] Ascensor · Subir al piso 13");
            return (door.Target == 0 ? "[E] Abrir · " : "[E] Cerrar · ") + door.Name;
        }

        public bool TryInteract()
        {
            if (!Target(out var door)) return false;
            if (door != null)
            {
                door.Blocked = false;
                door.Target = 1 - door.Target;
                if (Floor == 13 && game.Enemy) game.Enemy.AlertNoise(door.Center, .5f);
                return true;
            }
            string blocked = LiftBlock();
            if (blocked != null) { game.ShowNotification(blocked, 2); return true; }
            Destination = Floor == 13 ? 12 : 13;
            elapsed = Fade = 0;
            Travelling = true;
            game.IsSprinting = false;
            game.CurrentInteractionPrompt = "";
            game.Audio.Spatial("P13_Door_Open", game.PlayerPosition, .4f);
            return true;
        }

        public void TickLift(float dt)
        {
            if (!Travelling) return;
            float previous = elapsed;
            elapsed += dt;
            // Apertura y cierre en origen. El cambio de posición sucede a negro completo.
            float open = Mathf.SmoothStep(0, 1, elapsed / .5f) - Mathf.SmoothStep(0, 1, (elapsed - .7f) / .6f);
            open += Mathf.SmoothStep(0, 1, (elapsed - 2.35f) / .6f) - Mathf.SmoothStep(0, 1, (elapsed - 3.15f) / .55f);
            geometry.SetLift(open);
            Fade = Mathf.SmoothStep(0, 1, (elapsed - 1.25f) / .45f) - Mathf.SmoothStep(0, 1, (elapsed - 2.15f) / .45f);
            if (previous < 1.25f && elapsed >= 1.25f) game.Audio.Spatial("lift_motor", game.PlayerPosition, .55f);
            if (previous < 1.95f && elapsed >= 1.95f)
            {
                var landing = geometry.LiftPoint(Destination) + Vector3.forward * 1.85f;
                landing.y = game.PlayerPosition.y;
                if (World.CanStand(landing))
                {
                    game.PlayerPosition = landing;
                    game.Yaw = 180;
                    game.Pitch = 0;
                    game.Audio.Spatial("lift_ding", landing, .55f);
                }
                else Destination = Floor;
            }
            if (elapsed < 3.7f) return;
            Travelling = false;
            Fade = 0;
            geometry.SetLift(0);
            if (Floor == 13 && Memories.Complete)
            {
                game.StartFinalChase();
                return;
            }
            game.ShowNotification(Floor == 12 ? "Piso 12 · Administración. El pasillo está a tu espalda." : "Piso 13 · Vigilancia");
        }
    }
}
