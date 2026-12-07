using UnityEngine;

namespace Piso13.Realidad
{
    [DisallowMultipleComponent]
    public sealed class P13PuzzleButton : MonoBehaviour
    {
        [SerializeField] private bool _isFinalButton;
        [SerializeField] private P13PuzzleColor _color;
        [SerializeField] private Collider _interactionCollider;
        public bool IsFinalButton => _isFinalButton;
        public P13PuzzleColor Color => _color;
        public Collider InteractionCollider => _interactionCollider;
        private void OnDrawGizmosSelected()
        {
            if (_interactionCollider == null) return;
            Gizmos.color = UnityEngine.Color.cyan;
            Gizmos.DrawWireCube(_interactionCollider.bounds.center, _interactionCollider.bounds.size);
        }
    }
}
