using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Przedmiot leżący w świecie (zrzucony magazynek, zdjęty plecak). Trzyma egzemplarz z całym stanem.
    /// Pojemnik (plecak, cokolwiek z kieszeniami) wystawia swoje kieszenie, wszystkie dostępne, bo leży przed graczem.
    /// Luźny przedmiot leży w jednej „kieszeni na ziemi” wielkości samego przedmiotu: wzięcie go do ręki ją opróżnia
    /// i obiekt znika. Dzięki temu PocketInteraction obsługuje ziemię tak samo jak kieszenie na ciele.
    /// </summary>
    public sealed class WorldItem : MonoBehaviour
    {
        private static readonly List<WorldItem> AllItems = new List<WorldItem>();
        /// <summary>Wszystkie przedmioty w świecie (do wyszukiwania w zasięgu ręki).</summary>
        public static IReadOnlyList<WorldItem> All => AllItems;

        [SerializeReference] private ItemInstance item;
        private Pocket _ground;
        private readonly List<Pocket> _pockets = new List<Pocket>();
        private readonly Dictionary<Pocket, Transform> _anchors = new Dictionary<Pocket, Transform>();
        private bool _released;

        public ItemInstance Item => item;
        /// <summary>Ma własne kieszenie (np. plecak); inaczej to luźny przedmiot.</summary>
        public bool IsContainer => _ground == null;
        public IReadOnlyList<Pocket> Pockets => _pockets;
        /// <summary>Środek przedmiotu (punkt celowania przy wyborze, co jest „przed oczami”).</summary>
        public Vector3 Center => transform.TransformPoint(_center);
        public string DisplayName => item != null && item.Definition != null ? item.Definition.DisplayName : name;

        private Vector3 _center;

        public Transform AnchorOf(Pocket pocket) => pocket != null && _anchors.TryGetValue(pocket, out var t) ? t : null;

        public static WorldItem Find(ItemInstance instance)
        {
            foreach (var w in AllItems)
                if (w.item == instance) return w;
            return null;
        }

        /// <summary>Przedmiot w świecie, którego kieszeń to <paramref name="pocket"/>.</summary>
        public static WorldItem Owning(Pocket pocket)
        {
            foreach (var w in AllItems)
                if (w._anchors.ContainsKey(pocket)) return w;
            return null;
        }

        /// <summary>
        /// Kładzie egzemplarz w świecie. <paramref name="visualTemplate"/>: wygląd do skopiowania (np. magazynek z broni);
        /// bez niego klocek greybox o rozmiarze z siatki przedmiotu (plecak: bryła plecaka w kolorze z definicji).
        /// </summary>
        public static WorldItem Spawn(ItemInstance instance, Vector3 position, Quaternion rotation, Material material,
            Transform visualTemplate = null, Vector3 velocity = default)
        {
            if (instance == null) return null;
            var root = new GameObject($"World_{instance.Definition.Id}");
            root.transform.SetPositionAndRotation(position, rotation);
            var world = root.AddComponent<WorldItem>();
            world.item = instance;
            if (!AllItems.Contains(world)) AllItems.Add(world); // także poza Play Mode (OnEnable wtedy nie działa)

            bool container = InventoryQuery.PocketsOf(instance).GetEnumerator().MoveNext();
            Bounds local;
            if (visualTemplate != null) local = CopyVisual(root.transform, visualTemplate);
            else local = BuildGreybox(root.transform, instance, container, material);
            world._center = local.center;

            var box = root.AddComponent<BoxCollider>();
            box.center = local.center;
            box.size = Vector3.Max(local.size, Vector3.one * 0.02f);
            var body = root.AddComponent<Rigidbody>();
            body.mass = container ? 6f : 0.5f;
            body.linearVelocity = velocity;
            if (velocity != Vector3.zero) body.angularVelocity = Random.insideUnitSphere * 3f;

            if (container)
            {
                foreach (var p in InventoryQuery.PocketsOf(instance)) world._pockets.Add(p);
                // Punkty kieszeni na przedniej ściance, od góry do dołu (przód plecaka = +z, zwrócony do gracza).
                int n = world._pockets.Count;
                for (int i = 0; i < n; i++)
                {
                    float t = n == 1 ? 0.5f : i / (float)(n - 1);
                    var anchor = new GameObject($"Pocket_{world._pockets[i].Spec.Id}").transform;
                    anchor.SetParent(root.transform, false);
                    anchor.localPosition = local.center + new Vector3(0f, Mathf.Lerp(0.3f, -0.3f, t) * local.size.y, local.extents.z + 0.01f);
                    world._anchors[world._pockets[i]] = anchor;
                }
            }
            else
            {
                world._ground = new Pocket(new PocketSpec("ground", "Na ziemi", Mathf.Max(1, instance.Size.x), Mathf.Max(1, instance.Size.y)));
                world._ground.TryAdd(instance);
                world._pockets.Add(world._ground);
                var anchor = new GameObject("Pocket_ground").transform;
                anchor.SetParent(root.transform, false);
                anchor.localPosition = local.center;
                world._anchors[world._ground] = anchor;
            }
            return world;
        }

        /// <summary>Trzymany przez postać (np. plecak w rękach): bez fizyki i kolizji, przyczepiony do rodzica.</summary>
        public void SetHeld(Transform parent)
        {
            var body = GetComponent<Rigidbody>();
            if (body != null) { body.isKinematic = true; body.detectCollisions = false; }
            var box = GetComponent<Collider>();
            if (box != null) box.enabled = false;
            transform.SetParent(parent, true);
        }

        /// <summary>Puszczony: znów leży w świecie z fizyką.</summary>
        public void SetFree()
        {
            transform.SetParent(null, true);
            var box = GetComponent<Collider>();
            if (box != null) box.enabled = true;
            var body = GetComponent<Rigidbody>();
            if (body != null) { body.isKinematic = false; body.detectCollisions = true; }
        }

        public bool IsHeld => transform.parent != null;

        /// <summary>Zabiera egzemplarz ze świata (np. zakładany plecak) i usuwa obiekt. Zawartość kieszeni zostaje w egzemplarzu.</summary>
        public ItemInstance Release()
        {
            _released = true;
            AllItems.Remove(this);
            if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject);
            return item;
        }

        private void OnEnable() { if (!_released && !AllItems.Contains(this)) AllItems.Add(this); }
        private void OnDisable() => AllItems.Remove(this);

        private void Update()
        {
            // Luźny przedmiot wzięty z ziemi: kieszeń pusta, obiekt znika.
            if (!IsContainer && _ground.IsEmpty) Release();
        }

        private static Bounds CopyVisual(Transform root, Transform template)
        {
            var copy = Instantiate(template.gameObject, root);
            copy.SetActive(true);
            copy.name = "Visual";
            copy.transform.SetPositionAndRotation(template.position, template.rotation);
            copy.transform.localScale = template.lossyScale;
            foreach (var c in copy.GetComponentsInChildren<Collider>()) DestroyNow(c);
            return LocalBounds(root, copy.GetComponentsInChildren<Renderer>());
        }

        private static Bounds BuildGreybox(Transform root, ItemInstance instance, bool container, Material material)
        {
            if (instance.Definition is WearableDefinition wearable && wearable.Model != null)
            {
                // Model noszony ma szelki na +Z (do pleców); na ziemi i w rękach przód plecaka ma być na +z, więc obrót o 180°.
                // Postawiony na ziemi (spód na y = 0) i wyśrodkowany.
                var model = GearModel.Create(wearable, root, material);
                model.name = "Visual";
                GearModel.ShowHarness(model, false);
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var b = LocalBounds(root, model.GetComponentsInChildren<Renderer>());
                model.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);
                return LocalBounds(root, model.GetComponentsInChildren<Renderer>());
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Visual";
            DestroyNow(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            var size = instance.Size;
            Vector3 scale = instance.Definition is BackpackDefinition
                ? new Vector3(0.32f, 0.42f, 0.22f)
                : new Vector3(0.07f * Mathf.Max(1, size.x), container ? 0.12f : 0.04f, 0.07f * Mathf.Max(1, size.y));
            go.transform.localScale = scale;
            go.transform.localPosition = new Vector3(0f, scale.y * 0.5f, 0f);
            var renderer = go.GetComponent<Renderer>();
            if (material != null) renderer.sharedMaterial = material;
            var color = instance.Definition is WearableDefinition w ? w.GreyboxColor : new Color(0.45f, 0.45f, 0.42f);
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
            return new Bounds(go.transform.localPosition, scale);
        }

        private static Bounds LocalBounds(Transform root, Renderer[] renderers)
        {
            bool any = false;
            var b = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var r in renderers)
            {
                var lb = r.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = root.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return any ? b : new Bounds(Vector3.zero, Vector3.one * 0.05f);
        }

        private static void DestroyNow(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        /// <summary>
        /// Który z punktów jest „przed oczami”: w zasięgu ręki od ciała i najbliżej kierunku patrzenia (kąt nie większy niż podany).
        /// Zwraca indeks albo -1.
        /// </summary>
        public static int PickFocus(Vector3 eye, Vector3 forward, Vector3 body, IList<Vector3> points, float reach, float maxAngle)
        {
            int best = -1;
            float bestAngle = maxAngle;
            for (int i = 0; i < points.Count; i++)
            {
                var flat = points[i] - body; flat.y = 0f;
                if (flat.magnitude > reach) continue;
                float angle = Vector3.Angle(forward, points[i] - eye);
                if (angle <= bestAngle) { bestAngle = angle; best = i; }
            }
            return best;
        }
    }
}
