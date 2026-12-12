#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Strefa.Enemies;
using Strefa.Inventory;
using Strefa.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Strefa.Tests
{
    /// <summary>Wciska F (interakcję) w czytniku wejścia na jedną klatkę, po jego Update, przed kieszeniami i przeszukaniem.</summary>
    [DefaultExecutionOrder(-50)]
    public sealed class FakeInteractPress : MonoBehaviour
    {
        public PlayerInputReader Reader;
        public bool Press;
        private static readonly PropertyInfo Interact = typeof(PlayerInputReader).GetProperty("InteractPressedThisFrame");
        private void Update()
        {
            if (!Press || Reader == null) return;
            Interact.SetValue(Reader, true);
            Press = false;
        }
    }

    /// <summary>
    /// Zgłoszenie Damiana: przy przeciwniku nie pojawia się przeszukanie. Gracz kuca obok ciała (martwego albo rannego na ziemi),
    /// patrzy na biodra: <see cref="BodySearch.Focus"/> wskazuje ciało, a F zaczyna przeszukanie (mrugnięcie, ułożenie).
    /// </summary>
    public sealed class BodySearchPromptTests
    {
        private const string Scene = "Assets/Strefa/Scenes/Przeciwnicy.unity";

        [UnityTest] public IEnumerator Dead_HintAndF_StartSearch() => Check(false);
        [UnityTest] public IEnumerator Downed_HintAndF_StartSearch() => Check(true);

        private static IEnumerator Check(bool downed)
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;

            var body = Object.FindObjectsByType<EnemyBody>(FindObjectsInactive.Exclude).FirstOrDefault(b => b.name == "Enemy_Bandit");
            var search = Object.FindFirstObjectByType<BodySearch>();
            var motor = Object.FindFirstObjectByType<PlayerMotor>();
            var look = Object.FindFirstObjectByType<LookController>();
            var pockets = Object.FindFirstObjectByType<PocketInteraction>();
            var reader = Object.FindFirstObjectByType<PlayerInputReader>();
            Assert.IsNotNull(body); Assert.IsNotNull(search); Assert.IsNotNull(reader);

            if (downed)
                typeof(EnemyVitals).GetField("downed", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(body.Vitals, true);
            else
                body.KillOffline("test");
            yield return new WaitForSeconds(body.DownedSettleTime + 0.5f);
            Assert.IsTrue(downed ? body.Downed && body.Lying : body.Dead, "Ciało nie w oczekiwanym stanie");

            Vector3 hips = body.Hips.position;
            Vector3 away = motor.transform.position - hips; away.y = 0f;
            away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.back;
            motor.Teleport(new Vector3(hips.x, motor.transform.position.y, hips.z) + away * 1.0f);
            motor.SetCrouched(true);
            look.BeginInspect(hips);
            yield return new WaitForSeconds(0.8f);
            look.EndInspect();
            yield return null;

            var f = BindingFlags.NonPublic | BindingFlags.Instance;
            string state = $"Focus {(search.Focus != null ? search.Focus.name : "null")}, kucanie {motor.Low}, kieszenie: tryb {typeof(PocketInteraction).GetField("_modeActive", f)?.GetValue(pockets)}, " +
                           $"Focus {(pockets.Focus != null ? pockets.Focus.name : "null")}, wzrok na kieszeni ciała {typeof(PocketInteraction).GetField("_bodyGaze", f)?.GetValue(pockets) != null}, " +
                           $"Busy {pockets.Busy}, ExternalBusy {pockets.ExternalBusy}, RadialOpen {pockets.RadialOpen}, ExternalInteractTarget {pockets.ExternalInteractTarget}";
            Debug.Log($"[Test] {(downed ? "ranny" : "martwy")} przed F: {state}");
            Assert.AreSame(body, search.Focus, $"Brak podpowiedzi przeszukania: {state}");

            var press = new GameObject("FakeF").AddComponent<FakeInteractPress>();
            press.Reader = reader;
            press.Press = true;
            yield return null;
            yield return new WaitForSeconds(search.BlinkTime * 2f + 0.3f);
            string after = $"ułożony {body.LaidOut}, kieszenie: RadialOpen {pockets.RadialOpen}, Busy {pockets.Busy}";
            Debug.Log($"[Test] {(downed ? "ranny" : "martwy")} po F: {after}");
            Assert.IsTrue(body.LaidOut, $"F nie zaczęło przeszukania: {after}; przed F: {state}");
        }
    }
}
#endif
