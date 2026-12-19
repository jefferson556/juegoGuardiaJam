using Turno0313;
using UnityEngine;

namespace Piso13.Realidad
{
    // Additive cable puzzle. The authored level, lockers, guard and light puzzle remain owned by Dev.
    [DefaultExecutionOrder(-20)]
    public sealed class P13GddDirector : MonoBehaviour
    {
        public P13RealidadGame Game { get; private set; }
        public CableCircuit Circuit { get; } = new CableCircuit();
        public P13ElectricalBox ElectricalBox { get; private set; }
        public bool Blackout { get; private set; }
        public bool BlackoutCompleted { get; private set; }
        public bool CircuitOpen { get; private set; }
        public bool ConsumedInput => CircuitOpen || Time.frameCount <= consumedFrame;
        public Vector3 PanelPosition => ElectricalBox ? ElectricalBox.transform.position : Vector3.zero;
        public const string PowerObjective = "Dirígete al cuarto de servidores para restaurar la energía";
        [System.Serializable] public class PanelPlacement { public Vector3 position; public float yaw; public Vector3 outward; }
        readonly P13BlackoutLighting lighting = new P13BlackoutLighting();
        AudioSource sound;
        float previousTimeScale;
        bool previousAudioPause, previousCursorVisible;
        CursorLockMode previousCursorLock;
        int consumedFrame = -1;
        bool Active => Game && Game.Phase == P13RealidadGame.GamePhase.Playing && !Game.ShowModal &&
            !Game.CCTV && !Game.IsInLocker && !Game.IsPhoneCallActive && !Game.IsPlayerMovementFrozen &&
            (!Game.Menus || (!Game.Menus.Paused && !Game.Menus.OnTitle));

        public void ResetSession(P13RealidadGame game)
        {
            if (ElectricalBox) ElectricalBox.CloseImmediately();
            FinishModal(); lighting.Restore(); Game = game;
            Blackout = BlackoutCompleted = false; Circuit.Reset();
            if (!sound) { sound = gameObject.AddComponent<AudioSource>(); sound.playOnAwake = false; sound.ignoreListenerPause = true; DemoSettingsRuntime.Route(sound, "Effects"); }
            if (!ElectricalBox && Game.SceneBindings && Game.World != null)
            {
                var prefab = Resources.Load<GameObject>("Models/ElectricalBox/ElectricalBoxPrefab");
                // Recalculate from the current Dev room/walls, never use the older map's placement.
                if (!prefab || !P13ElectricalBoxPlacement.TryFind(Game.World, Game.SceneBindings, out var pose))
                {
                    Debug.LogError("Cajetín: falta el modelo o una pared accesible en Servidores.");
                    return;
                }
                var panel = Instantiate(prefab, Game.World.Root).transform;
                panel.name = "Cajetín de emergencia (aditivo)";
                ElectricalBox = panel.GetComponent<P13ElectricalBox>() ?? panel.gameObject.AddComponent<P13ElectricalBox>();
                ElectricalBox.Initialize(this); panel.position = pose.position;
                var front = ElectricalBox.CameraAnchor.position - ElectricalBox.CameraTarget.position; front.y = 0;
                panel.Rotate(Vector3.up, Vector3.SignedAngle(front, pose.outward, Vector3.up), Space.World);
            }
            if (ElectricalBox) ElectricalBox.ResetPuzzle();
        }
        void Update()
        {
            if (!CircuitOpen) return;
            if (!Game || Game.Phase != P13RealidadGame.GamePhase.Playing) { if (ElectricalBox) ElectricalBox.CloseImmediately(); FinishModal(); return; }
            if (MenuKit.BackPressed()) CloseModal();
        }
        void LateUpdate() { if (Blackout) lighting.Enforce(); }
        public bool StartBlackout()
        {
            if (!ElectricalBox || BlackoutCompleted) return false;
            if (Blackout) return true;
            Blackout = true; lighting.Begin(Game); Play("P13_Door_Closing");
            Game.ShowNotification(PowerObjective, 8); return true;
        }
        bool Targeted()
        {
            if (!ElectricalBox || !Game || !Game.View) return false;
            if (!Physics.Raycast(Game.View.transform.position, Game.View.transform.forward, out var hit, 2.3f)) return false;
            return hit.transform == ElectricalBox.transform || hit.transform.IsChildOf(ElectricalBox.transform);
        }
        public string InteractionPrompt() => Active && Targeted() ? (Blackout ? "[E] Reparar circuito de emergencia" : "Circuito de emergencia · conectado") : null;
        public bool TryInteract()
        {
            if (!Active || !Targeted()) return false;
            if (Blackout) OpenCircuit(); return true;
        }
        public void OpenCircuit()
        {
            if (!Active || !Blackout || CircuitOpen || !Targeted()) return;
            previousTimeScale = Time.timeScale; previousAudioPause = AudioListener.pause;
            previousCursorLock = Cursor.lockState; previousCursorVisible = Cursor.visible;
            CircuitOpen = true; consumedFrame = Time.frameCount;
            Time.timeScale = 0; AudioListener.pause = true; Game.CursorLock(false);
            ElectricalBox.Open(FinishModal); Play("P13_Door_Open");
        }
        public void CloseModal() { if (ElectricalBox && ElectricalBox.Viewing) { if (!ElectricalBox.Closing) Play("P13_Door_Closing"); ElectricalBox.Close(); } else FinishModal(); }
        void FinishModal()
        {
            if (!CircuitOpen) return;
            CircuitOpen = false; consumedFrame = Time.frameCount;
            Time.timeScale = previousTimeScale; AudioListener.pause = previousAudioPause;
            Cursor.lockState = previousCursorLock; Cursor.visible = previousCursorVisible;
        }
        public CableCircuit.Result Connect(int a, int b)
        {
            if (!Blackout || !CircuitOpen || !ElectricalBox || !ElectricalBox.Ready) return CableCircuit.Result.Ignored;
            var result = Circuit.Connect(a, b);
            if (result == CableCircuit.Result.Wrong) { Game.Reality = Mathf.Max(1, Game.Reality - Circuit.LastPenalty); Play("P13_Door_Latch"); }
            else if (result == CableCircuit.Result.Connected) Play("P13_Door_Latch");
            else if (result == CableCircuit.Result.Solved)
            {
                Blackout = false; BlackoutCompleted = true; lighting.Restore(); Play("P13_Door_Latch");
                ElectricalBox.NotifyPowerRestored(); CloseModal();
                Game.ShowNotification("Circuito restablecido. Baja al piso 12 por CAM 03.", 5);
            }
            return result;
        }
        void Play(string name) { var clip = Resources.Load<AudioClip>("Audio/" + name); if (clip && sound) sound.PlayOneShot(clip, .5f); }
        void OnGUI() { if (CircuitOpen && ElectricalBox) ElectricalBox.Draw(); }
        void OnDestroy() { if (ElectricalBox) ElectricalBox.CloseImmediately(); FinishModal(); lighting.Restore(); }
    }
}
