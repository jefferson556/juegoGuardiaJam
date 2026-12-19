using System.Collections.Generic;
using UnityEngine;

namespace Piso13.Realidad
{
    // Se instancia una vez por mundo. Los materiales compartidos siguen perteneciendo al FBX de origen.
    sealed class P13NightGeometry
    {
        readonly Transform root;
        readonly Dictionary<string, Material> finishes = new Dictionary<string, Material>();
        readonly List<(Transform leaf, Vector3 closed, float side)> lift = new List<(Transform, Vector3, float)>();
        readonly Vector3 upper, lower;
        public BoxCollider Printer, Archive, Chair;
        readonly Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        readonly Material lettering;

        public P13NightGeometry(P13RealidadWorld world)
        {
            lettering = new Material(Shader.Find("Turno0313/World Text")) { mainTexture = font.material.mainTexture };
            var models = world.Root.Find("Geometria") ?? world.Root;
            root = new GameObject("Noche 3").transform;
            root.SetParent(world.Root, false);
            foreach (var renderer in models.Find("Piso13_CAM01").GetComponentsInChildren<MeshRenderer>())
                foreach (var material in renderer.sharedMaterials)
                    if (material && material.name.StartsWith("CAM01_")) finishes[material.name] = material;

            var floor = models.Find("Piso12_Administrativo");
            floor.gameObject.SetActive(true);
            foreach (var renderer in floor.GetComponentsInChildren<MeshRenderer>())
            {
                var material = renderer.sharedMaterial;
                if (!material) continue;
                switch (material.name)
                {
                    case "P12_Floor": renderer.sharedMaterial = finishes["CAM01_Baldosa"]; break;
                    case "P12_Metal": renderer.sharedMaterial = finishes["CAM01_Acero"]; break;
                    case "P12_Wood": renderer.sharedMaterial = finishes["CAM01_Laminado"]; break;
                    case "P12_Paint": renderer.sharedMaterial = finishes["CAM01_Pintura"]; break;
                    case "P12_Paper": renderer.sharedMaterial = finishes["CAM01_Papel"]; break;
                    case "P12_Fabric": renderer.sharedMaterial = finishes["CAM01_Tapiceria"]; break;
                }
            }

            var props = new P13OfficeDressing(root, world);
            props.Floor13();
            props.Floor12(this);

            var original = models.Find("CAM03_Ascensor");
            var copy = Object.Instantiate(original, root);
            copy.name = "Ascensor 12";
            copy.position += new Vector3(30, 0, .41f);
            upper = BindLift(original, false);
            lower = BindLift(copy, true);

            // El FBX deja dos huecos entre las primeras jambas y el ascensor.
            foreach (float x in new[] { 28.925f, 31.075f })
            {
                Part(root, "Tabique", new Vector3(x, 1.59f, -4.95f), new Vector3(.25f, 3.18f, 2.5f), "Pintura");
                world.Leaves.Add(new Obstacle(x - .125f, x + .125f, -6.2f, -3.7f));
            }

            foreach (float z in new[] { -5.4f, -.1f, 5.1f, 9.4f, 13.6f, 17.8f, 22f })
            {
                Part(root, "Luminaria", new Vector3(30, 3.13f, z), new Vector3(1.32f, .09f, .32f), "MetalBorde");
                Part(root, "Difusor", new Vector3(30, 3.07f, z), new Vector3(1.22f, .04f, .24f), "Fluorescent_On");
                var light = new GameObject("Luz del pasillo").AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.position = new Vector3(30, 2.92f, z);
                light.type = LightType.Point;
                light.range = 5;
                light.color = new Color(.72f, .85f, .89f);
                world.AddLight(light, .66f);
            }
        }

        public void EnableFloor(P13RealidadWorld world)
        {
            var models = world.Root.Find("Geometria") ?? world.Root;
            models.Find("Piso12_Administrativo").gameObject.SetActive(true);
            foreach (var light in world.Lights)
                if (light && world.IsFloor12(light.transform.position)) light.gameObject.SetActive(true);
        }

        public void Dispose() => Object.Destroy(lettering);

        void Label(Transform parent, string text, Vector3 position, float yaw, float width)
        {
            var label = new GameObject("Rótulo " + text).AddComponent<TextMesh>();
            label.font = font;
            label.fontSize = 64;
            label.text = text;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = new Color(.78f, .86f, .82f);
            var renderer = label.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = lettering;
            label.characterSize *= width / Mathf.Max(.01f, renderer.bounds.size.x);
            label.transform.SetParent(parent, false);
            label.transform.localPosition = position;
            label.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        Transform Part(Transform parent, string name, Vector3 pos, Vector3 size, string finish)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = pos;
            part.transform.localScale = size;
            Object.Destroy(part.GetComponent<Collider>());
            part.GetComponent<MeshRenderer>().sharedMaterial = finishes["CAM01_" + finish];
            return part.transform;
        }

