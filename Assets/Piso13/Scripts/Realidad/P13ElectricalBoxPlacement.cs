using UnityEngine;

namespace Piso13.Realidad
{
    public static class P13ElectricalBoxPlacement
    {
        // Use the level's authored spatial volumes, including all scene transform overrides.
        // No fallback to guessed coordinates: an inaccessible panel must fail validation.
        public static bool TryFind(P13RealidadWorld world, P13RealidadSceneBindings bindings, out P13GddDirector.PanelPlacement placement)
        {
            placement = null;
            if (world == null || !bindings) return false;
            Physics.SyncTransforms();
            P13RealidadSpatialAuthoring room = null;
            foreach (var candidate in bindings.OfKind(P13RealidadSpatialAuthoring.SpatialKind.Room))
                if (candidate.Id == 6 && candidate.Floor == 13) { room = candidate; break; }
            if (!room) return false;
            foreach (var wall in bindings.OfKind(P13RealidadSpatialAuthoring.SpatialKind.Wall))
            {
                if (wall.Floor != 13) continue;
                var bounds = wall.WorldBounds;
                foreach (var outward in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                {
                    var along = new Vector3(outward.z, 0, -outward.x);
                    float reach = Mathf.Abs(along.x) * bounds.extents.x + Mathf.Abs(along.z) * bounds.extents.z;
                    float depth = Mathf.Abs(outward.x) * bounds.extents.x + Mathf.Abs(outward.z) * bounds.extents.z;
                    for (float offset = -reach + .5f; offset <= reach - .5f; offset += .25f)
                    {
                        var position = bounds.center + outward * (depth + .12f) + along * offset;
                        position.y = 1.45f;
                        var approach = position + outward * .95f; approach.y = .8f;
                        if (!room.ContainsXZ(position, .12f) || !room.ContainsXZ(approach, .4f) || !world.CanStand(approach, .4f)) continue;
                        if (!world.Clear(approach, position + outward * .2f, .1f)) continue;
                        if (!world.Clear(position - along * .38f, position + along * .38f, .08f)) continue;
                        // Dev uses native colliders for furniture/racks that are not in World.Leaves.
                        // Reserve the player's approach and the close-up camera's full line of sight.
                        var camera = position + outward * .85f;
                        var bottom = new Vector3(camera.x, .45f, camera.z);
                        var top = new Vector3(camera.x, 1.45f, camera.z);
                        if (Physics.CheckCapsule(bottom, top, .34f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                        var eye = new Vector3(camera.x, 1.55f, camera.z);
                        var face = position + outward * .2f;
                        if (Physics.Linecast(eye, face, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                        if (Physics.Linecast(camera, face, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                        // The open door and shoulder-width approach must remain inside the same room.
                        if (!room.ContainsXZ(position + along * .4f) || !room.ContainsXZ(position - along * .4f)) continue;
                        placement = new P13GddDirector.PanelPlacement { position = position, outward = outward };
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
