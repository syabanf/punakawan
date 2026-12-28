using System;
using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>A fight: waves of spirits around a point. Quest zones wait for the story, patrol zones start on their own.</summary>
    public class EncounterZone : MonoBehaviour
    {
        [Serializable]
        public struct Spawn
        {
            public string prefab;
            public Vector3 at;
            public int wave;
            public Vector3[] patrol;
        }

        public string id;
        public bool ambient;
        /// <summary>Later waves arrive already hunting the player.</summary>
        public List<Spawn> spawns = new();

        static readonly List<EncounterZone> all = new();
        readonly List<Enemy> alive = new();
        Action cleared;
        int wave;

        public bool Running { get; private set; }
        /// <summary>True while no enemy of this fight has noticed the player.</summary>
        public bool Silent { get; private set; }
        public int Left => alive.Count;
        public bool Engaged => alive.Exists(e => e.Aware);
        public Enemy Boss => alive.Find(e => e.Kind == EnemyKind.Boss);

        /// <summary>The centre of the fight, or the nearest spirit once the player is there. A spirit that strayed far is still shown.</summary>
        public Vector3 Marker(Vector3 player)
        {
            var best = transform.position;
            float nearest = Vector3.Distance(best, player) < 20 ? float.MaxValue : 35;
            foreach (var e in alive)
            {
                float d = Vector3.Distance(e.transform.position, player);
                if (d >= nearest) continue;
                nearest = d;
                best = e.transform.position;
            }
            return best + Vector3.up * 2.3f;
        }

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        public static EncounterZone Find(string id) => all.Find(z => z.id == id);

        public static void StartAmbient()
        {
            foreach (var z in all)
                if (z.ambient && !z.Running)
                    z.Begin(null);
        }

        /// <summary>After a defeat, fights that had started begin again from their first wave.</summary>
        public static void ResetEngaged()
        {
            foreach (var z in all)
            {
                if (!z.Running || !z.Engaged && z.wave == 0) continue;
                foreach (var e in z.alive) Destroy(e.gameObject);
                z.alive.Clear();
                z.Begin(z.cleared);
            }
        }

        public void Begin(Action onCleared)
        {
            cleared = onCleared;
            wave = 0;
            Running = Silent = true;
            StartWave();
        }

        void StartWave()
        {
            foreach (var s in spawns)
            {
                if (s.wave != wave) continue;
                var e = Create(s.prefab, s.at);
                e.Patrol(s.patrol ?? Array.Empty<Vector3>());
                if (wave > 0) e.Notice();
            }
        }

        /// <summary>Adds a spirit mid-fight, already hunting.</summary>
        public void Reinforce(string prefab, Vector3 at) => Create(prefab, at).Notice();

        Enemy Create(string prefab, Vector3 at)
        {
            var e = Instantiate(GameAssets.Prefab(prefab), at, Quaternion.Euler(0, UnityEngine.Random.Range(0, 360), 0), transform).GetComponent<Enemy>();
            alive.Add(e);
            e.Died += OnDied;
            e.Noticed += Alarm;
            Vfx.Fog(at + Vector3.up * 0.8f, Palette.Fog);
            return e;
        }

        void Alarm()
        {
            Silent = false;
            foreach (var e in alive.ToArray())
                if ((e.transform.position - PlayerController.I.transform.position).sqrMagnitude < 15 * 15)
                    e.Notice();
        }

        void OnDied(Enemy e)
        {
            alive.Remove(e);
            if (alive.Count > 0 || !Running) return;
            wave++;
            if (spawns.Exists(s => s.wave == wave))
            {
                Hud.I.Float(Loc.T("Kabut menebal lagi...", "The fog thickens again..."), Palette.Fog);
                Invoke(nameof(StartWave), 1.6f);
                return;
            }
            Running = false;
            cleared?.Invoke();
        }
    }
}
