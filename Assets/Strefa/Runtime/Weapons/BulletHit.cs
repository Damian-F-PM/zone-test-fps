using UnityEngine;

namespace Strefa.Weapons
{
    /// <summary>Trafienie pociskiem: gdzie, z jakiego kierunku, który collider i jaką amunicją (tag kalibru, np. Ammo.556x45).</summary>
    public readonly struct BulletHit
    {
        public readonly Vector3 Point;
        /// <summary>Kierunek lotu pocisku (znormalizowany).</summary>
        public readonly Vector3 Direction;
        public readonly Collider Collider;
        /// <summary>Ciało fizyczne trafionego collidera (ragdoll); może być null.</summary>
        public readonly Rigidbody Body;
        public readonly string Caliber;

        public BulletHit(Vector3 point, Vector3 direction, Collider collider, Rigidbody body, string caliber)
        {
            Point = point; Direction = direction; Collider = collider; Body = body; Caliber = caliber ?? "";
        }
    }

    /// <summary>
    /// Coś, co przyjmuje trafienia pociskiem (przeciwnik; później gracz). Strzelec szuka go w rodzicach trafionego collidera,
    /// więc broń gracza i przyszła broń przeciwników zadają trafienia tą samą drogą.
    /// </summary>
    public interface IBulletReceiver
    {
        void ReceiveBullet(in BulletHit hit);
    }
}
