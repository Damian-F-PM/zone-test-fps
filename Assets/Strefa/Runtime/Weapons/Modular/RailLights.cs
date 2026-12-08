using System.Collections.Generic;
using Strefa.Devices;
using Strefa.Mounting;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Latarki zamontowane jako części (np. na szynie): wiązka w punkcie <see cref="Emitter"/> części, włącznik w punkcie
    /// <see cref="Switch"/>. Działają z <see cref="WeaponLight"/> tak samo jak latarka na opaskach (włącznik z tyłu).
    /// </summary>
    public static class RailLights
    {
        public const string Emitter = "LightEmitter";
        public const string Switch = "LightSwitch";
        public const string RootName = "RailLights";

        public static List<MountedLight> Build(Transform weapon, List<PlacedPart> layout, Vector3 offset)
        {
            var lights = new List<MountedLight>();
            var old = weapon.Find(RootName);
            if (old != null)
            {
                old.SetParent(null, false);
                if (Application.isPlaying) Object.Destroy(old.gameObject); else Object.DestroyImmediate(old.gameObject);
            }
            Transform root = null;
            foreach (var p in layout)
            {
                var flashlight = p.Definition.FindComponent<FlashlightComponent>();
                if (flashlight == null || !p.Definition.TryGetAnchor(Emitter, out var emitter)) continue;
                if (root == null)
                {
                    root = new GameObject(RootName).transform;
                    root.SetParent(weapon, false);
                }
                var state = p.Item.GetState<FlashlightState>();
                var go = new GameObject(p.Definition.Id);
                go.transform.SetParent(root, false);
                go.transform.localPosition = p.TransformPoint(emitter.Position) + offset;
                go.transform.localRotation = p.Rotation * emitter.Rotation;
                var light = go.AddComponent<Light>();
                light.type = LightType.Spot;
                light.range = flashlight.Range;
                light.spotAngle = flashlight.SpotAngle;
                light.innerSpotAngle = flashlight.SpotAngle * 0.45f;
                light.intensity = flashlight.Intensity;
                light.color = flashlight.Color;
                light.shadows = LightShadows.None;
                light.enabled = state != null && state.On;
                Vector3 sw = p.Definition.TryGetAnchor(Switch, out var s) ? s.Position : emitter.Position;
                lights.Add(new MountedLight
                {
                    Host = p.Item, Flashlight = flashlight, State = state, Light = light, Switch = SwitchKind.Tailcap,
                    SwitchPoint = p.TransformPoint(sw) + offset, Name = p.Definition.DisplayName,
                });
            }
            return lights;
        }
    }
}