        // Frente en -Z. Las bandejas y el escáner comparten los acabados de la caseta.
        public Transform CreateCopier(Transform parent)
        {
            var unit = new GameObject("Impresora multifunción").transform;
            unit.SetParent(parent, false);
            void Panel(string name, string finish, float x, float y, float z, float w, float h, float d)
                => Part(unit, name, new Vector3(x,y,z), new Vector3(w,h,d), finish);

            foreach (int x in new[] {-1,1})
                foreach (int z in new[] {-1,1})
                    Panel("Rueda","Goma", .26f*x,.04f,.22f*z,.065f,.08f,.09f);
            Panel("Zócalo","Goma",0,.1f,0,.65f,.06f,.56f);
            Panel("Chasis","MetalBorde",0,.385f,0,.66f,.51f,.56f);
            for (int i=0;i<3;i++)
            {
                float y = .217f+i*.168f;
                Panel("Bandeja","Papel",0,y,-.287f,.636f,.16f,.03f);
                Panel("Tirador","Goma",0,y+.033f,-.306f,.215f,.03f,.014f);
                Panel("Visor","Acero",.26f,y,-.307f,.028f,.066f,.011f);
            }
            Panel("Salida","Goma",0,.65f,0,.65f,.04f,.57f);
            Panel("Papel","Papel",-.045f,.68f,-.124f,.24f,.018f,.38f);
            Panel("Fondo","Plastico",0,.77f,.165f,.65f,.2f,.22f);
            Panel("Alimentador","Papel",.24f,.77f,-.105f,.175f,.2f,.35f);
            Panel("Escáner","Papel",0,.905f,0,.7f,.11f,.59f);
            Panel("Cristal","Goma",0,.976f,.012f,.68f,.032f,.54f);
            Panel("Tapa","Papel",0,1.02f,.012f,.68f,.059f,.54f);
            Panel("Guía","MetalBorde",-.06f,1.058f,.055f,.46f,.018f,.31f);
            Panel("Rodillo","Plastico",.172f,1.085f,.055f,.18f,.07f,.34f);
            Panel("Original","Papel",-.074f,1.07f,.055f,.31f,.005f,.23f);
            var console = Part(unit,"Controles",new Vector3(.124f,.947f,-.32f),new Vector3(.31f,.12f,.046f),"Goma");
            console.localRotation = Quaternion.Euler(42,0,0);
            Part(console,"Pantalla",new Vector3(-.14f,0,-.51f),new Vector3(.58f,.72f,.04f),"Screen");
            Part(console,"Listo",new Vector3(.338f,0,-.51f),new Vector3(.114f,.29f,.04f),"ScreenText");
            return unit;
        }

        public Transform CreateDoor(DoorData data, string roomName)
        {
            var pivot = new GameObject("Puerta " + data.id).transform;
            pivot.SetParent(root, false);
            var model = P13RealidadWorld.Model("Puerta_Madera", pivot);
            model.transform.localScale = new Vector3(data.width, 1, 1);
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                renderer.sharedMaterial = finishes["CAM01_Laminado"];
            foreach (int side in new[] { -1, 1 })
            {
                Part(pivot, "Placa", new Vector3(data.width - .14f, 1, side * .04f), new Vector3(.085f, .24f, .02f), "Acero");
                Part(pivot, "Manija", new Vector3(data.width - .21f, 1.04f, side * .075f), new Vector3(.18f, .035f, .065f), "MetalBorde");
            }
            var collider = pivot.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(data.width * .5f, 1.14f, 0);
            collider.size = new Vector3(data.width, 2.28f, .08f);
            pivot.position = data.hinge;
            if (data.floor == 12)
            {
                var center = (data.hinge + data.Tip(0)) * .5f;
                float side = data.swing > 0 ? 1 : -1;
                Part(pivot, "Identificación", new Vector3(data.width / 2, 1.58f, side * .05f), new Vector3(.92f, .21f, .025f), "Goma");
                Label(pivot, roomName, new Vector3(data.width / 2, 1.58f, side * .065f), side > 0 ? 180 : 0, Mathf.Min(.78f, roomName.Length * .067f));
                // Placa perpendicular al pasillo, legible en ambos sentidos.
                var plaque = new Vector3(data.hinge.x + side * .39f, 2.25f, data.hinge.z + .33f);
                Part(root, "Señal", plaque, new Vector3(.53f, .19f, .04f), "Goma");
                foreach (int face in new[] { -1, 1 })
                    Label(root, roomName, plaque + Vector3.forward * (.023f * face), face > 0 ? 180 : 0, Mathf.Min(.45f, roomName.Length * .042f));
                Part(root, "Dintel", center + Vector3.up * 2.82f, new Vector3(.25f, .72f, data.width + .08f), "Pintura");
            }
            return pivot;
        }

        Vector3 BindLift(Transform model, bool downstairs)
        {
            var renderers = model.GetComponentsInChildren<MeshRenderer>();
            Vector3 center = Vector3.zero;
            foreach (var renderer in renderers)
            {
                if (downstairs && renderer.name.EndsWith("_ScreenText")) renderer.enabled = false;
                if (!renderer.name.StartsWith("CAM03_Door_")) continue;
                lift.Add((renderer.transform, renderer.transform.position, renderer.name.Contains("_L_") ? -1 : 1));
                center += renderer.bounds.center * .5f;
            }
            if (downstairs)
            {
                Label(root, "12", center + new Vector3(0, 1.48f, .025f), 180, .105f);
                // La placa lateral con el 13 está combinada con la malla del ascensor.
                var plaque = center + new Vector3(-.54f, 1.82f, .055f);
                Part(root, "Planta administrativa", plaque, new Vector3(.32f, .19f, .02f), "Goma");
                Label(root, "12", plaque + Vector3.forward * .013f, 180, .12f);
            }
            Part(root, "Fondo de cabina", center - Vector3.forward * .025f, new Vector3(1.36f, 2.2f, .02f), "Goma");
            return center + Vector3.up * .35f;
        }

        public Vector3 LiftPoint(int floor) => floor == 12 ? lower : upper;

        public void SetLift(float openness)
        {
            foreach (var (leaf, closed, side) in lift)
                leaf.position = closed + Vector3.right * (side * .68f * openness);
        }
    }
}
