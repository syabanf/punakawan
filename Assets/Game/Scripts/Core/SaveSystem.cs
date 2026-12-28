using System;
using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    [Serializable]
    public class SaveData
    {
        public int quest, level = 1, xp, shards, flasks = 3, vitality, arrows = 12;
        /// <summary>The garment worn in each wardrobe slot, and the ones paid for with shards.</summary>
        public int[] outfit = new int[Wardrobe.Slots];
        public List<string> garments = new();
        /// <summary>Spoils of the hunt, and fish by kind with the longest of each in centimetres.</summary>
        public int meat, hide, hunted;
        public int[] fish = new int[Fish.All.Length];
        public float[] record = new float[Fish.All.Length];
        public int[] weaponRank = new int[4];
        public bool[] unlocked = { true, false, false, false };
        public Vector3 checkpoint;
        public List<string> synced = new();
        public List<string> collected = new();
    }

    /// <summary>One JSON save slot, written at quest steps and viewpoints. PlayerPrefs also persists in a browser.</summary>
    public static class SaveSystem
    {
        const string Key = "akik.save";

        public static SaveData Data { get; private set; } = new();
        public static bool Exists => PlayerPrefs.HasKey(Key);
        static bool borrowed;

        /// <summary>Plays on data that is never written, for a mode outside the story.</summary>
        public static void Borrow(SaveData data)
        {
            Data = data;
            borrowed = true;
        }

        public static void Write()
        {
            if (GameInput.Virtual || borrowed) return;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }

        public static void Load()
        {
            borrowed = false;
            try
            {
                Data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(Key)) ?? new SaveData();
            }
            catch (ArgumentException e)
            {
                Debug.LogWarning($"The save could not be read, starting fresh: {e.Message}");
                Data = new SaveData();
            }
            // Older saves dressed another hero, with a slot for hats.
            if (Data.outfit.Length != Wardrobe.Slots) Data.outfit = new int[Wardrobe.Slots];
            Array.Resize(ref Data.fish, Fish.All.Length);
            Array.Resize(ref Data.record, Fish.All.Length);
        }

        public static void Delete()
        {
            borrowed = false;
            Data = new SaveData();
            if (!GameInput.Virtual) PlayerPrefs.DeleteKey(Key);
        }
    }
}
