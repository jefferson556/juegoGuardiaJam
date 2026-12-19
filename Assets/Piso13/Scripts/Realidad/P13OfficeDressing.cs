using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Piso13.Realidad
{
    // Los FBX de EscenarioPasillo conservan los pivotes de la escena de modelado.
    // Las coordenadas aquí corresponden al centro de la huella de cada grupo.
    internal sealed class P13OfficeDressing
    {
        const string Models = "Models/masElementos/";
        const string Crate = "CajaTrastos", Boxes = "Cajas_low", Stack = "Cajas_esquina";
        const string Bin = "CajaPlasticaCerrada", Cabinet = "Archivero_low", Seat = "Sillas";
        const string Litter = "Nueva carpeta/TEXTU BOTELLA,PAPEL,LATA/Botella_lata_papel_low";
        readonly Transform root;
        readonly P13RealidadWorld world;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= DressScene;
            SceneManager.sceneLoaded += DressScene;
        }

        static void DressScene(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Prologo" && scene.name != Turno0313.MenuKit.TitleScene) return;
            var props = new P13OfficeDressing(null);
            SceneManager.MoveGameObjectToScene(props.root.gameObject, scene);
            if (scene.name == "Prologo") props.Prologue();
            else props.Floor13();
        }

        public P13OfficeDressing(Transform parent, P13RealidadWorld world = null)
        {
            this.world = world;
            root = new GameObject("Utilería de oficina").transform;
            root.SetParent(parent, true);
        }

        Transform Place(string model, float x, float z, float yaw, float scale = 1)
        {
            var path = Models + (model == Litter ? model : "Modelos/" + model);
            var prefab = Resources.Load<GameObject>(path);
            if (!prefab) { Debug.LogError("Falta el modelo " + path); return null; }
            var group = new GameObject(prefab.name).transform;
            group.SetParent(root, false);
            var item = Object.Instantiate(prefab, group, false).transform;
            item.localScale *= scale;
            item.rotation = Quaternion.Euler(0, yaw, 0) * item.rotation;
            var meshes = item.GetComponentsInChildren<MeshRenderer>();
            var bounds = meshes[0].bounds;
            for (int i = 1; i < meshes.Length; i++) bounds.Encapsulate(meshes[i].bounds);
            group.position = new Vector3(x, 0, z);
            item.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            if (model != Litter) Solid(group, bounds.size);
            return group;
        }

        void Solid(Transform group, Vector3 size)
        {
            var box = group.gameObject.AddComponent<BoxCollider>();
            box.size = size;
            box.center = Vector3.up * (size.y * .5f);
            if (world == null) return;
            var b = box.bounds;
            world.Leaves.Add(new Obstacle(b.min.x, b.max.x, b.min.z, b.max.z, size.y));
            if (world.IsFloor12(group.position)) return;
            var obstacle = group.gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = box.center;
            obstacle.size = box.size;
            obstacle.carving = true;
        }

        void Prologue()
        {
            Place(Stack, 4.66f, -7.72f, 2, .8f);
            Place(Crate, 5.1f, -6.36f, 171);
            Place(Cabinet, -5.36f, -.97f, 90, 1.35f);
            Place(Boxes, -5.25f, 1.81f, 7);
            Place(Litter, -4.49f, .62f, 37, 3.6f);
            Place(Seat, 5.37f, .72f, -96);
            Place(Seat, 5.37f, 1.64f, -90);
            Place(Bin, 5.26f, 9.95f, -8);
            Place(Boxes, 3.89f, 10.14f, 95, .82f);
        }

        // Mismas referencias espaciales en Sueño, las cámaras y Realidad.
        public void Floor13()
        {
            Place(Boxes, -3.72f, 1.96f, 0, .75f);
            Place(Litter, -4.23f, 1.04f, 60, 3.5f);
            Place(Crate, -3.79f, -2.16f, 6, .84f);
            Place(Bin, -2.27f, 2.34f, -4, .78f);
            Place(Litter, -2.04f, 1.68f, -68, 3);
            Place(Crate, 3.18f, -7.21f, -5);
            Place(Boxes, 4.42f, 2.22f, 91, .82f);
            Place(Cabinet, 3.61f, 2.22f, 180, 1.32f);
            Place(Litter, 4.86f, 1.47f, 177, 3.4f);
        }

        public void Floor12(P13NightGeometry geometry)
        {
            // Distribución alternada entre jambas. El centro queda libre para el recorrido.
            Place(Boxes, 29.35f, -.3f, 0, .70f);
            Place(Litter, 29.5f, .67f, -81, 3);
            Copier(geometry, 30.65f, 4.5f, 90, .84f);
            Place(Cabinet, 30.65f, 3.84f, -90, 1.23f);
            Place(Seat, 29.35f, 9.05f, 88, .81f);
            Place(Seat, 29.35f, 9.88f, 90, .81f);
            Place(Crate, 30.65f, 13.54f, 91, .84f);
            Place(Boxes, 29.35f, 17.78f, 0, .70f);
            Place(Litter, 29.46f, 18.68f, 54, 3.2f);
            Place(Stack, 31.68f, 23.03f, 0, .71f);
            Place(Bin, 30.1f, 23.39f, 7);
            Place(Crate, 29.13f, 23.4f, -4, .78f);

            // Recepción y mantenimiento.
            geometry.Printer = Copier(geometry, 24.59f, -3.6f, -90).GetComponent<BoxCollider>();
            Place(Cabinet, 24.55f, -4.34f, 90, 1.42f);
            Place(Seat, 26.52f, -5.16f, 10);
            Place(Stack, 25.43f, -6.42f, 180, .71f);
            Place(Litter, 25.52f, -5.28f, 12, 3.5f);
            Place(Stack, 34.57f, -6.09f, 90, .74f);
            Place(Crate, 33.2f, -6.63f, -8);
            Place(Bin, 35.26f, -1.15f, 88);
            Place(Boxes, 33.77f, -.77f, 98);

            // Descanso y archivo.
            Place(Seat, 25.02f, .82f, 0);
            Place(Seat, 25.92f, .83f, -4);
            Place(Litter, 26.66f, .75f, 120, 3.4f);
            Place(Bin, 27.65f, .88f, -12);
            Place(Boxes, 33.89f, .77f, 90);
            geometry.Archive = Place(Cabinet, 35.46f, .68f, -90, 1.4f)?.GetComponent<BoxCollider>();
            Place(Crate, 31.59f, 4.45f, 90, .7f);

            // Espera, administración, dirección y enfermería.
            for (int i=0; i<3; i++) Place(Seat, 25.42f + .88f*i, 5.83f, 0);
            Place(Litter, 28.04f, 5.84f, -20, 3.38f);
            Copier(geometry, 33.73f, 8.84f, 0);
            Place(Cabinet, 34.35f, 8.9f, 180, 1.42f);
            Place(Boxes, 32.26f, 8.78f, 90, .85f);
            Place(Cabinet, 24.65f, 11.64f, 90, 1.5f);
            Place(Seat, 25.96f, 10.85f, -8);
            Place(Boxes, 27.88f, 12.97f, 87, .83f);
            Place(Bin, 35.26f, 10.02f, 0);
            Place(Cabinet, 35.32f, 12.91f, -90, 1.35f);
            Place(Seat, 32.1f, 12.86f, 192);

            // Servicios, clausurado y reservas al fondo.
            Place(Crate, 24.91f, 14.24f, 5);
            Place(Bin, 26.15f, 14.24f, -3);
            Place(Boxes, 26.7f, 17.16f, 94);
            Place(Stack, 34.81f, 14.56f, 180, .63f);
            geometry.Chair = Place(Seat, 33.64f, 17.03f, 151)?.GetComponent<BoxCollider>();
            Place(Litter, 32.65f, 17.15f, 49, 3.37f);
            Place(Stack, 25.28f, 20.84f, 0, .74f);
            Place(Crate, 24.92f, 18.42f, -7);
            Place(Boxes, 27.43f, 18.47f, 90);
            Place(Stack, 34.74f, 18.88f, 180, .76f);
            Place(Bin, 35.19f, 21.25f, 0);
            Place(Boxes, 33.71f, 21.29f, 88);
            Place(Crate, 32.27f, 21.28f, -3);
        }

        Transform Copier(P13NightGeometry geometry, float x, float z, float yaw, float depth = 1)
        {
            var unit = geometry.CreateCopier(root);
            unit.SetPositionAndRotation(new Vector3(x,0,z), Quaternion.Euler(0,yaw,0));
            unit.localScale = new Vector3(1,1,depth);
            Solid(unit, new Vector3(.7f,1.12f,.64f));
            return unit;
        }
    }
}
