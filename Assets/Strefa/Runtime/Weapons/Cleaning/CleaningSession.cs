using System.Collections.Generic;
using Strefa.Devices;
using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>
    /// Czyszczenie broni na macie: rozbieranie krok po kroku, szorowanie odsłoniętych części właściwym narzędziem, składanie.
    /// Brud schodzi z prawdziwych podzespołów broni (<see cref="PartConditionState"/>) od razu, po trochu za każde pociągnięcie.
    /// Bez MonoBehaviour i bez rysowania: widok podaje położenie kursora na macie (x 0..<see cref="BoardWidth"/>, y 0..1).
    /// </summary>
    public sealed class CleaningSession
    {
        public const float BoardWidth = 2f;
        private const float GrabMargin = 0.012f;

        private readonly DeviceAssembly _weapon;
        private readonly Dictionary<string, PartConditionState> _conditions = new Dictionary<string, PartConditionState>();
        private readonly Dictionary<string, float> _startDirt = new Dictionary<string, float>();
        private readonly Dictionary<string, int> _strokes = new Dictionary<string, int>();
        private StripGesture _gesture;
        private Vector2 _last;
        private float _turnPoint;
        private int _strokeSign;

        public FieldStripProcedure Procedure { get; }
        public FieldStripState Strip { get; }
        public CleanTool Tool { get; private set; } = CleanTool.Hands;
        /// <summary>Kierunek pracy rąk: zakładanie części zamiast zdejmowania.</summary>
        public bool Assembling { get; set; }
        public string Message { get; private set; } = "";
        public StripStep ActiveStep { get; private set; }
        public CleanJob ActiveJob { get; private set; }
        public float ActiveProgress => _gesture != null ? _gesture.Progress : ActiveJob != null ? JobProgress(ActiveJob) : 0f;

        public CleaningSession(FieldStripProcedure procedure, DeviceAssembly weapon)
        {
            Procedure = procedure;
            _weapon = weapon;
            Strip = new FieldStripState(procedure);
            foreach (var job in procedure.Jobs)
            {
                if (string.IsNullOrEmpty(job.Path) || _conditions.ContainsKey(job.Path)) continue;
                var state = weapon.Find(job.Path)?.GetState<PartConditionState>();
                if (state == null) continue;
                _conditions[job.Path] = state;
                _startDirt[job.Path] = state.Dirt;
            }
        }

        // ---------- Stan dla widoku ----------

        public bool IsVisible(string partId) => Strip.IsVisible(partId);
        public Rect RectOf(string partId) => Strip.RectOf(partId);

        /// <summary>Brud podzespołu, który widać na tej części maty (0, gdy część nie zbiera brudu).</summary>
        public float DirtOf(string partId)
        {
            foreach (var j in Procedure.Jobs)
                if (j.PartId == partId && _conditions.TryGetValue(j.Path, out var c)) return c.Dirt;
            return 0f;
        }

        /// <summary>Podzespoły ze stanem: ścieżka, nazwa, brud.</summary>
        public IEnumerable<(string path, string name, float dirt)> Conditions()
        {
            foreach (var kv in _conditions)
                yield return (kv.Key, DeviceAssembly.PartOf(_weapon.Find(kv.Key)).DisplayName, kv.Value.Dirt);
        }

        public float JobProgress(CleanJob job) =>
            _strokes.TryGetValue(job.Id, out int n) ? Mathf.Clamp01(n / (float)job.Strokes) : 0f;

        public bool IsExposed(CleanJob job) =>
            IsVisible(job.PartId) && (string.IsNullOrEmpty(job.ExposedBy) || Strip.IsDone(job.ExposedBy));

        /// <summary>Najbrudniejszy podzespół broni (0..1).</summary>
        public static float MaxDirt(DeviceAssembly weapon)
        {
            float max = 0f;
            foreach (var p in weapon.Layout())
            {
                var c = p.Item.GetState<PartConditionState>();
                if (c != null) max = Mathf.Max(max, c.Dirt);
            }
            return max;
        }

        public static string Percent(float value) => $"{Mathf.RoundToInt(value * 100f)}%";

        // ---------- Mysz ----------

        public void SelectTool(CleanTool tool)
        {
            Release();
            Tool = tool;
            Message = "";
        }

        /// <summary>Łapie to, co leży pod kursorem: rękami część z możliwym ruchem, narzędziem część na wierzchu.</summary>
        public bool Press(Vector2 at)
        {
            Release();
            Message = "";
            string why = "";
            foreach (var part in PartsAt(at))
            {
                if (PressPart(part.Id, at)) return true;
                if (why == "") why = Message;
                if (Tool != CleanTool.Hands) break;
            }
            Message = why;
            return false;
        }

        public bool PressPart(string partId, Vector2 at)
        {
            Release();
            Message = "";
            _last = at;
            return Tool == CleanTool.Hands ? Grab(partId) : StartScrub(partId, at);
        }

        public void Drag(Vector2 at, float dt)
        {
            Vector2 from = _last;
            _last = at;
            if (ActiveStep != null) DragStep(from, at, dt);
            else if (ActiveJob != null) DragScrub(at);
        }

        public void Release()
        {
            ActiveStep = null;
            _gesture = null;
            ActiveJob = null;
        }

        private List<StripPart> PartsAt(Vector2 at)
        {
            var hits = new List<StripPart>();
            for (int pass = 0; pass < 2 && hits.Count == 0; pass++)
                foreach (var p in Procedure.Parts)
                    if (IsVisible(p.Id) && Grow(RectOf(p.Id), pass * GrabMargin).Contains(at)) hits.Add(p);
            hits.Sort((a, b) => b.Layer.CompareTo(a.Layer));
            return hits;
        }

        private static Rect Grow(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + 2f * by, r.height + 2f * by);

        // ---------- Rozbieranie i składanie ----------

        private bool Grab(string partId)
        {
            var step = Strip.Next(partId, Assembling, out string why);
            if (step == null) { Message = why; return false; }
            ActiveStep = step;
            _gesture = new StripGesture(step, RectOf(partId).center, Assembling);
            return true;
        }

        private void DragStep(Vector2 from, Vector2 to, float dt)
        {
            _gesture.Advance(from, to, dt);
            if (_gesture.Slipped)
            {
                Message = "Sprężyna wyskoczyła z palców. Wolniej.";
                Release();
                return;
            }
            if (!_gesture.Done) return;
            if (Assembling) Strip.TryUndo(ActiveStep.Id, out _);
            else Strip.TryDo(ActiveStep.Id, out _);
            Release();
            if (Assembling && Strip.IsAssembled) Message = "Broń złożona.";
        }

        // ---------- Szorowanie ----------

        /// <summary>Długość pociągnięcia, która się liczy: krótsza na małych częściach.</summary>
        public static float StrokeLengthFor(Rect part) => Mathf.Min(0.1f, part.width * 0.7f);

        private bool StartScrub(string partId, Vector2 at)
        {
            var job = FindJob(partId, out string why);
            if (job == null) { Message = why; return false; }
            ActiveJob = job;
            _turnPoint = at.x;
            _strokeSign = 0;
            return true;
        }

        private CleanJob FindJob(string partId, out string why)
        {
            why = "";
            bool finished = false, any = false;
            foreach (var j in Procedure.Jobs)
            {
                if (j.PartId != partId) continue;
                any = true;
                if (j.Tool != Tool) continue;
                if (JobProgress(j) >= 1f) { finished = true; continue; }
                if (!IsExposed(j))
                {
                    var step = Procedure.Step(j.ExposedBy);
                    why = step != null && !Strip.IsDone(step.Id) ? $"Najpierw: {step.Label}" : "Nie ma dojścia do tej części";
                    return null;
                }
                foreach (var a in j.After)
                    if (JobProgress(Procedure.Job(a)) < 1f) { why = $"Najpierw: {Procedure.Job(a).Label}"; return null; }
                return j;
            }
            why = finished ? "To już zrobione" : any ? "To narzędzie tu nie pasuje" : "Tej części nie trzeba czyścić";
            return null;
        }

        /// <summary>Liczy pociągnięcia tam i z powrotem; ruch poza częścią i trzymanie w miejscu nic nie dają.</summary>
        private void DragScrub(Vector2 at)
        {
            var rect = RectOf(ActiveJob.PartId);
            float x = Mathf.Clamp(at.x, rect.xMin, rect.xMax);
            if (at.y < rect.yMin - 0.05f || at.y > rect.yMax + 0.05f) return;
            float moved = x - _turnPoint;
            // Dalszy ruch w tę samą stronę przesuwa punkt zwrotny, nie liczy się drugi raz.
            if (_strokeSign != 0 && moved * _strokeSign > 0f) { _turnPoint = x; return; }
            if (Mathf.Abs(moved) < StrokeLengthFor(rect)) return;
            _strokeSign = moved > 0f ? 1 : -1;
            _turnPoint = x;
            AddStroke(ActiveJob);
        }

        private void AddStroke(CleanJob job)
        {
            _strokes.TryGetValue(job.Id, out int n);
            _strokes[job.Id] = n + 1;
            ApplyDirt(job.Path);
            if (n + 1 < job.Strokes) return;
            Message = $"{job.Label}: gotowe";
            Release();
        }

        /// <summary>Brud podzespołu = brud na początku × część pociągnięć, które zostały (wszystkie czynności na nim, z olejem).</summary>
        private void ApplyDirt(string path)
        {
            if (!_conditions.TryGetValue(path, out var state)) return;
            int all = 0, done = 0;
            foreach (var j in Procedure.Jobs)
            {
                if (j.Path != path) continue;
                all += j.Strokes;
                if (_strokes.TryGetValue(j.Id, out int n)) done += Mathf.Min(n, j.Strokes);
            }
            state.Dirt = done >= all ? 0f : _startDirt[path] * (1f - done / (float)all);
        }

        // ---------- Koniec ----------

        /// <summary>Odejście od maty: reszta składa się sama, wyczyszczone zostaje wyczyszczone.</summary>
        public string Finish()
        {
            Release();
            Strip.AssembleAll();
            float before = 0f;
            foreach (var d in _startDirt.Values) before = Mathf.Max(before, d);
            return $"Broń złożona. Najbrudniejsza część: było {Percent(before)}, jest {Percent(MaxDirt(_weapon))}.";
        }

        /// <summary>Czyszczenie bez minigry (umiejętność): wszystko czyste, broń złożona.</summary>
        public string CleanAll()
        {
            _weapon.Clean();
            foreach (var j in Procedure.Jobs) _strokes[j.Id] = j.Strokes;
            return Finish();
        }
    }
}
