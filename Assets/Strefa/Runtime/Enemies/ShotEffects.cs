using UnityEngine;

namespace Strefa.Enemies
{
    /// <summary>Kierunek celowego chybienia: punkt obok celu, nie bliżej niż <c>minOffset</c> (czysty C#).</summary>
    public static class NearMiss
    {
        /// <param name="randomOffset">Losowy wektor w kuli o promieniu rozrzutu (np. Random.insideUnitSphere * spread).</param>
        public static Vector3 Point(Vector3 aim, Vector3 randomOffset, float minOffset)
        {
            if (randomOffset.magnitude >= minOffset) return aim + randomOffset;
            var dir = randomOffset.sqrMagnitude > 1e-6f ? randomOffset.normalized : Vector3.up;
            return aim + dir * minOffset;
        }
    }

    /// <summary>Ślady trafień w świecie (pula ciemnych kwadratów), wspólne dla strzelców przeciwnika.</summary>
    public sealed class ImpactMarks
    {
        private readonly GameObject[] _marks;
        private readonly float _size;
        private int _next;
        private MaterialPropertyBlock _block;

        public ImpactMarks(int max, float size)
        {
            _marks = new GameObject[Mathf.Max(1, max)];
            _size = size;
        }

        public void Place(Vector3 point, Vector3 normal)
        {
            var mark = _marks[_next];
            if (mark == null)
            {
                mark = GameObject.CreatePrimitive(PrimitiveType.Quad);
                mark.name = "ImpactMark";
                Object.Destroy(mark.GetComponent<Collider>());
                var r = mark.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _block ??= new MaterialPropertyBlock();
                _block.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.05f));
                _block.SetColor("_Color", new Color(0.05f, 0.05f, 0.05f));
                r.SetPropertyBlock(_block);
                mark.transform.localScale = Vector3.one * _size;
                _marks[_next] = mark;
            }
            mark.transform.SetPositionAndRotation(point + normal * 0.002f, Quaternion.LookRotation(-normal));
            _next = (_next + 1) % _marks.Length;
        }
    }

    /// <summary>Błysk wylotu: krótkie światło punktowe przy lufie.</summary>
    public sealed class MuzzleFlash
    {
        private Light _light;
        private float _until;

        public void Fire(Transform muzzle, float now, float duration = 0.05f)
        {
            if (muzzle == null) return;
            if (_light == null)
            {
                var go = new GameObject("MuzzleFlash");
                _light = go.AddComponent<Light>();
                _light.type = LightType.Point;
                _light.range = 4f;
                _light.intensity = 3f;
                _light.color = new Color(1f, 0.8f, 0.45f);
                _light.shadows = LightShadows.None;
            }
            _light.transform.SetParent(muzzle, false);
            _light.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            _light.enabled = true;
            _until = now + duration;
        }

        public void Tick(float now)
        {
            if (_light != null && _light.enabled && now >= _until) _light.enabled = false;
        }
    }
}
