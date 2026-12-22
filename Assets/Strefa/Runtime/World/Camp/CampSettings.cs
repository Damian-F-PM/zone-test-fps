using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>Co robi czynność w obozie.</summary>
    public enum CampActivityKind
    {
        /// <summary>Oczyszczenie i porządne opatrzenie ran: koniec krwawienia, mniej bólu.</summary>
        TreatWounds,
        /// <summary>Zdjęcie opaski uciskowej i opatrzenie rany pod nią: kończyna znowu sprawna.</summary>
        RemoveTourniquet,
        /// <summary>Czyszczenie broni.</summary>
        ServiceWeapon,
        /// <summary>Czekanie do zmroku (sen jest możliwy dopiero w nocy).</summary>
        WaitForDusk,
        /// <summary>Sen do świtu; na końcu zapis stanu.</summary>
        Sleep,
    }

    /// <summary>Jedna czynność w obozie (dane).</summary>
    [Serializable]
    public sealed class CampActivity
    {
        public string Id = "activity";
        public string Label = "Czynność";
        public CampActivityKind Kind;
        [Tooltip("Czas nocy (godziny gry); czekanie trwa do zmroku, sen do świtu.")]
        [Min(0f)] public float Hours = 1f;

        public CampActivity() { }
        public CampActivity(string id, string label, CampActivityKind kind, float hours)
        {
            Id = id; Label = label; Kind = kind; Hours = hours;
        }
    }

    /// <summary>
    /// Obóz jako dane: kiedy jest noc, ile snu wystarcza, co ile trwa i co daje. Nowa czynność = nowy wpis
    /// (rodzaj skutku z <see cref="CampActivityKind"/>).
    /// </summary>
    [CreateAssetMenu(menuName = "Strefa/Obóz/Ustawienia obozu", fileName = "CampSettings")]
    public sealed class CampSettings : ScriptableObject
    {
        [Header("Noc")]
        [Range(0f, 24f)] public float DuskHour = 22f;
        [Range(0f, 24f)] public float DawnHour = 5f;
        [Tooltip("Tyle godzin snu daje pełny odpoczynek; mniej = niewyspanie.")]
        [Min(0.5f)] public float FullSleepHours = 6f;

        [Header("Leczenie w obozie")]
        [Tooltip("Mnożnik bólu ran po oczyszczeniu i porządnym opatrzeniu.")]
        [Range(0f, 1f)] public float TreatedPainScale = 0.7f;
        [Tooltip("Siła skutków ciężkiej rany po leczeniu w obozie (do końca goi się w bazie).")]
        [Range(0f, 1f)] public float TreatedEffectScale = 0.5f;

        public List<CampActivity> Activities = new List<CampActivity>();

        /// <summary>Ustawienia domyślne w pamięci (generator sceny zapisuje je jako asset).</summary>
        public static CampSettings CreateDefault()
        {
            var s = CreateInstance<CampSettings>();
            s.name = "Oboz_MVP";
            s.Activities = new List<CampActivity>
            {
                new CampActivity("treat", "Oczyść i opatrz rany", CampActivityKind.TreatWounds, 1.5f),
                new CampActivity("tourniquet_off", "Zdejmij opaskę, opatrz ranę", CampActivityKind.RemoveTourniquet, 0.5f),
                new CampActivity("weapon", "Wyczyść broń", CampActivityKind.ServiceWeapon, 1.5f),
                new CampActivity("wait", "Czekaj do zmroku", CampActivityKind.WaitForDusk, 0f),
                new CampActivity("sleep", "Śpij do świtu", CampActivityKind.Sleep, 0f),
            };
            return s;
        }
    }
}
