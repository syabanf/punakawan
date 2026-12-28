using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Akik
{
    /// <summary>References that runtime code spawns from. Filled in by the world builder.</summary>
    public class GameAssets : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string name;
            public GameObject prefab;
        }

        public List<Entry> prefabs = new();
        public RuntimeAnimatorController humanoid;
        public Material trail, wisp, spiritSight, hitFlash, glow, smoke, leaf, bird, ribbon, wave, earth, wood, dissolve, beam, shield;
        public TMP_FontAsset bodyFont, titleFont;

        static GameAssets instance;
        public static GameAssets I => instance ? instance : instance = Resources.Load<GameAssets>("GameAssets");

        public static GameObject Prefab(string name)
        {
            foreach (var e in I.prefabs)
                if (e.name == name)
                    return e.prefab;
            throw new ArgumentException($"GameAssets has no prefab named '{name}'");
        }
    }
}
