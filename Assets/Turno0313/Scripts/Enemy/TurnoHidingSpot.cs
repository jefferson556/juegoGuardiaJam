using UnityEngine;

namespace Turno0313
{
    /// <summary>
    /// Área de escondite para el jugador en la escena Turno_13 (Piso 13).
    /// - Se coloca en cualquier GameObject con un Collider (Trigger).
    /// - Al entrar el jugador, este queda oculto para los enemigos.
    /// - El enemigo perseguidor se dirigirá al último punto conocido (la entrada del escondite)
    ///   y luego perderá el rastro, regresando a su patrullaje.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class TurnoHidingSpot : MonoBehaviour
    {
        public static bool IsPlayerHidden { get; private set; }
        public static Vector3 LastKnownPosition { get; private set; }

        [Header("Mensajes y Notificaciones")]
        [Tooltip("Mensaje en pantalla al entrar al escondite (opcional)")]
        [SerializeField] string enterMessage = "Te has escondido.";
        [Tooltip("Mensaje en pantalla al salir del escondite (opcional)")]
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
                if (!string.IsNullOrEmpty(enterMessage))
                    GameMessages.Show(enterMessage, 1.5f);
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
                    if (!string.IsNullOrEmpty(exitMessage))
                        GameMessages.Show(exitMessage, 1.0f);
                }
            }
        }

        bool IsPlayer(Collider other)
        {
            if (other.CompareTag("Player")) return true;
            if (other.GetComponent<PlayerController>() != null) return true;
            if (PlayerController.Instance != null && (other.transform == PlayerController.Instance.transform || other.transform.IsChildOf(PlayerController.Instance.transform))) return true;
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
