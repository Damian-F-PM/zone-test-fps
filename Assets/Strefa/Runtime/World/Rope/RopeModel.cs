using System;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>Ocena punktu kotwicznego widoczna dla gracza. Prawdziwy stan (czy puści) jest ukryty do szarpnięcia.</summary>
    public enum AnchorGrade { Solid, Uncertain, Weak }

    /// <summary>Parametry punktu kotwicznego (dane, ustawiane przez projektanta poziomu).</summary>
    [Serializable]
    public sealed class AnchorSpec
    {
        public AnchorGrade Grade = AnchorGrade.Solid;
        [Tooltip("Szansa, że punkt puści pod obciążeniem (losowana przy kotwiczeniu).")]
        [Range(0f, 1f)] public float FailChance;
        [Tooltip("Czas kotwiczenia (s, F przytrzymane z liną w lewej dłoni).")]
        [Min(0.1f)] public float AnchorSeconds = 3f;
        [Tooltip("Zasięg hałasu szarpnięcia (m).")]
        [Min(0f)] public float TugNoise = 4f;

        public static AnchorSpec Of(AnchorGrade grade) => new AnchorSpec
        {
            Grade = grade,
            FailChance = grade switch { AnchorGrade.Solid => 0f, AnchorGrade.Uncertain => 0.5f, _ => 0.85f },
        };
    }

    /// <summary>Punkt kotwiczny z zawiązaną liną: czy puści (losowane przy kotwiczeniu) i czy gracz go sprawdził.</summary>
    public sealed class AnchorModel
    {
        public AnchorSpec Spec { get; }
        public bool WillFail { get; }
        public bool Tested { get; private set; }
        public bool Failed { get; private set; }

        /// <param name="roll">0..1; punkt puści, gdy roll &lt; FailChance.</param>
        public AnchorModel(AnchorSpec spec, float roll)
        {
            Spec = spec ?? new AnchorSpec();
            WillFail = roll < Spec.FailChance;
        }

        /// <summary>Szarpnięcie: ujawnia, czy punkt trzyma.</summary>
        public string Tug()
        {
            Tested = true;
            return WillFail ? "Rusza się. Ten punkt może puścić." : "Trzyma.";
        }

        public void Fail() => Failed = true;

        public string Describe()
        {
            string grade = Spec.Grade switch { AnchorGrade.Solid => "pewny", AnchorGrade.Uncertain => "niepewny", _ => "słaby" };
            string test = !Tested ? "niesprawdzony" : WillFail ? "rusza się" : "trzyma";
            return Failed ? "zerwany" : $"{grade}, {test}";
        }
    }

    /// <summary>Strojenie zjazdu i wspinania (dane na komponencie gracza).</summary>
    [Serializable]
    public sealed class RopeSettings
    {
        [Header("Zjazd")]
        [Tooltip("Prędkość bez klawiszy (m/s).")] public float NeutralSpeed = 1.2f;
        [Tooltip("S: puszczasz linę (m/s).")] public float FastSpeed = 3.5f;
        [Tooltip("W: hamujesz (m/s).")] public float BrakeSpeed = 0.2f;
        public float Acceleration = 5f;
        [Tooltip("Dodatek do prędkości na każdą jednostkę obciążenia (1 = pełny ładunek).")] public float LoadSpeedBonus = 0.35f;
        [Tooltip("Powyżej tej prędkości dłonie się grzeją (m/s).")] public float SafeSpeed = 1.6f;
        [Tooltip("Przyrost gorąca dłoni na 1 m/s ponad bezpieczną prędkość, na sekundę.")] public float HeatGain = 0.45f;
        [Tooltip("Mnożnik gorąca w rękawicach.")] public float GloveHeatScale = 0.2f;
        public float HeatCooling = 0.3f;
        [Tooltip("Powyżej tej prędkości dłonie nie utrzymają liny (m/s).")] public float SlipSpeed = 4.2f;
        [Tooltip("Ile sekund ponad prędkością ześlizgu do utraty chwytu.")] public float SlipSeconds = 0.5f;

        [Header("Siły rąk")]
        [Tooltip("Utrata sił na sekundę przy wiszeniu w miejscu (bez obciążenia). Mała: wspinanie i wiszenie trwają długo (10× dłużej niż w pierwszej wersji).")] public float HoldDrain = 0.006f;
        [Tooltip("Od tej prędkości zjazd nie męczy rąk (m/s).")] public float EffortlessSpeed = 2f;

        [Header("Odbicie od ściany (spacja)")]
        public float PushSeconds = 0.9f;
        public float PushSpeed = 3f;
        public float PushOut = 0.7f;
        public float PushGripCost = 0.003f;

        [Header("Wspinanie (QTE: na przemian LPM i PPM)")]
        public float PullStep = 0.4f;
        [Tooltip("Okno rytmu po poprzednim podciągnięciu (s): za wcześnie = ześlizg, później ręce wiszą i słabną.")]
        public float WindowMin = 0.3f;
        public float WindowMax = 10f;
        public float PullGripCost = 0.0035f;
        public float SlipBack = 0.35f;
        public float MissGripCost = 0.005f;
    }

    public enum RopeMode { Descending, Climbing }

    /// <summary>Wynik kroku na linie.</summary>
    public readonly struct RopeStep
    {
        /// <summary>Gracz stracił chwyt i spada.</summary>
        public readonly bool Fell;
        public readonly string Message;
        public RopeStep(bool fell, string message) { Fell = fell; Message = message; }
        public static readonly RopeStep None = new RopeStep(false, null);
    }

    /// <summary>
    /// Gracz na linie, bez MonoBehaviour. Pozycja to odległość dłoni poniżej krawędzi (0 = przy krawędzi, Length = koniec liny).
    /// Zjazd: W hamuje, S puszcza, za szybko grzeje dłonie i grozi ześlizgiem, za wolno męczy ręce.
    /// Wspinanie: na przemian lewa i prawa ręka w rytmie; po wyczerpaniu sił gracz zjeżdża bez hamowania.
    /// </summary>
    public sealed class RopeModel
    {
        public RopeSettings Settings { get; }
        public float Length { get; }
        public RopeMode Mode { get; private set; }
        public float Position { get; private set; }
        /// <summary>Prędkość w dół (m/s); ujemna przy podciąganiu nie występuje, wspinanie jest krokowe.</summary>
        public float Speed { get; private set; }
        /// <summary>Gorąco dłoni 0..1; przy 1 dłonie się parzą.</summary>
        public float Heat { get; private set; }
        /// <summary>Siły rąk 0..1; przy 0 nie da się hamować ani podciągać.</summary>
        public float Grip { get; private set; } = 1f;
        /// <summary>Sekundy parzenia dłoni (później: rana dłoni).</summary>
        public float BurnSeconds { get; private set; }
        public bool AtBottom => Position >= Length - 0.001f;
        public bool AtTop => Position <= 0.001f;
        public float PushTimer { get; private set; }
        /// <summary>Odsunięcie od ściany przy odbiciu (m).</summary>
        public float PushOffset => PushTimer > 0f ? Mathf.Sin(PushTimer / Settings.PushSeconds * Mathf.PI) * Settings.PushOut : 0f;
        /// <summary>Która ręka ma się teraz podciągnąć.</summary>
        public bool ExpectLeft { get; private set; } = true;
        /// <summary>Czas od ostatniego podciągnięcia (s).</summary>
        public float SinceLastPull { get; private set; } = 10f;

        /// <summary>Mnożnik utraty sił rąk (rany rąk, kanał <c>WoundChannels.RopeGripDrainScale</c>).</summary>
        public float GripCostScale { get; set; } = 1f;

        private float _overSlip;

        public RopeModel(RopeSettings settings, float length, float position, RopeMode mode, float grip = 1f)
        {
            Settings = settings ?? new RopeSettings();
            Length = Mathf.Max(0f, length);
            Position = Mathf.Clamp(position, 0f, Length);
            Mode = mode;
            Grip = Mathf.Clamp01(grip);
        }

        /// <summary>Czy przy tej pozycji ręce mieszczą się w oknie rytmu (dla wskaźnika QTE).</summary>
        public bool InWindow => SinceLastPull >= Settings.WindowMin && SinceLastPull <= Settings.WindowMax;

        /// <summary>Krok zjazdu. <paramref name="control"/>: -1 hamuj (W), 0 nic, +1 puść (S). <paramref name="load"/>: obciążenie (1 = pełny ładunek).</summary>
        public RopeStep StepDescent(float dt, float control, float load, bool gloves)
        {
            if (Mode != RopeMode.Descending || dt <= 0f) return RopeStep.None;
            var s = Settings;
            load = Mathf.Max(0f, load);
            float bonus = 1f + s.LoadSpeedBonus * load;
            float target = Grip <= 0f ? s.FastSpeed * bonus
                : control < -0.1f ? s.BrakeSpeed * (1f + 0.5f * load)
                : control > 0.1f ? s.FastSpeed * bonus
                : s.NeutralSpeed * bonus;
            if (PushTimer > 0f) target = Mathf.Max(target, s.PushSpeed);
            Speed = Mathf.MoveTowards(Speed, target, s.Acceleration * dt);

            bool wasBurning = Heat >= 1f;
            float heatGain = Mathf.Max(0f, Speed - s.SafeSpeed) * s.HeatGain * (gloves ? s.GloveHeatScale : 1f) * (PushTimer > 0f ? 0.3f : 1f);
            Heat = Mathf.Clamp01(Heat + (heatGain - s.HeatCooling) * dt);
            if (Heat >= 1f) BurnSeconds += dt;

            float effort = 1f - Mathf.Clamp01(Speed / s.EffortlessSpeed);
            Grip = Mathf.Clamp01(Grip - s.HoldDrain * (1f + load) * effort * GripCostScale * dt);
            if (PushTimer > 0f) PushTimer = Mathf.Max(0f, PushTimer - dt);

            Position = Mathf.Min(Length, Position + Speed * dt);
            if (AtBottom) Speed = 0f;

            _overSlip = Speed > s.SlipSpeed ? _overSlip + dt : 0f;
            if (_overSlip >= s.SlipSeconds) return new RopeStep(true, "Lina wyrywa się z dłoni!");
            if (!wasBurning && Heat >= 1f) return new RopeStep(false, gloves ? "Rękawice dymią, dłonie pieką" : "Parzysz dłonie!");
            return RopeStep.None;
        }

        /// <summary>Odbicie od ściany: chwila szybszego zjazdu z mniejszym tarciem. False, gdy się nie da (w trakcie, bez sił).</summary>
        public bool PushOff()
        {
            if (Mode != RopeMode.Descending || PushTimer > 0f || Grip <= 0f || AtBottom) return false;
            PushTimer = Settings.PushSeconds;
            Grip = Mathf.Clamp01(Grip - Settings.PushGripCost * GripCostScale);
            return true;
        }

        /// <summary>Przejście w zjazd (np. S przy wspinaniu).</summary>
        public void StartDescent()
        {
            if (Mode == RopeMode.Descending) return;
            Mode = RopeMode.Descending;
            Speed = 0f;
        }

        /// <summary>Przejście we wspinanie (LPM/PPM przy zjeździe); false bez sił.</summary>
        public bool StartClimb()
        {
            if (Mode == RopeMode.Climbing) return true;
            if (Grip <= 0f) return false;
            Mode = RopeMode.Climbing;
            Speed = 0f;
            PushTimer = 0f;
            SinceLastPull = Settings.WindowMin;
            return true;
        }

        /// <summary>Wiszenie przy wspinaniu: ręce słabną; po wyczerpaniu sił gracz zaczyna zjeżdżać.</summary>
        public RopeStep StepClimb(float dt, float load)
        {
            if (Mode != RopeMode.Climbing || dt <= 0f) return RopeStep.None;
            SinceLastPull += dt;
            Grip = Mathf.Clamp01(Grip - Settings.HoldDrain * (1f + Mathf.Max(0f, load)) * GripCostScale * dt);
            if (Grip > 0f) return RopeStep.None;
            Mode = RopeMode.Descending;
            Speed = 0f;
            return new RopeStep(false, "Ręce nie dają rady, zjeżdżasz");
        }

        /// <summary>Podciągnięcie jedną ręką (QTE). Właściwa ręka w oknie rytmu = w górę; zła albo za wcześnie = ześlizg.</summary>
        public RopeStep Pull(bool left, float load)
        {
            if (Mode != RopeMode.Climbing) return RopeStep.None;
            var s = Settings;
            load = Mathf.Max(0f, load);
            if (left != ExpectLeft || SinceLastPull < s.WindowMin)
            {
                Position = Mathf.Min(Length, Position + s.SlipBack);
                Grip = Mathf.Clamp01(Grip - s.MissGripCost * (1f + load) * GripCostScale);
                SinceLastPull = 0f;
                return Grip <= 0f ? StepClimb(0.0001f, load) : new RopeStep(false, left != ExpectLeft ? "Zła ręka, zsuwasz się" : "Za szybko, zsuwasz się");
            }
            Position = Mathf.Max(0f, Position - s.PullStep);
            Grip = Mathf.Clamp01(Grip - s.PullGripCost * (1f + load) * GripCostScale);
            ExpectLeft = !ExpectLeft;
            SinceLastPull = 0f;
            return Grip <= 0f ? StepClimb(0.0001f, load) : RopeStep.None;
        }

        public string Describe() =>
            $"{(Mode == RopeMode.Climbing ? "wspinanie" : "zjazd")}, {Position:0.0}/{Length:0.0} m, {Speed:0.0} m/s, siły {Grip:P0}, dłonie {Heat:P0}{(BurnSeconds > 0f ? $", oparzenie {BurnSeconds:0.0} s" : "")}";
    }
}
