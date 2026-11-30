using UnityEngine;

namespace Firstgame.Combat
{
    /// <summary>Data about a single hit.</summary>
    public readonly struct HitInfo
    {
        public readonly int Damage;
        /// <summary>Direction the attack was travelling (e.g. right for a side slash facing right).</summary>
        public readonly Vector2 Direction;
        public readonly Vector2 SourcePosition;

        public HitInfo(int damage, Vector2 direction, Vector2 sourcePosition)
        {
            Damage = damage;
            Direction = direction;
            SourcePosition = sourcePosition;
        }
    }

    /// <summary>Anything the player's attacks can hit (enemies, breakable walls, levers...).</summary>
    public interface IDamageable
    {
        void TakeHit(HitInfo hit);
    }
}
