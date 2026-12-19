using System.IO;
using System.Collections.Generic;
using System.Linq;
using Piso13.Realidad;
using Turno0313;
using UnityEngine;

namespace Piso13.Editor
{
    public static partial class NightAccessChecks
    {
        static void Look(P13RealidadGame g, Vector3 eye, Vector3 target)
        {
            var rotation = Quaternion.LookRotation(target - eye);
            g.PlayerPosition = new Vector3(eye.x, .8f, eye.z);
            g.EyeHeight = eye.y;
            g.Yaw = rotation.eulerAngles.y;
            g.Pitch = Mathf.DeltaAngle(0, rotation.eulerAngles.x);
            g.View.transform.SetPositionAndRotation(eye, rotation);
            Physics.SyncTransforms();
        }

        static void Inspect(P13RealidadGame g, string room, float x, float z)
        {
            var door = g.Data.doors.Single(d => d.id == room);
            var center = (door.hinge + door.Tip(0)) * .5f + Vector3.up * .8f;
            var side = door.hinge.x < 30 ? Vector3.left : Vector3.right;
            Aim(g, center - side * .95f, side.x * 90);
            Check(g.Access.TryInteract(), "No abre " + room);
            for (int i = 0; i < 25; i++) g.Access.TickDoors(.05f);
            var prop = g.World.Root.Find("Noche 3/Utilería de oficina").Cast<Transform>()
                .Single(t => Mathf.Abs(t.position.x - x) < .01f && Mathf.Abs(t.position.z - z) < .01f);
            var box = prop.GetComponent<BoxCollider>();
            // Follow walkable points from the hall to a real interaction position.
            var queue = new Queue<Vector2Int>();
            var seen = new HashSet<Vector2Int>();
            Vector3 origin = center - side * .95f;
            queue.Enqueue(Vector2Int.zero);
            seen.Add(Vector2Int.zero);
            while (queue.Count > 0)
            {
                var tile = queue.Dequeue();
                var point = origin + new Vector3(tile.x, 0, tile.y) * .15f;
                if (!g.World.CanStand(point)) continue;
                var eye = new Vector3(point.x, 1.65f, point.z);
                if (Vector3.Distance(eye, box.bounds.center) < 2.25f && Vector3.Dot(point-center, side) > .5f)
                {
                    Look(g, eye, box.bounds.center);
                    if (g.Access.Memories.Prompt() != null)
                    {
                        Capture(g.View, "Recuerdo-" + room);
                        File.AppendAllText(Output+"PlayMode.txt","PASS acceso a " + room + " desde " + point + "\n");
                        return;
                    }
                }
                for (int i = 0; i < 4; i++)
                {
                    var next = tile + (i == 0 ? Vector2Int.left : i == 1 ? Vector2Int.right :
                        i == 2 ? Vector2Int.up : Vector2Int.down);
                    if (next.sqrMagnitude < 1600 && seen.Add(next)) queue.Enqueue(next);
                }
            }
            Check(false, "Objeto inaccesible en " + room + " " + box.bounds);
        }

        static void ReportChemical(P13RealidadGame g)
        {
            void Approach(Vector3 point)
            {
                Look(g, new Vector3(point.x, 1.65f, point.z - .9f), point);
            }
            var panel = g.SceneBindings.EmergencyPuzzle;
            foreach (var color in new[] { P13PuzzleColor.Azul, P13PuzzleColor.Rojo, P13PuzzleColor.Amarillo, P13PuzzleColor.Verde })
                panel.PressColor(color);
            Approach(panel.FinalButton.InteractionCollider.bounds.center);
            Check(panel.IsComplete && panel.TryInteract(g), "Puerta falsa del panel");
            var puzzle = g.SceneBindings.MannequinPuzzle;
            foreach (var socket in puzzle.Sockets)
            {
                var item = puzzle.Items.SingleOrDefault(i => P13MannequinPuzzle.IsPlacementCorrect(socket.MannequinRole, socket.Slot, i.ItemId));
                if (!item) continue;
                Approach(item.InteractionCollider.bounds.center);
                Check(puzzle.TryInteract(g) && puzzle.HeldItem == item, "Recoger " + item.ItemId);
                Approach(socket.transform.position);
                Check(puzzle.TryInteract(g) && socket.PlacedItem == item, "Colocar " + item.ItemId);
            }
            Check(puzzle.SmokeActivated && puzzle.AreMannequinsReportable, "Humo de los maniquíes");
            Approach(puzzle.Mannequins.Single(m => m.IsAnomaly).ReportCollider.bounds.center);
            Check(puzzle.TryReport(g) && puzzle.AnomalyReported && g.FifthAnomalyReported, "Reporte del químico");
            File.AppendAllText(Output+"PlayMode.txt","PASS panel de colores, objetos de maniquíes, humo y reporte del químico\n");
        }

