using System;
using System.Collections.Generic;
using UnityEngine;

namespace Piso13.Realidad
{
    [DisallowMultipleComponent]
    public sealed class P13MannequinPuzzle : MonoBehaviour
    {
        [Serializable]
        public sealed class MannequinEntry
        {
            public P13MannequinRole Role;
            public string DisplayName;
            public Transform Root;
            public Collider ReportCollider;
            public ParticleSystem SmokeEffect;
            public bool IsAnomaly;
            public Color SmokeColor = new Color(0.62f, 0.62f, 0.62f, 0.65f);
            [NonSerialized] public bool IsReported;
        }

        [Header("Mano y Linterna del Jugador")]
        public Transform ItemHoldAnchor;
        public GameObject FlashlightMesh;

        [Header("Ítems y Anclajes")]
        public List<P13MannequinItem> Items = new List<P13MannequinItem>();
        public List<P13MannequinSocket> Sockets = new List<P13MannequinSocket>();
        public List<MannequinEntry> Mannequins = new List<MannequinEntry>();

        [Header("Interacción")]
        [Min(0.5f)] public float InteractionDistance = 1.35f;
        [Min(0.5f)] public float ReportDistance = 3.0f;
        public LayerMask InteractionMask = Physics.DefaultRaycastLayers;

        public P13MannequinItem HeldItem { get; private set; }
        public bool IsHoldingItem => HeldItem != null;
        public bool SmokeActivated { get; private set; }
        public bool AreMannequinsReportable { get; private set; }
        public bool AnomalyReported { get; private set; }

        bool _flashlightWasOnBeforeHold;
        bool _hasSavedFlashlightState;

        public static bool IsPlacementCorrect(P13MannequinRole role, P13MannequinSocketSlot slot, P13MannequinItemId itemId)
        {
            if (role == P13MannequinRole.Policia)
            {
                if (slot == P13MannequinSocketSlot.ManoDerecha) return itemId == P13MannequinItemId.RadioPoli;
                if (slot == P13MannequinSocketSlot.ManoIzquierda) return itemId == P13MannequinItemId.BotellaV220;
                return false;
            }
            if (role == P13MannequinRole.Quimico)
            {
                return slot == P13MannequinSocketSlot.Cara && itemId == P13MannequinItemId.MascaraGas;
            }
            if (role == P13MannequinRole.Electrico)
            {
                if (slot == P13MannequinSocketSlot.ManoDerecha) return itemId == P13MannequinItemId.Pinza;
                if (slot == P13MannequinSocketSlot.ManoIzquierda) return itemId == P13MannequinItemId.Papeles;
                return false;
            }
            return false;
        }

        public void ResetSession()
        {
            HeldItem = null;
            SmokeActivated = false;
            AreMannequinsReportable = false;
            AnomalyReported = false;
            _hasSavedFlashlightState = false;
            _flashlightWasOnBeforeHold = false;

            if (Sockets != null)
            {
                for (int i = 0; i < Sockets.Count; i++)
                    if (Sockets[i] != null) Sockets[i].ResetSession();
            }

            if (Items != null)
            {
                for (int i = 0; i < Items.Count; i++)
                    if (Items[i] != null) Items[i].ResetSession();
            }

            if (Mannequins != null)
            {
                for (int i = 0; i < Mannequins.Count; i++)
                {
                    var m = Mannequins[i];
                    if (m == null) continue;
                    m.IsReported = false;
                    if (m.ReportCollider != null) m.ReportCollider.enabled = false;
                    if (m.SmokeEffect != null)
                    {
                        m.SmokeEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        m.SmokeEffect.gameObject.SetActive(false);
                    }
                }
            }

            if (FlashlightMesh != null) FlashlightMesh.SetActive(true);
        }

