using Piso13.Realidad;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace Piso13.Editor
{
    [CustomEditor(typeof(P13EmergencyLightPuzzle))]
    public sealed class P13EmergencyLightPuzzleEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            var puzzle = (P13EmergencyLightPuzzle)target;
            root.Add(new HelpBox("La secuencia SIEMPRE es 1 → 2 → 3 → 4. Intercambia Number entre colores para cambiar la combinación; cada número debe aparecer una sola vez. Guarda la escena antes de Play. Ajusta emisión/alcance en los P13PuzzleLightGroup referenciados.", HelpBoxMessageType.Info));
            var status = new HelpBox("", HelpBoxMessageType.Info);
            System.Action validate = () =>
            {
                if (puzzle == null) return;
                var errors = puzzle.ValidateConfiguration();
                status.text = errors.Count == 0 ? "Configuración válida." : string.Join("\n", errors);
                status.messageType = errors.Count == 0 ? HelpBoxMessageType.Info : HelpBoxMessageType.Error;
            };
            root.Add(new Button(validate) { text = "Validar puzzle" });
            root.Add(status);
            InspectorElement.FillDefaultInspector(root, serializedObject, this);
            root.RegisterCallback<SerializedPropertyChangeEvent>(_ => validate());
            var state = new Label(); root.Add(state);
            root.schedule.Execute(() =>
            {
                if (puzzle == null) return;
                state.text = "Estado: " + (puzzle.IsComplete ? "Completo" : "Espera número " + puzzle.NextRequiredNumber) + " | Puerta: " + (puzzle.Door == null ? "Sin referencia" : puzzle.Door.IsOpen ? "Abierta" : puzzle.Door.IsOpening ? "Abriendo" : "Cerrada");
            }).Every(250);
            validate();
            return root;
        }
    }
}
