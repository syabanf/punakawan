using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace Akik
{
    public enum EnemyKind { Grunt, Brute, Caster, Boss }

    /// <summary>
    /// A fog spirit or a soldier it possesses. Patrols until it notices the player, searches where it saw or heard something, circles while waiting for an attack turn,
    /// then telegraphs a blow that can be countered, dodged or interrupted.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(CharacterAnim))]
    public class Enemy : MonoBehaviour, IFoe
    {
        [SerializeField] EnemyKind kind;
        [SerializeField] float maxHealth = 60, damage = 11, speed = 4.4f, reach = 2.3f, radius = 0.45f, attackRate = 1, poise = 3, tall = 1.9f;
        /// <summary>Spirits drag their feet until they hunt.</summary>
        [SerializeField] bool haunts;
        [SerializeField] int xp = 14, shards = 1;

        public EnemyKind Kind => kind;
        public float Health { get; private set; }
        public float MaxHealth => maxHealth;
        public Vector3 Core => transform.position + Vector3.up * (1.1f * transform.localScale.y);
        public float Girth => radius;
        public float Share => Health / maxHealth;
        public bool Aware { get; private set; }
        /// <summary>0..1, fills while the player is in view.</summary>
        public float Suspicion { get; private set; }
        public bool Alive => !dead;
        /// <summary>Seconds until a blow that no guard can turn aside; only a dodge helps.</summary>
        public float StrikesIn => deadlyUntil - Time.time;
        public bool Deadly => StrikesIn > 0;
        public bool Threatening => Time.time > threatFrom && Time.time < threatUntil;
        public bool CanBeAssassinated => !Aware && !held && kind != EnemyKind.Boss;
        public bool CanBeExecuted => !held && kind switch
        {
            EnemyKind.Boss => false,
            EnemyKind.Brute => Open || Health < maxHealth * 0.4f,
            _ => true,
        };
        /// <summary>Guard broken: light attacks land in full.</summary>
        public bool Open => Time.time < openUntil;

        public event Action<Enemy> Died;
        public event Action Noticed;

        NavMeshAgent agent;
        CharacterAnim anim;
        SkinnedMeshRenderer body;
        Material[] skin;
        GlowShell shell;
        Luwes supple;
        float flashUntil;
        BossMoves boss;
        Coroutine action;
        Vector3 home;
        Vector3[] patrol = { };
        int leg, flashes;
        bool held, dead;
        float threatFrom, threatUntil, deadlyUntil, openUntil, rootedUntil, nextTurn, waitUntil, poiseLeft, orbit, lostFor, searchUntil;
        Vector3 searchAt;

        Transform Player => PlayerController.I.transform;
        float Distance => Flat(Player.position - transform.position).magnitude;

        public void Configure(EnemyKind kind, float health, float damage, float speed, float reach, float radius, float attackRate, float poise, int xp, int shards, bool haunts, float tall)
        {
            this.kind = kind;
            maxHealth = health;
            this.damage = damage;
            this.speed = speed;
            this.reach = reach;
            this.radius = radius;
            this.attackRate = attackRate;
            this.poise = poise;
            this.xp = xp;
            this.shards = shards;
            this.haunts = haunts;
            this.tall = tall;
        }

        public void Patrol(Vector3[] points) => patrol = points;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            anim = GetComponent<CharacterAnim>();
            boss = GetComponent<BossMoves>();
            supple = GetComponent<Luwes>();
            agent.updateRotation = false;
            Health = maxHealth;
            poiseLeft = poise;
            home = transform.position;
            orbit = Random.value < 0.5f ? -1 : 1;
            nextTurn = Time.time + Random.Range(0.4f, 1.6f);
        }

        void Start()
        {
            body = GetComponentInChildren<SkinnedMeshRenderer>();
            skin = body.sharedMaterials;
            shell = new GlowShell(body);
        }

        void OnEnable() => EnemyDirector.I.Add(this);
        void OnDisable() => EnemyDirector.I.Remove(this);

        void Update()
        {
            shell.Wear(dead ? null : Time.unscaledTime < flashUntil ? GameAssets.I.hitFlash : PlayerController.I.GetComponent<PlayerCombat>().VisionLeft > 0 ? GameAssets.I.spiritSight : null);
            if (dead || held) return;
            if (!GameManager.Playing)
            {
                Stop();
                if (action == null) anim.Play(Aware ? "Guard" : "Idle", 0.2f);
                return;
            }
            KeepApart();
            if (!Aware) Watch();
            else if (action == null) Fight();
        }

        // ---- Before the fight -----------------------------------------------------------

        void Watch()
        {
            float rate = Sight();
            Suspicion = Mathf.Clamp01(Suspicion + (rate > 0 ? rate : -0.35f) * Time.deltaTime);
            if (Suspicion >= 1)
            {
                Notice();
                return;
            }
            if (rate > 0 && Suspicion > 0.3f)
            {
                searchAt = Player.position;
                searchUntil = Time.time + SearchSeconds;
                Stop();
                Turn(Player.position - transform.position, 3);
                anim.Play("Idle", 0.2f);
                return;
            }
            if (Time.time < searchUntil) Search();
            else Wander();
        }

        const float SearchSeconds = 9;

        /// <summary>Walks to the last thing seen or heard and looks around it.</summary>
        void Search()
        {
            if (Flat(searchAt - transform.position).magnitude > 2.2f)
            {
                Go(searchAt, 2.3f);
                Walk(2.3f);
                return;
            }
            Stop();
            anim.Play("Guard", 0.3f);
            transform.Rotate(0, Mathf.Sin(Time.time * 1.6f) * 70 * Time.deltaTime, 0);
        }

        /// <summary>A sound worth a look. Enemies already fighting ignore it.</summary>
        public void Investigate(Vector3 at)
        {
            if (Aware || held || dead || kind == EnemyKind.Boss) return;
            searchAt = at;
            searchUntil = Time.time + SearchSeconds;
            Suspicion = Mathf.Max(Suspicion, 0.35f);
        }

        /// <summary>How fast the player is being noticed: sight cone, distance, crouching and footsteps.</summary>
        float Sight()
        {
            var player = PlayerController.I;
            if (player.Motion == Motion.Dead) return 0;
            var to = Player.position - transform.position;
            float d = to.magnitude;
            if (player.Hidden) return d < 1.1f ? 2.5f : 0;
            if (d < 6 && player.Speed > 7 || d < 1.3f && !player.Crouching) return 2.5f;
            float range = (player.Crouching ? 9 : 16) * Wardrobe.Perks.sight * Cuaca.I.Sight;
            if (d > range || Vector3.Angle(transform.forward, Flat(to)) > 58) return 0;
            if (Physics.Linecast(Eyes, Player.position + Vector3.up * (player.Crouching ? 0.8f : 1.4f), Layers.World)) return 0;
            return Mathf.Lerp(2.6f, 0.45f, d / range);
        }

        bool Sees(Vector3 at) => Vector3.Angle(transform.forward, Flat(at - transform.position)) < 70 && !Physics.Linecast(Eyes, at, Layers.World);

        Vector3 Eyes => transform.position + Vector3.up * (tall * 0.84f);

        void Wander()
        {
            if (Time.time < waitUntil || patrol.Length == 0 && Time.time < waitUntil + 1)
            {
                anim.Play("Idle", 0.25f);
                return;
            }
            if (agent.hasPath && agent.remainingDistance > 0.5f)
            {
                Walk(Amble);
                return;
            }
            var next = patrol.Length > 0 ? patrol[leg++ % patrol.Length] : home + Flat(Random.insideUnitSphere) * 5;
            waitUntil = Time.time + Random.Range(1.2f, 3);
            Go(next, Amble);
        }

        float Amble => haunts ? 1.05f : 1.5f;
        public Vector3 Velocity => agent.enabled ? agent.velocity : Vector3.zero;

        public void Notice()
        {
            if (Aware || dead) return;
            Aware = true;
            Suspicion = 1;
            Audio.Play(Sfx.Alert, 0.5f);
            Noticed?.Invoke();
        }

        // ---- Fighting -------------------------------------------------------------------

        void Fight()
        {
            var player = PlayerController.I;
            bool visible = !player.Hidden && !Physics.Linecast(Eyes, Player.position + Vector3.up * 1.2f, Layers.World);
            lostFor = visible || kind == EnemyKind.Boss || Siege.On ? 0 : lostFor + Time.deltaTime;
            if (lostFor > 5)
            {
                LoseTrack();
                return;
            }
            if (Time.time < rootedUntil)
            {
                Stop();
                anim.Play("Hit", 0.1f, 0.2f);
                return;
            }
            bool ranged = kind == EnemyKind.Caster;
            float d = Distance;
            if (Time.time > nextTurn && d < (!ranged ? 12 : Siege.On ? 50 : 18) && Mathf.Abs(Player.position.y - transform.position.y) < (!ranged ? 2 : Siege.On ? 80 : 14)
                && EnemyDirector.I.ClaimAttack(this))
            {
                Act(kind switch
                {
                    EnemyKind.Caster => d < 5 ? StepAway() : CastBolt(),
                    EnemyKind.Brute when Random.value < 0.4f => Pound(),
                    EnemyKind.Grunt when d is > 3 and < 8 && Random.value < 0.35f => Lunge(),
                    EnemyKind.Boss => boss.Next(this),
                    _ => Melee(attackRate),
                });
                return;
            }
            float ring = ranged ? 10 : kind == EnemyKind.Boss ? 5 : 4.2f;
            var away = Flat(transform.position - Player.position).normalized;
            var spot = Player.position + Quaternion.Euler(0, orbit * 24, 0) * away * ring;
            bool far = d > ring + 2.5f;
            Go(spot, far ? speed : 1.7f);
            Walk(agent.speed, !far);
        }

        void LoseTrack()
        {
            Aware = false;
            lostFor = 0;
            Suspicion = 0;
            Investigate(Player.position + Flat(Random.insideUnitSphere) * 5);
            Hud.I.Float(Loc.T("Mereka kehilangan jejakmu", "They lost your trail"), Palette.Pancawarna);
        }

        void Act(IEnumerator attack)
        {
            action = StartCoroutine(Run());

            IEnumerator Run()
            {
                yield return attack;
                action = null;
                EndTurn();
            }
        }

        void EndTurn()
        {
            threatUntil = deadlyUntil = 0;
            EnemyDirector.I.ReleaseAttack(this);
            nextTurn = Time.time + (kind == EnemyKind.Boss ? Random.Range(0.8f, 1.6f) : Random.Range(1.4f, 3.2f));
            orbit = -orbit;
        }

        /// <summary>Closes in, winds up with a visible warning, then strikes on the contact frame of the clip.</summary>
        public IEnumerator Melee(float rate)
        {
            for (float t = 0; t < 2.5f && Distance > reach * 0.85f; t += Time.deltaTime)
            {
                Go(Player.position, speed * 1.15f);
                Walk(speed, true);
                yield return null;
            }
            if (Distance > reach * 1.5f) yield break;
            Stop();
            const float contact = 0.8f, end = 1.4f;
            Play("EnemyAttack", rate);
            Threaten(0.22f / rate, contact / rate);
            Audio.Play(Sfx.Alert, 0.25f);
            for (float t = 0; t < contact; t += Time.deltaTime * rate)
            {
                if (t < 0.62f) FacePlayer(10);
                else if (agent.isOnNavMesh && Distance > radius + 0.9f) agent.Move(transform.forward * (3.2f * Time.deltaTime));
                yield return null;
            }
            Audio.Play(Sfx.Swing, 0.7f);
            StrikePlayer(reach, 100, damage, true);
            yield return new WaitForSeconds((end - contact) / rate);
        }

        /// <summary>A thrust from afar that cannot be parried. It leaves the attacker open when it misses.</summary>
        public IEnumerator Lunge()
        {
            Stop();
            const float rate = 0.42f, contact = 0.267f / rate;
            Play("Thrust", rate);
            Warn(contact);
            for (float t = 0; t < contact; t += Time.deltaTime)
            {
                if (t < contact * 0.6f) FacePlayer(14);
                else if (agent.isOnNavMesh && Distance > radius + 0.8f) agent.Move(transform.forward * (24 * Time.deltaTime));
                yield return null;
            }
            Audio.Play(Sfx.Swing);
            Vfx.Dust(transform.position, 2, 5);
            StrikePlayer(reach + 0.3f, 80, damage * 1.4f, false);
            yield return new WaitForSeconds(1);
        }

        /// <summary>The brute brings his club down; everything inside the red circle is struck.</summary>
        IEnumerator Pound()
        {
            for (float t = 0; t < 2 && Distance > reach; t += Time.deltaTime)
            {
                Go(Player.position, speed * 1.15f);
                Walk(speed, true);
                yield return null;
            }
            Stop();
            const float circle = 3.6f, windup = 1;
            Play("Heavy", 0.433f / windup);
            Warn(windup);
            Vfx.Danger(transform.position, circle, windup);
            for (float t = 0; t < windup; t += Time.deltaTime)
            {
                FacePlayer(5);
                yield return null;
            }
            Audio.Play(Sfx.Heavy);
            CameraRig.I.Shake(0.5f);
            Vfx.Slam(transform.position + transform.forward * 1.2f, Palette.Merah, circle);
            StrikePlayer(circle, 360, damage * 1.2f, false);
            yield return new WaitForSeconds(0.9f);
        }

        /// <summary>A caster who is cornered melts into fog and steps out of it further off.</summary>
        IEnumerator StepAway()
        {
            Stop();
            Play("StepBack", 1);
            yield return new WaitForSeconds(0.25f);
            Vanish(transform.position + Quaternion.Euler(0, Random.Range(-60, 60), 0) * Flat(transform.position - Player.position).normalized * 7);
            yield return CastBolt();
        }

        /// <summary>Goes up in fog here and appears at the closest standing room there.</summary>
        public void Vanish(Vector3 to)
        {
            if (!NavMesh.SamplePosition(to, out var spot, 4, NavMesh.AllAreas)) return;
            Vfx.Fog(transform.position + Vector3.up, Palette.FogDeep, 30);
            agent.Warp(spot.position);
            Turn(Player.position - transform.position, 1000);
            Vfx.Fog(transform.position + Vector3.up, Palette.Kabut, 30);
            Audio.Play(Sfx.Power, 0.4f);
        }

        IEnumerator CastBolt()
        {
            Stop();
            for (float t = 0; t < 0.3f; t += Time.deltaTime)
            {
                FacePlayer(14);
                yield return null;
            }
            Play("Cast", 0.75f);
            Threaten(0.1f, 0.5f);
            yield return new WaitForSeconds(0.5f);
            int bolts = Random.value < 0.35f ? 3 : 1;
            for (int i = 0; i < bolts; i++) Bolt((i - (bolts - 1) / 2f) * 14);
            yield return new WaitForSeconds(0.6f);
        }

        /// <summary>Fires one fog bolt at the player, turned sideways by a number of degrees.</summary>
        public void Bolt(float spread)
        {
            var from = transform.position + Vector3.up * 1.4f * transform.localScale.y + transform.forward * 0.7f;
            var to = Player.position + Vector3.up * 1.1f - from;
            Projectile.Launch(from, Quaternion.Euler(0, spread, 0) * to.normalized * (Siege.On ? 26 : 13), Palette.Kabut, damage, false);
            Audio.Play(Sfx.Power, 0.35f);
        }

        public void Play(string clip, float rate) => anim.Play(clip, 0.08f, rate, true);

        public void FacePlayer(float pace) => Turn(Player.position - transform.position, pace);

        public void Threaten(float from, float until)
        {
            threatFrom = Time.time + from;
            threatUntil = Time.time + until;
            Vfx.Glint(Brow, Palette.Gold);
        }

        /// <summary>Announces a blow that has to be dodged, landing after some seconds.</summary>
        public void Warn(float seconds)
        {
            deadlyUntil = Time.time + seconds;
            Vfx.Glint(Brow, Palette.Red);
            Audio.Play(Sfx.Alert, 0.6f);
        }

        Vector3 Brow => transform.position + (Vector3.up * (tall * 0.92f) + transform.forward * 0.25f) * transform.localScale.y;

        /// <summary>Hurts the player if they stand inside the arc and neither dodge nor parry.</summary>
        public void StrikePlayer(float range, float arc, float amount, bool canParry)
        {
            var player = PlayerController.I;
            var to = Player.position - transform.position;
            if (Mathf.Abs(to.y) > 1.6f || Flat(to).magnitude > range || Vector3.Angle(transform.forward, Flat(to)) > arc / 2) return;
            var defence = player.GetComponent<PlayerCombat>();
            if (player.DodgeFresh) defence.DodgedPerfectly();
            if (canParry && defence.TryDeflect(this) || player.Invulnerable) return;
            CameraRig.I.Shake(0.4f);
            Vfx.Slash(Player.position + Vector3.up * 1.1f, Flat(to).normalized, Palette.Red);
            PlayerStats.I.Hurt(amount);
        }

        void Turn(Vector3 direction, float pace)
        {
            direction = Flat(direction);
            if (direction.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), pace * Time.deltaTime);
        }

        // ---- Taking damage ----------------------------------------------------------------

        void Interrupt()
        {
            if (action != null) StopCoroutine(action);
            action = null;
            EndTurn();
        }

        /// <summary>Returns true when the blow was turned aside by a guard.</summary>
        public bool Hurt(float amount, bool heavy)
        {
            if (dead) return false;
            flashUntil = Time.unscaledTime + 0.09f;
            Shove(heavy ? 3.4f : 0.9f);
            if (supple) supple.Jolt(transform.position - Player.position, heavy ? 2.2f : 1.2f);
            if (!Aware)
            {
                Notice();
                amount *= 1.5f;
            }
            if (kind is EnemyKind.Brute or EnemyKind.Boss && !Open)
            {
                poiseLeft -= heavy ? 1.5f : kind == EnemyKind.Boss ? 0.35f : 0;
                if (poiseLeft <= 0) BreakGuard();
                else if (!heavy && kind == EnemyKind.Brute)
                {
                    Wound(amount * 0.2f);
                    return !dead;
                }
                else
                {
                    Wound(amount * 0.7f);
                    return false;
                }
            }
            else if (kind == EnemyKind.Grunt && !heavy && action == null && !held && Random.value < 0.16f)
            {
                Play("Block", 1);
                Pause(0.4f);
                return true;
            }
            Wound(amount);
            if (!dead && !held && kind != EnemyKind.Boss) Stagger(heavy ? 0.9f : 0.45f);
            return false;
        }

        /// <summary>The middle of the head, for aiming.</summary>
        public Vector3 Head => transform.position + Vector3.up * (tall * 0.85f * transform.localScale.y);

        /// <summary>Whether a straight flight passes through the body.</summary>
        public bool Touches(Vector3 from, Vector3 to, out Vector3 at, out bool head)
        {
            Vector3 way = Flat(to - from), gap = Flat(transform.position - from);
            float t = Mathf.Clamp01(Vector3.Dot(gap, way) / Mathf.Max(0.0001f, way.sqrMagnitude)), scale = transform.localScale.y;
            at = Vector3.Lerp(from, to, t);
            float height = at.y - transform.position.y;
            head = height > 0.78f * tall * scale;
            return !dead && Flat(at - transform.position).magnitude < radius * 0.85f && height > 0 && height < 1.03f * tall * scale;
        }

        /// <summary>An arrow. One that kills an unaware enemy raises no alarm. Returns the damage dealt.</summary>
        public float Shot(float amount, bool head)
        {
            if (head) amount *= 2;
            if (Aware || kind == EnemyKind.Boss) Hurt(amount, false);
            else if (head || amount * 2 >= Health) Wound(amount = Health);
            else Hurt(amount, true);
            return amount;
        }

        void BreakGuard()
        {
            poiseLeft = poise;
            openUntil = Time.time + 3.6f;
            Hud.I.Float(Loc.T("Pertahanan jebol!", "Guard broken!"), Palette.Gold);
            Vfx.Ring(transform.position, Palette.Gold, 3, 40);
            Stagger(kind == EnemyKind.Boss ? 2.4f : 1.3f);
        }

        /// <summary>Slides away from the player by some metres; the big ones hardly move.</summary>
        void Shove(float metres)
        {
            if (Time.time < rootedUntil || !agent.isOnNavMesh) return;
            var way = Flat(transform.position - Player.position).normalized * (metres * kind switch { EnemyKind.Boss => 0.1f, EnemyKind.Brute => 0.35f, _ => 1 });
            StartCoroutine(Slide());

            IEnumerator Slide()
            {
                const float seconds = 0.24f;
                for (float t = 0; t < 1 && !dead; t += Time.deltaTime / seconds)
                {
                    agent.Move(way * (2 * (1 - t) * Time.deltaTime / seconds));
                    yield return null;
                }
            }
        }

        void Stagger(float seconds)
        {
            bool thrown = seconds > 0.8f && kind is EnemyKind.Grunt or EnemyKind.Caster;
            if (thrown) Play("Knock", 0.8f);
            else Play(Random.value < 0.4f ? "HitHead" : "Hit", 0.45f / Mathf.Max(0.45f, seconds * 0.7f));
            Pause(seconds);
        }

        void Pause(float seconds)
        {
            Interrupt();
            Stop();
            action = StartCoroutine(Hold());

            IEnumerator Hold()
            {
                yield return new WaitForSeconds(seconds);
                action = null;
            }
        }

        public void Strike(float amount, bool heavy)
        {
            if (dead) return;
            if (heavy)
            {
                Hurt(amount, true);
                Hud.I.Number(Core, amount, false);
                return;
            }
            flashUntil = Time.unscaledTime + 0.02f;
            Notice();
            Wound(amount);
        }

        void Wound(float amount)
        {
            Health -= amount;
            if (Health <= 0) Die();
        }

        public void Root(float seconds) => rootedUntil = Time.time + (kind == EnemyKind.Boss ? seconds * 0.4f : seconds);

        public void Burn(float perSecond, float seconds)
        {
            StartCoroutine(Tick());

            IEnumerator Tick()
            {
                for (float t = 0; t < seconds && !dead; t += 0.5f)
                {
                    Wound(perSecond * 0.5f);
                    Vfx.Burst(transform.position + Vector3.up, Palette.Merah, 6, 1.5f, 0.3f, 0.6f, -0.5f);
                    yield return new WaitForSeconds(0.5f);
                }
            }
        }

        /// <summary>Times this enemy was struck by the current lightning chain; step 0 starts a new chain.</summary>
        public int TimesFlashed(int chainStep) => chainStep == 0 ? flashes = 0 : flashes;
        public void Flash() => flashes++;

        /// <summary>The player turned the blow around: the hit lands after a delay and may kill.</summary>
        public void Countered(float amount, float delay) => Seize(delay, () =>
        {
            if (kind == EnemyKind.Boss) poiseLeft -= 2;
            else openUntil = Time.time + 2.5f;
            Wound(amount);
            if (dead) return;
            if (kind == EnemyKind.Boss && poiseLeft <= 0) BreakGuard();
            else Stagger(1.1f);
        });

        public void Execute(float delay) => Seize(delay, () => Wound(Health));

        public void Assassinated(float delay) => Seize(delay, () => Wound(Health));

        void Seize(float delay, Action then)
        {
            Interrupt();
            Stop();
            held = true;
            StartCoroutine(Wait());

            IEnumerator Wait()
            {
                yield return new WaitForSeconds(delay);
                held = false;
                Aware = true;
                Audio.Play(Sfx.Heavy);
                Vfx.Slash(transform.position + Vector3.up * 1.2f, transform.position - Player.position + Vector3.up * 0.3f, Palette.Cream);
                then();
            }
        }

        void Die()
        {
            if (dead) return;
            dead = true;
            Health = 0;
            Interrupt();
            EnemyDirector.I.Remove(this);
            agent.enabled = false;
            Play(kind == EnemyKind.Boss ? "DieC" : Falls[Random.Range(0, Falls.Length)], 1.1f);
            Audio.Play(Sfx.Kill, 0.8f);
            PlayerStats.I.AddXp(xp);
            foreach (var other in EnemyDirector.I.Within(transform.position, 12))
                if (other.Sees(transform.position + Vector3.up)) other.Investigate(transform.position);
            if (kind == EnemyKind.Grunt && tall > 1.5f && PlayerBow.Learned && Random.value < 0.6f) PlayerBow.AddArrows(2);
            if (shards > 1 || Random.value < 0.35f) PlayerStats.I.AddShards(shards);
            Died?.Invoke(this);
            StartCoroutine(Dissolve());

            IEnumerator Dissolve()
            {
                yield return new WaitForSeconds(1.2f);
                Vfx.Fog(transform.position + Vector3.up * 0.4f, Palette.Fog, 24);
                shell.Wear(null);
                body.sharedMaterials = Array.ConvertAll(skin, Burning);
                float next = 0;
                yield return Ease.Tween(1.5f, t =>
                {
                    foreach (var m in body.sharedMaterials) m.SetFloat(Gone, t);
                    if (t < next) return;
                    next = t + 0.03f;
                    Vfx.Mote(transform.position + new Vector3(Random.Range(-0.7f, 0.7f), 0.15f, Random.Range(-0.7f, 0.7f)), Vector3.up * Random.Range(0.8f, 2.2f), Palette.Kabut, 0.12f, 1.2f);
                }, x => x, false);
                foreach (var m in body.sharedMaterials) Destroy(m);
                Destroy(gameObject);
            }
        }

        static readonly string[] Falls = { "Die", "DieB", "DieC" };
        static readonly int Gone = Shader.PropertyToID("_Gone");

        /// <summary>A copy of a material that can burn away.</summary>
        public static Material Burning(Material from)
        {
            var m = new Material(GameAssets.I.dissolve);
            if (from.HasTexture("_BaseMap")) m.SetTexture("_BaseMap", from.GetTexture("_BaseMap"));
            if (from.HasColor("_BaseColor")) m.SetColor("_BaseColor", from.GetColor("_BaseColor"));
            return m;
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);

        public void Go(Vector3 to, float pace)
        {
            if (!agent.isOnNavMesh) return;
            agent.isStopped = false;
            agent.speed = pace;
            agent.SetDestination(to);
        }

        public void Walk(float pace, bool facePlayer = false)
        {
            var v = Flat(agent.velocity);
            Turn(facePlayer ? Player.position - transform.position : v, 9);
            if (v.magnitude < 0.3f) anim.Play(Aware ? "Guard" : "Idle", 0.2f);
            else anim.Step(pace > 3 && v.magnitude > 1.9f ? "Run" : haunts && !Aware ? "Haunt" : "Walk", v.magnitude);
        }

        public void Stop()
        {
            if (!agent.isOnNavMesh) return;
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }

        void KeepApart()
        {
            var gap = Flat(Player.position - transform.position);
            float room = radius + 0.32f;
            if (gap.magnitude > room || Mathf.Abs(Player.position.y - transform.position.y) > 1.5f || PlayerController.I.Motion == Motion.Scripted) return;
            PlayerController.I.Push(gap.normalized * ((room - gap.magnitude) * 8 * Time.deltaTime));
        }
    }
}