        public bool AreAllCorrectItemsPlaced()
        {
            bool hasPoliciaRight = false;
            bool hasPoliciaLeft = false;
            bool hasQuimicoFace = false;
            bool hasElectricoRight = false;
            bool hasElectricoLeft = false;

            if (Sockets == null) return false;
            for (int i = 0; i < Sockets.Count; i++)
            {
                var s = Sockets[i];
                if (s == null || s.PlacedItem == null) continue;
                var id = s.PlacedItem.ItemId;
                if (s.MannequinRole == P13MannequinRole.Policia && s.Slot == P13MannequinSocketSlot.ManoDerecha && id == P13MannequinItemId.RadioPoli) hasPoliciaRight = true;
                else if (s.MannequinRole == P13MannequinRole.Policia && s.Slot == P13MannequinSocketSlot.ManoIzquierda && id == P13MannequinItemId.BotellaV220) hasPoliciaLeft = true;
                else if (s.MannequinRole == P13MannequinRole.Quimico && s.Slot == P13MannequinSocketSlot.Cara && id == P13MannequinItemId.MascaraGas) hasQuimicoFace = true;
                else if (s.MannequinRole == P13MannequinRole.Electrico && s.Slot == P13MannequinSocketSlot.ManoDerecha && id == P13MannequinItemId.Pinza) hasElectricoRight = true;
                else if (s.MannequinRole == P13MannequinRole.Electrico && s.Slot == P13MannequinSocketSlot.ManoIzquierda && id == P13MannequinItemId.Papeles) hasElectricoLeft = true;
            }

            return hasPoliciaRight && hasPoliciaLeft && hasQuimicoFace && hasElectricoRight && hasElectricoLeft;
        }

        bool CanUse(P13RealidadGame game)
        {
            return game != null && game.isActiveAndEnabled && game.Phase == P13RealidadGame.GamePhase.Playing &&
                   !game.CCTV && !game.ShowModal && !game.IsPlayerMovementFrozen && !game.IsPhoneCallActive && !game.IsInLocker;
        }

        void SetHoldingVisualState(P13RealidadGame game, bool holding)
        {
            if (holding)
            {
                if (!_hasSavedFlashlightState && game != null)
                {
                    _flashlightWasOnBeforeHold = game.Flashlight;
                    _hasSavedFlashlightState = true;
                }
                if (FlashlightMesh != null) FlashlightMesh.SetActive(false);
                if (game != null) game.SetFlashlightForItemHold(false);
            }
            else
            {
                if (FlashlightMesh != null) FlashlightMesh.SetActive(true);
                if (game != null && _hasSavedFlashlightState)
                {
                    game.SetFlashlightForItemHold(_flashlightWasOnBeforeHold);
                }
                _hasSavedFlashlightState = false;
            }
        }

        void ActivateAllSmokeAndReporting()
        {
            if (SmokeActivated) return;
            SmokeActivated = true;
            AreMannequinsReportable = true;

            if (Mannequins != null)
            {
                for (int i = 0; i < Mannequins.Count; i++)
                {
                    var m = Mannequins[i];
                    if (m == null) continue;
                    if (m.ReportCollider != null) m.ReportCollider.enabled = true;
                    if (m.SmokeEffect != null)
                    {
                        m.SmokeEffect.gameObject.SetActive(true);
                        var main = m.SmokeEffect.main;
                        main.startColor = m.SmokeColor;
                        m.SmokeEffect.Clear(true);
                        m.SmokeEffect.Play(true);
                    }
                }
            }

            // Desactivar colliders de sockets para que el raycast de [R] alcance limpiamente a los 3 maniquíes
            if (Sockets != null)
            {
                for (int i = 0; i < Sockets.Count; i++)
                    if (Sockets[i] != null && Sockets[i].InteractionCollider != null)
                        Sockets[i].InteractionCollider.enabled = false;
            }
        }

