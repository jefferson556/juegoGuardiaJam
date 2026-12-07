using UnityEngine;

namespace Piso13.Realidad
{
    [DisallowMultipleComponent]
    public sealed class P13FalseDoor : MonoBehaviour
    {
        [Header("Bisagra persistente")]
        [SerializeField] private Transform _hinge;
        [SerializeField] private Transform _soundOrigin;
        [SerializeField] private Vector3 _axis = Vector3.up;
        [SerializeField] private float _openAngle = 90f;
        [SerializeField, Min(0.01f)] private float _duration = 1.15f;
        [Header("Audio de apertura")]
        [SerializeField] private AudioClip _openClip;
        [SerializeField, Range(0, 1)] private float _volume = 0.5f;
        private Quaternion _closedRotation;
        private bool _hasClosedPose;
        private float _elapsed;
        public bool IsOpening { get; private set; }
        public bool IsOpen { get; private set; }
        public Transform Hinge => _hinge;
        public AudioClip OpenClip => _openClip;
        public bool IsConfigured => _hinge != null && _soundOrigin != null && _openClip != null && _axis.sqrMagnitude > 0.001f && _duration > 0f;
        public void ResetSession()
        {
            if (_hinge != null)
            {
                if (!_hasClosedPose) { _closedRotation = _hinge.localRotation; _hasClosedPose = true; }
                _hinge.localRotation = _closedRotation;
            }
            _elapsed = 0;
            IsOpening = false;
            IsOpen = false;
        }
        public bool TryOpen(P13RealidadAudio audio)
        {
            if (!IsConfigured || IsOpening || IsOpen || audio == null) return false;
            if (!_hasClosedPose) ResetSession();
            IsOpening = true;
            audio.Spatial(_openClip.name, _soundOrigin.position, _volume);
            return true;
        }
        public void Tick(float deltaTime)
        {
            if (!IsOpening || deltaTime <= 0 || _hinge == null) return;
            _elapsed += deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            _hinge.localRotation = _closedRotation * Quaternion.AngleAxis(Mathf.SmoothStep(0, 1, t) * _openAngle, _axis.normalized);
            if (t >= 1f) { IsOpening = false; IsOpen = true; }
        }
    }
}
