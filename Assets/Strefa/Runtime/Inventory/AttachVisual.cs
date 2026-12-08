using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Wygląd punktu zewnętrznego (karabińczyk, troki) na postaci albo na przedmiocie w świecie: okucie zawsze, a przedmiot,
    /// który w nim jest, wisi widocznie na zewnątrz (model z <see cref="HeldVisuals"/>). Układ punktu: +Z na zewnątrz, +Y w górę.
    /// Zawartość sprawdzana co klatkę, więc wystarczy zmienić kieszeń (wzięcie do ręki, odpadnięcie, stół MOLLE).
    /// </summary>
    public sealed class AttachVisual : MonoBehaviour
    {
        private Pocket _point;
        private Material _material;
        private ItemInstance _shown;
        private GameObject _model;
        private bool _built;
        private AttachSway _sway;
        private Quaternion _baseRotation = Quaternion.identity;
        private Vector3 _baseShift, _lastPosition, _lastVelocity;
        private bool _hasLast;
        private AudioSource _audio;
        private static bool _clinkLoaded;
        private static AudioClip _clink;

        /// <summary>Ścieżka w <c>Resources</c> dźwięku brzęku (np. <c>Assets/Strefa/Resources/Strefa/Audio/AttachClink.wav</c>).</summary>
        public const string ClinkResourcePath = "Strefa/Audio/AttachClink";

        /// <summary>
        /// Dźwięk brzęku przypiętej rzeczy. Na razie brak (cisza): wystarczy wrzucić plik pod <see cref="ClinkResourcePath"/>
        /// albo ustawić tę właściwość z kodu. Null = brzęk liczony (kołysanie, <see cref="ClinkCount"/>), ale niesłyszalny.
        /// </summary>
        public static AudioClip ClinkClip
        {
            get
            {
                if (!_clinkLoaded) { _clinkLoaded = true; _clink = Resources.Load<AudioClip>(ClinkResourcePath); }
                return _clink;
            }
            set { _clinkLoaded = true; _clink = value; }
        }

        /// <summary>Kołysanie pokazywanego przedmiotu (do testów i podglądu).</summary>
        public AttachSway Sway => _sway;
        /// <summary>Ile razy brzęknęło (do testów).</summary>
        public int ClinkCount { get; private set; }

        public Pocket Point => _point;
        /// <summary>Pokazywany przedmiot (null = punkt pusty).</summary>
        public ItemInstance Shown => _shown;

        public static AttachVisual Add(Transform anchor, Pocket point, Material material)
        {
            if (anchor == null || point == null || !point.Spec.IsAttachPoint) return null;
            var v = anchor.gameObject.AddComponent<AttachVisual>();
            v._point = point;
            v._material = material;
            v._sway = AttachSway.For(point.Spec);
            v.BuildHardware();
            v.Sync();
            return v;
        }

        private void LateUpdate()
        {
            Sync();
            UpdateSway();
        }

        /// <summary>Kołysanie z przyspieszenia punktu i brzęk przy zawróceniu (tylko karabińczyk; dźwięk z <see cref="ClinkClip"/>, na razie brak).</summary>
        private void UpdateSway()
        {
            float dt = Time.deltaTime;
            var pos = transform.position;
            if (!_hasLast || dt <= 0f) { _lastPosition = pos; _lastVelocity = Vector3.zero; _hasLast = true; return; }
            // Teleport albo zmiana rodzica (plecak zdjęty, wzięty do rąk): bez szarpnięcia.
            if ((pos - _lastPosition).sqrMagnitude > 0.5f * 0.5f) { _lastPosition = pos; _lastVelocity = Vector3.zero; return; }
            var velocity = (pos - _lastPosition) / dt;
            // Przyspieszenie = zmiana prędkości / dt: przy dużym FPS skok prędkości daje duży, ale krótki impuls (ta sama zmiana prędkości).
            var accel = (velocity - _lastVelocity) / dt;
            _lastPosition = pos; _lastVelocity = velocity;
            if (_model == null) return;
            if (_sway.Step(dt, transform.InverseTransformDirection(accel))) Clink(_sway.LastClinkStrength);
            var r = _sway.Rotation;
            _model.transform.localRotation = r * _baseRotation;
            _model.transform.localPosition = r * _baseShift;
        }

        private void Clink(float strength)
        {
            ClinkCount++;
            if (!Application.isPlaying) return;
            var clip = ClinkClip;
            if (clip == null) return;
            if (_audio == null)
            {
                _audio = gameObject.AddComponent<AudioSource>();
                _audio.playOnAwake = false;
                _audio.spatialBlend = 1f;
                _audio.minDistance = 0.4f;
                _audio.maxDistance = 10f;
                _audio.rolloffMode = AudioRolloffMode.Linear;
            }
            _audio.pitch = Random.Range(0.85f, 1.2f);
            _audio.PlayOneShot(clip, Mathf.Lerp(0.05f, 0.18f, strength));
        }

        private void Sync()
        {
            ItemInstance item = null;
            foreach (var i in _point.Items) { item = i; break; }
            if (_built && item == _shown) return;
            _built = true;
            _shown = item;
            if (_model != null) Destroy(_model);
            _model = null;
            if (item == null || !Application.isPlaying) return;

            _model = HeldVisuals.Build(item, _material);
            _model.name = $"Attached_{item.Definition.Id}";
            _model.transform.SetParent(transform, false);
            bool strap = _point.Spec.Mount == MountKind.Strap;
            // Model narzędzia wychodzi wzdłuż +Z: na karabińczyku zwisa w dół, w trokach leży w poprzek (wzdłuż +X punktu),
            // w kieszeni na butelkę stoi pionowo.
            _model.transform.localRotation = _point.Spec.AttachUpright ? Quaternion.LookRotation(Vector3.up, Vector3.back)
                : strap ? Quaternion.LookRotation(Vector3.right, Vector3.forward)
                : Quaternion.LookRotation(Vector3.down, Vector3.forward);
            _model.transform.localPosition = Vector3.zero;
            var b = LocalBounds(_model);
            var shift = strap
                ? new Vector3(-b.center.x, -b.center.y, 0.012f - b.min.z)
                : new Vector3(-b.center.x, -0.025f - b.max.y, 0.012f - b.min.z);
            _model.transform.localPosition = shift;
            _baseRotation = _model.transform.localRotation;
            _baseShift = shift;
        }

        private void BuildHardware()
        {
            var steel = new Color(0.20f, 0.21f, 0.22f);
            if (_point.Spec.AttachUpright)
            {
                // Kieszeń z siatki/gumy: dno i opaska.
                var mesh = new Color(0.16f, 0.17f, 0.14f);
                Part("Holder_Band", new Vector3(0f, -0.02f, 0.035f), new Vector3(0.085f, 0.03f, 0.008f), mesh);
                Part("Holder_Bottom", new Vector3(0f, -0.13f, 0.035f), new Vector3(0.085f, 0.012f, 0.07f), mesh);
            }
            else if (_point.Spec.Mount == MountKind.Strap)
            {
                var webbing = new Color(0.14f, 0.15f, 0.12f);
                Part("Strap_L", new Vector3(-0.09f, 0f, 0.02f), new Vector3(0.025f, 0.10f, 0.008f), webbing);
                Part("Strap_R", new Vector3(0.09f, 0f, 0.02f), new Vector3(0.025f, 0.10f, 0.008f), webbing);
            }
            else
            {
                Part("Carabiner_A", new Vector3(-0.008f, -0.012f, 0.008f), new Vector3(0.005f, 0.05f, 0.005f), steel);
                Part("Carabiner_B", new Vector3(0.008f, -0.012f, 0.008f), new Vector3(0.005f, 0.05f, 0.005f), steel);
                Part("Carabiner_C", new Vector3(0f, 0.012f, 0.008f), new Vector3(0.02f, 0.005f, 0.005f), steel);
                Part("Carabiner_D", new Vector3(0f, -0.036f, 0.008f), new Vector3(0.02f, 0.005f, 0.005f), steel);
            }
        }

        private void Part(string name, Vector3 position, Vector3 size, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            var collider = go.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(collider); else DestroyImmediate(collider);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (_material != null) r.sharedMaterial = _material;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            r.SetPropertyBlock(block);
        }

        private Bounds LocalBounds(GameObject root)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                var lb = r.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = transform.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return any ? b : new Bounds(Vector3.zero, Vector3.one * 0.04f);
        }
    }
}
