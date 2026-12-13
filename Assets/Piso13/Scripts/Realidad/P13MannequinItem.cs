using UnityEngine;

namespace Piso13.Realidad
{
    public enum P13MannequinItemKind
    {
        HandItem,
        FaceMask
    }

    public enum P13MannequinItemId
    {
        MascaraGas,
        BotellaV220,
        RadioPoli,
        LataCoka,
        Pinza,
        Papeles
    }

    public sealed class P13MannequinReturnPoint : MonoBehaviour
    {
        public P13MannequinItem Item;
    }

    [DisallowMultipleComponent]
    public sealed class P13MannequinItem : MonoBehaviour
    {
        [Header("Identidad")]
        public P13MannequinItemId ItemId;
        public P13MannequinItemKind Kind = P13MannequinItemKind.HandItem;
        public string DisplayName = "Objeto";

        [Header("Ajuste al sostener en ManoLinterna (editable en Inspector)")]
        public Vector3 HoldLocalPosition = Vector3.zero;
        public Vector3 HoldLocalEuler = new Vector3(74.959f, 0f, 0f);
        public bool OverrideHoldScale = false;
        public Vector3 HoldLocalScale = Vector3.one;

        [Header("Retorno al punto original")]
        [Min(0.05f)] public float ReturnSpotRadius = 0.28f;

        [Header("Referencias")]
        public Collider InteractionCollider;

        public bool IsHeld { get; private set; }
        public P13MannequinSocket PlacedSocket { get; private set; }
        public Collider ReturnCollider => _returnCollider;
        public Vector3 InitialWorldCenter => _initialWorldCenter;

        bool _capturedInitial;
        Transform _initialParent;
        Vector3 _initialLocalPos;
        Quaternion _initialLocalRot;
        Vector3 _initialLocalScale;
        Vector3 _initialWorldScale;
        Vector3 _initialWorldCenter;
        GameObject _returnSpotObj;
        SphereCollider _returnCollider;

        void Awake()
        {
            if (InteractionCollider == null) InteractionCollider = GetComponent<Collider>();
            CaptureInitialState();
        }

        void OnDestroy()
        {
            if (_returnSpotObj != null)
            {
                Destroy(_returnSpotObj);
                _returnSpotObj = null;
                _returnCollider = null;
            }
        }

        public void CaptureInitialState()
        {
            if (_capturedInitial) return;
            _capturedInitial = true;
            _initialParent = transform.parent;
            _initialLocalPos = transform.localPosition;
            _initialLocalRot = transform.localRotation;
            _initialLocalScale = transform.localScale;
            _initialWorldScale = transform.lossyScale;

            if (InteractionCollider != null)
            {
                _initialWorldCenter = InteractionCollider.bounds.center;
            }
            else
            {
                var r = GetComponentInChildren<Renderer>();
                _initialWorldCenter = r != null ? r.bounds.center : transform.position;
            }
            EnsureReturnSpot();
        }

        void EnsureReturnSpot()
        {
            if (!Application.isPlaying || _returnSpotObj != null) return;
            _returnSpotObj = new GameObject(name + "_ReturnSpot");
            _returnSpotObj.transform.SetParent(_initialParent, false);
            _returnSpotObj.transform.position = _initialWorldCenter;
            _returnSpotObj.transform.rotation = Quaternion.identity;
            _returnSpotObj.transform.localScale = ComputeLocalScaleForWorld(_initialParent, Vector3.one);
            var rp = _returnSpotObj.AddComponent<P13MannequinReturnPoint>();
            rp.Item = this;
            _returnCollider = _returnSpotObj.AddComponent<SphereCollider>();
            _returnCollider.isTrigger = true;
            _returnCollider.radius = ReturnSpotRadius;
            _returnCollider.enabled = false;
        }

        public void ResetSession()
        {
            CaptureInitialState();
            if (PlacedSocket != null)
            {
                PlacedSocket.ClearReferenceOnly(this);
                PlacedSocket = null;
            }
            IsHeld = false;
            if (_returnCollider != null) _returnCollider.enabled = false;
            transform.SetParent(_initialParent, false);
            transform.localPosition = _initialLocalPos;
            transform.localRotation = _initialLocalRot;
            transform.localScale = _initialLocalScale;
            if (InteractionCollider != null) InteractionCollider.enabled = true;
            gameObject.SetActive(true);
        }

        public void AttachToHand(Transform anchor)
        {
            CaptureInitialState();
            EnsureReturnSpot();
            if (PlacedSocket != null)
            {
                PlacedSocket.ClearReferenceOnly(this);
                PlacedSocket = null;
            }
            IsHeld = true;
            if (InteractionCollider != null) InteractionCollider.enabled = false;
            if (_returnCollider != null) _returnCollider.enabled = true;
            transform.SetParent(anchor, false);
            transform.localPosition = HoldLocalPosition;
            transform.localRotation = Quaternion.Euler(HoldLocalEuler);
            if (OverrideHoldScale)
            {
                transform.localScale = HoldLocalScale;
            }
            else
            {
                transform.localScale = ComputeLocalScaleForWorld(anchor, _initialWorldScale);
            }
        }

        public void ReturnToInitialSpot()
        {
            CaptureInitialState();
            if (PlacedSocket != null)
            {
                PlacedSocket.ClearReferenceOnly(this);
                PlacedSocket = null;
            }
            IsHeld = false;
            if (_returnCollider != null) _returnCollider.enabled = false;
            transform.SetParent(_initialParent, false);
            transform.localPosition = _initialLocalPos;
            transform.localRotation = _initialLocalRot;
            transform.localScale = _initialLocalScale;
            if (InteractionCollider != null) InteractionCollider.enabled = true;
        }

        public void AttachToSocket(P13MannequinSocket socket, Vector3 localPos, Vector3 localEuler, bool overrideScale, Vector3 localScale)
        {
            CaptureInitialState();
            if (PlacedSocket != null && PlacedSocket != socket)
            {
                PlacedSocket.ClearReferenceOnly(this);
            }
            IsHeld = false;
            if (_returnCollider != null) _returnCollider.enabled = false;
            PlacedSocket = socket;
            transform.SetParent(socket.transform, false);
            transform.localPosition = localPos;
            transform.localRotation = Quaternion.Euler(localEuler);
            if (overrideScale)
            {
                transform.localScale = localScale;
            }
            else
            {
                transform.localScale = ComputeLocalScaleForWorld(socket.transform, _initialWorldScale);
            }
            if (InteractionCollider != null) InteractionCollider.enabled = true;
        }

        static Vector3 ComputeLocalScaleForWorld(Transform parent, Vector3 targetWorldScale)
        {
            if (parent == null) return targetWorldScale;
            Vector3 p = parent.lossyScale;
            float sx = Mathf.Abs(p.x) > 0.0001f ? targetWorldScale.x / p.x : targetWorldScale.x;
            float sy = Mathf.Abs(p.y) > 0.0001f ? targetWorldScale.y / p.y : targetWorldScale.y;
            float sz = Mathf.Abs(p.z) > 0.0001f ? targetWorldScale.z / p.z : targetWorldScale.z;
            return new Vector3(sx, sy, sz);
        }
    }
}
