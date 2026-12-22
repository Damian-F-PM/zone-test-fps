using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strefa.World
{
    /// <summary>Miejsce w obozie, z którego sięga się po czynności (scenka bez swobodnego chodzenia).</summary>
    public enum CampSpotKind { Tent, Fire, Entrance }

    /// <summary>Co robi czynność w obozie.</summary>
    public enum CampActivityKind
    {
        /// <summary>Oczyszczenie i porządne opatrzenie ran: koniec krwawienia, mniej bólu.</summary>
        TreatWounds,
        /// <summary>Zdjęcie opaski uciskowej i opatrzenie rany pod nią: kończyna znowu sprawna.</summary>
        RemoveTourniquet,
        /// <summary>Czyszczenie broni.</summary>
        ServiceWeapon,
        /// <summary>Sen do świtu; na końcu zapis gry.</summary>
        Sleep,
        /// <summary>Wczytanie ostatniego noclegu (test).</summary>
        LoadSave,
    }

    /// <summary>Jedna czynność w obozie (dane).</summary>
    [Serializable]
    public sealed class CampActivity
    {
        public string Id = "activity";
        public string Label = "Czynność";
        public CampSpotKind Spot = CampSpotKind.Fire;
        public CampActivityKind Kind;
        [Tooltip("Czas nocy (godziny gry); sen trwa do świtu.")]
        [Min(0f)] public float Hours = 1f;

        public CampActivity() { }
        public CampActivity(string id, string label, CampSpotKind spot, CampActivityKind kind, float hours)
        {
            Id = id; Label = label; Spot = spot; Kind = kind; Hours = hours;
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

        public IEnumerable<CampActivity> At(CampSpotKind spot)
        {
            foreach (var a in Activities) if (a != null && a.Spot == spot) yield return a;
        }
    }
}
