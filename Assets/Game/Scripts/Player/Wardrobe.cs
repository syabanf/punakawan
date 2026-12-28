using System;
using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>One thing to wear: which parts of Petruk's model it shows and what it does for him.</summary>
    public class Garment
    {
        public string id;
        public Text2 name, perk;
        public string[] parts = { };
        /// <summary>The story step that gives it, and its price in shards. Both 0 means Petruk starts with it.</summary>
        public int quest, price;
        /// <summary>The dye of cloth and trim; a vest has only the first.</summary>
        public Color cloth, accent;
        /// <summary>Hangs the simulated cape from the shoulders.</summary>
        public bool cape;
        public Perks perks = Perks.None;

        public bool Owned => SaveSystem.Data.quest >= quest && (price == 0 || SaveSystem.Data.garments.Contains(id));
        public string Terms => price > 0 ? Loc.T($"{price} serpihan", $"{price} shards") : Loc.T("Terbuka lewat cerita", "Unlocked by the story");
    }

    /// <summary>Multipliers from clothing: damage dealt, damage taken, enemy sight, stone energy and running speed.</summary>
    public struct Perks
    {
        public float damage, hurt, sight, energy, speed;

        public static Perks None => new() { damage = 1, hurt = 1, sight = 1, energy = 1, speed = 1 };

        public static Perks operator *(Perks a, Perks b) => new()
        {
            damage = a.damage * b.damage, hurt = a.hurt * b.hurt, sight = a.sight * b.sight, energy = a.energy * b.energy, speed = a.speed * b.speed,
        };
    }

    public class Outfit
    {
        public Text2 name;
        public int[] pieces;
    }

    /// <summary>Dresses the player by switching parts of the model and dyeing the cloth.</summary>
    public class Wardrobe : MonoBehaviour
    {
        public const int Slots = 5;
        const int Dye = Slots - 1;
        /// <summary>The story step that hands over the wayang armour.</summary>
        const int Wayang = 8;

        public static Wardrobe I { get; private set; }
        /// <summary>The combined effect of everything worn.</summary>
        public static Perks Perks { get; private set; } = Perks.None;

        public static readonly Text2[] SlotNames =
        {
            new("ROMPI", "VEST"), new("BAWAHAN", "LEGS"), new("PERHIASAN", "JEWELLERY"), new("PUNGGUNG", "BACK"), new("WARNA KAIN", "DYE"),
        };

        static Perks With(float damage = 1, float hurt = 1, float sight = 1, float energy = 1, float speed = 1) =>
            new() { damage = damage, hurt = hurt, sight = sight, energy = energy, speed = speed };

        static Garment Colour(string id, string name, string english, string cloth, string accent) =>
            new() { id = "warna-" + id, name = new(name, english), perk = new("", ""), cloth = Palette.Hex(cloth), accent = Palette.Hex(accent) };

        static Garment Vest(string id, string name, string english, string perk, string englishPerk, string tint, Perks perks, int quest = 0, int price = 0) =>
            new() { id = id, name = new(name, english), perk = new(perk, englishPerk), cloth = Palette.Hex(tint), perks = perks, quest = quest, price = price };

        static readonly Garment[][] Rack =
        {
            new[]
            {
                Vest("rompi", "Rompi kulit hitam", "Black leather vest", "Luka -6%", "Damage taken -6%", "FFFFFF", With(hurt: 0.94f)),
                Vest("telik", "Rompi telik", "Scout's vest", "Musuh melihat 20% lebih dekat", "Enemies see 20% less far", "3F7D5E", With(sight: 0.8f), price: 6),
                Vest("zirah", "Rompi prajurit", "Soldier's vest", "Luka -22%", "Damage taken -22%", "B5713A", With(hurt: 0.78f), quest: 5),
                Vest("antakusuma", "Kotang Antakusuma", "Antakusuma vest", "Luka -20%, tenaga batu +20%", "Damage taken -20%, stone energy +20%", "4A63C8", With(hurt: 0.8f, energy: 1.2f), quest: Wayang),
                Vest("siem", "Rompi Merah Siem", "Siem Red vest", "Serangan +8%, tenaga batu +25%", "Damage +8%, stone energy +25%", "C8322B", With(damage: 1.08f, energy: 1.25f), quest: 10),
            },
            new Garment[]
            {
                new() { id = "pangsi", name = new("Celana pangsi", "Pangsi trousers"), perk = new("Lari +5%", "Speed +5%"), parts = new[] { "Pangsi", "Samping" }, perks = With(speed: 1.05f) },
                new() { id = "cawat", name = new("Cawat prajurit dan keris", "Soldier's loincloth and keris"), perk = new("Serangan +5%", "Damage +5%"), parts = new[] { "Cawat", "Sabuk", "Celana", "Keris" }, perks = With(damage: 1.05f) },
                new() { id = "kain", name = new("Kain lereng", "Lereng batik cloth"), perk = new("Tenaga batu +15%", "Stone energy +15%"), parts = new[] { "Kain", "Celana" }, price = 5, perks = With(energy: 1.15f) },
                new() { id = "dodot", name = new("Dodot dan cinde", "Dodot and silk trousers"), perk = new("Serangan +8%", "Damage +8%"), parts = new[] { "Dodot", "Cinde" }, quest = Wayang, perks = With(damage: 1.08f) },
            },
            new Garment[]
            {
                new() { id = "polos", name = new("Kalung dan kelat bahu", "Beads and arm bands"), perk = new("", "") },
                new() { id = "kelat", name = new("Gelang kaki emas", "Gold anklets"), perk = new("Serangan +6%", "Damage +6%"), parts = new[] { "Kelat" }, price = 4, perks = With(damage: 1.06f) },
            },
            new Garment[]
            {
                new() { id = "kosong", name = new("Tanpa kain", "Nothing"), perk = new("Lari +2%", "Speed +2%"), perks = With(speed: 1.02f) },
                new() { id = "jubah", name = new("Jubah", "Cape"), perk = new("Musuh melihat 10% lebih dekat", "Enemies see 10% less far"), cape = true, quest = 3, perks = With(sight: 0.9f) },
                new() { id = "praba", name = new("Praba gunungan", "Gunungan wings"), perk = new("Tenaga batu +10%", "Stone energy +10%"), parts = new[] { "Praba" }, cape = true, quest = Wayang, perks = With(energy: 1.1f) },
            },
            new[]
            {
                Colour("nila", "Nila dan emas", "Indigo and gold", "39456F", "C99A45"),
                Colour("gading", "Gading dan soga", "Ivory and sogan brown", "D9CDB2", "8A5230"),
                Colour("lumut", "Lumut dan gading", "Moss and ivory", "56683F", "D9CDB2"),
                Colour("marun", "Marun dan emas", "Maroon and gold", "7C2436", "D2A04C"),
                Colour("arang", "Arang dan merah siem", "Charcoal and siem red", "2C2B31", "A53A2B"),
                Colour("kunyit", "Kunyit dan nila", "Turmeric and indigo", "C98B2E", "39456F"),
            },
        };

        public static readonly Outfit[] Sets =
        {
            new() { name = new("Punakawan", "Punakawan"), pieces = new[] { 0, 0, 0, 0, 0 } },
            new() { name = new("Prajurit", "Soldier"), pieces = new[] { 2, 1, 1, 0, 1 } },
            new() { name = new("Senapati", "Captain"), pieces = new[] { 2, 1, 1, 1, 3 } },
            new() { name = new("Telik", "Scout"), pieces = new[] { 1, 0, 0, 1, 2 } },
            new() { name = new("Menak", "Noble"), pieces = new[] { 4, 2, 1, 1, 3 } },
            new() { name = new("Wayang", "Wayang"), pieces = new[] { 3, 3, 1, 2, 3 } },
        };

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Flutter = Shader.PropertyToID("_Kibar"), Leather = Shader.PropertyToID("_Rompi");
        readonly Dictionary<string, SkinnedMeshRenderer> parts = new();
        readonly HashSet<string> worn = new();
        /// <summary>What the mirror shows. It may hold things that are not owned yet.</summary>
        readonly int[] trying = new int[Slots];
        public event Action Changed;
        MaterialPropertyBlock dye;

        void Awake()
        {
            I = this;
            dye = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true)) parts[r.name] = r;
        }

        void Start()
        {
            GameManager.I.StateChanged += _ => Restore();
            QuestLine.I.Started += Restore;
            Restore();
        }

        /// <summary>Back to what is saved: anything tried on but not owned comes off.</summary>
        void Restore()
        {
            Array.Copy(SaveSystem.Data.outfit, trying, Slots);
            Dress();
        }

        public Garment Trying(int slot) => Rack[slot][trying[slot]];

        public void Turn(int slot, int by)
        {
            trying[slot] = (trying[slot] + by + Rack[slot].Length) % Rack[slot].Length;
            Keep(slot);
        }

        public void Buy(int slot)
        {
            var g = Trying(slot);
            if (!PlayerStats.Spend(g.price)) return;
            SaveSystem.Data.garments.Add(g.id);
            Audio.Play(Sfx.Level, 0.6f);
            Keep(slot);
        }

        public static bool Complete(Outfit set)
        {
            for (int i = 0; i < Slots; i++)
                if (!Rack[i][set.pieces[i]].Owned) return false;
            return true;
        }

        public void Wear(Outfit set)
        {
            for (int i = 0; i < Slots; i++)
            {
                trying[i] = set.pieces[i];
                Keep(i);
            }
        }

        void Keep(int slot)
        {
            if (Trying(slot).Owned)
            {
                SaveSystem.Data.outfit[slot] = trying[slot];
                SaveSystem.Write();
            }
            Dress();
        }

        void Dress()
        {
            worn.Clear();
            worn.Add("Badan");
            var sum = Perks.None;
            bool cape = false;
            for (int i = 0; i < Slots; i++)
            {
                worn.UnionWith(Trying(i).parts);
                cape |= Trying(i).cape;
                sum *= Rack[i][SaveSystem.Data.outfit[i]].perks;
            }
            Perks = sum;
            if (!worn.Contains("Pangsi") && !worn.Contains("Cinde")) worn.Add("Paha");
            if (cape) worn.Remove("Keris");
            var colour = Trying(Dye);
            foreach (var (name, r) in parts)
            {
                r.gameObject.SetActive(worn.Contains(name));
                // Trousers and loincloth take the main colour; everything draped over them takes the accent.
                bool main = name is "Pangsi" or "Cawat" or "Cinde";
                bool loose = name is "Dodot" or "Samping" or "Kain" or "Cawat" or "Sabuk";
                for (int i = 0; i < r.sharedMaterials.Length; i++)
                {
                    dye.Clear();
                    if (r.sharedMaterials[i].name.EndsWith("GolekPetruk"))
                    {
                        dye.SetColor(Leather, Trying(0).cloth);
                        r.SetPropertyBlock(dye, i);
                    }
                    if (!r.sharedMaterials[i].name.Contains("Kain")) continue;
                    dye.SetFloat(Flutter, loose ? 1 : 0);
                    r.SetPropertyBlock(dye, i);
                    if (r.sharedMaterials[i].name.EndsWith("Gelap") || r.sharedMaterials[i].name.EndsWith("Putih")) continue;
                    // A hem takes the other colour of the pair.
                    bool hem = r.sharedMaterials[i].name.EndsWith("Tepi");
                    dye.SetColor(BaseColor, main != hem ? colour.cloth : colour.accent);
                    r.SetPropertyBlock(dye, i);
                }
            }
            var sheet = GetComponent<Kain>();
            sheet.Worn = cape;
            sheet.Dye(colour.cloth, colour.accent);
            Changed?.Invoke();
        }
    }
}
