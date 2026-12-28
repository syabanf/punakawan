using UnityEngine;

namespace Akik
{
    /// <summary>The kinds of fish: how long they grow, how hard they pull and what they are worth.</summary>
    public class Fish
    {
        public string prefab;
        public Text2 name;
        /// <summary>Centimetres.</summary>
        public float smallest, largest;
        /// <summary>Length of the model in metres.</summary>
        public float model;
        public float pull;
        public int worth;

        /// <summary>The save file counts catches in this order.</summary>
        public static readonly Fish[] All =
        {
            new() { prefab = "Tawes", name = new("Tawes", "Java barb"), smallest = 14, largest = 38, model = 0.34f, pull = 0.55f, worth = 1 },
            new() { prefab = "Gabus", name = new("Gabus", "Snakehead"), smallest = 25, largest = 72, model = 0.46f, pull = 0.8f, worth = 2 },
            new() { prefab = "Kancra", name = new("Kancra", "Mahseer"), smallest = 32, largest = 88, model = 0.5f, pull = 1, worth = 3 },
        };

        public static int IndexOf(string prefab) => System.Array.FindIndex(All, f => f.prefab == prefab);

        /// <summary>Most fish are of middling size; a giant is rare.</summary>
        public float Length() => Mathf.Lerp(smallest, largest, Mathf.Pow(Random.value, 1.7f));
    }
}
