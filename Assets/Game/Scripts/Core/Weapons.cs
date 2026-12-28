using UnityEngine;

namespace Akik
{
    public enum Power { Akar, GeniSawal, Kilat, LimaWarna }
    public enum Style { Blade, Fists, Staff }

    public class Weapon
    {
        public string prefab;
        public Text2 name, stone, powerName, powerInfo;
        public Color color;
        /// <summary>The stone's colour, light enough to read as text.</summary>
        public Color Ink => Color.Lerp(color, Palette.Cream, 0.4f);
        public float damage, heavy, reach, arc, speed;
        public bool dual;
        public Power power;
        public Style style;

        /// <summary>The clip that holds this weapon ready.</summary>
        public string Guard => style switch { Style.Staff => "StaffGuard", Style.Fists => "Fists", _ => "Guard" };

        /// <summary>Damage multiplier from ranks bought with shards.</summary>
        public static float RankBonus(int rank) => 1 + 0.25f * rank;
    }

    public static class Weapons
    {
        public const int MaxRank = 3;
        public const float PowerCost = 50;

        public static readonly Weapon[] All =
        {
            new()
            {
                prefab = "Kujang", color = Palette.Hijau, damage = 18, heavy = 38, reach = 2.3f, arc = 130, speed = 1.15f, power = Power.Akar,
                name = new("Kujang", "Kujang"), stone = new("Hejo Parahyangan", "Highland Green"),
                powerName = new("Akar Parahyangan", "Roots of Parahyangan"),
                powerInfo = new("Memulihkan tenaga dan mengikat musuh di sekitar.", "Restores health and roots nearby enemies."),
            },
            new()
            {
                prefab = "Golok", color = Palette.Merah, damage = 28, heavy = 62, reach = 2.6f, arc = 140, speed = 0.95f, power = Power.GeniSawal,
                name = new("Golok", "Golok"), stone = new("Merah Siem", "Siem Red"),
                powerName = new("Geni Sawal", "Fire of Mount Sawal"),
                powerInfo = new("Gelombang api yang membakar semua musuh di depan.", "A wave of fire that burns every enemy ahead."),
            },
            new()
            {
                prefab = "Cincin", color = Palette.Kalimaya, damage = 13, heavy = 30, reach = 2.0f, arc = 100, speed = 1.5f, power = Power.Kilat, dual = true, style = Style.Fists,
                name = new("Cincin Bilah", "Blade Rings"), stone = new("Kalimaya", "Kalimaya Opal"),
                powerName = new("Kilat Kalimaya", "Opal Lightning"),
                powerInfo = new("Melesat dari musuh ke musuh, sampai lima sasaran.", "Flash between up to five enemies."),
            },
            new()
            {
                prefab = "Toya", color = Palette.Pancawarna, damage = 20, heavy = 44, reach = 3.2f, arc = 220, speed = 1.05f, power = Power.LimaWarna, style = Style.Staff,
                name = new("Toya", "Staff"), stone = new("Pancawarna", "Five-Colour Stone"),
                powerName = new("Lima Warna", "Five Colours"),
                powerInfo = new("Lima batu melayang mengejar musuh terdekat.", "Five stones home in on the nearest enemies."),
            },
        };
    }
}
