using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Piso13.Realidad
{
    public sealed class P13RealidadWorld
    {
        public readonly WorldData Data;
        public readonly List<Obstacle> Leaves = new List<Obstacle>();
        public bool DoorClosed;
        public int Revision;
        public Transform Root, OfficeDoor;
        public readonly List<Light> Lights = new List<Light>();
        public readonly List<Transform> Windows = new List<Transform>();
        readonly List<Tuple<Material, Color, int>> emitters = new List<Tuple<Material, Color, int>>();
        public P13RealidadSceneBindings Scene { get; private set; }
        readonly Dictionary<Light, float> baseIntensities = new Dictionary<Light, float>();
        readonly List<KeyValuePair<Light, float>> lightDistances = new List<KeyValuePair<Light, float>>();

        public P13RealidadWorld(WorldData d)
        {
            Data = d;
        }

        public P13RealidadWorld(P13RealidadSceneBindings scene)
        {
            Scene = scene;
            Data = scene.CreateData();
            Root = scene.WorldRoot;
            OfficeDoor = scene.OfficeDoor;
            Lights.AddRange(scene.Lights);
            Windows.AddRange(scene.Windows);
            foreach (var light in Lights) baseIntensities[light] = light.intensity;
        }

        public IEnumerable<Obstacle> Obstacles(bool floor12, bool dynamic = true)
        {
            var all = floor12 ? Data.floor12 : Data.walls.Concat(Data.furniture);
            foreach (var o in all)
                yield return o;
            if (!floor12 && DoorClosed)
                yield return Data.officeDoor;
            if (dynamic)
                foreach (var o in Leaves)
                    yield return o;
        }

        public bool IsFloor12(Vector3 p) => Scene != null ? Scene.IsFloor12(p) : p.x > 20;
        public Bounds NavigationBounds(bool floor12)
        {
            if (Scene != null) return Scene.FloorBounds(floor12).WorldBounds;
            return floor12 ? new Bounds(new Vector3(30,1.7f,8.3f),new Vector3(12,3.4f,31.2f)) : new Bounds(new Vector3(0,1.7f,0),new Vector3(15.4f,3.4f,15.4f));
        }

        public bool Clear(Vector3 a, Vector3 b, float pad = 0, bool walking = false)
        {
            if (IsFloor12(a) != IsFloor12(b))
                return false;
            if (walking)
            {
                a.y = .2f;
                b.y = .2f;
            }

            foreach (var o in Obstacles(IsFloor12(a)))
                if (o.Intersects(a, b, pad))
                    return false;
            return true;
        }

        public bool CanStand(Vector3 p, float radius = .34f, bool dynamic = true)
        {
            bool floor12 = IsFloor12(p);
            if (Scene != null)
            {
                if (!Scene.FloorBounds(floor12).ContainsXZ(p, floor12 ? radius : 0)) return false;
            }
            else if (floor12)
            {
                if (p.x <= 24 + radius || p.x >= 36 - radius || p.z >= 23.9f - radius || p.z <= -7.3f + radius)
                    return false;
            }
            else if (Mathf.Abs(p.x) >= 7.7f || Mathf.Abs(p.z) >= 7.7f)
                return false;
            foreach (var o in Obstacles(floor12, dynamic))
                if (o.Overlaps(p, radius))
                    return false;
            return true;
        }

        public Vector3 Move(Vector3 p, Vector3 delta, float radius)
        {
            var next = p + new Vector3(delta.x, 0, 0);
            if (CanStand(next, radius) && Clear(p, next, 0.05f, true))
                p = next;
            next = p + new Vector3(0, 0, delta.z);
            if (CanStand(next, radius) && Clear(p, next, 0.05f, true))
                p = next;
            return p;
        }

        public static GameObject Box(string name, Vector3 pos, Vector3 size, Color color, Transform parent = null)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
            o.name = name;
            o.transform.SetParent(parent, false);
            o.transform.localPosition = pos;
            o.transform.localScale = size;
            UnityEngine.Object.Destroy(o.GetComponent<Collider>());
            var m = new Material(LitShader());
            m.color = color;
            m.SetFloat("_Smoothness", .2f);
            o.GetComponent<Renderer>().sharedMaterial = m;
            return o;
        }

        public const string LitShaderName = "Universal Render Pipeline/Lit";
        static Shader lit;

        public static Shader LitShader()
        {
            if (!lit)
                lit = Shader.Find(LitShaderName);
            if (!lit)
                lit = Shader.Find("Standard");
            if (!lit)
                throw new InvalidOperationException("Falta el shader " + LitShaderName);
            return lit;
        }

        public static GameObject Model(string name, Transform parent)
        {
            var prefab = Resources.Load<GameObject>("Models/" + name + "/" + name);
            if (!prefab)
                prefab = Resources.Load<GameObject>("Models/" + name);
            if (!prefab)
                throw new InvalidOperationException("Modelo requerido ausente: " + name);
            var wrapper = new GameObject(name);
            wrapper.transform.SetParent(parent, false);
            var model = UnityEngine.Object.Instantiate(prefab, wrapper.transform);
            model.name = "Visual";
            var tr = model.GetComponentsInChildren<Transform>(true);
            Func<string, Transform> find = n => tr.FirstOrDefault(t => t.name == "P13_AXIS_" + n);
            var origin = find("O");
            if (origin && find("X") && find("Y") && find("Z"))
            {
                Vector3 x = find("X").position - origin.position, y = find("Y").position - origin.position, z = find("Z").position - origin.position;
                Quaternion rotation = Quaternion.LookRotation(z.normalized, y.normalized);
                float sign = Vector3.Dot(Vector3.Cross(y, z), x) >= 0 ? 1 : -1;
                model.transform.rotation = Quaternion.Inverse(rotation);
                model.transform.localScale = new Vector3(sign / x.magnitude, 1 / y.magnitude, 1 / z.magnitude);
                model.transform.localPosition -= wrapper.transform.InverseTransformVector(origin.position - wrapper.transform.position);
            }

            foreach (var c in model.GetComponentsInChildren<Collider>())
                UnityEngine.Object.Destroy(c);
            return wrapper;
        }

        public void Build()
        {
            Root = new GameObject("Piso13_Realidad_World").transform;
            foreach (var name in new[] { "Piso13_CAM01", "CAM02_Recepcion", "CAM03_Ascensor", "CAM04_Pasillo", "CAM05_Archivo", "CAM06_Servidores", "CAM07_Tecnica", "CAM08_Abandonada", "CAM09_Almacen", "Piso12_Administrativo" })
            {
                var loaded = Model(name, Root);
                if (name == "Piso13_CAM01")
                    foreach (var t in loaded.GetComponentsInChildren<Transform>(true))
                        if (new[] { "CAM02_Recepcion", "CAM03_Ascensor", "CAM04_Pasillo", "CAM05_Archivo", "CAM06_Servidores", "CAM07_Tecnica", "CAM08_Abandonada", "CAM09_Almacen" }.Contains(t.name))
                            t.gameObject.SetActive(false);
            }

            OfficeDoor = Model("CAM01_Puerta", Root).transform;
            OfficeDoor.position = P13RealidadRules.RK(1.85f, 1.35f, 3);
            for (int i = 0; i < Data.cameras.Length; i++)
            {
                var c = Data.cameras[i];
                var l = new GameObject("Luz_" + c.shortName).AddComponent<Light>();
                l.transform.SetParent(Root);
                l.transform.position = c.position + Vector3.down * .1f;
                l.type = LightType.Point;
                l.range = 8;
                l.intensity = .38f;
                l.color = new Color(.55f, .72f, .8f);
                Lights.Add(l);
            }

            foreach (var room in Data.rooms12)
            {
                var l = new GameObject("Luz_" + room.name).AddComponent<Light>();
                l.transform.SetParent(Root);
                l.transform.position = room.position + Vector3.up * 2;
                l.type = LightType.Point;
                l.range = 7;
                l.intensity = .32f;
                l.color = new Color(.55f, .72f, .8f);
                Lights.Add(l);
            }

            RenderSettings.reflectionIntensity = .2f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.025f, .032f, .045f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(.015f, .022f, .03f);
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = .015f;

            foreach (var p in new[] { P13RealidadRules.RK(-7.68f, 1.85f, -5.2f), P13RealidadRules.RK(-7.68f, 1.85f, -.4f), P13RealidadRules.RK(24, 1.75f, -7.3f), P13RealidadRules.RK(36, 1.75f, -7.3f), P13RealidadRules.RK(24, 1.75f, -11.5f), P13RealidadRules.RK(36, 1.75f, -11.5f), P13RealidadRules.RK(24, 1.75f, 2.4f), P13RealidadRules.RK(36, 1.75f, -2.6f) })
            {
                var w = new GameObject("LluviaVentana").transform;
                w.SetParent(Root);
                w.position = p;
                Windows.Add(w);
                for (int i = 0; i < 14; i++)
                    Box("Gota", new Vector3(.01f, (i * .397f) % 1.5f - .75f, (i * .173f) % 2 - .99f), new Vector3(.006f, .10f, .006f), new Color(.19f, .26f, .32f), w);
            }
        }

        public const float OfficeDoorSlideSpeed = 3.6f;

        public void SnapOfficeDoor()
        {
            if (OfficeDoor == null) return;
            if (Scene != null)
            {
                var endpoint = DoorClosed ? Scene.DoorClosed : Scene.DoorOpen;
                if (endpoint != null) OfficeDoor.SetPositionAndRotation(endpoint.position, endpoint.rotation);
                SyncOfficeDoorObstacle();
            }
            else
            {
                OfficeDoor.localPosition = new Vector3(DoorClosed ? 0f : 1.85f, 1.35f, -3f);
            }
        }

        void SyncOfficeDoorObstacle()
        {
            if (Scene == null) return;
            var doorObstacle = Scene.OfKind(P13RealidadSpatialAuthoring.SpatialKind.OfficeDoorObstacle).FirstOrDefault();
            if (doorObstacle != null)
            {
                var col = doorObstacle.GetComponent<Collider>();
                if (col != null) col.enabled = DoorClosed;
            }
        }

        public void AddLight(Light light, float intensity)
        {
            light.intensity = intensity;
            Lights.Add(light);
            baseIntensities[light] = intensity;
        }

        public void UpdateLights(Vector3 observer, int budget, float multiplier, float brightness, float dt = -1f)
        {
            int count = Lights.Count;
            if (count > 0)
            {
                lightDistances.Clear();
                for (int i = 0; i < count; i++)
                {
                    var light = Lights[i];
                    if (light != null)
                    {
                        float distSq = (light.transform.position - observer).sqrMagnitude;
                        lightDistances.Add(new KeyValuePair<Light, float>(light, distSq));
                    }
                }

                lightDistances.Sort((a, b) => a.Value.CompareTo(b.Value));

                int distCount = lightDistances.Count;
                for (int i = 0; i < distCount; i++)
                {
                    var light = lightDistances[i].Key;
                    light.enabled = i < budget;
                    float initial = baseIntensities.TryGetValue(light, out var value) ? value : (light.transform.position.x > 20 ? .32f : .38f);
                    light.intensity = initial * multiplier * (1 + brightness);
                }
            }

            if (OfficeDoor != null)
            {
                float step = (dt >= 0f ? dt : Time.deltaTime) * OfficeDoorSlideSpeed;
                if (Scene != null)
                {
                    var endpoint = DoorClosed ? Scene.DoorClosed : Scene.DoorOpen;
                    if (endpoint != null)
                    {
                        if (step > 0f)
                        {
                            OfficeDoor.position = Vector3.MoveTowards(OfficeDoor.position, endpoint.position, step);
                            OfficeDoor.rotation = Quaternion.RotateTowards(OfficeDoor.rotation, endpoint.rotation, 180f * (dt >= 0f ? dt : Time.deltaTime));
                        }
                        else
                        {
                            OfficeDoor.SetPositionAndRotation(endpoint.position, endpoint.rotation);
                        }
                    }
                    SyncOfficeDoorObstacle();
                }
                else
                {
                    var targetLocal = new Vector3(DoorClosed ? 0f : 1.85f, 1.35f, -3f);
                    OfficeDoor.localPosition = step > 0f ? Vector3.MoveTowards(OfficeDoor.localPosition, targetLocal, step) : targetLocal;
                }
            }
        }
    }

    public sealed class P13RealidadNavigation
    {
        readonly P13RealidadWorld world;
        const float spacing = .2f;
        public const float Radius = .36f;
        bool floor12;
        int width, height, revision = -1;
        bool closed;
        bool[] grid;
        Vector3 gridOrigin;

        public P13RealidadNavigation(P13RealidadWorld world)
        {
            this.world = world;
        }

        Vector3 Point(int i)
        {
            return new Vector3(i % width * spacing + gridOrigin.x, .8f, i / width * spacing + gridOrigin.z);
        }

        void Select(Vector3 p)
        {
            bool f = world.IsFloor12(p);
            if (grid != null && f == floor12 && closed == world.DoorClosed && revision == world.Revision)
                return;
            floor12 = f;
            closed = world.DoorClosed;
            revision = world.Revision;
            var bounds = world.NavigationBounds(f);
            gridOrigin = bounds.min + new Vector3(.1f, 0, .1f);
            width = Mathf.Max(1, Mathf.RoundToInt((bounds.size.x - .2f) / spacing) + 1);
            height = Mathf.Max(1, Mathf.RoundToInt((bounds.size.z - .2f) / spacing) + 1);
            grid = new bool[width * height];
            for (int i = 0; i < grid.Length; i++)
                grid[i] = world.CanStand(Point(i), Radius + .02f) && world.Clear(Point(i), Point(i), Radius + .01f, true);
        }

        public Vector3 Safe(Vector3 p)
        {
            Select(p);
            if (world.CanStand(p, Radius + .02f) && world.Clear(p, p, 0.05f, true))
                return p;
            float best = float.MaxValue;
            Vector3 result = p;
            for (int i = 0; i < grid.Length; i++)
                if (grid[i])
                {
                    float d = (p - Point(i)).sqrMagnitude;
                    if (d < best)
                    {
                        best = d;
                        result = Point(i);
                    }
                }

            return result;
        }

        int Nearest(Vector3 p)
        {
            int result = -1;
            float best = 2.25f;
            for (int i = 0; i < grid.Length; i++)
                if (grid[i])
                {
                    float d = (p - Point(i)).sqrMagnitude;
                    if (d < best && world.Clear(p, Point(i), 0.05f, true))
                    {
                        best = d;
                        result = i;
                    }
                }

            // Fallback si no hay Clear directo por contacto con pared o mueble
            if (result < 0)
            {
                best = 9.0f;
                for (int i = 0; i < grid.Length; i++)
                    if (grid[i])
                    {
                        float d = (p - Point(i)).sqrMagnitude;
                        if (d < best)
                        {
                            best = d;
                            result = i;
                        }
                    }
            }

            return result;
        }

        public List<Vector3> Path(Vector3 start, Vector3 goal)
        {
            var empty = new List<Vector3>();
            if (world.IsFloor12(start) != world.IsFloor12(goal))
                return empty;
            goal = Safe(goal);
            start = Safe(start);
            if (world.Clear(start, goal, 0.05f, true))
                return new List<Vector3> { goal };
            int from = Nearest(start), to = Nearest(goal);
            if (from < 0 || to < 0)
                return empty;
            var costs = Enumerable.Repeat(float.PositiveInfinity, grid.Length).ToArray();
            var parents = Enumerable.Repeat(-1, grid.Length).ToArray();
            var seen = new bool[grid.Length];
            var heap = new Heap();
            costs[from] = 0;
            heap.Push(from, 0);
            while (heap.Count > 0)
            {
                int current = heap.Pop();
                if (seen[current])
                    continue;
                seen[current] = true;
                if (current == to)
                    break;
                int x = current % width, z = current / width;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0)
                            continue;
                        int nx = x + dx, nz = z + dz;
                        if (nx < 0 || nx >= width || nz < 0 || nz >= height)
                            continue;
                        int next = nz * width + nx;
                        if (!grid[next] || seen[next])
                            continue;
                        if (dx != 0 && dz != 0 && (!grid[z * width + nx] || !grid[nz * width + x]))
                            continue;
                        if (!world.Clear(Point(current), Point(next), 0.05f, true))
                            continue;
                        float c = costs[current] + spacing * (dx == 0 || dz == 0 ? 1 : 1.414214f);
                        if (c < costs[next])
                        {
                            costs[next] = c;
                            parents[next] = current;
                            heap.Push(next, c + Vector3.Distance(Point(next), Point(to)));
                        }
                    }
            }

            if (float.IsInfinity(costs[to]))
                return empty;
            var path = new List<Vector3> { goal };
            int node = to;
            while (node != from)
            {
                path.Add(Point(node));
                node = parents[node];
                if (node < 0)
                    return empty;
            }

            path.Add(Point(from));
            path.Reverse();
            var smooth = new List<Vector3>();
            var anchor = start;
            for (int i = 0; i < path.Count;)
            {
                int last = i;
                for (int j = i; j < path.Count; j++)
                {
                    if (world.Clear(anchor, path[j], 0.08f, true))
                        last = j;
                    else
                        break;
                }

                smooth.Add(path[last]);
                anchor = path[last];
                i = last + 1;
            }

            return smooth;
        }

        sealed class Heap
        {
            readonly List<KeyValuePair<int, float>> a = new List<KeyValuePair<int, float>>();
            public int Count => a.Count;

            void Swap(int i, int j)
            {
                var t = a[i];
                a[i] = a[j];
                a[j] = t;
            }

            public void Push(int id, float p)
            {
                a.Add(new KeyValuePair<int, float>(id, p));
                int i = a.Count - 1;
                while (i > 0)
                {
                    int parent = (i - 1) / 2;
                    if (a[parent].Value <= a[i].Value)
                        break;
                    Swap(i, parent);
                    i = parent;
                }
            }

            public int Pop()
            {
                int id = a[0].Key;
                var last = a[a.Count - 1];
                a.RemoveAt(a.Count - 1);
                if (a.Count > 0)
                {
                    a[0] = last;
                    int i = 0;
                    while (2 * i + 1 < a.Count)
                    {
                        int c = 2 * i + 1;
                        if (c + 1 < a.Count && a[c + 1].Value < a[c].Value)
                            c++;
                        if (a[i].Value <= a[c].Value)
                            break;
                        Swap(i, c);
                        i = c;
                    }
                }

                return id;
            }
        }
    }
}
