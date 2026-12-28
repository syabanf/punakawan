using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Akik
{
    /// <summary>The main story as an ordered list of steps. The save file stores the current index.</summary>
    public class QuestLine : MonoBehaviour
    {
        public static QuestLine I { get; private set; }

        class Step
        {
            public Text2 text;
            public string talk, sync, zone;
            public Line[] lines, reward;
            /// <summary>A step with a boss: what is said before and after the fight, and what is filmed at its end.</summary>
            public Line[] intro, after;
            public Func<IEnumerator> film;
            public int unlock = -1;
        }

        static readonly Step[] Steps =
        {
            new() { text = new("Temui Ki Wira", "Meet Ki Wira"), talk = "KiWira", lines = Story.Opening },
            new() { text = new("Usir jurig dari huma. Mengendap di alang-alang (C), lalu sirep (F)", "Drive the spirits from the fields. Sneak through tall grass (C), then strike (F)"), zone = "Huma" },
            new() { text = new("Kembali ke Ki Wira", "Return to Ki Wira"), talk = "KiWira", lines = Story.AfterFields },
            new() { text = new("Panjat ranggon di huma dan sinkronkan", "Climb the watch platform in the fields and synchronise"), sync = "Huma" },
            new() { text = new("Bebaskan gerbang Kawali. Panah penjaga dari jauh", "Free the gate of Kawali. Shoot its guards from afar"), zone = "Parigi", unlock = 2, reward = Story.GotRings },
            new() { text = new("Panjat menara di dalam kuta dan sinkronkan", "Climb the tower inside the wall and synchronise"), sync = "Parigi" },
            new() { text = new("Bersihkan buruan di bawah caringin", "Clear the yard under the banyan"), zone = "Buruan", unlock = 3, reward = Story.GotStaff },
            new() { text = new("Temui Empu Sarga, pandai besi di pasar", "Meet Empu Sarga, the smith at the market"), talk = "Empu", lines = Story.Smith },
            new() { text = new("Bebaskan keraton Surawisesa. Bersiul (G) untuk memancing penjaga", "Free the Surawisesa palace. Whistle (G) to lure the guards"), zone = "Surawisesa" },
            new() { text = new("Menghadap Prabu Niskala Wastu Kancana", "Speak with Prabu Niskala Wastu Kancana"), talk = "Prabu", lines = Story.Audience, unlock = 1, reward = Story.GotGolok },
            new() { text = new("Panjat atap Surawisesa dan sinkronkan", "Climb the roof of Surawisesa and synchronise"), sync = "Surawisesa" },
            new() { text = new("Masuki rimba lewat gerbang barat dan usir penunggunya", "Enter the forest through the west gate and drive out its spirits"), zone = "Rimba" },
            new() { text = new("Panjat ranggon di rimba dan sinkronkan", "Climb the watch platform in the forest and synchronise"), sync = "Rimba" },
            new() { text = new("Masuki Gua Akik dan rebut kembali batu induknya", "Enter Gua Akik and win back its mother stone"), zone = "Gua", reward = Story.MotherStone },
            new() { text = new("Seberangi situ, panjat andang di Candi Cangkuang", "Cross the lake and climb the platform at Candi Cangkuang"), sync = "Cangkuang" },
            new() { text = new("Hadapi Sang Kabut Lupa di Astana Gede", "Face the Forgetting Fog at Astana Gede"), zone = "Astana", intro = Story.BossIntro, after = Story.Ending, film = Scenes.Ending },

            new() { text = new("Kembali menghadap Prabu Niskala di Surawisesa", "Return to Prabu Niskala at Surawisesa"), talk = "Prabu", lines = Story.EastwardFog },
            new() { text = new("Lewat gerbang timur ke Lembur Pasir, temui Ambu Rukmi", "Take the east gate to Lembur Pasir and meet Ambu Rukmi"), talk = "Rukmi", lines = Story.Weaver },
            new() { text = new("Lindungi Lembur Pasir dari orang-orang senapati", "Defend Lembur Pasir from the captain's men"), zone = "Pasir", reward = Story.VillageSafe },
            new() { text = new("Telusuri Ci Tanduy ke hulu dan bebaskan maung di curug", "Follow Ci Tanduy upstream and free the tigers at the waterfall"), zone = "Curug", reward = Story.TigersFreed },
            new() { text = new("Naik ke puncak curug lewat jalan barat dan sinkronkan", "Take the western path to the top of the waterfall and synchronise"), sync = "Curug" },
            new() { text = new("Seberangi sasak ke Karang Kamulyan, temui Aki Balangan", "Cross the bamboo bridge to Karang Kamulyan and meet Aki Balangan"), talk = "Balangan", lines = Story.Keeper },
            new() { text = new("Rebut Panyabungan Hayam di Karang Kamulyan", "Win back the cockfighting ground at Karang Kamulyan"), zone = "Karang", reward = Story.GroundWon },
            new() { text = new("Panjat ranggon di Karang Kamulyan dan sinkronkan", "Climb the watch platform at Karang Kamulyan and synchronise"), sync = "Karang" },
            new() { text = new("Susul Senapati Tanpa Nama ke kawah", "Follow the Nameless Captain to the crater"), zone = "Kawah", intro = Story.CaptainIntro, after = Story.NamesSpoken, film = Scenes.Dawn },
        };

        /// <summary>The step in which the king is free to talk.</summary>
        public const int PalaceFreed = 9;

        /// <summary>The step count of a finished story.</summary>
        public static int Length => Steps.Length;

        static readonly Text2 FreeRoam = new("Galuh sudah ingat. Jelajahi negerinya dan cari serpihan akik.", "Galuh remembers. Roam the land and look for akik shards.");

        public event Action Started;
        public bool Finished => SaveSystem.Data.quest >= Steps.Length;
        public string Objective => Siege.On ? Siege.I.Objective : Finished ? FreeRoam : Now.text;
        public EncounterZone ActiveZone { get; private set; }

        Step Now => Steps[SaveSystem.Data.quest];

        void Awake() => I = this;

        /// <summary>Where the marker points, or null in free roam.</summary>
        public Vector3? Target
        {
            get
            {
                if (Siege.On) return Siege.I.Target;
                if (Finished) return null;
                if (Now.talk != null) return Find<Npc>(n => n.id == Now.talk).transform.position + Vector3.up * 2.3f;
                if (Now.sync != null) return Find<Viewpoint>(v => v.id == Now.sync).transform.position + Vector3.up;
                return (ActiveZone ? ActiveZone : EncounterZone.Find(Now.zone)).Marker(PlayerController.I.transform.position);
            }
        }

        static T Find<T>(Predicate<T> match) where T : Interactable
        {
            foreach (var item in Interactable.All)
                if (item is T t && match(t))
                    return t;
            throw new InvalidOperationException($"The scene has no matching {typeof(T).Name}");
        }

        public void Begin()
        {
            WorldMemory.I.ShowSaved();
            Started?.Invoke();
            EncounterZone.StartAmbient();
            if (SaveSystem.Data.quest > 0) PlayerController.I.SetCheckpoint(SaveSystem.Data.checkpoint);
            PlayerController.I.Respawn();
            CameraRig.I.Aim(PlayerController.I.transform.eulerAngles.y, 12);
            Enter();
            if (SaveSystem.Data.quest == 0) StartCoroutine(Scenes.Opening());
        }

        void Enter()
        {
            ActiveZone = null;
            if (Finished) return;
            if (Now.sync != null && SaveSystem.Data.synced.Contains(Now.sync))
            {
                Advance();
                return;
            }
            if (Now.zone == null) return;
            ActiveZone = EncounterZone.Find(Now.zone);
            if (Now.intro != null) StartCoroutine(MeetBoss());
            else ActiveZone.Begin(() => StartCoroutine(Cleared()));
        }

        void Advance()
        {
            var player = PlayerController.I.transform.position;
            SaveSystem.Data.quest++;
            SaveSystem.Data.checkpoint = player;
            PlayerController.I.SetCheckpoint(player);
            SaveSystem.Write();
            Audio.Play(Sfx.Level, 0.5f);
            Enter();
        }

        public void Talk(string id)
        {
            StartCoroutine(Conversation());

            IEnumerator Conversation()
            {
                bool quest = !Finished && Now.talk == id;
                var lines = id == "Entin" ? Story.GingerBrew : id == "Darma" ? Story.Fishing : id == "Pitar" ? Story.PitarHome : quest ? Now.lines : Story.Hint(id, Objective);
                GameManager.I.Set(GameState.Dialogue);
                yield return DialogueBox.I.Show(id, lines);
                GameManager.I.Set(GameState.Playing);
                if (id == "Entin")
                {
                    SaveSystem.Data.flasks = PlayerStats.FlaskCapacity;
                    SaveSystem.Data.arrows = PlayerBow.MaxArrows;
                    PlayerStats.I.Heal(1);
                    int paid = PlayerStats.SellProvisions();
                    if (paid > 0)
                    {
                        yield return Say(Story.Trade);
                        PlayerStats.I.AddShards(paid);
                    }
                    else Hud.I.Float(Loc.T("Cai jahe dan anak panah terisi penuh", "Ginger brew and arrows refilled"), Palette.Pancawarna);
                }
                if (!quest) yield break;
                yield return Grant(Now);
                Advance();
            }
        }

        public void Synced(string id)
        {
            if (!Finished && Now.sync == id) Advance();
        }

        IEnumerator Cleared()
        {
            var done = Now;
            GameManager.I.SlowMotion(1, 0.35f);
            CameraRig.I.Finish(1.2f);
            bool silent = ActiveZone.Silent;
            Hud.I.Banner(silent ? Loc.T("SENYAP", "UNSEEN") : Loc.T("KABUT TERUSIR", "FOG LIFTED"),
                silent ? Loc.T("Tak seorang pun menyadarimu. +5 serpihan", "No one noticed you. +5 shards") : done.text, Palette.Hijau);
            yield return new WaitForSeconds(2.2f);
            yield return Grant(done);
            PlayerStats.I.AddShards(silent ? 8 : 3);
            Advance();
        }

        /// <summary>Hands over what a step promises: a weapon, or a find that the story comments on.</summary>
        static IEnumerator Grant(Step step)
        {
            if (step.unlock < 0)
            {
                if (step.reward == null) yield break;
                Audio.Play(Sfx.Sync);
                PlayerStats.I.AddShards(12);
                PlayerStats.I.Refill();
                yield return Say(step.reward);
                yield break;
            }
            var weapon = Weapons.All[step.unlock];
            SaveSystem.Data.unlocked[step.unlock] = true;
            Audio.Play(Sfx.Sync);
            PlayerController.I.GetComponent<PlayerCombat>().Equip(step.unlock);
            Hud.I.Banner(weapon.name.ToString().ToUpperInvariant(), weapon.stone, weapon.color);
            yield return Say(step.reward);
        }

        static IEnumerator Say(Line[] lines)
        {
            GameManager.I.Set(GameState.Dialogue);
            yield return DialogueBox.I.Show("", lines);
            GameManager.I.Set(GameState.Playing);
        }

        IEnumerator MeetBoss()
        {
            var arena = ActiveZone.transform.position;
            while ((PlayerController.I.transform.position - arena).magnitude > 24 || !GameManager.Playing) yield return null;
            ActiveZone.Begin(() => StartCoroutine(Win()));
            yield return new WaitForSeconds(0.4f);
            yield return Scenes.Boss(ActiveZone.Boss);
            yield return Say(Now.intro);
            ActiveZone.Boss.Notice();
        }

        /// <summary>Brings everyone who speaks to stand in front of Petruk. Returns where they came from.</summary>
        static List<(Npc npc, Vector3 home, Quaternion facing)> Gather(Line[] lines, Vector3 raka)
        {
            var homes = new List<(Npc npc, Vector3 home, Quaternion facing)>();
            foreach (var item in Interactable.All)
            {
                if (item is not Npc npc || !Array.Exists(lines, line => line.who == npc.id)) continue;
                homes.Add((npc, npc.transform.position, npc.transform.rotation));
                var away = Quaternion.Euler(0, homes.Count switch { 1 => -4, 2 => 52, _ => -34 }, 0) * Vector3.forward;
                if (NavMesh.SamplePosition(raka + away * 2.6f, out var ground, 3, NavMesh.AllAreas)) npc.transform.position = ground.position;
                npc.transform.rotation = Quaternion.LookRotation(-away);
            }
            return homes;
        }

        IEnumerator Win()
        {
            var done = Now;
            GameManager.I.SlowMotion(2.5f, 0.25f);
            Audio.Play(Sfx.Sync);
            yield return new WaitForSecondsRealtime(3.5f);
            yield return Hud.I.Fade(1);
            // From here to the end of the film nobody can be spoken to: a second conversation would block this one.
            GameManager.I.Set(GameState.Dialogue);
            PlayerStats.I.AddShards(8);
            var player = PlayerController.I;
            player.Teleport(ActiveZone.transform.position);
            player.FaceNow(Vector3.forward);
            CameraRig.I.Aim(24, 5);
            Advance();
            var homes = Gather(done.after, player.transform.position);
            yield return Hud.I.Fade(0);
            yield return Say(done.after);
            foreach (var (npc, home, facing) in homes) npc.transform.SetPositionAndRotation(home, facing);
            yield return done.film();
            GameManager.I.Set(Finished ? GameState.Ended : GameState.Playing);
        }
    }
}
