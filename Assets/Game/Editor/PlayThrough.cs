using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace Akik.EditorTools
{
    /// <summary>
    /// An automated player. It presses the same virtual buttons a person would and plays the story from start to end,
    /// logging each step to Logs/playthrough.txt. Use it after changing the world, movement or combat.
    /// </summary>
    public static class PlayThrough
    {
        const string LogPath = "Logs/playthrough.txt";
        static IEnumerator run;
        static float started;
        static int lastFrame;
        static float nextPress, aimSince, blindUntil;

        static PlayerController Player => PlayerController.I;
        static Vector3 At => Player.transform.position;

        [MenuItem("Akik/Play-through test")]
        public static void Begin() => Begin(0);

        /// <summary>Call in Play mode. A first step above 0 skips earlier story and unlocks what it would have given.</summary>
        public static void Begin(int firstStep) => Begin(firstStep, Story());

        /// <summary>Call in Play mode. Fishes at every spot and hunts one animal of each kind.</summary>
        [MenuItem("Akik/Hunting and fishing test")]
        public static void BeginWild() => Begin(4, Wild());

        /// <summary>Call in Play mode. Flies through the sky mode until it is won or lost.</summary>
        [MenuItem("Akik/Mode Arcade test")]
        public static void BeginSiege()
        {
            Prepare(Skies());
            GameManager.I.BeginSiege();
        }

        static void Prepare(IEnumerator script)
        {
            File.WriteAllText(LogPath, "");
            nextPress = aimSince = blindUntil = 0;
            GameInput.Virtual = true;
            GameManager.TestSpeed = 3;
            run = script;
            started = Time.realtimeSinceStartup;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        static void Begin(int firstStep, IEnumerator script)
        {
            Prepare(script);
            GameManager.I.Begin(false);
            if (firstStep > 0)
            {
                var data = SaveSystem.Data;
                data.quest = firstStep;
                data.level = 1 + firstStep / 2;
                for (int i = 0; i < 4; i++) data.unlocked[i] = true;
                data.checkpoint = At;
                PlayerStats.I.Refill();
                QuestLine.I.Begin();
            }
        }

        static void Tick()
        {
            if (!Application.isPlaying)
            {
                EditorApplication.update -= Tick;
                return;
            }
            if (Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            if (GameManager.I.State == GameState.Cutscene)
            {
                GameInput.VirtualMove = Vector2.zero;
                return;
            }
            if (GameManager.I.State == GameState.Dialogue)
            {
                GameInput.VirtualMove = Vector2.zero;
                Press(Act.Submit, 0.15f);
                return;
            }
            GameInput.VirtualPresses.Remove(Act.Submit);
            if (run.MoveNext()) return;
            EditorApplication.update -= Tick;
            GameInput.VirtualMove = Vector2.zero;
        }

        static void Say(string text) => File.AppendAllText(LogPath, $"{Time.realtimeSinceStartup - started,6:0.0}  {text}\n");

        static void Press(Act act, float every)
        {
            if (Time.unscaledTime < nextPress) return;
            nextPress = Time.unscaledTime + every;
            GameInput.VirtualPresses.Add(act);
        }

        static IEnumerator Story()
        {
            var quest = QuestLine.I;
            while (!quest.Finished)
            {
                int step = SaveSystem.Data.quest;
                // Shards are there to be spent: the weapon in hand first, then health.
                while (PlayerStats.BuyWeaponRank(Player.GetComponent<PlayerCombat>().Slot)) { }
                while (PlayerStats.I.BuyVitality()) { }
                Say($"step {step}: {(string)quest.Objective}  health {PlayerStats.I.Health:0}/{PlayerStats.I.MaxHealth:0} level {SaveSystem.Data.level}");
                float begin = Time.time;
                bool climbing = false;
                while (!quest.Finished && SaveSystem.Data.quest == step)
                {
                    if (Time.time - begin > 150)
                    {
                        Say($"STUCK at {At} motion {Player.Motion}, goal {quest.Target}");
                        yield break;
                    }
                    if (Player.Motion == Motion.Dead)
                    {
                        Say($"died at {At}");
                        while (Player.Motion == Motion.Dead) yield return null;
                    }
                    if (quest.Target is { } below && At.y - below.y > 4 && At.y - Ground(At) > 4) Descend(below);
                    else if (EnemyDirector.I.InCombat) Fight();
                    else if (Prey() is { } prey) Hunt(prey);
                    else if (quest.Target is { } goal) climbing = Approach(goal, climbing);
                    yield return null;
                }
                Say($"   done in {Time.time - begin:0} s");
            }
            float won = Time.time;
            while (GameManager.I.State != GameState.Ended && Time.time - won < 60) yield return null;
            Say(GameManager.I.State == GameState.Ended ? "STORY COMPLETE" : "STUCK before the closing screen");
        }

        static IEnumerator Skies()
        {
            while (!Flight.I) yield return null;
            string goal = "";
            int lives = 0;
            float side = 1;
            while (GameManager.I.State != GameState.Ended)
            {
                var siege = Siege.I;
                if (siege.Objective != goal || siege.Lives != lives)
                {
                    (goal, lives) = (siege.Objective, siege.Lives);
                    Say($"{goal}  lives {lives} health {PlayerStats.I.Health:0} score {siege.Score}");
                }
                if (Time.realtimeSinceStartup - started > 600)
                {
                    Say($"STUCK at {At} motion {Player.Motion}, {siege.Progress}, foes {EnemyDirector.I.Foes.Count}, target {siege.Target}");
                    yield break;
                }
                if (Player.Motion == Motion.Fly && siege.Target is { } foe)
                {
                    var eye = Camera.main.transform.position;
                    var look = Quaternion.LookRotation(foe - eye).eulerAngles;
                    CameraRig.I.Aim(look.y, Mathf.DeltaAngle(0, look.x));
                    float gap = Vector3.Distance(foe, At);
                    if (Random.value < 0.3f * Time.deltaTime) side = -side;
                    if (siege.Travelling)
                    {
                        GameInput.VirtualMove = Vector2.up;
                        GameInput.VirtualSprint = true;
                        GameInput.VirtualHold = false;
                        GameInput.VirtualRise = 0;
                        yield return null;
                        continue;
                    }
                    GameInput.VirtualMove = new Vector2(side * 0.7f, gap > 26 ? 1 : gap < 14 ? -0.7f : 0);
                    GameInput.VirtualSprint = gap > 45;
                    GameInput.VirtualRise = At.y < Siege.Ground(At).y + 8 ? 1 : 0;
                    GameInput.VirtualHold = gap < 60;
                    float dice = Random.value;
                    if (PlayerStats.I.Energy > 60) Press(dice < 0.3f ? Act.Power : dice < 0.75f ? Act.Heavy : dice < 0.9f ? Act.Dodge : Act.Counter, 1.2f);
                    if (PlayerStats.I.Health < 60) Press(Act.Heal, 0.5f);
                }
                yield return null;
            }
            GameInput.VirtualHold = false;
            GameInput.VirtualRise = 0;
            Say($"SIEGE {(Siege.I.Won ? "WON" : "LOST")}  lives {Siege.I.Lives} score {Siege.I.Score}");
        }

        static IEnumerator Wild()
        {
            var fishing = Player.GetComponent<Fishing>();
            int stuck = 0;
            foreach (var spot in Object.FindObjectsByType<FishingSpot>(FindObjectsInactive.Exclude))
            {
                Put(spot.transform.position);
                float begin = Time.time;
                int before = Caught;
                var phase = FishingPhase.None;
                while (Caught == before && Time.time - begin < 90)
                {
                    if (EnemyDirector.I.InCombat) Fight();
                    else if (Vector3.Distance(At, spot.transform.position) > 2) Put(spot.transform.position);
                    else
                    {
                        GameInput.VirtualMove = Vector2.zero;
                        if (fishing.Phase != phase) Say($"   {spot.name}: {phase = fishing.Phase}");
                        if (phase == FishingPhase.None && Player.Motion == Motion.Ground) Press(Act.Interact, 1);
                        if (phase == FishingPhase.Bite) Press(Act.Attack, 0.3f);
                        GameInput.VirtualHold = phase == FishingPhase.Reel && fishing.Tension < (fishing.Surging ? 0.35f : 0.7f);
                    }
                    yield return null;
                }
                GameInput.VirtualHold = false;
                if (Caught == before) stuck++;
                Say($"{spot.name}: {(Caught > before ? "caught" : "STUCK")} after {Time.time - begin:0} s, record {string.Join(" / ", SaveSystem.Data.record)}");
                while (fishing.Busy) yield return null;
            }

            foreach (string kind in new[] { "Rusa", "Mencek", "Meri", "Bagong" })
            {
                int before = SaveSystem.Data.hunted;
                float begin = Time.time;
                Animal prey = null;
                while (SaveSystem.Data.hunted == before && Time.time - begin < 90)
                {
                    yield return null;
                    if (EnemyDirector.I.InCombat)
                    {
                        Fight();
                        continue;
                    }
                    if (!prey || prey.Dead && !prey.Available)
                    {
                        prey = System.Array.Find(Object.FindObjectsByType<Animal>(FindObjectsInactive.Exclude), a => !a.Dead && a.Species == kind);
                        if (!prey) break;
                        Put(prey.transform.position - prey.transform.forward * 20);
                        SaveSystem.Data.arrows = PlayerBow.MaxArrows;
                        Say($"   {kind} at {prey.transform.position}");
                    }
                    Stalk(prey);
                }
                GameInput.VirtualAim = false;
                bool done = SaveSystem.Data.hunted > before;
                if (!done) stuck++;
                Say($"{kind}: {(done ? "skinned" : "STUCK")} after {Time.time - begin:0} s, health {PlayerStats.I.Health:0}");
            }
            Say(stuck == 0 ? "WILD COMPLETE" : $"STUCK {stuck} times");
        }

        static int Caught => System.Linq.Enumerable.Sum(SaveSystem.Data.fish);

        static void Put(Vector3 near)
        {
            if (NavMesh.SamplePosition(near, out var spot, 12, NavMesh.AllAreas)) near = spot.position;
            Player.Teleport(near + Vector3.up * 0.1f);
        }

        static void Stalk(Animal prey)
        {
            float d = Vector3.Distance(prey.transform.position, At);
            bool clear = !prey.Dead && d < 32 && !Physics.Linecast(At + Vector3.up * (Player.Crouching ? 0.9f : 1.5f), prey.Chest, Layers.World);
            // The boar is met with the blade, unless it runs.
            if (prey.Species == "Bagong" && !prey.Dead && d < 14)
            {
                Head(prey.transform.position, d > 5);
                if (d < 2.4f) Press(Act.Attack, 0.25f);
                if (d < 1) GameInput.VirtualMove = Vector2.zero;
                return;
            }
            bool calm = !prey.Dead && prey.Velocity.magnitude < 3;
            if (Player.Crouching != calm) Press(Act.Crouch, 0.5f);
            GameInput.VirtualAim = clear;
            if (clear)
            {
                GameInput.VirtualMove = Vector2.zero;
                var way = prey.Chest - Camera.main.transform.position;
                CameraRig.I.Aim(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg);
                var bow = Player.GetComponent<PlayerBow>();
                if (bow.Draw < 1 || !bow.OnTarget || Time.unscaledTime < nextPress) return;
                Say($"   arrow, {d:0} m, health {prey.Health:0}");
                Press(Act.Attack, 0.3f);
                return;
            }
            if (prey.Dead && d < 2)
            {
                GameInput.VirtualMove = Vector2.zero;
                Press(Act.Interact, 0.4f);
                return;
            }
            Walk(prey.transform.position);
            GameInput.VirtualSprint = !calm;
        }

        static void Head(Vector3 to, bool sprint)
        {
            var d = to - At;
            CameraRig.I.Aim(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 12);
            GameInput.VirtualMove = Vector2.up;
            GameInput.VirtualAim = false;
            GameInput.VirtualSprint = sprint;
        }

        static bool Approach(Vector3 goal, bool climbing)
        {
            var flat = goal - At;
            float height = flat.y;
            flat.y = 0;
            if (flat.magnitude < 1.9f && Mathf.Abs(height) < 2.6f)
            {
                GameInput.VirtualMove = Vector2.zero;
                if (Player.Motion == Motion.Ground) Press(Act.Interact, 0.4f);
                return climbing;
            }
            // Roofs: walk to the wall below, then keep pushing at it.
            bool high = goal.y - Ground(goal) > 5;
            if (high && flat.magnitude < (climbing ? 14 : 9))
            {
                // Eaves reach out over the wall, so once past the perch keep pushing at the building behind it.
                var into = IntoBuilding();
                bool past = flat.magnitude < 1.5f || Vector3.Dot(flat, into) < 0;
                Head(past && Physics.Raycast(At + Vector3.up, into, 6, Layers.World) ? At + into : goal, true);
                if (Player.Motion == Motion.Ground) Press(Act.Jump, 0.8f);
                return true;
            }
            Walk(goal);
            return false;
        }

        /// <summary>Leaps into the hay when standing on a synchronised perch, otherwise walks off the edge.</summary>
        static void Descend(Vector3 goal)
        {
            GameInput.VirtualMove = Vector2.zero;
            if (Player.Motion == Motion.Climb) Press(Act.Crouch, 0.3f);
            if (Player.Motion != Motion.Ground) return;
            if (Player.GetComponent<Interactor>().Prompt != null) Press(Act.Interact, 0.4f);
            else Head(goal, false);
        }

        static Vector3 IntoBuilding()
        {
            foreach (var item in Interactable.All)
                if (item is Viewpoint v && (v.transform.position - At).magnitude < 40)
                {
                    var d = v.transform.position - v.hay.position;
                    d.y = 0;
                    return d;
                }
            return Player.transform.forward;
        }

        static readonly Vector3[] Crossings = { new(-160, 2, 48), new(-100, 2, 7), new(100, 2, 7), new(206, 2, 7) };

        /// <summary>Height of the bare terrain at a place.</summary>
        static float Ground(Vector3 at)
        {
            foreach (var land in Terrain.activeTerrains)
            {
                var corner = at - land.transform.position;
                var size = land.terrainData.size;
                if (land.name.StartsWith("Tanah") && corner.x >= 0 && corner.z >= 0 && corner.x <= size.x && corner.z <= size.z) return land.SampleHeight(at) + land.transform.position.y;
            }
            return 0;
        }

        static void Walk(Vector3 goal)
        {
            // One path search does not reach across the whole map, so the bridges and the city gates serve as waypoints: the nearest one on the way.
            if (Mathf.Abs(goal.x - At.x) > 45)
            {
                float nearest = float.MaxValue;
                var end = goal;
                foreach (var way in Crossings)
                {
                    float off = Mathf.Abs(At.x - way.x);
                    if ((At.x - way.x) * (end.x - way.x) >= 0 || off < 4 || off > nearest) continue;
                    nearest = off;
                    goal = way;
                }
            }
            // Roofs and platforms are reached from the ground below them; in the cave the goal lies under the hill.
            goal.y = Mathf.Min(Ground(goal), Mathf.Max(goal.y - 2, 0)) + 0.2f;
            var path = new NavMeshPath();
            if (NavMesh.SamplePosition(At, out var from, 3, NavMesh.AllAreas) && NavMesh.SamplePosition(goal, out var to, 12, NavMesh.AllAreas)
                && NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) && path.corners.Length > 1)
                Head((path.corners[1] - At).magnitude < 0.6f && path.corners.Length > 2 ? path.corners[2] : path.corners[1], true);
            else Head(goal, true);
        }

        /// <summary>The closest enemy that has noticed nothing yet.</summary>
        static Enemy Prey()
        {
            Enemy best = null;
            foreach (var e in EnemyDirector.I.Within(At, 30))
                if (e.CanBeAssassinated && (!best || (e.transform.position - At).sqrMagnitude < (best.transform.position - At).sqrMagnitude)) best = e;
            return best;
        }

        /// <summary>Shoots with a clear line, otherwise sneaks up from behind.</summary>
        static void Hunt(Enemy prey)
        {
            Vector3 head = prey.Head;
            bool clear = PlayerBow.Learned && SaveSystem.Data.arrows > 0 && !Physics.Linecast(At + Vector3.up * 1.5f, head, Layers.World);
            // The camera beside the shoulder can be blocked where the chest is not: move on and try again later.
            clear &= Time.time > blindUntil;
            if (!clear || !GameInput.VirtualAim) aimSince = Time.time;
            else if (Time.time - aimSince > 4) blindUntil = Time.time + 3;
            GameInput.VirtualAim = clear;
            if (clear)
            {
                GameInput.VirtualMove = Vector2.zero;
                var d = head - Camera.main.transform.position;
                CameraRig.I.Aim(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
                var bow = Player.GetComponent<PlayerBow>();
                if (bow.Draw >= 1 && bow.OnTarget) Loosed(prey);
                return;
            }
            if (!Player.Crouching) Press(Act.Crouch, 0.5f);
            if (Player.GetComponent<Interactor>().Prompt != null && Vector3.Distance(prey.transform.position, At) < 4)
            {
                Say($"   sneak kill on {prey.name}, hidden {Player.Hidden}");
                Press(Act.Interact, 0.4f);
                return;
            }
            Walk(prey.transform.position - prey.transform.forward * 1.5f);
            GameInput.VirtualSprint = false;
        }

        static void Loosed(Enemy prey)
        {
            if (Time.unscaledTime < nextPress) return;
            Say($"   arrow at {prey.name}, {Vector3.Distance(prey.transform.position, At):0} m, {SaveSystem.Data.arrows} left");
            Press(Act.Attack, 0.3f);
            aimSince = Time.time;
        }

        static void Fight()
        {
            GameInput.VirtualAim = false;
            if (Player.Crouching) Press(Act.Crouch, 0.5f);
            Enemy target = null;
            float near = 40;
            foreach (var e in EnemyDirector.I.Alive())
            {
                float d = Vector3.Distance(e.transform.position, At);
                if (!e.Aware || d > near) continue;
                near = d;
                target = e;
            }
            if (!target) return;
            var stats = PlayerStats.I;
            if (stats.Health < stats.MaxHealth * 0.4f && SaveSystem.Data.flasks > 0) Press(Act.Heal, 0.3f);
            else if (EnemyDirector.I.Alive().Exists(e => e.StrikesIn is > 0 and < 0.22f && Vector3.Distance(e.transform.position, At) < 9)) Press(Act.Dodge, 0.12f);
            else if (EnemyDirector.I.Threat(At)) Press(Act.Counter, 0.12f);
            else if (stats.Energy >= Weapons.PowerCost + 10 && near < 5) Press(Act.Power, 0.5f);
            if (near > 4)
            {
                if (near > 8) Walk(target.transform.position);
                else Head(target.transform.position, true);
                return;
            }
            Head(target.transform.position, false);
            // Now and then a jump into a plunging blow, or a charged one.
            GameInput.VirtualHold = Time.time % 12 < 3;
            if (Time.time % 12 > 10.5f && Player.Motion == Motion.Ground) Press(Act.Jump, 0.3f);
            Press(target.Kind == EnemyKind.Brute && !target.Open ? Act.Heavy : Act.Attack, 0.22f);
        }
    }
}
