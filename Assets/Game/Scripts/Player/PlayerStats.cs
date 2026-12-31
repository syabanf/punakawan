using System;
using System.Linq;
using UnityEngine;

namespace Akik
{
    /// <summary>Health, stone energy, levels, shards and bandrek flasks.</summary>
    public class PlayerStats : MonoBehaviour
    {
        public static PlayerStats I { get; private set; }

        public const int MaxLevel = 12, MaxVitality = 4, FlaskCapacity = 4;
        public const float MaxEnergy = 100;

        public float Health { get; private set; }
        public float Energy { get; private set; } = 50;
        public float MaxHealth => 100 + (Save.level - 1) * 12 + Save.vitality * 25;
        public float DamageBonus => 1 + (Save.level - 1) * 0.08f;
        public static int XpFor(int level) => 60 + level * 45;

        public event Action Damaged;
        static SaveData Save => SaveSystem.Data;
        float lastHurt;

        void Awake()
        {
            I = this;
            Health = MaxHealth;
        }

        void Update()
        {
            if (!GameManager.Playing) return;
            if (Health > 0 && !EnemyDirector.I.InCombat && Time.time - lastHurt > 5)
                Health = Mathf.Min(MaxHealth, Health + 5 * Time.deltaTime);
            if (GameInput.Down(Act.Heal)) Drink();
        }

        public void Refill() => Health = MaxHealth;

        void Drink()
        {
            if (Health >= MaxHealth) return;
            if (Save.flasks > 0)
            {
                Save.flasks--;
                Heal(0.5f);
            }
            else if (Eat()) Heal(0.25f);
        }

        /// <summary>Meat and fish carried along.</summary>
        public static int Food => Save.meat + Save.fish.Sum();

        /// <summary>Takes one helping, fish before meat.</summary>
        static bool Eat()
        {
            int kind = Array.FindIndex(Save.fish, count => count > 0);
            if (kind >= 0) Save.fish[kind]--;
            else if (Save.meat > 0) Save.meat--;
            else return false;
            return true;
        }

        /// <summary>Hands over everything caught and skinned, and returns the shards it is worth.</summary>
        public static int SellProvisions()
        {
            int worth = Save.meat + Save.hide * 2 + Save.fish.Select((count, kind) => count * Fish.All[kind].worth).Sum();
            Save.meat = Save.hide = 0;
            Array.Clear(Save.fish, 0, Save.fish.Length);
            return (worth + 1) / 2;
        }

        public void Heal(float share)
        {
            Health = Mathf.Min(MaxHealth, Health + MaxHealth * share);
            Audio.Play(Sfx.Heal);
            Vfx.Burst(transform.position + Vector3.up, Palette.Hijau, 20, 2.5f, 0.14f, 0.9f, -0.3f);
        }

        public void Hurt(float amount)
        {
            if (Health <= 0) return;
            // Hands answer later than keys, so they are forgiven more.
            Health -= amount * Wardrobe.Perks.hurt * (Tangan.Flying ? 0.6f : 1);
            lastHurt = Time.time;
            Audio.Play(Sfx.Hurt);
            Damaged?.Invoke();
            if (Health > 0) return;
            Health = 0;
            PlayerController.I.Die();
            GameManager.I.SlowMotion(1.2f);
            GameManager.I.StartCoroutine(Siege.On ? Siege.I.Fallen() : GameManager.I.RespawnPlayer());
        }

        public void AddEnergy(float amount) => Energy = Mathf.Clamp(Energy + amount * (amount > 0 ? Wardrobe.Perks.energy : 1), 0, MaxEnergy);

        public bool SpendEnergy(float amount)
        {
            if (Energy < amount) return false;
            Energy -= amount;
            return true;
        }

        public void AddXp(int amount)
        {
            if (Siege.On || Save.level >= MaxLevel) return;
            Save.xp += amount;
            while (Save.level < MaxLevel && Save.xp >= XpFor(Save.level))
            {
                Save.xp -= XpFor(Save.level);
                Save.level++;
                Health = MaxHealth;
                Hud.I.Banner(Loc.T($"TINGKAT {Save.level}", $"LEVEL {Save.level}"),
                    Loc.T("Tenaga dan kekuatan bertambah", "Health and damage increased"), Palette.Gold);
                Audio.Play(Sfx.Level);
                Vfx.Ring(transform.position, Palette.Gold, 3);
                Vfx.Burst(transform.position + Vector3.up, Palette.Gold, 40, 6, 0.16f, 1);
            }
        }

        public void AddShards(int amount)
        {
            if (Siege.On) return;
            Save.shards += amount;
            Audio.Play(Sfx.Pickup);
            Hud.I.Float($"+{amount} {Loc.T("serpihan akik", "akik shards")}", Palette.Pancawarna);
        }

        public static int WeaponCost(int rank) => 4 + rank * 4;
        public static int VitalityCost(int owned) => 3 + owned * 3;

        public static bool BuyWeaponRank(int slot)
        {
            int rank = Save.weaponRank[slot];
            if (!Save.unlocked[slot] || rank >= Weapons.MaxRank || !Spend(WeaponCost(rank))) return false;
            Save.weaponRank[slot]++;
            return true;
        }

        public bool BuyVitality()
        {
            if (Save.vitality >= MaxVitality || !Spend(VitalityCost(Save.vitality))) return false;
            Save.vitality++;
            Health = MaxHealth;
            return true;
        }

        public static bool Spend(int cost)
        {
            if (Save.shards < cost) return false;
            Save.shards -= cost;
            SaveSystem.Write();
            return true;
        }
    }
}