        bool RaycastTarget(Camera cam, float maxDist, out P13MannequinSocket socket, out P13MannequinItem item, out P13MannequinReturnPoint returnPoint)
        {
            socket = null;
            item = null;
            returnPoint = null;
            if (cam == null) return false;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            // Permitir alcance vertical hasta objetos en el suelo (p.ej. Pinza) exigiendo cercanía horizontal <= maxDist
            float rayLength = maxDist + 0.65f;
            var hits = Physics.RaycastAll(ray, rayLength, InteractionMask, QueryTriggerInteraction.Collide);
            if (hits == null || hits.Length == 0) return false;
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            Vector2 camXZ = new Vector2(cam.transform.position.x, cam.transform.position.z);

            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;

                // Si impactó primero con un muro/sólido que no es trigger ni parte de los maniquíes, detener el raycast
                if (!col.isTrigger && col.GetComponentInParent<P13MannequinPuzzle>() == null &&
                    col.GetComponentInParent<P13MannequinItem>() == null &&
                    col.GetComponentInParent<P13MannequinSocket>() == null)
                {
                    break;
                }

                Vector2 hitXZ = new Vector2(hits[i].point.x, hits[i].point.z);
                if (Vector2.Distance(camXZ, hitXZ) > maxDist) continue;

                if (HeldItem != null)
                {
                    var rp = col.GetComponentInParent<P13MannequinReturnPoint>();
                    if (rp != null && rp.Item == HeldItem)
                    {
                        returnPoint = rp;
                        return true;
                    }
                }

                var s = col.GetComponentInParent<P13MannequinSocket>();
                if (s != null && Sockets.Contains(s))
                {
                    socket = s;
                    item = s.PlacedItem;
                    return true;
                }

                var it = col.GetComponentInParent<P13MannequinItem>();
                if (it != null && Items.Contains(it) && !it.IsHeld)
                {
                    item = it;
                    socket = it.PlacedSocket;
                    return true;
                }
            }
            return false;
        }

