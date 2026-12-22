using System;
using System.Collections.Generic;
using Strefa.Devices;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Ruch, którym zdejmuje się część. Wspólny zestaw dla wszystkich broni; nowa broń to nowe kroki, nie nowy kod.</summary>
    public enum StripMotion
    {
        /// <summary>Wypchnij kołek: przytrzymaj do końca (<see cref="StripStep.Amount"/> = sekundy).</summary>
        Push,
        /// <summary>Zsuń albo wyciągnij wzdłuż <see cref="StripStep.Direction"/> (Amount = długość na macie).</summary>
        Slide,
        /// <summary>Obróć wokół środka części (Amount = stopnie).</summary>
        Turn,
        /// <summary>Jak Slide, ale pod sprężyną: szarpnięta za szybko wyskakuje z palców i zaczyna się od nowa.</summary>
        Spring,
    }

    public enum CleanTool { Hands, Brush, BoreBrush, ChamberBrush, Patch, Rag, Oil }

    /// <summary>Część na macie. Współrzędne maty: x 0..2, y 0..1 w dół (kwadratowe jednostki), lufa w prawo.</summary>
    [Serializable]
    public sealed class StripPart
    {
        public string Id;
        public string Name;
        [Tooltip("Miejsce w złożonej broni.")]
        public Rect Home;
        [Tooltip("Część, z którą jedzie, dopóki nie zostanie zdjęta (pusto = leży sama).")]
        public string Parent = "";
        [Tooltip("Krok, po którym część widać (pusto = widać od początku).")]
        public string ShownAfter = "";
        [Tooltip("Wyższa warstwa jest na wierzchu (rysowanie i chwytanie).")]
        public int Layer;
    }

    /// <summary>Jeden krok rozbierania. Składanie to te same kroki w odwrotną stronę.</summary>
    [Serializable]
    public sealed class StripStep
    {
        public string Id;
        public string Label;
        [Tooltip("Część, za którą łapie gracz.")]
        public string PartId;
        public StripMotion Motion;
        public Vector2 Direction = Vector2.right;
        public float Amount = 0.15f;
        [Tooltip("Kroki, które muszą być zrobione wcześniej.")]
        public List<string> After = new List<string>();
        [Tooltip("Część zostaje odłożona w miejscu To (lewy górny róg). Wyłączone: nic się nie przesuwa (np. kołek zostaje w komorze).")]
        public bool Moves;
        public Vector2 To;
        [Tooltip("Sprawdzenie, a nie zdjęcie części: przy składaniu cofa się samo.")]
        public bool CheckOnly;
    }

    /// <summary>Czyszczenie jednej części jednym narzędziem. Zdejmuje brud z podzespołu <see cref="Path"/> proporcjonalnie do ruchów.</summary>
    [Serializable]
    public sealed class CleanJob
    {
        public string Id;
        public string Label;
        public string PartId;
        public CleanTool Tool;
        [Tooltip("Ile pociągnięć (tam albo z powrotem).")]
        public int Strokes = 3;
        [Tooltip("Podzespół broni, z którego schodzi brud (ścieżka w DeviceAssembly).")]
        public string Path;
        [Tooltip("Krok, który odsłania to miejsce.")]
        public string ExposedBy = "";
        [Tooltip("Czynności, które muszą być skończone wcześniej (np. olej po czyszczeniu).")]
        public List<string> After = new List<string>();
    }

    /// <summary>
    /// Rozbieranie (field strip) i czyszczenie rodziny broni jako dane, wg instrukcji obsługi.
    /// Nowa broń = nowy asset; logika w <see cref="FieldStripState"/> i <see cref="CleaningSession"/>.
    /// </summary>
    public sealed class FieldStripProcedure : ScriptableObject
    {
        public string Id;
        public string DisplayName;
        [Tooltip("Id komory spustowej (korzenia broni): po niej poznaje się rodzinę.")]
        public List<string> RootParts = new List<string>();
        public List<StripPart> Parts = new List<StripPart>();
        [Tooltip("W kolejności rozbierania.")]
        public List<StripStep> Steps = new List<StripStep>();
        public List<CleanJob> Jobs = new List<CleanJob>();

        public StripPart Part(string id) => Parts.Find(p => p.Id == id);
        public StripStep Step(string id) => Steps.Find(s => s.Id == id);
        public CleanJob Job(string id) => Jobs.Find(j => j.Id == id);

        public bool Fits(DeviceAssembly weapon)
        {
            var root = weapon != null ? DeviceAssembly.PartOf(weapon.Root) : null;
            return root != null && RootParts.Contains(root.Id);
        }

        /// <summary>Błędy w danych (puste = w porządku): powtórzone id, odwołania donikąd, krok zależny od późniejszego.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            var parts = new HashSet<string>();
            foreach (var p in Parts) if (!parts.Add(p.Id)) errors.Add($"Powtórzona część {p.Id}");
            var steps = new HashSet<string>();
            foreach (var s in Steps)
            {
                if (!parts.Contains(s.PartId)) errors.Add($"Krok {s.Id}: nie ma części {s.PartId}");
                if (s.Amount <= 0f) errors.Add($"Krok {s.Id}: Amount musi być dodatni");
                foreach (var a in s.After) if (!steps.Contains(a)) errors.Add($"Krok {s.Id}: {a} nie jest wcześniejszym krokiem");
                if (!steps.Add(s.Id)) errors.Add($"Powtórzony krok {s.Id}");
            }
            foreach (var p in Parts)
            {
                if (!string.IsNullOrEmpty(p.Parent) && !parts.Contains(p.Parent)) errors.Add($"Część {p.Id}: nie ma części {p.Parent}");
                if (!string.IsNullOrEmpty(p.ShownAfter) && !steps.Contains(p.ShownAfter)) errors.Add($"Część {p.Id}: nie ma kroku {p.ShownAfter}");
            }
            var jobs = new HashSet<string>();
            foreach (var j in Jobs)
            {
                if (!parts.Contains(j.PartId)) errors.Add($"Czyszczenie {j.Id}: nie ma części {j.PartId}");
                if (!string.IsNullOrEmpty(j.ExposedBy) && !steps.Contains(j.ExposedBy)) errors.Add($"Czyszczenie {j.Id}: nie ma kroku {j.ExposedBy}");
                if (j.Strokes <= 0) errors.Add($"Czyszczenie {j.Id}: Strokes musi być dodatnie");
                foreach (var a in j.After) if (!jobs.Contains(a)) errors.Add($"Czyszczenie {j.Id}: {a} nie jest wcześniejszą czynnością");
                if (!jobs.Add(j.Id)) errors.Add($"Powtórzone czyszczenie {j.Id}");
            }
            return errors;
        }
    }
}
