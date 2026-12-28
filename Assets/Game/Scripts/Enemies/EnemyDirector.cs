using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>Knows every living spirit and decides whose turn it is to attack, so fights stay readable.</summary>
    public class EnemyDirector : MonoBehaviour
    {
        public static EnemyDirector I { get; private set; }

        [SerializeField] int maxAttackers = 2;
        [SerializeField] float attackSpacing = 0.55f;

        readonly List<Enemy> alive = new();
        readonly HashSet<Enemy> attackers = new();
        float nextAttack;

        /// <summary>Everything the player's stone can strike, in the order it appeared.</summary>
        public readonly List<IFoe> Foes = new();

        public bool InCombat { get; private set; }

        /// <summary>How many enemies are after the player.</summary>
        public int Hunting { get; private set; }

        void Awake() => I = this;

        void Update()
        {
            Hunting = 0;
            var player = PlayerController.I.transform.position;
            foreach (var e in alive)
                if (e.Aware && (e.transform.position - player).sqrMagnitude < 32 * 32)
                    Hunting++;
            InCombat = Hunting > 0 || Siege.On;
        }

        public void Add(Enemy e)
        {
            alive.Add(e);
            Foes.Add(e);
        }

        public void Remove(Enemy e)
        {
            alive.Remove(e);
            Foes.Remove(e);
            attackers.Remove(e);
        }

        /// <summary>A copy, so callers can kill enemies while looping.</summary>
        public List<Enemy> Alive() => new(alive);

        public List<Enemy> Within(Vector3 at, float radius) => alive.FindAll(e => (e.transform.position - at).sqrMagnitude < radius * radius);

        /// <summary>The first enemy a straight flight touches, where, and whether that is the head.</summary>
        public Enemy FirstStruck(Vector3 from, Vector3 to, out Vector3 at, out bool head)
        {
            Enemy first = null;
            at = to;
            head = false;
            foreach (var e in alive)
            {
                if (!e.Touches(from, to, out var p, out bool onHead) || (p - from).sqrMagnitude > (at - from).sqrMagnitude) continue;
                first = e;
                at = p;
                head = onHead;
            }
            return first;
        }

        /// <summary>Calls every unaware enemy in earshot to come and look. Animals prick up their ears.</summary>
        public void Noise(Vector3 at, float radius)
        {
            radius *= Cuaca.I.Hearing;
            foreach (var e in Within(at, radius)) e.Investigate(at);
            Animal.Noise(at, radius);
        }

        /// <summary>The closest enemy whose blow can be countered right now.</summary>
        public Enemy Threat(Vector3 at)
        {
            Enemy best = null;
            float nearest = 4.2f;
            foreach (var e in alive)
            {
                float d = Vector3.Distance(e.transform.position, at);
                if (!e.Threatening || d > nearest) continue;
                best = e;
                nearest = d;
            }
            return best;
        }

        public bool ClaimAttack(Enemy e)
        {
            if (Time.time < nextAttack || attackers.Count >= maxAttackers || PlayerController.I.Motion == Motion.Dead) return false;
            nextAttack = Time.time + attackSpacing;
            return attackers.Add(e);
        }

        public void ReleaseAttack(Enemy e) => attackers.Remove(e);
    }
}
