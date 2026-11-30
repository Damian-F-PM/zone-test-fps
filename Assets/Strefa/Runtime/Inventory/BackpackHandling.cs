using System.Collections;
using Strefa.Debugging;
using Strefa.Player;
using Strefa.Weapons;
using UnityEngine;

namespace Strefa.Inventory
{
    /// <summary>
    /// Plecak pod B. Założony: zdejmowanie (broń w low ready, ręce zajęte), plecak ląduje na ziemi przed graczem
    /// jako <see cref="WorldItem"/> i jego komory są dostępne (spojrzenie w dół na plecak, cyfry 1, 2...).
    /// Leżący w zasięgu ręki: zakładanie z powrotem, z całą zawartością.
    /// </summary>
    public sealed class BackpackHandling : MonoBehaviour
    {
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private Equipment equipment;
        [SerializeField] private PocketInteraction pockets;
        [SerializeField] private ReloadController reload;
        [SerializeField] private float takeOffTime = 1.2f;
        [SerializeField] private float putOnTime = 1.5f;
        [Tooltip("Gdzie kładziony jest plecak: przed graczem (m, w poziomie).")]
        [SerializeField] private float dropDistance = 0.8f;
        [Tooltip("Zasięg, z którego da się założyć leżący plecak (m, w poziomie).")]
        [SerializeField] private float pickUpReach = 1.5f;

        private bool _busy;
        private string _status = "";

        public bool Busy => _busy;

        public void Configure(PlayerInputReader reader, Equipment playerEquipment, PocketInteraction pocketInteraction, ReloadController reloadController)
        {
            input = reader; equipment = playerEquipment; pockets = pocketInteraction; reload = reloadController;
        }

        private void OnDestroy() => DebugOverlay.RemoveLine("Plecak");

        /// <summary>Pierwszy założony plecak (element z komorami wymagającymi zdjęcia).</summary>
        public ItemInstance WornBackpack()
        {
            if (equipment == null) return null;
            foreach (var item in equipment.Items)
                if (item.Definition is BackpackDefinition) return item;
            return null;
        }

        /// <summary>Najbliższy leżący plecak w zasięgu ręki.</summary>
        public WorldItem NearestBackpack()
        {
            WorldItem best = null;
            float bestDistance = pickUpReach;
            foreach (var w in WorldItem.All)
            {
                if (!(w.Item?.Definition is BackpackDefinition)) continue;
                var flat = w.transform.position - transform.position; flat.y = 0f;
                if (flat.magnitude > bestDistance) continue;
                bestDistance = flat.magnitude; best = w;
            }
            return best;
        }

        private void Update()
        {
            if (input == null || equipment == null) return;
            bool handsFree = !_busy && (pockets == null || (!pockets.Busy && pockets.Held == null)) && (reload == null || !reload.IsReloading);
            if (input.BackpackPressedThisFrame)
            {
                if (!handsFree) _status = "ręce zajęte";
                else if (WornBackpack() is ItemInstance worn) StartCoroutine(TakeOff(worn));
                else if (NearestBackpack() is WorldItem lying) StartCoroutine(PutOn(lying));
                else _status = "brak plecaka w zasięgu";
            }

            var current = WornBackpack();
            DebugOverlay.SetLine("Plecak", (current != null ? "na plecach (B: zdejmij)" : NearestBackpack() != null ? "leży obok (B: załóż)" : "brak") +
                (_busy ? ", ręce zajęte" : "") + (_status.Length > 0 ? $" | {_status}" : ""));
        }

        private IEnumerator TakeOff(ItemInstance backpack)
        {
            _busy = true;
            if (pockets != null) pockets.ExternalBusy = true;
            _status = "zdejmuję plecak";
            yield return new WaitForSeconds(takeOffTime);

            if (equipment.TakeOff(backpack))
            {
                var forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                var position = transform.position + forward * dropDistance + Vector3.up * 0.05f;
                // Przód plecaka (komory) zwrócony do gracza.
                WorldItem.Spawn(backpack, position, Quaternion.LookRotation(-forward, Vector3.up), equipment.GreyboxMaterial);
                _status = "plecak na ziemi: spójrz na niego, cyfry otwierają komory";
            }
            Release();
        }

        private IEnumerator PutOn(WorldItem lying)
        {
            var backpack = lying.Item;
            if (!equipment.CanWear(backpack, out var conflicts))
            {
                _status = $"nie da się założyć: koliduje z {(conflicts.Count > 0 ? conflicts[0].Definition.DisplayName : "?")}";
                yield break;
            }
            _busy = true;
            if (pockets != null) pockets.ExternalBusy = true;
            _status = "zakładam plecak";
            yield return new WaitForSeconds(putOnTime);

            if (lying != null && WorldItem.Find(backpack) == lying)
            {
                lying.Release();
                equipment.TryWear(backpack);
                _status = "";
            }
            Release();
        }

        private void Release()
        {
            _busy = false;
            if (pockets != null) pockets.ExternalBusy = false;
        }
    }
}
