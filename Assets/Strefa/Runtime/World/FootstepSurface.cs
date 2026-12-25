using UnityEngine;

namespace Strefa.World
{
    public enum GroundSound { Stone, Soft, Snow, Metal, Wood }

    /// <summary>Optional surface override on a collider or its parent.</summary>
    public sealed class FootstepSurface : MonoBehaviour
    {
        public GroundSound Surface;
    }
}
