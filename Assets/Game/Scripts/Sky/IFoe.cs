using UnityEngine;

namespace Akik
{
    /// <summary>Anything Petruk's stone can strike: spirits on foot, bats in the air, the stakes that hold the fog.</summary>
    public interface IFoe
    {
        /// <summary>The middle of the body, and how far it reaches from there.</summary>
        Vector3 Core { get; }
        float Girth { get; }
        /// <summary>Health left, 0 to 1.</summary>
        float Share { get; }
        /// <summary>A heavy blow throws the target back; a light one burns through any guard.</summary>
        void Strike(float damage, bool heavy);
    }
}
