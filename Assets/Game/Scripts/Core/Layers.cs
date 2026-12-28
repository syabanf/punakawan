using UnityEngine;

namespace Akik
{
    public static class Layers
    {
        public const int Player = 6, Enemy = 7, Boundary = 8;
        /// <summary>Everything the player can stand on or climb.</summary>
        public const int World = 1 << 0;
        public const int Solid = World | 1 << Boundary;
    }
}
