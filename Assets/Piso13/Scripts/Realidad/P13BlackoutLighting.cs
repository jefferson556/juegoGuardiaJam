using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Piso13.Realidad
{
    // A reversible snapshot of this scene, taken at the actual power cut.
    public sealed class P13BlackoutLighting
    {
        readonly Dictionary<Light, bool> lights = new Dictionary<Light, bool>();
        readonly Dictionary<Renderer, Material[]> originals = new Dictionary<Renderer, Material[]>();
        readonly Dictionary<Renderer, LightProbeUsage> probes = new Dictionary<Renderer, LightProbeUsage>();
        readonly Dictionary<Renderer, ReflectionProbeUsage> reflections = new Dictionary<Renderer, ReflectionProbeUsage>();
        readonly List<Material> temporary = new List<Material>();
        AmbientMode mode; Color ambient, sky, equator, ground, fog;
        float ambientIntensity, reflectionIntensity; Material skybox; SphericalHarmonicsL2 probe;
        LightmapData[] maps; Light flashlight; bool captured;
        Camera view; CameraClearFlags clearFlags; Color background;
        public void Begin(P13RealidadGame game)
        {
            if (captured) return;
            captured = true; flashlight = game.PuzzleFlashlight;
            view = game.View;
            if (view) { clearFlags = view.clearFlags; background = view.backgroundColor; view.clearFlags = CameraClearFlags.SolidColor; view.backgroundColor = Color.black; }
            // The existing emergency-light puzzle keeps control of its own lights and emission.
            var emergencyLights = new HashSet<Light>();
            var emergencyRenderers = new HashSet<Renderer>();
            foreach (var group in Object.FindObjectsByType<P13PuzzleLightGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                foreach (var light in group.Lights) if (light) emergencyLights.Add(light);
                foreach (var renderer in group.Renderers) if (renderer) emergencyRenderers.Add(renderer);
            }
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (light.gameObject.scene == game.gameObject.scene && light != flashlight && !emergencyLights.Contains(light)) lights[light] = light.enabled;
            foreach (var renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (renderer.gameObject.scene != game.gameObject.scene || renderer is LineRenderer || emergencyRenderers.Contains(renderer)) continue;
                probes[renderer] = renderer.lightProbeUsage; reflections[renderer] = renderer.reflectionProbeUsage;
                renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                var source = renderer.sharedMaterials; Material[] replacement = null;
                for (int i = 0; i < source.Length; i++)
                {
                    var material = source[i]; if (!material) continue;
                    bool unlit = material.shader && material.shader.name.ToLowerInvariant().Contains("unlit");
                    bool emissive = material.IsKeywordEnabled("_EMISSION") || (material.HasProperty("_EmissionColor") && material.GetColor("_EmissionColor").maxColorComponent > 0);
                    if (!unlit && !emissive) continue;
                    if (replacement == null) replacement = (Material[])source.Clone();
                    var copy = new Material(material); temporary.Add(copy); replacement[i] = copy;
                    copy.DisableKeyword("_EMISSION");
                    if (copy.HasProperty("_EmissionColor")) copy.SetColor("_EmissionColor", Color.black);
                    // Unlit building screens cannot receive flashlight illumination.
                    if (unlit) { if (copy.HasProperty("_BaseColor")) copy.SetColor("_BaseColor", Color.black); if (copy.HasProperty("_Color")) copy.SetColor("_Color", Color.black); }
                }
                if (replacement != null) { originals[renderer] = source; renderer.sharedMaterials = replacement; }
            }
            mode = RenderSettings.ambientMode; ambient = RenderSettings.ambientLight;
            sky = RenderSettings.ambientSkyColor; equator = RenderSettings.ambientEquatorColor; ground = RenderSettings.ambientGroundColor;
            ambientIntensity = RenderSettings.ambientIntensity; reflectionIntensity = RenderSettings.reflectionIntensity;
            skybox = RenderSettings.skybox; fog = RenderSettings.fogColor; probe = RenderSettings.ambientProbe;
            maps = LightmapSettings.lightmaps;
            LightmapSettings.lightmaps = new LightmapData[0];
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.black;
            RenderSettings.ambientIntensity = 0; RenderSettings.reflectionIntensity = 0; RenderSettings.skybox = null;
            RenderSettings.fogColor = Color.black; RenderSettings.ambientProbe = new SphericalHarmonicsL2();
            Enforce();
        }
        public void Enforce() { if (captured) foreach (var pair in lights) if (pair.Key) pair.Key.enabled = false; }
        public void Restore()
        {
            if (!captured) return; captured = false;
            if (view) { view.clearFlags = clearFlags; view.backgroundColor = background; }
            foreach (var pair in lights) if (pair.Key) pair.Key.enabled = pair.Value;
            foreach (var pair in originals) if (pair.Key) pair.Key.sharedMaterials = pair.Value;
            foreach (var pair in probes) if (pair.Key) pair.Key.lightProbeUsage = pair.Value;
            foreach (var pair in reflections) if (pair.Key) pair.Key.reflectionProbeUsage = pair.Value;
            RenderSettings.ambientMode = mode; RenderSettings.ambientLight = ambient;
            RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = equator; RenderSettings.ambientGroundColor = ground;
            RenderSettings.ambientIntensity = ambientIntensity; RenderSettings.reflectionIntensity = reflectionIntensity;
            RenderSettings.skybox = skybox; RenderSettings.fogColor = fog; RenderSettings.ambientProbe = probe;
            LightmapSettings.lightmaps = maps;
            foreach (var material in temporary) if (material) Object.Destroy(material);
            lights.Clear(); originals.Clear(); probes.Clear(); reflections.Clear(); temporary.Clear();
        }
    }
}
