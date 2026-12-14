using Strefa.Enemies;
using UnityEngine;

namespace Strefa.Wyprawa
{
    /// <summary>
    /// Ciało leżące w lokacji od początku (np. kurier z celem kontraktu): na starcie sceny zabija <see cref="EnemyBody"/> na tym samym
    /// obiekcie (ragdoll pada w miejscu), więc przeszukuje się je jak każde martwe ciało (kucnięcie, F) z całym ekwipunkiem.
    /// </summary>
    [RequireComponent(typeof(EnemyBody))]
    public sealed class ExpeditionCorpse : MonoBehaviour
    {
        public string Cause = "zabity przed przybyciem gracza";

        private void Start()
        {
            var body = GetComponent<EnemyBody>();
            if (body != null && !body.Dead) body.KillOffline(Cause);
        }
    }
}
