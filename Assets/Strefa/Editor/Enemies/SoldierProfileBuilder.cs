using System.IO;
using Strefa.Enemies;
using UnityEditor;
using UnityEngine;

namespace Strefa.Editor.Enemies
{
    /// <summary>
    /// Profil żołnierza (percepcja, wagi mózgu, osłony, ogień) jako asset w <see cref="Folder"/>; istniejący jest nadpisywany
    /// wartościami z generatora (GUID zostaje). <see cref="Build"/> bez zapisu tworzy profil w pamięci (testy).
    /// Profil bandyty (<see cref="BanditPath"/>) to ten sam kod z gorszymi liczbami; doktryny oddziałów: <see cref="SquadDoctrineBuilder"/>.
    /// </summary>
    public static class SoldierProfileBuilder
    {
        public const string Folder = "Assets/Strefa/Generated/Enemies";
        public const string RegularPath = Folder + "/SoldierProfile_Regular.asset";
        public const string BanditPath = Folder + "/SoldierProfile_Bandit.asset";

        public static SoldierProfile Generate() => Generate(RegularPath, Fill);
        public static SoldierProfile GenerateBandit() => Generate(BanditPath, FillBandit);

        private static SoldierProfile Generate(string path, System.Action<SoldierProfile> fill)
        {
            Directory.CreateDirectory(Folder);
            var asset = AssetDatabase.LoadAssetAtPath<SoldierProfile>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<SoldierProfile>();
                AssetDatabase.CreateAsset(asset, path);
            }
            fill(asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }

        public static SoldierProfile Build()
        {
            var p = ScriptableObject.CreateInstance<SoldierProfile>();
            Fill(p);
            return p;
        }

        public static SoldierProfile BuildBandit()
        {
            var p = ScriptableObject.CreateInstance<SoldierProfile>();
            FillBandit(p);
            return p;
        }

        /// <summary>Bandyta: wolniej zauważa, rzadziej szuka osłony, dłuższe serie, słabiej trafia.</summary>
        private static void FillBandit(SoldierProfile p)
        {
            Fill(p);
            p.DisplayName = "Bandyta";
            p.WalkSpeed = 1.3f;
            p.RunSpeed = 3.8f;
            p.Perception.NoticeSecondsNear = 1.1f;
            p.Perception.NoticeSecondsFar = 6.5f;
            p.Perception.CombatMemorySeconds = 10f;
            p.Weights.TakeCover = 0.5f;
            p.Weights.CoverUnderFire = 0.3f;
            p.Weights.Shoot = 0.9f;
            p.Weights.ShootExposedUnderFire = 0.1f;
            p.Fire.AimDelay = 0.5f;
            p.Fire.BurstMin = 3;
            p.Fire.BurstMax = 6;
            p.Fire.BurstPauseMin = 0.5f;
            p.Fire.BurstPauseMax = 1.2f;
            p.Fire.NpcHitChance = 0.1f;
        }

        /// <summary>Żołnierz regularny: ostrożny, chętnie za osłoną, krótkie serie.</summary>
        private static void Fill(SoldierProfile p)
        {
            p.DisplayName = "Żołnierz";
            p.ThinkRate = 5f;
            p.WalkSpeed = 1.4f;
            p.RunSpeed = 3.6f;
            p.GuardSweepAngle = 45f;
            p.GuardSweepPeriod = 14f;
            p.Perception = new PerceptionSettings
            {
                SightRange = 35f, FieldOfView = 120f, CloseRange = 2.5f, LowStanceRangeScale = 0.55f,
                NoticeSecondsNear = 0.8f, NoticeSecondsFar = 5f, FastNoticeScale = 1.8f, FastSpeed = 2.5f,
                SuspiciousAt = 0.3f, CombatHoldAt = 0.6f, CombatMemorySeconds = 15f, CalmDownSeconds = 30f,
                HearingAwareness = 0.45f, UncertaintyBase = 0.5f, HeardUncertainty = 3f, UncertaintyGrowth = 1.2f,
                UncertaintyMax = 12f, ForgetSeconds = 60f,
            };
            p.Weights = new SoldierWeights
            {
                Guard = 0.2f, Investigate = 0.6f, TakeCover = 0.7f, CoverUnderFire = 0.4f, Shoot = 0.8f, ShootFromCover = 0.15f,
                ShootExposedUnderFire = 0.25f, Reload = 0.9f, Hysteresis = 0.15f, MinActionSeconds = 0.8f, ArriveDistance = 1.5f,
                InvestigateCooldown = 3f, TakeCoverCooldown = 3f, ShootCooldown = 1.2f, ReloadCooldown = 0.5f,
            };
            p.Cover = new CoverSettings();
            p.Fire = new FireSettings();
        }
    }
}