        MannequinEntry RaycastReportableMannequin(Camera cam)
        {
            if (!AreMannequinsReportable || cam == null || Mannequins == null) return null;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            var hits = Physics.RaycastAll(ray, ReportDistance, InteractionMask, QueryTriggerInteraction.Collide);
            if (hits == null || hits.Length == 0) return null;
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                for (int m = 0; m < Mannequins.Count; m++)
                {
                    var entry = Mannequins[m];
                    if (entry == null || entry.IsReported) continue;
                    if (entry.ReportCollider == col || (entry.Root != null && col.transform.IsChildOf(entry.Root)))
                    {
                        return entry;
                    }
                }
                if (!col.isTrigger) break;
            }
            return null;
        }

        public string GetPrompt(P13RealidadGame game)
        {
            if (!CanUse(game) || game.View == null) return null;

            if (AreMannequinsReportable)
            {
                var rep = RaycastReportableMannequin(game.View);
                if (rep != null)
                {
                    return $"{rep.DisplayName}: ¿Deseas reportar que encontraste una anomalía? [R]";
                }
            }

            if (SmokeActivated) return null;

            P13MannequinSocket socket;
            P13MannequinItem item;
            P13MannequinReturnPoint returnPoint;
            if (!RaycastTarget(game.View, InteractionDistance, out socket, out item, out returnPoint)) return null;

            if (HeldItem != null)
            {
                if (returnPoint != null && returnPoint.Item == HeldItem)
                {
                    return $"[E] Dejar {HeldItem.DisplayName}";
                }
                if (socket != null)
                {
                    if (!socket.CanAccept(HeldItem))
                    {
                        return HeldItem.Kind == P13MannequinItemKind.FaceMask
                            ? "La máscara solo puede colocarse en la cara"
                            : "Este objeto solo puede colocarse en una mano";
                    }
                    if (socket.PlacedItem != null)
                    {
                        return "Tienes que dejar el objeto donde estaba para tomar otro";
                    }
                    return $"[E] Colocar {HeldItem.DisplayName} en {socket.SlotLabel()}";
                }
                if (item != null)
                {
                    return "Tienes que dejar el objeto donde estaba para tomar otro";
                }
            }
            else
            {
                if (item != null)
                {
                    return $"[E] Recoger {item.DisplayName}";
                }
            }

            return null;
        }

        public bool TryInteract(P13RealidadGame game)
        {
            if (!CanUse(game) || game.View == null || SmokeActivated) return false;

            P13MannequinSocket socket;
            P13MannequinItem item;
            P13MannequinReturnPoint returnPoint;
            if (!RaycastTarget(game.View, InteractionDistance, out socket, out item, out returnPoint)) return false;

            if (HeldItem != null)
            {
                if (returnPoint != null && returnPoint.Item == HeldItem)
                {
                    var returning = HeldItem;
                    HeldItem = null;
                    returning.ReturnToInitialSpot();
                    SetHoldingVisualState(game, false);
                    if (game.Audio != null) game.Audio.Spatial("P13_UI_Hover", returning.InitialWorldCenter, 0.4f);
                    return true;
                }

                if (socket != null)
                {
                    if (!socket.CanAccept(HeldItem))
                    {
                        game.ShowNotification(
                            HeldItem.Kind == P13MannequinItemKind.FaceMask
                                ? "La máscara solo puede colocarse en la cara."
                                : "Este objeto solo puede colocarse en una mano.",
                            2.2f);
                        return true;
                    }

                    if (socket.PlacedItem != null)
                    {
                        game.ShowNotification("Tienes que dejar el objeto donde estaba para tomar otro", 2.8f);
                        return true;
                    }

                    var placing = HeldItem;
                    HeldItem = null;
                    socket.Place(placing);
                    SetHoldingVisualState(game, false);

                    if (!IsPlacementCorrect(socket.MannequinRole, socket.Slot, placing.ItemId))
                    {
                        game.ShowNotification("El técnico no necesita ese objeto", 3.0f);
                    }

                    if (game.Audio != null) game.Audio.Spatial("P13_UI_Hover", socket.transform.position, 0.5f);

                    if (AreAllCorrectItemsPlaced())
                    {
                        ActivateAllSmokeAndReporting();
                    }
                    return true;
                }

                if (item != null)
                {
                    game.ShowNotification("Tienes que dejar el objeto donde estaba para tomar otro", 2.8f);
                    return true;
                }

                return false;
            }

            // Mano vacía: recoger ítem (suelto o colocado en socket)
            if (item != null)
            {
                HeldItem = item;
                HeldItem.AttachToHand(ItemHoldAnchor);
                SetHoldingVisualState(game, true);
                if (game.Audio != null) game.Audio.Spatial("P13_UI_Hover", game.PlayerPosition, 0.4f);
                return true;
            }

            return false;
        }

        public bool TryReport(P13RealidadGame game)
        {
            if (!CanUse(game) || !AreMannequinsReportable || game.View == null) return false;
            var entry = RaycastReportableMannequin(game.View);
            if (entry == null) return false;

            if (entry.IsAnomaly)
            {
                if (!game.ReportFifthAnomaly()) return false;
                entry.IsReported = true;
                AnomalyReported = true;
                if (entry.ReportCollider != null) entry.ReportCollider.enabled = false;
                game.Reality = Mathf.Min(100f, game.Reality + 10f);
                if (game.Audio != null) game.Audio.Spatial("P13_UI_Hover", entry.Root != null ? entry.Root.position : game.PlayerPosition, 0.8f);
                game.ShowNotification($"¡ANOMALÍA ENCONTRADA!: {entry.DisplayName} (+10% Realidad)", 3.5f);
                Turno0313.NightJournal.RecordReality(entry.DisplayName, "Maniquí químico emitiendo humo verde anómalo");
                return true;
            }

            // Los otros 2 maniquíes (Policia / Electrico) son falsas alarmas
            game.Sleep = Mathf.Max(0f, game.Sleep - 10f);
            if (game.Audio != null) game.Audio.Spatial("P13_Door_Latch", entry.Root != null ? entry.Root.position : game.PlayerPosition, 0.6f);
            game.ShowNotification($"FALSA ALARMA: {entry.DisplayName} no es una anomalía (-10% Realidad)", 3.2f);
            if (game.Enemy != null) game.Enemy.OnFalseReport(game.PlayerPosition);
            return true;
        }
    }
}
