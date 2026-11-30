namespace Strefa.Vitals
{
    /// <summary>Co postać robi w tej klatce; zbiera to <see cref="PlayerVitals"/> z ruchu, ekwipunku i broni.</summary>
    public struct ExertionContext
    {
        /// <summary>Prędkość pozioma (m/s).</summary>
        public float Speed;
        public float WalkSpeed;
        public float SprintSpeed;
        public bool Crouched;
        /// <summary>Sprint taktyczny (dwa razy Shift).</summary>
        public bool TacticalSprint;
        /// <summary>Masa niesiona (kg) i stosunek do masy komfortowej (1 = pełny ładunek).</summary>
        public float CarriedMass;
        public float LoadRatio;
        /// <summary>Broń w górze przed sobą (kolba w dołku, nie low/high ready, nie na pasie).</summary>
        public bool WeaponRaised;
        /// <summary>0..1 celowanie przez przyrządy.</summary>
        public float Ads;
        /// <summary>Broń w górze trzymana jedną ręką.</summary>
        public bool OneHanded;
        /// <summary>Broń podparta (wychylanie przy krawędzi, później); zatrzymuje męczenie rąk.</summary>
        public bool Supported;
        /// <summary>Broń zwisa na pasie.</summary>
        public bool Slung;
        /// <summary>Moment siły broni względem dołka (kg·m): masa razy odległość środka masy.</summary>
        public float WeaponMoment;
        /// <summary>Gracz chce wstrzymać oddech (Shift w ADS na stojąco).</summary>
        public bool HoldBreath;

        public bool Moving => Speed > 0.1f;
        /// <summary>Wysiłek ruchu 0..1: 0,4 = marsz, 1 = sprint.</summary>
        public float MoveEffort
        {
            get
            {
                if (!Moving) return 0f;
                float walk = WalkSpeed > 0.01f ? WalkSpeed : 2.5f;
                float sprint = SprintSpeed > walk ? SprintSpeed : walk * 2f;
                return Speed <= walk ? 0.4f * Speed / walk : UnityEngine.Mathf.Lerp(0.4f, 1f, (Speed - walk) / (sprint - walk));
            }
        }
    }
}
