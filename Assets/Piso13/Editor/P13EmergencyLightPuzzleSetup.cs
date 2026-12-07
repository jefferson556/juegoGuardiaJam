using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Piso13.Realidad;

namespace Piso13.Editor
{
    public static class P13EmergencyLightPuzzleSetup
    {
        private const string Materials = "Assets/Piso13/Materials/Realidad/PuzzleLuces";
        private static Transform[] All => EditorSceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        private static Transform Named(string name) => All.Single(t => t.name == name);
        private static void CheckScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorSceneManager.GetActiveScene().path != "Assets/Piso13/Scenes/Piso13 Realidad.unity") throw new InvalidOperationException("Configurar solo Piso13 Realidad fuera de Play.");
        }
        private static T Add<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : Undo.AddComponent<T>(go);
        }
        private static void Ref(SerializedObject so, string name, UnityEngine.Object obj) => so.FindProperty(name).objectReferenceValue = obj;
        private static void Refs(SerializedObject so, string name, UnityEngine.Object[] objects)
        {
            var p = so.FindProperty(name); p.arraySize = objects.Length;
            for (int i = 0; i < objects.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = objects[i];
        }
        private static Light LightOn(Transform anchor, Color color, float range, float intensity)
        {
            var light = Add<Light>(anchor.gameObject);
            Undo.RecordObject(light, "Configurar luz del puzzle");
            light.type = LightType.Point; light.lightmapBakeType = LightmapBakeType.Realtime;
            light.color = color; light.range = range; light.intensity = intensity; light.shadows = LightShadows.None; light.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(light);
            return light;
        }
        private static P13PuzzleLightGroup Group(Transform root, Renderer renderer, Transform[] anchors, Color color, float range, float intensity, float emission, bool mask, float maskRadius)
        {
            var existing = root.GetComponent<P13PuzzleLightGroup>();
            if (existing != null) return existing; // No sobrescribir ediciones en ejecuciones posteriores.
            Directory.CreateDirectory(Materials);
            string path = Materials + "/M_" + root.name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(renderer.sharedMaterial) { name = "M_" + root.name };
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.white);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                if (mask) material.SetTexture("_EmissionMap", BuildMask(renderer, anchors, maskRadius, Materials + "/Mask_" + root.name + ".png"));
                else material.SetTexture("_EmissionMap", null);
                AssetDatabase.CreateAsset(material, path);
            }
            Undo.RecordObject(renderer, "Variante de emisión del puzzle");
            renderer.sharedMaterial = material;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            var lights = anchors.Select(a => LightOn(a, color, range, intensity)).ToArray();
            var group = Add<P13PuzzleLightGroup>(root.gameObject);
            var so = new SerializedObject(group);
            Refs(so, "_renderers", new UnityEngine.Object[] { renderer });
            Refs(so, "_lights", lights.Cast<UnityEngine.Object>().ToArray());
            so.FindProperty("_range").floatValue = range;
            so.FindProperty("_lightIntensity").floatValue = intensity;
            so.FindProperty("_emissionIntensity").floatValue = emission;
            so.ApplyModifiedProperties();
            return group;
        }
        private static Texture2D BuildMask(Renderer renderer, Transform[] anchors, float radius, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;
            // Rasterizar UV usando posición mundial. Solo se emite cerca de los difusores/anclajes.
            const int resolution = 1024;
            var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices; var uv = mesh.uv; var triangles = mesh.triangles;
            var world = vertices.Select(renderer.transform.TransformPoint).ToArray();
            var pixels = Enumerable.Repeat(new Color32(0, 0, 0, 255), resolution * resolution).ToArray();
            int litPixels = 0;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int ia = triangles[i], ib = triangles[i + 1], ic = triangles[i + 2];
                var bounds = new Bounds(world[ia], Vector3.zero); bounds.Encapsulate(world[ib]); bounds.Encapsulate(world[ic]);
                if (!anchors.Any(a => Vector3.Distance(bounds.ClosestPoint(a.position), a.position) < radius)) continue;
                Vector2 aUV = uv[ia] * (resolution - 1), bUV = uv[ib] * (resolution - 1), cUV = uv[ic] * (resolution - 1);
                float denominator = (bUV.y - cUV.y) * (aUV.x - cUV.x) + (cUV.x - bUV.x) * (aUV.y - cUV.y);
                if (Mathf.Abs(denominator) < 0.0001f) continue;
                int minX = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(aUV.x, Mathf.Min(bUV.x, cUV.x))), 0, resolution - 1);
                int maxX = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(aUV.x, Mathf.Max(bUV.x, cUV.x))), 0, resolution - 1);
                int minY = Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(aUV.y, Mathf.Min(bUV.y, cUV.y))), 0, resolution - 1);
                int maxY = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(aUV.y, Mathf.Max(bUV.y, cUV.y))), 0, resolution - 1);
                for (int y = minY; y <= maxY; y++) for (int x = minX; x <= maxX; x++)
                {
                    float a = ((bUV.y - cUV.y) * (x - cUV.x) + (cUV.x - bUV.x) * (y - cUV.y)) / denominator;
                    float b = ((cUV.y - aUV.y) * (x - cUV.x) + (aUV.x - cUV.x) * (y - cUV.y)) / denominator;
                    float c = 1 - a - b;
                    if (a < 0 || b < 0 || c < 0) continue;
                    var point = world[ia] * a + world[ib] * b + world[ic] * c;
                    if (!anchors.Any(t => (t.position - point).sqrMagnitude <= radius * radius)) continue;
                    int index = y * resolution + x;
                    if (pixels[index].r == 0) litPixels++;
                    pixels[index] = new Color32(255, 255, 255, 255);
                }
            }
            if (litPixels == 0) throw new InvalidOperationException("Máscara vacía para " + renderer.name);
            var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false, true);
            texture.SetPixels32(pixels); texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = false; importer.wrapMode = TextureWrapMode.Clamp; importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            Debug.Log("Máscara localizada " + path + ": " + litPixels + " píxeles.");
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        private static readonly string[] ColorNames = { "azul", "roja", "amarilla", "verde" };
        private static readonly Color[] LightColors = { new Color(0.02f, 0.15f, 1f), Color.red, new Color(1f, 0.8f, 0.02f), new Color(0.02f, 1f, 0.08f) };
        public static void BuildColorLights()
        {
            CheckScene();
            for (int i = 0; i < 4; i++)
            {
                var lamp = Named("luz_emergencia_" + ColorNames[i]);
                var lampAnchors = lamp.GetComponentsInChildren<Transform>(true).Where(a => a.name.StartsWith("GameObject")).ToArray();
                Group(lamp, lamp.GetComponentInChildren<Renderer>(), lampAnchors, LightColors[i], 2.5f, 0.65f, 4f, true, 0.15f);
                var button = Named("boton_" + ColorNames[i]);
                Group(button, button.GetComponent<Renderer>(), new[] { button.GetChild(0) }, LightColors[i], 0.4f, 0.25f, 3f, true, 0.06f);
            }
            var duplicate = Named("Boton_Puerta_Falsa");
            // Copia exacta confirmada: conservar objeto y componentes, excluir su doble visual/collider.
            foreach (var renderer in duplicate.GetComponentsInChildren<Renderer>(true)) { Undo.RecordObject(renderer, "Excluir visual duplicado amarillo"); renderer.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(renderer); }
            foreach (var collider in duplicate.GetComponentsInChildren<Collider>(true)) { Undo.RecordObject(collider, "Excluir collider duplicado amarillo"); collider.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(collider); }
            Save();
        }
        public static void BuildIndicators()
        {
            CheckScene();
            var panel = Named("PanelLucesPasillo");
            var sphere = panel.Find("Tres/Sphere");
            float referenceRadius = 0.5f * Mathf.Max(sphere.lossyScale.x, Mathf.Max(sphere.lossyScale.y, sphere.lossyScale.z));
            foreach (var c in sphere.GetComponents<Collider>()) { Undo.RecordObject(c, "Conservar esfera como referencia"); c.enabled = false; }
            foreach (var r in sphere.GetComponents<Renderer>()) { Undo.RecordObject(r, "Conservar esfera como referencia"); r.enabled = false; }
            var names = new[] { "Uno", "Dos", "Tres", "Cuatro", "Cinco" };
            for (int i = 0; i < names.Length; i++)
            {
                var indicator = panel.Find(names[i]);
                Transform anchor = i == 2 ? sphere : indicator.Cast<Transform>().FirstOrDefault();
                if (anchor == null)
                {
                    var go = new GameObject("FuenteLuz_" + names[i]); Undo.RegisterCreatedObjectUndo(go, "Anclaje indicador");
                    go.transform.SetParent(indicator, false); go.transform.position = indicator.GetComponent<Renderer>().bounds.center + Vector3.back * 0.005f;
                    anchor = go.transform;
                }
                Group(indicator, indicator.GetComponent<Renderer>(), new[] { anchor }, Color.green, referenceRadius, 0.12f, 4f, false, 0);
            }
            var final = panel.Find("BotonRojo_mesh");
            Group(final, final.GetComponent<Renderer>(), new[] { final.GetChild(0) }, Color.red, 0.15f, 0.2f, 2.5f, false, 0);
            Save();
        }
        public static void BuildDoor()
        {
            CheckScene(); var door = Named("PuertaFalsa");
            if (door.GetComponent<P13FalseDoor>() != null) return;
            var collider = door.GetComponent<BoxCollider>();
            var pivotObject = new GameObject("PuertaFalsa_Pivot"); Undo.RegisterCreatedObjectUndo(pivotObject, "Crear bisagra");
            var pivot = pivotObject.transform;
            pivot.position = door.TransformPoint(collider.center + Vector3.forward * collider.size.z * 0.5f);
            pivot.rotation = Quaternion.identity;
            Undo.SetTransformParent(door, pivot, "Puerta falsa con bisagra");
            var controller = Add<P13FalseDoor>(door.gameObject); var so = new SerializedObject(controller);
            Ref(so, "_hinge", pivot); Ref(so, "_soundOrigin", door);
            Ref(so, "_openClip", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Piso13/Resources/Audio/P13_Door_Open.wav"));
            so.FindProperty("_openAngle").floatValue = -90f;
            so.ApplyModifiedProperties();
            var obstacle = Add<UnityEngine.AI.NavMeshObstacle>(door.gameObject);
            Undo.RecordObject(obstacle, "Obstáculo dinámico de puerta");
            obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box; obstacle.center = collider.center; obstacle.size = collider.size;
            obstacle.carving = true; obstacle.carveOnlyStationary = false; obstacle.carvingMoveThreshold = 0.05f;
            Save();
        }
        public static void Connect()
        {
            CheckScene(); var panel = Named("PanelLucesPasillo");
            var puzzle = panel.GetComponent<P13EmergencyLightPuzzle>();
            if (puzzle != null) { Debug.Log("Puzzle ya conectado; no sobrescribir tabla."); return; }
            puzzle = Add<P13EmergencyLightPuzzle>(panel.gameObject);
            var so = new SerializedObject(puzzle); var colors = so.FindProperty("_colors"); colors.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                var buttonRoot = Named("boton_" + ColorNames[i]); var anchor = buttonRoot.GetChild(0);
                var collider = anchor.GetComponent<BoxCollider>(); Undo.RecordObject(collider, "Collider pulsable del puzzle");
                collider.isTrigger = true; collider.enabled = true; PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
                var button = Add<P13PuzzleButton>(anchor.gameObject); var bs = new SerializedObject(button);
                bs.FindProperty("_color").enumValueIndex = i; Ref(bs, "_interactionCollider", collider); bs.ApplyModifiedProperties();
                var entry = colors.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("_color").enumValueIndex = i;
                entry.FindPropertyRelative("_number").intValue = i + 1;
                entry.FindPropertyRelative("_lightColor").colorValue = LightColors[i];
                entry.FindPropertyRelative("_button").objectReferenceValue = button;
                entry.FindPropertyRelative("_emergencyLight").objectReferenceValue = Named("luz_emergencia_" + ColorNames[i]).GetComponent<P13PuzzleLightGroup>();
                entry.FindPropertyRelative("_buttonLight").objectReferenceValue = buttonRoot.GetComponent<P13PuzzleLightGroup>();
            }
            Refs(so, "_indicators", new[] { "Uno", "Dos", "Tres", "Cuatro" }.Select(n => (UnityEngine.Object)panel.Find(n).GetComponent<P13PuzzleLightGroup>()).ToArray());
            Ref(so, "_completeIndicator", panel.Find("Cinco").GetComponent<P13PuzzleLightGroup>());
            var finalRoot = panel.Find("BotonRojo_mesh"); var finalAnchor = finalRoot.GetChild(0);
            var finalCollider = finalAnchor.GetComponent<BoxCollider>(); Undo.RecordObject(finalCollider, "Collider botón final"); finalCollider.isTrigger = true;
            var finalButton = Add<P13PuzzleButton>(finalAnchor.gameObject); var fs = new SerializedObject(finalButton);
            fs.FindProperty("_isFinalButton").boolValue = true; Ref(fs, "_interactionCollider", finalCollider); fs.ApplyModifiedProperties();
            Ref(so, "_finalButton", finalButton); Ref(so, "_finalButtonLight", finalRoot.GetComponent<P13PuzzleLightGroup>());
            Ref(so, "_door", Named("PuertaFalsa").GetComponent<P13FalseDoor>()); so.ApplyModifiedProperties();
            var bindings = All.Select(t => t.GetComponent<P13RealidadSceneBindings>()).Single(b => b != null);
            var bindingSO = new SerializedObject(bindings); Ref(bindingSO, "_emergencyPuzzle", puzzle); bindingSO.ApplyModifiedProperties();
            Save();
        }
        private static void Save()
        {
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }
    }
}
