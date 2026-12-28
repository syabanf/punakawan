using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace Akik
{
    /// <summary>
    /// The sky mode, "Mode Arcade" in the menu: the stone lifts Petruk and the war crosses the country in three acts. Kawali under attack, the misty
    /// forest of Gunung Sawal with the king of the bats, and a storm over the southern sea where the serpent waits. Rings of light
    /// lead from one to the next. It plays on a borrowed save, so the story is never touched.
    /// </summary>
    public class Siege : MonoBehaviour
    {
        public static Siege I { get; private set; }
        public static bool On => I;
        /// <summary>Set before the scene reloads, to start another round at once.</summary>
        public static bool Again;

        const string BestKey = "akik.sukma";
        const int Crowd = 9, Warriors = 5, Stakes = 3;
        /// <summary>Height of the southern sea, and the line it lies south of.</summary>
        public const float Sea = -3, Shore = -345;

        class Act
        {
            public Text2 name;
            public Rect area;
            public float ceiling;
            public Vector3 entrance;
            public Langit weather;
        }

        static readonly Act Kawali = new()
        {
            name = new("KAWALI", "KAWALI"), area = Rect.MinMaxRect(-94, -150, 94, 186), ceiling = 78, entrance = new(0, 34, -74), weather = Langit.Cerah,
        };
        static readonly Act Sawal = new()
        {
            name = new("GUNUNG SAWAL", "MOUNT SAWAL"), area = Rect.MinMaxRect(-70, 300, 250, 560), ceiling = 235, entrance = new(60, 135, 320), weather = Langit.Kabut,
        };
        static readonly Act Segara = new()
        {
            name = new("SEGARA KIDUL", "THE SOUTHERN SEA"), area = Rect.MinMaxRect(-170, -760, 170, -500), ceiling = 85, entrance = new(0, 26, -520), weather = Langit.Badai,
        };

        /// <summary>Open ground for the stakes: the yard, the drill field and the rice barns.</summary>
        static readonly Vector3[] Sites = { new(0, 0, 34), new(58, 0, 74), new(-46, 0, -14) };

        /// <summary>Kills within this many seconds of each other raise the multiplier.</summary>
        const float ChainSeconds = 5;

        public int Score { get; private set; }
        public int Best { get; private set; }
        public bool Record { get; private set; }
        public bool Won { get; private set; }
        public int Lives { get; private set; } = 3;
        public int Chain => Time.time < chainUntil ? Mathf.Min(1 + chain / 3, 5) : 1;
        /// <summary>The bat king or the serpent, while it lives.</summary>
        public Penerbang Boss { get; private set; }
        public string Objective { get; private set; } = "";
        public string Progress { get; private set; } = "";

        readonly List<IFoe> foes = new();
        readonly List<Pasak> stakes = new();
        readonly List<Gelang> rings = new();
        Act act = Kawali;
        /// <summary>Between two acts the whole country is open.</summary>
        public bool Travelling { get; private set; }
        Vector3 entrance = Kawali.entrance;
        int chain;
        float chainUntil, nextAttack;

        public static void Begin()
        {
            SaveSystem.Borrow(new SaveData { quest = QuestLine.Length, level = 5, outfit = new[] { 3, 3, 1, 2, 3 } });
            new GameObject("Mode Arcade").AddComponent<Siege>();
        }

        void Awake()
        {
            I = this;
            Best = PlayerPrefs.GetInt(BestKey, 0);
            var player = PlayerController.I;
            foreach (var part in new MonoBehaviour[] { player.GetComponent<PlayerCombat>(), player.GetComponent<PlayerBow>(), player.GetComponent<Fishing>(), player.GetComponent<Interactor>() })
                part.enabled = false;
            player.GetComponent<PlayerCombat>().Disarm();
            player.gameObject.AddComponent<Flight>();
            gameObject.AddComponent<SkyHud>();
            // The walls that end the world for walkers do not hold a flyer.
            foreach (var wall in FindObjectsByType<BoxCollider>())
                if (wall.gameObject.layer == Layers.Boundary) wall.enabled = false;
            // The people of Kawali have fled.
            foreach (var person in FindObjectsByType<Townsfolk>()) person.gameObject.SetActive(false);
            foreach (var person in FindObjectsByType<Npc>()) person.gameObject.SetActive(false);
        }

        IEnumerator Start()
        {
            WorldMemory.I.Burn();
            Cuaca.I.Set(act.weather, true);
            // Petruk stands until the screen is dark, long enough for his portrait.
            yield return Lift();
            StartCoroutine(Run());
        }

        // ---- The course of the battle ------------------------------------------------------

        IEnumerator Run()
        {
            yield return new WaitForSeconds(0.8f);
            Hud.I.Banner(Loc.T("MODE ARCADE", "ARCADE MODE"), Loc.T("Batu mengangkat Petruk. Kabut menyerang Kawali", "The stone lifts Petruk. The fog attacks Kawali"), Palette.Hijau);
            yield return new WaitForSeconds(3.4f);

            yield return Wave(1, Loc.T("Jatuhkan kawanan kalong kabut", "Bring down the fog bats"), "KKKKKKKK");
            yield return Wave(2, Loc.T("Habisi dukun dan pasukan jurig di darat", "Destroy the shamans and spirits on the ground"), "DJJKSDJBKKDJKKDB");
            yield return Anchors();

            yield return Travel(Sawal);
            yield return Wave(4, Loc.T("Lawan kesatria kabut di atas rimba", "Fight the fog warriors above the forest"), "SKSKKSRKSS");
            yield return Duel(5, Loc.T("Kalahkan Raja Kalong", "Defeat the Bat King"), () => Kalong.Spawn(new Vector3(90, 190, 500), true), 5000);

            yield return Travel(Segara);
            yield return Wave(6, Loc.T("Patahkan barisan kesatria merah", "Break the line of red warriors"), "SRKSRKRS");
            yield return Duel(7, Loc.T("Taklukkan Naga Segara Kidul", "Subdue the Serpent of the Southern Sea"), () => Naga.Spawn(new Vector3(0, Sea, -640)), 9000);
            StartCoroutine(Finish(true));
        }

        /// <summary>Rings of light lead over the country to the next act.</summary>
        IEnumerator Travel(Act next)
        {
            Travelling = true;
            foreach (var foe in foes.ToArray()) foe.Strike(9999, false);
            if (Lives < 3)
            {
                Lives++;
                Hud.I.Float(Loc.T("Satu nyawa kembali", "One life returns"), Palette.Hijau);
            }
            Objective = Loc.T($"Ikuti gelang cahaya ke {next.name}", $"Follow the rings of light to {next.name}");
            Hud.I.Banner(next.name, Loc.T("Ikuti gelang cahaya. Tahan Shift untuk melaju", "Follow the rings of light. Hold Shift to rush"), Palette.Gold);
            Audio.Play(Sfx.Sync, 0.6f);
            Cuaca.I.Set(next.weather);

            Vector3 from = PlayerController.I.transform.position, way = next.entrance - from;
            var side = Vector3.Cross(Vector3.up, way).normalized;
            int count = Mathf.Max(5, Mathf.RoundToInt(way.magnitude / 85));
            Vector3 On(float t)
            {
                var at = from + way * t + side * (Mathf.Sin(t * Mathf.PI * 3) * 34 * (1 - t));
                at.y = Mathf.Max(Mathf.Lerp(from.y, next.entrance.y, t), Ground(at).y + 24);
                return at;
            }
            for (int i = 1; i <= count; i++)
            {
                float t = i / (float)count;
                rings.Add(Gelang.Place(On(t), On(t) - On(t - 0.04f)));
            }
            int caught = 0;
            while (rings.Count > 0)
            {
                Progress = $"{count - rings.Count} / {count}";
                for (int i = 0; i < rings.Count; i++) rings[i].Light(i == 0);
                int crossed = PlayerController.I.Motion == Motion.Dead ? 0 : rings[0].Crossed(PlayerController.I.transform.position + Vector3.up);
                if (crossed != 0)
                {
                    entrance = rings[0].transform.position;
                    if (crossed > 0)
                    {
                        Reward(50 * ++caught, entrance);
                        Flight.I.Boost();
                        rings[0].Take();
                    }
                    else Destroy(rings[0].gameObject);
                    rings.RemoveAt(0);
                }
                yield return null;
            }
            act = next;
            entrance = next.entrance;
            Travelling = false;
            Relief();
            yield return new WaitForSeconds(1);
        }

        void Announce(int number, string goal)
        {
            Objective = goal;
            Hud.I.Banner(Loc.T($"GELOMBANG {number}", $"WAVE {number}"), goal, Palette.Gold);
            Audio.Play(Sfx.Alert);
        }

        /// <summary>One letter per enemy: K bat, S warrior, R red warrior, D shaman, J spirit, B brute.</summary>
        IEnumerator Wave(int number, string goal, string order)
        {
            Announce(number, goal);
            int crowd = order.Contains('R') ? Warriors : Crowd;
            for (int sent = 0; sent < order.Length || foes.Count > 0;)
            {
                if (sent < order.Length && foes.Count < crowd) Spawn(order[sent++]);
                int left = order.Length - sent + foes.Count;
                Progress = left > 0 ? $"{left} {Loc.T("musuh tersisa", "enemies left")}" : "";
                yield return new WaitForSeconds(0.3f);
            }
            Relief();
            yield return new WaitForSeconds(2.5f);
        }

        /// <summary>The stakes stand until they are cut; the fog keeps sending help meanwhile.</summary>
        IEnumerator Anchors()
        {
            Announce(3, Loc.T("Putuskan pasak kabut", "Sever the fog stakes"));
            foreach (var site in Sites)
            {
                var stake = Pasak.Raise(Clearing(site));
                stakes.Add(stake);
                stake.Severed += Cut;
                yield return new WaitForSeconds(0.5f);
            }
            while (stakes.Count > 0)
            {
                Progress = $"{Stakes - stakes.Count} / {Stakes}";
                if (foes.Count < 4 + Stakes - stakes.Count) Spawn(Random.value < 0.25f ? 'D' : 'K');
                yield return new WaitForSeconds(1.6f);
            }
            Relief();
            yield return new WaitForSeconds(3);
        }

        /// <summary>The nearest bare ground, away from houses and rocks.</summary>
        static Vector3 Clearing(Vector3 site)
        {
            const float Room = 6;
            for (int step = 0; step < 160; step++)
            {
                // A spiral with a step of about three metres.
                var at = site + Quaternion.Euler(0, step * 137.5f, 0) * Vector3.forward * (2.2f * Mathf.Sqrt(step));
                if (!Physics.CheckCapsule(at + Vector3.up * (Room + 1.5f), at + Vector3.up * 16, Room, Layers.World)) return Ground(at);
            }
            return Ground(site);
        }

        void Cut(Pasak stake)
        {
            stakes.Remove(stake);
            Reward(1000, stake.Core);
            Hud.I.Banner(Loc.T("PASAK PUTUS", "STAKE SEVERED"), $"{Stakes - stakes.Count} / {Stakes}", Palette.Kabut);
        }

        IEnumerator Duel(int number, string goal, Func<Penerbang> summon, int worth)
        {
            Announce(number, goal);
            Progress = "";
            Boss = summon();
            bool down = false;
            Boss.Died += boss =>
            {
                down = true;
                Reward(worth, boss.Core);
            };
            GameManager.I.SlowMotion(1.2f);
            CameraRig.I.Shake(0.8f);
            while (!down) yield return null;
            Boss = null;
            GameManager.I.SlowMotion(2, 0.35f);
            foreach (var foe in foes.ToArray()) foe.Strike(9999, false);
            yield return new WaitForSeconds(4);
        }

        IEnumerator Finish(bool won)
        {
            Won = won;
            Record = Score > Best;
            if (Record && !GameInput.Virtual)
            {
                PlayerPrefs.SetInt(BestKey, Score);
                PlayerPrefs.Save();
            }
            Best = Mathf.Max(Best, Score);
            if (won)
            {
                Hud.I.Banner(Loc.T("TATAR SUNDA SELAMAT", "THE SUNDA LAND IS SAFE"), "", Palette.Gold);
                Cuaca.I.Set(Langit.Cerah);
                WorldMemory.I.Calm();
                yield return new WaitForSecondsRealtime(5.5f);
            }
            GameManager.I.Set(GameState.Ended);
        }

        /// <summary>The player went down: another life, or the end of the round.</summary>
        public IEnumerator Fallen()
        {
            Lives--;
            chain = 0;
            yield return new WaitForSecondsRealtime(2.2f);
            if (Lives == 0)
            {
                StopAllCoroutines();
                yield return Finish(false);
                yield break;
            }
            yield return Lift();
        }

        /// <summary>Puts Petruk in the air at the last safe place behind a dark screen.</summary>
        IEnumerator Lift()
        {
            yield return Hud.I.Fade(1);
            Flight.I.Rise(entrance);
            var ahead = (Target ?? new Vector3(act.area.center.x, 0, act.area.center.y)) - entrance;
            CameraRig.I.Aim(Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, 8);
            yield return Hud.I.Fade(0);
        }

        // ---- Enemies -----------------------------------------------------------------------

        void Spawn(char kind)
        {
            var player = PlayerController.I.transform.position;
            if (kind is 'K' or 'S' or 'R')
            {
                // Out of the fog ahead of the player, high enough to clear the roofs.
                var at = player + Quaternion.Euler(0, CameraRig.I.Yaw + Random.Range(-70f, 70f), 0) * Vector3.forward * Random.Range(38f, 55f);
                at = Inside(at);
                at.y = Mathf.Max(player.y + Random.Range(-4f, 14f), Ground(at).y + 10);
                Penerbang flyer = kind == 'K' ? Kalong.Spawn(at, false) : Kesatria.Spawn(at, kind == 'R');
                int prize = kind switch { 'K' => 100, 'S' => 200, _ => 350 };
                foes.Add(flyer);
                flyer.Died += f => Lost(f, prize);
                return;
            }
            var (prefab, worth) = kind switch { 'D' => ("JurigDukun", 150), 'B' => ("JurigButa", 250), _ => ("JurigKabut", 80) };
            for (int tries = 0; tries < 12; tries++)
            {
                var near = Inside(player + Quaternion.Euler(0, Random.Range(0, 360), 0) * Vector3.forward * Random.Range(18f, 40f));
                near.y = 0;
                if (!NavMesh.SamplePosition(near, out var hit, 12, NavMesh.AllAreas)) continue;
                // The floor inside the city wall is walkable too, but no beam reaches an enemy in there.
                if (Physics.CheckCapsule(hit.position + Vector3.up * 0.7f, hit.position + Vector3.up * 1.6f, 0.4f, Layers.World)) continue;
                var enemy = Instantiate(GameAssets.Prefab(prefab), hit.position, Quaternion.identity).GetComponent<Enemy>();
                Vfx.Fog(hit.position + Vector3.up, Palette.Kabut);
                enemy.Notice();
                foes.Add(enemy);
                enemy.Died += e => Lost(e, worth);
                return;
            }
        }

        void Lost(IFoe foe, int worth)
        {
            foes.Remove(foe);
            Reward(worth, foe.Core);
            PlayerStats.I.AddEnergy(6);
        }

        void Reward(int points, Vector3 at)
        {
            chain = Time.time < chainUntil ? chain + 1 : 1;
            chainUntil = Time.time + ChainSeconds;
            Score += points * Chain;
            Hud.I.Number(at, points * Chain, true);
        }

        /// <summary>A breath between waves.</summary>
        static void Relief()
        {
            if (PlayerStats.I.Health > 0) PlayerStats.I.Heal(0.35f);
        }

        /// <summary>The king calls bats to his side.</summary>
        public void Call(int bats)
        {
            for (int i = 0; i < bats && foes.Count < Crowd; i++) Spawn('K');
        }

        /// <summary>Bats take turns, so that the sky never fills with bolts.</summary>
        public bool MayAttack()
        {
            if (Time.time < nextAttack || PlayerController.I.Motion == Motion.Dead) return false;
            nextAttack = Time.time + 0.55f;
            return true;
        }

        /// <summary>What the marker and the compass point at: the next ring, the boss, the nearest stake, or a foe out of reach.</summary>
        public Vector3? Target
        {
            get
            {
                if (rings.Count > 0) return rings[0].transform.position;
                if (Boss) return Boss.Core;
                var from = PlayerController.I.transform.position;
                Vector3? best = null;
                float nearest = float.MaxValue;
                foreach (var foe in stakes.Count > 0 ? stakes : (IEnumerable<IFoe>)foes)
                {
                    float d = Vector3.Distance(foe.Core, from);
                    if (d >= nearest) continue;
                    nearest = d;
                    best = foe.Core;
                }
                return best;
            }
        }

        // ---- The arena ---------------------------------------------------------------------

        Vector3 Inside(Vector3 at) => new(Mathf.Clamp(at.x, act.area.xMin, act.area.xMax), at.y, Mathf.Clamp(at.z, act.area.yMin, act.area.yMax));

        /// <summary>The highest surface below the sky at this place: a roof, a tree, the ground or the sea.</summary>
        public static Vector3 Ground(Vector3 at)
        {
            float y = Physics.Raycast(new Vector3(at.x, 460, at.z), Vector3.down, out var hit, 520, Layers.World) ? hit.point.y : 0;
            return new Vector3(at.x, at.z < Shore ? Mathf.Max(y, Sea) : y, at.z);
        }

        /// <summary>This place lies on open water.</summary>
        public static bool OverSea(Vector3 at) => at.z < Shore && Ground(at).y <= Sea;

        /// <summary>Turns a flight back at the edges of the arena.</summary>
        public Vector3 Contain(Vector3 at, Vector3 velocity)
        {
            // On the way to the next act only the sea and the far mountains stop him.
            var back = Travelling ? Vector3.zero : Inside(at) - at;
            back.y = Mathf.Min(0, (Travelling ? 280 : act.ceiling) - at.y);
            float crest = Sea + 1 + 1.8f * Laut.Swell;
            if (at.z < Shore && at.y < crest) back.y = crest - at.y;
            for (int axis = 0; axis < 3; axis++)
                if (back[axis] * velocity[axis] < 0)
                    velocity[axis] = back[axis] * 2;
            return velocity;
        }
    }
}
