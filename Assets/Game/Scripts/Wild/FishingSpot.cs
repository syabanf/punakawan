using UnityEngine;

namespace Akik
{
    /// <summary>A place at the water's edge from which a line can be cast. It faces the water.</summary>
    public class FishingSpot : Interactable
    {
        /// <summary>Where the float lands.</summary>
        public Vector3 cast;
        /// <summary>What bites here; a kind listed twice bites twice as often.</summary>
        public string[] fish;

        public override string Prompt => Loc.T("Memancing", "Fish");
        public override void Use() => PlayerController.I.GetComponent<Fishing>().Begin(this);
    }
}
