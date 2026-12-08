using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.Body.Mocap
{
    /// <summary>Klatka kluczowa dłoni: nadgarstek w układzie celu (ładownica, gniazdo magazynka, chwyt) i poza palców.</summary>
    [Serializable]
    public struct HandKeyframe
    {
        public float Time;
        public Vector3 Position;
        public Quaternion Rotation;
        public HandPose Fingers;

        public HandKeyframe(float time, Vector3 position, Quaternion rotation, HandPose fingers)
        {
            Time = time; Position = position; Rotation = rotation; Fingers = fingers;
        }
    }

    /// <summary>Ścieżka jednej dłoni: klatki względem jednego celu. Cel nazwany, bo w grze wskazuje go system (ReloadController itp.).</summary>
    [Serializable]
    public class HandTrack
    {
        [Tooltip("Nazwa celu, względem którego zapisano klatki (np. pouch, magwell, handguard).")]
        public string Target = "";
        public List<HandKeyframe> Keys = new List<HandKeyframe>();

        public float Duration => Keys.Count > 0 ? Keys[Keys.Count - 1].Time : 0f;
        public bool IsEmpty => Keys.Count == 0;

        /// <summary>Nadgarstek i palce w chwili <paramref name="t"/> (w układzie celu). Pozycje Catmull–Rom, obroty Slerp.</summary>
        public HandKeyframe Sample(float t)
        {
            if (Keys.Count == 0) return new HandKeyframe(t, Vector3.zero, Quaternion.identity, new HandPose());
            if (t <= Keys[0].Time) return Keys[0];
            int last = Keys.Count - 1;
            if (t >= Keys[last].Time) return Keys[last];
            int i = 0;
            while (i < last - 1 && Keys[i + 1].Time < t) i++;
            var a = Keys[i]; var b = Keys[i + 1];
            float u = Mathf.InverseLerp(a.Time, b.Time, t);
            var p0 = Keys[Mathf.Max(0, i - 1)].Position;
            var p3 = Keys[Mathf.Min(last, i + 2)].Position;
            var pos = CatmullRom(p0, a.Position, b.Position, p3, u);
            var rot = Quaternion.Slerp(a.Rotation, b.Rotation, u);
            var fingers = a.Fingers != null && b.Fingers != null ? HandPose.Lerp(a.Fingers, b.Fingers, u) : (a.Fingers ?? b.Fingers);
            return new HandKeyframe(t, pos, rot, fingers);
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
        }
    }

    /// <summary>
    /// Nagranie ruchu dłoni (np. z Questa 3) zredukowane do klatek kluczowych, zapisane względem celów,
    /// więc to samo nagranie pasuje do ładownicy w innym miejscu kamizelki albo do innej broni.
    /// Odtwarza je <see cref="PoseClipPlayer"/> jako cele IK rąk.
    /// </summary>
    [CreateAssetMenu(menuName = "Strefa/Postać/Nagranie pozy dłoni", fileName = "PoseClip")]
    public class PoseClip : ScriptableObject
    {
        public HandTrack Left = new HandTrack();
        public HandTrack Right = new HandTrack();
        [Tooltip("Źródło nagrania (np. Quest 3, rig, ręcznie).")]
        public string Source = "";

        public float Duration => Mathf.Max(Left.Duration, Right.Duration);
        public HandTrack Track(bool right) => right ? Right : Left;
    }
}
