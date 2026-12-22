using System;
using System.Collections.Generic;
using Strefa.Vitals;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>Wiersz listy zabiegów.</summary>
    public sealed class TreatmentRow
    {
        public string Text;
        /// <summary>Powód blokady; null = dostępny.</summary>
        public string Reason;
        public bool Enabled => Reason == null;
        /// <summary>Rana albo opaska; null = tabletka przeciwbólowa.</summary>
        public Wound Wound;
    }

    /// <summary>
    /// Leczenie ran w obozie albo bazie bez MonoBehaviour i bez widoku: lista zabiegów, bieżąca minigra, skutek i upływ czasu.
    /// Tę samą sesję otwiera ekran obozu i stół opatrunkowy; przedmioty bierze przez podane funkcje.
    /// </summary>
    public sealed class TreatmentSession
    {
        public const string PainkillersId = "painkillers", AntisepticId = "antiseptic", GauzeId = "gauze";
        public const float TourniquetHours = 0.25f, AnimationSeconds = 2.5f;

        private readonly CampSettings _settings;
        private readonly VitalsModel _model;
        private readonly GameClock _clock;
        private readonly Func<string, bool> _has, _consume;
        private readonly bool _limitByDawn;
        private readonly List<TreatmentRow> _rows = new List<TreatmentRow>();
        private Wound _wound;
        private int _seed;

        public TreatmentSession(CampSettings settings, VitalsModel model, GameClock clock, Func<string, bool> has, Func<string, bool> consume,
            bool limitByDawn = true, int seed = 0)
        {
            _settings = settings; _model = model; _clock = clock; _has = has ?? (_ => false); _consume = consume ?? (_ => false);
            _limitByDawn = limitByDawn; _seed = seed;
            Status?.MarkChecked();
            Refresh();
        }

        public WoundsStatus Status => _model?.Get<WoundsStatus>();
        public IReadOnlyList<TreatmentRow> Rows => _rows;
        /// <summary>Trwający zabieg; null = lista.</summary>
        public IProcedureGame Active { get; private set; }
        public string ActiveTitle { get; private set; } = "";
        public string Message { get; private set; } = "";
        public string Time => _clock != null ? _clock.ToString() : "";

        public void Refresh()
        {
            _rows.Clear();
            var status = Status;
            if (status == null) return;
            foreach (var w in status.Wounds)
            {
                if (w.Definition == null) continue;
                string name = $"{w.Definition.DisplayName} ({WoundDefinition.PartName(w.Part)})";
                if (w.Definition.StopsBleedingOnPart) { Add(w, $"{name}: zdejmij", TourniquetHours); continue; }
                var next = WoundTreatment.Next(w);
                if (next != null) Add(w, $"{name}: {WoundTreatment.Label(next.Value)}", WoundTreatment.Hours(next.Value));
            }
            if (_rows.Count > 0 && !status.PainMasked && _has(PainkillersId))
                _rows.Add(new TreatmentRow { Text = "Połknij przeciwbólowe (pewniejsza ręka)" });
        }

        private void Add(Wound w, string text, float hours)
        {
            bool late = _limitByDawn && _clock != null && CampNight.IsNight(_settings, _clock.Hours) && hours > CampNight.HoursUntilDawn(_settings, _clock.Hours);
            _rows.Add(new TreatmentRow { Wound = w, Text = $"{text} ({Mathf.RoundToInt(hours * 60f)} min)", Reason = late ? "Nie zdążysz przed świtem." : null });
        }

        /// <summary>Wybór wiersza: zaczyna zabieg albo od razu połyka leki.</summary>
        public void Choose(int index)
        {
            if (Active != null || index < 0 || index >= _rows.Count || !_rows[index].Enabled) return;
            var row = _rows[index];
            Message = "";
            if (row.Wound == null)
            {
                if (_consume(PainkillersId)) { Status.TakePainkiller(0.7f, 600f); Message = "Ból zelżał, ręka pewniejsza."; }
                Refresh();
                return;
            }
            _wound = row.Wound;
            ActiveTitle = row.Text;
            Active = Create(_wound);
        }

        private IProcedureGame Create(Wound w)
        {
            if (w.Definition.StopsBleedingOnPart) return new TimedProcedure("Luzujesz opaskę…", AnimationSeconds, 1f);
            var fatigue = _model.Get<LongFatigueStatus>();
            float tremor = WoundTreatment.Tremor(Status, fatigue != null ? fatigue.Value : 0f);
            switch (WoundTreatment.Next(w))
            {
                case ProcedureKind.ExtractBullet: return new BulletGame(++_seed, tremor);
                case ProcedureKind.Stitch: return new StitchGame(++_seed, tremor);
                case ProcedureKind.Disinfect: return new TimedProcedure("Przemywasz ranę…", AnimationSeconds, 1f);
                default: return new TimedProcedure("Nastawiasz i usztywniasz…", AnimationSeconds, 1f);
            }
        }

        /// <summary>Krok bieżącego zabiegu; po zakończeniu liczy skutek i czas.</summary>
        public void Tick(Vector2 cursor, bool pressed, bool held, float dt)
        {
            if (Active == null) return;
            Active.Tick(cursor, pressed, held, dt);
            if (Active.Done) Finish();
        }

        /// <summary>Przerwanie zabiegu: nic się nie dzieje, rana czeka.</summary>
        public void Cancel()
        {
            Active = null;
            _wound = null;
            Refresh();
        }

        private void Finish()
        {
            float quality = Active.Quality, hours;
            if (_wound.Definition.StopsBleedingOnPart)
            {
                WoundTreatment.RemoveTourniquet(Status, _wound);
                hours = TourniquetHours;
                Message = "Opaska zdjęta. Kończyna wraca do siebie.";
            }
            else
            {
                var kind = WoundTreatment.Next(_wound).Value;
                hours = WoundTreatment.Hours(kind);
                Message = Comment(quality);
                if (kind == ProcedureKind.Disinfect) quality = Disinfect();
                if (kind == ProcedureKind.SetBone)
                {
                    _wound.Splinted = true;
                    Message = "Kość nastawiona.";
                }
                if (WoundTreatment.Complete(_wound, quality, _settings.TreatedPainScale, _settings.TreatedEffectScale))
                    Message += _wound.Definition.Severe ? " Rana opatrzona, do końca zagoi się w bazie." : " Rana opatrzona, zagoi się sama.";
            }
            CampNight.Pass(_model, _clock, hours);
            Cancel();
        }

        /// <summary>Odkażenie działa zawsze (przegotowana woda), a środek i czysta gaza robią to lepiej.</summary>
        private float Disinfect()
        {
            bool antiseptic = _has(AntisepticId) && _consume(AntisepticId), gauze = _has(GauzeId) && _consume(GauzeId);
            Message = antiseptic && gauze ? "Rana odkażona, czysta gaza na wierzchu."
                : antiseptic ? "Rana odkażona, ale bez czystej gazy."
                : gauze ? "Przemyte wodą i zakryte czystą gazą. Przydałby się odkażacz."
                : "Przemyte samą wodą. Będzie się goić dłużej.";
            return 0.4f + (antiseptic ? 0.3f : 0f) + (gauze ? 0.3f : 0f);
        }

        private static string Comment(float quality) =>
            quality >= 0.8f ? "Czysta robota." : quality >= 0.5f ? "Może być." : "Kiepsko poszło, będzie się goić dłużej.";
    }
}
