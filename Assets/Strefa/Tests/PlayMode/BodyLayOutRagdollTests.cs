#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Strefa.Enemies;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Strefa.Tests
{
    /// <summary>
    /// Ułożenie ciała do przeszukania (<see cref="EnemyBody.LayOut"/>) zatrzymuje tylko ragdoll tego ciała: inne martwe ciała
    /// dalej mają fizykę, a przeciwnik zabity później normalnie upada. Scena TestGym, przeciwnicy z Podwórka.
    /// </summary>
    public sealed class BodyLayOutRagdollTests
    {
        private const string ScenePath = "Assets/Strefa/Scenes/Przeciwnicy.unity";

        private static EnemyBody Find(string name) =>
            Object.FindObjectsByType<EnemyBody>(FindObjectsInactive.Exclude).FirstOrDefault(b => b.name == name);

        private static bool AllDynamic(EnemyBody body) => body.Bodies.Where(b => b != null).All(b => !b.isKinematic);
        private static int Kinematic(EnemyBody body) => body.Bodies.Count(b => b != null && b.isKinematic);

        [UnityTest]
        public IEnumerator LayOut_StopsOnlyItsOwnRagdoll()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;

            var bandit = Find("Enemy_Bandit");
            var soldier = Find("Enemy_Soldier");
            var packer = Find("Enemy_Packer");
            Assert.IsNotNull(bandit, "Brak Enemy_Bandit w scenie");
            Assert.IsNotNull(soldier, "Brak Enemy_Soldier w scenie");
            Assert.IsNotNull(packer, "Brak Enemy_Packer w scenie");
            Assert.AreNotSame(bandit.Bodies[0], soldier.Bodies[0], "Ciała ragdolla współdzielone między przeciwnikami");

            var simMode = Physics.simulationMode;
            float timeScale = Time.timeScale;
            var gravity = Physics.gravity;

            bandit.KillOffline("test");
            soldier.KillOffline("test");
            yield return new WaitForSeconds(1.5f);
            Assert.IsTrue(AllDynamic(bandit), $"Bandyta po śmierci: kinematycznych {Kinematic(bandit)}");
            Assert.IsTrue(AllDynamic(soldier), $"Żołnierz po śmierci: kinematycznych {Kinematic(soldier)}");

            bandit.LayOut();
            Assert.IsTrue(bandit.LaidOut, "LayOut nie ułożył ciała");
            yield return new WaitForSeconds(0.5f);

            Debug.Log($"[Test] po LayOut: żołnierz kinematycznych {Kinematic(soldier)}/{soldier.Bodies.Count}, tragarz {Kinematic(packer)}/{packer.Bodies.Count}, " +
                      $"simMode {Physics.simulationMode}, timeScale {Time.timeScale}, gravity {Physics.gravity}");
            Assert.IsTrue(AllDynamic(soldier), $"Żołnierz (martwy, nieułożony) po ułożeniu bandyty: kinematycznych {Kinematic(soldier)}");

            // Martwe, nieułożone ciało reaguje na pchnięcie.
            var limb = soldier.Hips.GetComponent<Rigidbody>() ?? soldier.Bodies[0];
            Vector3 before = limb.position;
            limb.AddForce(Vector3.up * 40f, ForceMode.VelocityChange);
            yield return new WaitForSeconds(0.2f);
            Debug.Log($"[Test] żołnierz po pchnięciu: przesunięcie {(limb.position - before).magnitude:0.000} m");
            Assert.Greater((limb.position - before).magnitude, 0.05f, "Ciało żołnierza nie rusza się po pchnięciu");

            // Zabity po ułożeniu innego ciała upada jak ragdoll.
            Vector3 hipsBefore = packer.Hips.position;
            packer.KillOffline("test");
            yield return null;
            var animator = packer.GetComponent<Animator>();
            Assert.IsTrue(animator == null || !animator.enabled, "Animator tragarza dalej włączony");
            Assert.IsTrue(AllDynamic(packer), $"Tragarz zabity po ułożeniu: kinematycznych {Kinematic(packer)}");
            yield return new WaitForSeconds(1.5f);
            Debug.Log($"[Test] tragarz: biodra opadły o {hipsBefore.y - packer.Hips.position.y:0.000} m, kinematycznych {Kinematic(packer)}");
            Assert.Greater(hipsBefore.y - packer.Hips.position.y, 0.3f, "Tragarz nie upadł");

            Assert.AreEqual(simMode, Physics.simulationMode, "Zmieniony Physics.simulationMode");
            Assert.AreEqual(timeScale, Time.timeScale, "Zmieniony Time.timeScale");
            Assert.AreEqual(gravity, Physics.gravity, "Zmieniona grawitacja");
        }

        /// <summary>Pełna ścieżka gracza: zabicie kulą w głowę, przeszukanie przez <see cref="BodySearch"/> (mrugnięcie, ułożenie).</summary>
        [UnityTest]
        public IEnumerator SearchByPlayer_KeepsOtherRagdolls()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;

            var bandit = Find("Enemy_Bandit");
            var soldier = Find("Enemy_Soldier");
            var packer = Find("Enemy_Packer");
            var search = Object.FindFirstObjectByType<BodySearch>();
            Assert.IsNotNull(search, "Brak BodySearch w scenie");

            Shoot(bandit);
            Shoot(soldier);
            yield return new WaitForSeconds(1.5f);
            Assert.IsTrue(bandit.Dead && soldier.Dead, "Strzał w głowę nie zabił");
            Assert.IsTrue(AllDynamic(soldier), $"Żołnierz po śmierci: kinematycznych {Kinematic(soldier)}");

            typeof(BodySearch).GetMethod("Begin", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(search, new object[] { bandit });
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(bandit.LaidOut, "Przeszukanie nie ułożyło ciała");
            Debug.Log($"[Test] po przeszukaniu: żołnierz kinematycznych {Kinematic(soldier)}/{soldier.Bodies.Count}, simMode {Physics.simulationMode}, timeScale {Time.timeScale}");
            Assert.IsTrue(AllDynamic(soldier), $"Żołnierz po przeszukaniu bandyty: kinematycznych {Kinematic(soldier)}");

            Vector3 hipsBefore = packer.Hips.position;
            Shoot(packer);
            yield return new WaitForSeconds(1.5f);
            Debug.Log($"[Test] tragarz po strzale: martwy {packer.Dead}, biodra opadły o {hipsBefore.y - packer.Hips.position.y:0.000} m, kinematycznych {Kinematic(packer)}");
            Assert.IsTrue(packer.Dead, "Tragarz nie zginął");
            Assert.IsTrue(AllDynamic(packer), $"Tragarz zabity po przeszukaniu: kinematycznych {Kinematic(packer)}");
            Assert.Greater(hipsBefore.y - packer.Hips.position.y, 0.3f, "Tragarz nie upadł");
        }

        /// <summary>Wszyscy przeciwnicy w scenie (także żołnierze z agentem i oddziały): ułożenie wartownika nie zatrzymuje innych ciał.</summary>
        [UnityTest]
        public IEnumerator SearchSoldier_KeepsAllOtherRagdolls()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return new WaitForSeconds(0.5f);

            var all = Object.FindObjectsByType<EnemyBody>(FindObjectsInactive.Exclude).ToList();
            foreach (var b in all) { Shoot(b); if (!b.Dead) b.KillOffline("test"); }
            yield return new WaitForSeconds(2f);
            var dead = all.Where(b => b != null && b.isActiveAndEnabled && b.Dead).ToList();
            Debug.Log($"[Test] przed: ciał {dead.Count}, z kinematycznymi: {string.Join(", ", dead.Where(b => Kinematic(b) > 0).Select(b => $"{b.name}:{Kinematic(b)}"))}");

            var target = Find("Enemy_Sentry") ?? dead.First(b => b.GetComponent<EnemySoldier>() != null);
            var search = Object.FindFirstObjectByType<BodySearch>();
            typeof(BodySearch).GetMethod("Begin", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(search, new object[] { target });
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(target.LaidOut, "Przeszukanie nie ułożyło ciała");
            var frozen = dead.Where(b => b != target && b != null && Kinematic(b) > 0).Select(b => $"{b.name}:{Kinematic(b)}/{b.Bodies.Count}").ToList();
            Debug.Log($"[Test] po ułożeniu {target.name}: zatrzymane {frozen.Count}: {string.Join(", ", frozen)}");
            Assert.IsEmpty(frozen, "Ciała zatrzymane po ułożeniu innego");

            var foreign = new System.Collections.Generic.List<string>();
            foreach (var b in all.Where(x => x != null))
                foreach (var smr in b.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.rootBone != null && !smr.rootBone.IsChildOf(b.transform)) foreign.Add($"{b.name}/{smr.name}: rootBone {smr.rootBone.root.name}");
                    if (smr.bones.Any(x => x != null && !x.IsChildOf(b.transform))) foreign.Add($"{b.name}/{smr.name}: kości z {smr.bones.First(x => x != null && !x.IsChildOf(b.transform)).root.name}");
                }
            Debug.Log($"[Test] siatki z cudzymi kośćmi: {foreign.Count}: {string.Join("; ", foreign.Take(10))}");
            Assert.IsEmpty(foreign, "Siatka przeciwnika podpięta do kości innego");
        }

        /// <summary>
        /// Zgłoszenie Damiana: po ułożeniu jednego ciała żołnierze w potyczce po śmierci od razu leżą w pozie przeszukania.
        /// Ułożenie bandyty, chwila walki oddziałów, potem strzał w głowę każdemu stojącemu żołnierzowi potyczki: ma upaść jak ragdoll.
        /// </summary>
        [UnityTest]
        public IEnumerator SkirmishDeathsAfterLayOut_FallAsRagdoll()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return new WaitForSeconds(0.5f);

            var bandit = Find("Enemy_Bandit");
            Shoot(bandit);
            yield return new WaitForSeconds(1f);
            var search = Object.FindFirstObjectByType<BodySearch>();
            typeof(BodySearch).GetMethod("Begin", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(search, new object[] { bandit });
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(bandit.LaidOut);

            var squads = Object.FindObjectsByType<EnemySquad>(FindObjectsInactive.Exclude);
            var soldiers = squads.SelectMany(q => q.GetComponentsInChildren<EnemyBody>()).Where(b => b != bandit && !b.Dead).ToList();
            Debug.Log($"[Test] oddziały {squads.Length}, żywych żołnierzy {soldiers.Count}");
            Assert.IsNotEmpty(soldiers, "Brak żołnierzy w oddziałach");
            var bad = new System.Collections.Generic.List<string>();
            foreach (var s in soldiers)
            {
                if (s == null || s.Dead || !s.isActiveAndEnabled) continue;
                Vector3 hips = s.Hips.position;
                bool lying = s.Lying, laid = s.LaidOut;
                Shoot(s);
                yield return null;
                yield return new WaitForSeconds(1.2f);
                float drop = hips.y - s.Hips.position.y;
                string line = $"{s.name}: martwy {s.Dead}, leżał wcześniej {lying}, ułożony {s.LaidOut} (wcześniej {laid}), kinematycznych {Kinematic(s)}, biodra -{drop:0.00} m";
                Debug.Log($"[Test] {line}");
                if (s.Dead && (s.LaidOut || Kinematic(s) > 0 || (!lying && drop < 0.3f))) bad.Add(line);
            }
            Assert.IsEmpty(bad, "Zabici po ułożeniu innego ciała nie upadli jak ragdoll");
        }

        /// <summary>
        /// Przeszukanie jak plecaka: otwiera się w pozie 0 (na plecach), gracz klęczy w jednym z miejsc przy ciele; ładownica na
        /// plecach (klucz żołnierza) jest zasłonięta, obrót (E) odsłania ją; inne ciała bez zmian.
        /// </summary>
        [UnityTest]
        public IEnumerator Search_RotateRevealsRearPouch_OtherBodiesUnaffected()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;

            var bandit = Find("Enemy_Bandit");
            var soldier = Find("Enemy_Soldier");
            var search = Object.FindFirstObjectByType<BodySearch>();
            Assert.IsNotNull(search, "Brak BodySearch w scenie");
            bandit.KillOffline("test");
            soldier.KillOffline("test");
            yield return new WaitForSeconds(1.5f);

            typeof(BodySearch).GetMethod("Begin", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(search, new object[] { soldier });
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(search.Searching && search.Open == soldier, "Przeszukanie się nie otworzyło");
            Assert.IsTrue(soldier.LaidOut, "Ciało nie ułożone");
            Assert.AreEqual(CorpsePose.Back, soldier.SearchPose, "Przeszukanie nie zaczyna się na plecach");
            Assert.AreEqual(4, search.LeanPoints.Count);
            Assert.GreaterOrEqual(search.LeanIndex, 0, "Gracz nie klęczy przy ciele");

            int rear = -1;
            for (int i = 0; i < search.Spots.Count; i++) if (search.Spots[i].Zone == Strefa.Inventory.BodyZone.Back) rear = i;
            Assert.GreaterOrEqual(rear, 0, "Żołnierz bez ładownicy na plecach");
            Assert.IsFalse(search.IsAccessible(rear), "Ładownica na plecach dostępna, choć ciało leży na plecach");
            int front = -1;
            for (int i = 0; i < search.Spots.Count; i++) if (search.Spots[i].Zone == Strefa.Inventory.BodyZone.Chest) front = i;

            Vector3 laidAt = soldier.LaidAt;
            Vector3 banditHips = bandit.Hips.position;
            search.Rotate(1);
            yield return new WaitForSeconds(1f);
            Debug.Log($"[Test] po obrocie: poza {soldier.SearchPose}, miejsce {search.LeanIndex}, biodra od miejsca ułożenia {(new Vector2(soldier.Hips.position.x - laidAt.x, soldier.Hips.position.z - laidAt.z)).magnitude:0.000} m");
            Assert.AreEqual(CorpsePose.LeftSide, soldier.SearchPose, "Obrót nie zmienił pozy");
            Assert.IsTrue(search.IsAccessible(rear), "Ładownica na plecach dalej zasłonięta po obrocie");
            Assert.Less(new Vector2(soldier.Hips.position.x - laidAt.x, soldier.Hips.position.z - laidAt.z).magnitude, 0.05f, "Biodra uciekły przy obrocie");
            if (front >= 0)
            {
                search.Rotate(1);
                yield return new WaitForSeconds(1f);
                Assert.AreEqual(CorpsePose.Belly, soldier.SearchPose);
                Assert.IsFalse(search.IsAccessible(front), "Ładownica na piersi dostępna na brzuchu");
            }

            Assert.IsFalse(bandit.LaidOut, "Obrót ułożył inne ciało");
            Assert.IsTrue(AllDynamic(bandit), $"Inne ciało zatrzymane: kinematycznych {Kinematic(bandit)}");
            Assert.Less((bandit.Hips.position - banditHips).magnitude, 0.3f, "Inne ciało przestawione");

            search.Exit();
            Assert.IsFalse(search.Searching, "Wyjście nie zamknęło przeszukania");
        }

        /// <summary>
        /// Prawdziwa potyczka oddziałów: ranny na ziemi pada jak ragdoll (zaraz po powaleniu ciała z fizyką), a po upadku zastyga
        /// w miejscu (kinematyczny), nie w stałej pozie przeszukania. Zgłoszenie Damiana: „zabici w potyczce od razu w pozie przeszukania”.
        /// </summary>
        [UnityTest]
        public IEnumerator SkirmishDowned_FallsAsRagdollThenFreezes()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var bodies = Object.FindObjectsByType<EnemySquad>(FindObjectsInactive.Exclude).SelectMany(q => q.GetComponentsInChildren<EnemyBody>()).ToList();
            var downedAt = new System.Collections.Generic.Dictionary<EnemyBody, float>();
            var dynamicSeen = new System.Collections.Generic.HashSet<EnemyBody>();
            foreach (var b in bodies) b.WentDown += e => downedAt[e] = Time.time;

            float end = Time.time + 40f;
            while (Time.time < end)
            {
                foreach (var e in downedAt.Keys)
                    if (!e.Dead && Kinematic(e) == 0) dynamicSeen.Add(e);
                yield return null;
            }
            Debug.Log($"[Test] powaleni: {downedAt.Count}; upadli jak ragdoll: {dynamicSeen.Count}; zastygli: {downedAt.Keys.Count(e => !e.Dead && Kinematic(e) == e.Bodies.Count)}");
            Assert.IsNotEmpty(downedAt, "Nikt nie padł ranny w 40 s potyczki");
            foreach (var e in downedAt.Keys)
            {
                Assert.IsTrue(dynamicSeen.Contains(e), $"{e.name}: ranny nie upadł jak ragdoll");
                Assert.IsFalse(e.LaidOut, $"{e.name}: ranny w pozie przeszukania");
                if (!e.Dead && Time.time - downedAt[e] > e.DownedSettleTime + 0.5f)
                    Assert.AreEqual(e.Bodies.Count, Kinematic(e), $"{e.name}: ranny nie zastygł po upadku");
            }
        }

        /// <summary>
        /// Ranny (manekin z podwórka) zastyga w pozie, w której upadł, innej niż ułożenie do przeszukania; zabity potem leci
        /// dalej jako ragdoll z tej pozy.
        /// </summary>
        [UnityTest]
        public IEnumerator Downed_PoseDiffersFromSearch_DeathResumesRagdoll()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;

            var bandit = Find("Enemy_Bandit");
            var soldier = Find("Enemy_Soldier");
            Assert.IsNotNull(bandit, "Brak Enemy_Bandit w scenie");
            Assert.IsNotNull(soldier, "Brak Enemy_Soldier w scenie");

            // Powalenie bez zabicia: flaga modelu ran, ciało samo kładzie się w następnej klatce (EnemyBody.Update).
            typeof(EnemyVitals).GetField("downed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .SetValue(bandit.Vitals, true);
            Vector3 hipsBefore = bandit.Hips.position;
            yield return null;
            yield return null;
            Assert.IsTrue(bandit.Lying, "Ranny się nie położył");
            Assert.IsTrue(AllDynamic(bandit), $"Ranny w trakcie upadku: kinematycznych {Kinematic(bandit)}");

            yield return new WaitForSeconds(bandit.DownedSettleTime + 0.5f);
            Debug.Log($"[Test] ranny: biodra opadły o {hipsBefore.y - bandit.Hips.position.y:0.000} m, kinematycznych {Kinematic(bandit)}/{bandit.Bodies.Count}");
            Assert.AreEqual(bandit.Bodies.Count(b => b != null), Kinematic(bandit), "Ranny nie zastygł");
            Assert.Greater(hipsBefore.y - bandit.Hips.position.y, 0.3f, "Ranny nie upadł");

            soldier.KillOffline("test");
            yield return new WaitForSeconds(1.5f);
            soldier.LayOut();
            Assert.IsTrue(soldier.LaidOut, "LayOut nie ułożył ciała");
            float differs = MaxJointDifference(bandit, soldier);
            Debug.Log($"[Test] ranny a ułożony: największa różnica stawu {differs:0.0}°");
            Assert.Greater(differs, 5f, "Ranny leży w tej samej pozie co ciało ułożone do przeszukania");

            Vector3 frozen = bandit.Hips.position;
            bandit.KillOffline("test");
            yield return null;
            Assert.IsTrue(bandit.Dead, "Ranny nie zginął");
            Assert.IsTrue(AllDynamic(bandit), $"Zabity ranny bez fizyki: kinematycznych {Kinematic(bandit)}");
            yield return new WaitForSeconds(1f);
            Debug.Log($"[Test] zabity ranny: biodra przesunięte o {(bandit.Hips.position - frozen).magnitude:0.000} m od pozy zastygnięcia");
            Assert.Less((bandit.Hips.position - frozen).magnitude, 0.6f, "Zabity ranny poleciał z innej pozy niż ta, w której leżał");
        }

        /// <summary>Największa różnica obrotu lokalnego stawów ragdolla (bez bioder i ramion, które ułożenie ustawia) między dwoma ciałami.</summary>
        private static float MaxJointDifference(EnemyBody a, EnemyBody b)
        {
            var other = b.Hips.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            float max = 0f;
            int compared = 0;
            foreach (var t in a.Hips.GetComponentsInChildren<Transform>(true))
            {
                if (t == a.Hips || t.GetComponent<Rigidbody>() == null || t.name.Contains("UpperArm")) continue;
                if (!other.TryGetValue(t.name, out var u)) continue;
                compared++;
                max = Mathf.Max(max, Quaternion.Angle(t.localRotation, u.localRotation));
            }
            Assert.Greater(compared, 2, "Za mało wspólnych stawów do porównania");
            return max;
        }

        private static void Shoot(EnemyBody body)
        {
            var head = body.Head.GetComponent<Collider>();
            Vector3 dir = -body.transform.forward;
            Vector3 point = head.bounds.center - dir * 0.05f;
            body.ReceiveBullet(new Strefa.Weapons.BulletHit(point, dir, head, head.attachedRigidbody, "7.62x39"));
        }
    }
}
#endif
