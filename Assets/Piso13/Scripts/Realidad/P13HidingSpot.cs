using UnityEngine;

namespace Piso13.Realidad
{
    /// <summary>
    /// Área de escondite para el jugador en Piso 13 Realidad.
    /// - Al entrar el jugador al Trigger, se oculta del enemigo.
    /// - El enemigo perseguidor llega al último punto visto y pierde el rastro.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class P13HidingSpot : MonoBehaviour
    {
        public static bool IsPlayerHidden { get; private set; }
        public static Vector3 LastKnownPosition { get; private set; }

        public static void SetPlayerHidden(bool hidden, Vector3 position)
        {
            IsPlayerHidden = hidden;
            if (hidden)
            {
                LastKnownPosition = position;
            }
        }

        [SerializeField] string enterMessage = "Te has escondido.";
        [SerializeField] string exitMessage = "";

        static int activeSpotsCount = 0;

        void Awake()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (IsPlayer(other))
            {
                activeSpotsCount++;
                IsPlayerHidden = true;
                LastKnownPosition = other.transform.position;
                var game = P13RealidadGame.Instance;
                if (game != null && !string.IsNullOrEmpty(enterMessage))
                {
                    game.ShowNotification(enterMessage, 1.5f);
                }
            }
        }

        void OnTriggerExit(Collider other)
        {
            if (IsPlayer(other))
            {
                activeSpotsCount = Mathf.Max(0, activeSpotsCount - 1);
                if (activeSpotsCount == 0)
                {
                    IsPlayerHidden = false;
                    var game = P13RealidadGame.Instance;
                    if (game != null && !string.IsNullOrEmpty(exitMessage))
                    {
                        game.ShowNotification(exitMessage, 1.0f);
                    }
                }
            }
        }

        bool IsPlayer(Collider other)
        {
            if (other.CompareTag("Player")) return true;
            var game = P13RealidadGame.Instance;
            if (game != null && (other.transform.position - game.PlayerPosition).sqrMagnitude < 4f) return true;
            return false;
        }

        void OnDisable()
        {
            activeSpotsCount = 0;
            IsPlayerHidden = false;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0f, 1f, 0.4f, 0.35f);
            var col = GetComponent<Collider>();
            if (col is BoxCollider box)
            {
                Gizmos.matrix = transform.localToWorldMatrix;
                Gizmos.DrawCube(box.center, box.size);
                Gizmos.color = Color.green;
                Gizmos.DrawWireCube(box.center, box.size);
            }
            else
            {
                Gizmos.DrawWireSphere(transform.position, 1f);
            }
        }
    }
}