        static void Finale(P13RealidadGame g)
        {
            var memories = g.Access.Memories;
            var circuit = g.Gdd;
            var box = circuit.ElectricalBox;
            switch (stage)
            {
                case 6:
                    if (!g.HasFlashlight) g.TryPickupFlashlight();
                    if (!g.Flashlight) g.TryToggleFlashlight();
                    g.DisableEnemyForTesting = true;
                    g.TriggerAlertModal();
                    g.DismissModal();
                    Check(!g.ReportFifthAnomaly() && !circuit.Blackout, "Fallo del orden inicial");
                    g.OnFourAnomaliesCompleted();
                    ReportChemical(g);
                    Check(!g.ReportFifthAnomaly(), "Reporte único");
                    g.Menus.Ending.EvaluateProgress();
                    Check(circuit.Blackout && !g.EndingSequenceTriggered, "La llamada se adelantó al apagón");
                    Aim(g, new Vector3(0,.8f,-5.9f), 180);
                    Check(g.Access.TryInteract() && !g.Access.Travelling, "Ascensor sin suministro");
                    Look(g, box.CameraAnchor.position, box.CameraTarget.position);
                    Check(circuit.TryInteract() && circuit.CircuitOpen, "Abrir cajetín");
                    break;
                case 7:
                    if (!box.Ready) return;
                    circuit.Connect(0,4);
                    circuit.Connect(1,3);
                    circuit.Connect(2,5);
                    Check(circuit.BlackoutCompleted && !g.EndingSequenceTriggered, "Reparación sin anticipar la llamada");
                    break;
                case 8:
                    if (box.Viewing || circuit.ConsumedInput) return;
                    File.AppendAllText(Output+"PlayMode.txt","PASS quinta anomalía, apagón, cajetín y tres conexiones\n");
                    Aim(g, new Vector3(0,.8f,-5.9f), 180);
                    Check(g.Access.TryInteract() && g.Access.Travelling, "Descenso después del apagón");
                    break;
                case 9:
                    if (g.Access.Travelling) return;
                    Check(memories.Exploring && !g.EndingSequenceTriggered, "Búsqueda en piso 12");
                    Inspect(g, "recepcion", 24.59f, -3.6f);
                    Check(memories.TryInteract() && memories.Count == 1 && !memories.TryInteract(), "Ficha única");
                    Check(!g.EndingSequenceTriggered, "Final sin las tres pistas");
                    break;
                case 10:
                    Inspect(g, "archivo", 35.46f, .68f);
                    if (g.Flashlight) g.TryToggleFlashlight();
                    Check(!g.Flashlight && memories.TryInteract() && memories.Count == 1, "El archivo requiere luz");
                    Check(g.TryToggleFlashlight(), "Encender linterna");
                    break;
                case 11:
                    if (memories.Count < 2)
                    {
                        Check(memories.Prompt() != null && g.Flashlight, "Se perdió la firma");
                        return;
                    }
                    Inspect(g, "ritual", 33.64f, 17.03f);
                    Check(memories.TryInteract() && !memories.Complete, "Silla a oscuras");
                    g.TryToggleFlashlight();
                    Check(memories.TryInteract() && memories.Complete && !g.EndingSequenceTriggered, "Tercer recuerdo");
                    Check(NightJournal.Entries.Count(n => n.Chapter == "Recuerdos" && n.Night == 3) == 3, "Tres recuerdos en la libreta");
                    File.AppendAllText(Output+"PlayMode.txt","PASS ficha, firma con luz continua, silla a oscuras y libreta\n");
                    g.DisableEnemyForTesting = false;
                    Aim(g, new Vector3(30,.8f,-5.8f), 180);
                    Check(g.Access.TryInteract() && g.Access.Travelling, "Subir al piso 13");
                    break;
                case 12:
                    if (g.Access.Travelling) return;
                    Check(g.Access.Floor == 13 && g.EndingSequenceTriggered && !g.EndingPhoneRinging, "Regreso y cuenta atrás");
                    Check(g.Enemy.IsHunting && g.Enemy.State == RealidadEnemyState.Hunting && !g.Enemy.DisableProximityCapture, "Persecución final real");
                    Aim(g, new Vector3(0,.8f,-5.9f), 180);
                    Check(g.Access.TryInteract() && !g.Access.Travelling, "No se puede escapar al piso 12 en el cierre");
                    Look(g, g.VintagePhone.transform.position + new Vector3(0,.6f,-.85f), g.VintagePhone.transform.position);
                    break;
                case 13:
                    if (!g.EndingPhoneRinging) return;
                    Check(g.VintagePhone.IsEndingCall && g.VintagePhone.AnswerCall(), "Atender llamada final");
                    Check(g.IsRealityFrozen && g.IsPlayerMovementFrozen && !g.VintagePhone.CanSkipCall, "Protección de la escena final");
                    g.TriggerCapture();
                    Check(!g.Captured, "Captura durante la llamada");
                    File.AppendAllText(Output+"PlayMode.txt","PASS regreso, persecución, llamada de Elena e inmunidad al contestar\n");
                    break;
                case 14:
                    if (!g.CCTV) return;
                    Check(g.CameraIndex == 4, "La llamada debe mostrar CAM 05");
                    Check(g.SceneBindings.SleepingGuard.activeInHierarchy && !g.SceneBindings.Bed.activeSelf, "Gabriel en CAM 05");
                    Capture(g.View, "Final-CAM05");
                    break;
                case 15:
                    if (g.Phase != P13RealidadGame.GamePhase.DemoEnded) return;
                    g.RestartSession();
                    Check(!g.SceneBindings.SleepingGuard.activeInHierarchy && g.SceneBindings.Bed.activeSelf, "Reinicio de CAM 05");
                    Check(!g.EndingSequenceTriggered && !g.Gdd.Blackout && !g.Gdd.BlackoutCompleted && g.Access.Memories.Count == 0, "Reinicio de la noche");
                    File.AppendAllText(Output+"PlayMode.txt","PASS CAM 05, fin de demo y reinicio\n");
                    Finish("PASS "+checks+" comprobaciones en Play Mode",0);
                    return;
            }
            stage++;
        }
    }
}
