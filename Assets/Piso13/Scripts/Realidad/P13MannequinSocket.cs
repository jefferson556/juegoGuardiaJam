using System;
using System.Collections.Generic;
using UnityEngine;

namespace Piso13.Realidad
{
    public enum P13MannequinRole
    {
        Policia,
        Quimico,
        Electrico
    }

    public enum P13MannequinSocketSlot
    {
        ManoIzquierda,
        ManoDerecha,
        Cara
    }

    [DisallowMultipleComponent]
    public sealed class P13MannequinSocket : MonoBehaviour
    {
        [Serializable]
        public sealed class PlacementOverride
        {
            public P13MannequinItemId ItemId;
            public Vector3 LocalPosition = Vector3.zero;
            public Vector3 LocalEuler = Vector3.zero;
            public bool OverrideScale = false;
            public Vector3 LocalScale = Vector3.one;
        }

        [Header("Identidad del anclaje")]
        public P13MannequinRole MannequinRole;
        public P13MannequinSocketSlot Slot;
        public Collider InteractionCollider;

        [Header("Pose por defecto al colocar un objeto (editable en Inspector)")]
        public Vector3 DefaultLocalPosition = Vector3.zero;
        public Vector3 DefaultLocalEuler = Vector3.zero;

        [Header("Ajustes específicos por objeto (opcional)")]
        public List<PlacementOverride> ItemOverrides = new List<PlacementOverride>();

        public P13MannequinItemKind AcceptedKind =>
            Slot == P13MannequinSocketSlot.Cara ? P13MannequinItemKind.FaceMask : P13MannequinItemKind.HandItem;

        public P13MannequinItem PlacedItem { get; private set; }

        void Awake()
        {
            if (InteractionCollider == null) InteractionCollider = GetComponent<Collider>();
        }

        public bool CanAccept(P13MannequinItem item)
        {
            return item != null && item.Kind == AcceptedKind;
        }

        public void Place(P13MannequinItem item)
        {
            if (item == null) return;
            Vector3 pos = DefaultLocalPosition;
            Vector3 euler = DefaultLocalEuler;
            bool overrideScale = false;
            Vector3 scale = Vector3.one;

            if (ItemOverrides != null)
            {
                for (int i = 0; i < ItemOverrides.Count; i++)
                {
                    var ov = ItemOverrides[i];
                    if (ov != null && ov.ItemId == item.ItemId)
                    {
                        pos = ov.LocalPosition;
                        euler = ov.LocalEuler;
                        overrideScale = ov.OverrideScale;
                        scale = ov.LocalScale;
                        break;
                    }
                }
            }

            PlacedItem = item;
            item.AttachToSocket(this, pos, euler, overrideScale, scale);
        }

        public void ClearReferenceOnly(P13MannequinItem item)
        {
            if (PlacedItem == item) PlacedItem = null;
        }

        public void ResetSession()
        {
            PlacedItem = null;
            if (InteractionCollider != null) InteractionCollider.enabled = true;
        }

        public string SlotLabel()
        {
            switch (Slot)
            {
                case P13MannequinSocketSlot.ManoIzquierda: return "mano izquierda";
                case P13MannequinSocketSlot.ManoDerecha: return "mano derecha";
                default: return "cara";
            }
        }
    }
}
