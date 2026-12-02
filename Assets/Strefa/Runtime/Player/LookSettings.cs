using System;
using UnityEngine;

namespace Strefa.Player
{
    /// <summary>Parametry trzech osi: ciało, celowanie, kamera (freelook). Kąty w stopniach.</summary>
    [Serializable]
    public class LookSettings
    {
        [Tooltip("Stopnie na piksel ruchu myszy.")]
        public float Sensitivity = 0.1f;
        [Tooltip("Limit pochylenia celowania w górę i w dół.")]
        public float MaxPitch = 85f;
        [Tooltip("Limit obrotu kamery w poziomie względem broni przy freelooku.")]
        public float FreelookYawLimit = 75f;
        [Tooltip("Limit obrotu kamery w pionie względem broni przy freelooku.")]
        public float FreelookPitchLimit = 60f;
        [Tooltip("Szybkość powrotu kamery do osi broni po puszczeniu freelooka (1/s).")]
        public float FreelookReturnSpeed = 10f;
        [Tooltip("Gdy kierunek celowania odejdzie od bioder o więcej (= limit skrętu kręgosłupa), postać obraca się w miejscu.")]
        public float TurnInPlaceThreshold = 60f;
        [Tooltip("Ciało trzymane w miejscu (patrzenie na własne kieszenie): o ile stopni wzrok może odejść w bok od ciała.")]
        public float HoldBodyYawLimit = 100f;
        [Tooltip("Szybkość obracania ciała do kierunku celowania podczas ruchu (stopnie/s).")]
        public float BodyTurnSpeed = 360f;
    }
}
