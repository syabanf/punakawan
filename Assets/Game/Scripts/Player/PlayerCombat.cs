using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>
    /// Silat hack and slash: a four-hit chain that snaps to targets, kicks that break guards, a held blow that charges,
    /// attacks out of a sprint, a dodge or the air, timed counters that start a kill streak, perfect dodges,
    /// stealth and air assassinations, and one akik power per weapon.
    /// </summary>
    public class PlayerCombat : MonoBehaviour
    {
        struct Swing
        {
            public string clip;
            public float hit, cancel, end, power;
            /// <summary>Extra metres of approach, and the radius of a blow that shakes the ground.</summary>
            public float lunge, area;
            /// <summary>The feet strike, so they draw the trail instead of the weapon.</summary>
            public bool kick;
        }

        // Seconds at speed 1, taken from the contact frames in BlenderSource/mocap.py.
        // The left button strikes with the weapon or the hands.
        static readonly Swing[] Blade =
        {
            new() { clip = "Attack1", hit = 0.19f, cancel = 0.34f, end = 0.58f, power = 1 },
            new() { clip = "Attack2", hit = 0.19f, cancel = 0.34f, end = 0.58f, power = 1.05f },
            new() { clip = "Attack3", hit = 0.24f, cancel = 0.42f, end = 0.64f, power = 1.25f },
            new() { clip = "Staff4", hit = 0.30f, cancel = 0.60f, end = 0.86f, power = 1.9f },
        };
        static readonly Swing[] Staff =
        {
            new() { clip = "Staff1", hit = 0.19f, cancel = 0.33f, end = 0.47f, power = 1 },
            new() { clip = "Staff2", hit = 0.19f, cancel = 0.33f, end = 0.47f, power = 1.05f },
            new() { clip = "Staff3", hit = 0.23f, cancel = 0.38f, end = 0.53f, power = 1.25f },
            new() { clip = "Staff4", hit = 0.30f, cancel = 0.60f, end = 0.86f, power = 1.9f },
        };
        static readonly Swing[] Fists =
        {
            new() { clip = "Fist1", hit = 0.19f, cancel = 0.32f, end = 0.53f, power = 1 },
            new() { clip = "Fist2", hit = 0.19f, cancel = 0.34f, end = 0.60f, power = 1.05f },
            new() { clip = "Fist1", hit = 0.19f, cancel = 0.32f, end = 0.53f, power = 1.25f },
            new() { clip = "Cross", hit = 0.30f, cancel = 0.52f, end = 0.9f, power = 1.9f },
        };
        // The right button kicks, kicks around, and ends with the whole body in one blow.
        static readonly Swing Push = new() { clip = "Kick", hit = 0.27f, cancel = 0.44f, end = 0.73f, power = 0.75f, lunge = 1, kick = true };
        static readonly Swing Around = new() { clip = "Fist3", hit = 0.23f, cancel = 0.42f, end = 0.66f, power = 0.9f, lunge = 1, kick = true };
        static readonly Swing[] HeavyBlade = { Push, Around, new() { clip = "Attack4", hit = 0.30f, cancel = 0.62f, end = 0.84f, power = 1.4f, lunge = 2, area = 2.6f } };
        static readonly Swing[] HeavyStaff = { Push, Around, new() { clip = "Heavy", hit = 0.44f, cancel = 0.70f, end = 0.95f, power = 1.5f, area = 3 } };
        static readonly Swing[] HeavyFists = { Push, Around, new() { clip = "Fist4", hit = 0.30f, cancel = 0.62f, end = 0.92f, power = 1.5f, lunge = 1, kick = true } };

        static readonly Swing Dash = new() { clip = "Dash", hit = 0.30f, cancel = 0.66f, end = 1, power = 1.7f, lunge = 4 };
        static readonly Swing Cross = new() { clip = "Cross", hit = 0.30f, cancel = 0.52f, end = 0.9f, power = 1.7f, lunge = 4 };
        static readonly Swing Thrust = new() { clip = "Thrust", hit = 0.27f, cancel = 0.46f, end = 0.73f, power = 1.5f, lunge = 2 };
        static readonly Swing Kick = new() { clip = "Kick", hit = 0.27f, cancel = 0.46f, end = 0.73f, power = 1.5f, lunge = 2 };
        static readonly Swing Unleash = new() { clip = "Release", hit = 0.17f, cancel = 0.46f, end = 0.8f, lunge = 1.5f };

        Swing[] Chain => Weapon.style switch { Style.Staff => Staff, Style.Fists => Fists, _ => Blade };
        Swing[] HeavyChain => Weapon.style switch { Style.Staff => HeavyStaff, Style.Fists => HeavyFists, _ => HeavyBlade };

        Swing RushSwing => Weapon.style == Style.Fists ? Cross : Dash;
        Swing DodgeSwing => Weapon.style == Style.Fists ? Kick : Thrust;

        const float FullCharge = 0.9f, PlungeRadius = 3.6f;
        const float ParryWindow = 0.32f, StreakWindow = 2.2f, SnapRange = 5.5f;

        public int Slot { get; private set; }
        public Weapon Weapon => Weapons.All[Slot];
        public int Combo { get; private set; }
        public float VisionLeft => Mathf.Max(0, visionUntil - Time.time);

        /// <summary>The enemy that the camera and the blows stay on.</summary>
        public Enemy Locked => Kunci.I.Target as Enemy;

        [SerializeField] Transform rightSocket, leftSocket;

        PlayerController motor;
        PlayerBow bow;
        Fishing fishing;
        readonly List<BladeRibbon> ribbons = new();
        Coroutine swing;
        Transform held, hips, chest;
        bool sheathed;
        Swing[] chain;
        TrailRenderer[] feet;
        int step;
        bool canCancel, queuedLight, queuedHeavy;
        float chainUntil, comboUntil, parryUntil, streakUntil, visionUntil, nextParry, pressedAt, openingUntil;

        public void Bind(Transform right, Transform left)
        {
            rightSocket = right;
            leftSocket = left;
        }

        void Awake()
        {
            motor = GetComponent<PlayerController>();
            bow = GetComponent<PlayerBow>();
            fishing = GetComponent<Fishing>();
            hips = Kain.Find(transform, "hips");
            chest = Kain.Find(transform, "chest");
        }

        void Start()
        {
            feet = System.Array.ConvertAll(new[] { "foot.L", "foot.R" }, bone => Vfx.Trail(Kain.Find(transform, bone), Vector3.zero, Weapons.All[0].color.Alpha(0.55f), 0.24f, 0.2f));
            Draw(false);
            Equip(0);
        }

        void Update()
        {
            if (Time.time > comboUntil) Combo = 0;
            if (Locked) Vfx.LockRing(Locked.transform, Locked.Girth + 0.55f);
            if (!GameManager.Playing || motor.Motion is Motion.Dead) return;
            if (bow.Aiming || fishing.Busy)
            {
                queuedLight = queuedHeavy = false;
                return;
            }

            int pick = GameInput.WeaponSlot(Slot);
            if (pick >= 0) Equip(pick);
            if (GameInput.Down(Act.Vision))
            {
                visionUntil = Time.time + 8;
                Audio.Play(Sfx.Alert, 0.4f);
                Vfx.Ring(transform.position, Palette.Kalimaya, 12);
            }

            if (GameInput.Down(Act.Attack))
            {
                queuedLight = true;
                pressedAt = Time.time;
            }
            if (GameInput.Down(Act.Heavy)) queuedHeavy = true;
            bool free = motor.Motion == Motion.Ground || motor.Motion == Motion.Attack && canCancel;

            if (GameInput.Down(Act.Counter) && motor.Motion is Motion.Ground or Motion.Attack) Parry();
            else if (motor.Motion == Motion.Attack && GameInput.Down(Act.Dodge))
            {
                var wish = motor.Wish();
                motor.StartDodge(wish.sqrMagnitude > 0.02f ? wish.normalized : -transform.forward);
            }
            else if (GameInput.Down(Act.Power) && free) UsePower();
            else if (queuedLight && motor.Motion == Motion.Air && AssassinationTarget() is { } below) Assassinate(below);
            else if ((queuedLight || queuedHeavy) && motor.Motion == Motion.Air && motor.HighEnough) Plunge();
            else if (queuedHeavy && free) Begin(Next(HeavyChain), true);
            else if (queuedLight && free) LightAttack();

            if (motor.Motion is not (Motion.Attack or Motion.Dodge)) queuedLight = queuedHeavy = false;
        }

        public void Equip(int slot)
        {
            if (!SaveSystem.Data.unlocked[slot])
            {
                Hud.I.Float(Loc.T("Akik ini belum ditemukan", "You have not found this akik yet"), Palette.Fog);
                return;
            }
            Slot = slot;
            Sheathe(false);
            foreach (var socket in new[] { rightSocket, leftSocket })
                foreach (Transform child in socket)
                    Destroy(child.gameObject);
            ribbons.Clear();
            held = Attach(rightSocket);
            if (Weapon.dual) Attach(leftSocket);
            Vfx.Burst(rightSocket.position, Weapon.color, 10, 2, 0.08f);
        }

        /// <summary>Empty hands, for the stone alone.</summary>
        public void Disarm()
        {
            foreach (var socket in new[] { rightSocket, leftSocket }) socket.gameObject.SetActive(false);
        }

        /// <summary>While the bow is out, blades hang at the left hip and the staff lies along the back. Rings stay on the fingers.</summary>
        public void Sheathe(bool away)
        {
            if (!held || Weapon.style == Style.Fists || away == sheathed) return;
            sheathed = away;
            bool staff = Weapon.style == Style.Staff;
            held.SetParent(away ? staff ? chest : hips : rightSocket, false);
            held.localPosition = Vector3.zero;
            held.localRotation = Quaternion.identity;
            if (!away) return;
            var bone = held.parent;
            held.position = bone.position + transform.rotation * (staff ? new Vector3(-0.08f, -0.05f, -0.2f) : new Vector3(-0.21f, 0.02f, 0.06f));
            // Relative to the body now; the bone carries it from here.
            held.rotation = transform.rotation * (staff ? Quaternion.LookRotation(new Vector3(-0.35f, 1, 0)) : Quaternion.LookRotation(new Vector3(-0.12f, -0.75f, -0.65f), Vector3.right));
        }

        Transform Attach(Transform socket)
        {
            var weapon = Instantiate(GameAssets.Prefab(Weapon.prefab), socket, false).transform;
            float tip = Weapon.style switch { Style.Staff => 1, Style.Fists => 0.36f, _ => 0.56f };
            ribbons.Add(BladeRibbon.Attach(weapon, tip * 0.25f, tip, Weapon.color));
            if (Weapon.style == Style.Staff) ribbons.Add(BladeRibbon.Attach(weapon, -tip * 0.25f, -tip, Weapon.color));
            return weapon;
        }

        void Draw(bool on)
        {
            foreach (var r in ribbons) r.Drawing = on;
            if (!on) foreach (var foot in feet) foot.emitting = false;
        }

        // ---- Swings -------------------------------------------------------------------

        void LightAttack()
        {
            if (Time.time < streakUntil && Target() is { } next && next.CanBeExecuted)
            {
                Execute(next);
                return;
            }
            if (Time.time < openingUntil)
            {
                openingUntil = 0;
                var riposte = DodgeSwing;
                riposte.power = 3;
                riposte.lunge = 5;
                Begin(riposte, true);
            }
            else if (motor.JustDodged) Begin(DodgeSwing, false);
            else if (motor.Motion == Motion.Ground && motor.Speed > 7.2f) Begin(RushSwing, false);
            else Begin(Next(Chain), false);
        }

        /// <summary>The next blow of the chain, or the first when it has gone cold or the other button was last.</summary>
        Swing Next(Swing[] blows)
        {
            step = blows == chain && Time.time < chainUntil ? (step + 1) % blows.Length : 0;
            chain = blows;
            return blows[step];
        }

        void Begin(Swing s, bool heavy)
        {
            Cancel();
            swing = StartCoroutine(Perform(s, heavy));
        }

        public void Cancel()
        {
            if (swing != null) StopCoroutine(swing);
            swing = null;
            queuedLight = queuedHeavy = canCancel = false;
            Draw(false);
            motor.Release();
        }

        IEnumerator Perform(Swing s, bool heavy)
        {
            motor.HoldForAttack();
            var target = Target(s.lunge);
            var direction = target ? target.transform.position - transform.position : motor.Wish();
            motor.FaceNow(direction);
            motor.Anim.Play(s.clip, 0.05f, Weapon.speed, true);
            if (s.kick) foreach (var foot in feet) foot.emitting = true;
            else Draw(true);
            Audio.Play(Sfx.Swing, heavy ? 0.9f : 0.6f);
            if (s.lunge > 0) Vfx.Dust(transform.position, 2.4f, 5);

            // Lunge so the blade arrives in range on the contact frame.
            float hit = s.hit / Weapon.speed;
            float gap = target ? Mathf.Clamp(Flat(direction).magnitude - Weapon.reach * 0.62f, 0, SnapRange + s.lunge) : 0.7f + s.lunge;
            var heading = target ? Flat(direction).normalized : transform.forward;
            for (float t = 0; t < hit; t += Time.deltaTime)
            {
                motor.Push(heading * (gap * Time.deltaTime / hit));
                yield return null;
            }
            float damage = (heavy ? Weapon.heavy : Weapon.damage) * (s.power > 0 ? s.power : 1);
            if (s.area > 0) Quake(damage, s.area);
            else HitArc(damage, heavy, Weapon.arc * (heavy ? 1.2f : 1));
            yield return new WaitForSeconds((s.cancel - s.hit) / Weapon.speed);
            Draw(false);
            if (!heavy && !queuedLight && GameInput.AttackHeld && Time.time - pressedAt > 0.28f)
            {
                yield return Charge();
                yield break;
            }
            chainUntil = Time.time + 0.55f;
            canCancel = true;
            for (float t = s.cancel; t < s.end; t += Time.deltaTime * Weapon.speed)
            {
                if (motor.Wish().sqrMagnitude > 0.3f) break;
                yield return null;
            }
            swing = null;
            canCancel = false;
            motor.Release();
        }

        /// <summary>The button stays down after a blow: the stone gathers light until it is let go.</summary>
        IEnumerator Charge()
        {
            motor.Anim.Play("Charge", 0.1f, 1, true);
            float held = 0;
            for (float next = 0; GameInput.AttackHeld && held < 2.5f; held += Time.deltaTime)
            {
                if (Target() is { } facing) motor.FaceNow(facing.transform.position - transform.position);
                if (held >= next)
                {
                    next = held + 0.03f;
                    var out_ = Random.onUnitSphere;
                    Vfx.Mote(rightSocket.position + out_ * 0.9f, out_ * -2.8f, Weapon.color, 0.1f, 0.3f);
                }
                if (held < FullCharge && held + Time.deltaTime >= FullCharge)
                {
                    Vfx.Glint(rightSocket.position + Vector3.up * 0.3f, Weapon.color);
                    Vfx.Flash(rightSocket.position, Weapon.color, 8);
                    Audio.Play(Sfx.Parry, 0.35f);
                }
                yield return null;
            }
            float share = Mathf.Clamp01(held / FullCharge);
            var s = Unleash;
            s.power = Mathf.Lerp(0.9f, 1.9f, share);
            s.area = share < 1 ? 0 : 4.2f;
            yield return Perform(s, true);
        }

        /// <summary>A blow into the earth that throws everyone around it.</summary>
        void Quake(float damage, float radius)
        {
            var at = transform.position + transform.forward * 0.9f;
            Vfx.Slam(at, Weapon.color, radius);
            Audio.Play(Sfx.Heavy);
            GameManager.I.HitStop(0.1f);
            CameraRig.I.Shake(0.9f);
            foreach (var e in EnemyDirector.I.Within(at, radius + 0.4f)) Deal(e, damage, true);
            foreach (var a in Animal.Within(at, radius + 0.4f)) Deal(a, damage);
        }

        void Plunge()
        {
            Cancel();
            Draw(true);
            var target = Target(3);
            motor.Plunge(target ? target.transform.position : transform.position + transform.forward * 1.5f, drop =>
            {
                Draw(false);
                Quake(Weapon.heavy * Mathf.Clamp(0.8f + drop * 0.12f, 0.9f, 2.2f), PlungeRadius);
            });
        }

        /// <summary>Called by an attacker whose blow passed through a dodge that had only begun.</summary>
        public void DodgedPerfectly()
        {
            openingUntil = Time.time + 1.1f;
            GameManager.I.SlowMotion(0.9f, 0.3f);
            CameraRig.I.Punch(-7);
            PlayerStats.I.AddEnergy(15);
            AddCombo();
            Audio.Play(Sfx.Alert, 0.5f);
            Vfx.Ring(transform.position, Palette.Kalimaya, 3.5f, 45);
            Hud.I.Float(Loc.T("Elakan sempurna! Balas sekarang", "Perfect dodge! Strike back"), Palette.Kalimaya);
        }

        void HitArc(float damage, bool heavy, float arc)
        {
            bool any = false;
            foreach (var e in EnemyDirector.I.Alive())
            {
                var to = e.transform.position - transform.position;
                if (Mathf.Abs(to.y) > 1.8f || Flat(to).magnitude > Weapon.reach + e.Girth || Vector3.Angle(transform.forward, Flat(to)) > arc / 2) continue;
                any = true;
                Deal(e, damage, heavy);
            }
            foreach (var a in Animal.Within(transform.position, Weapon.reach + 1.2f))
            {
                var to = a.transform.position - transform.position;
                if (Vector3.Angle(transform.forward, Flat(to)) > arc / 2 + 15) continue;
                any = true;
                Deal(a, damage);
            }
            if (!any) return;
            GameManager.I.HitStop(heavy ? 0.085f : 0.05f);
            CameraRig.I.Shake(heavy ? 0.45f : 0.2f);
            CameraRig.I.Punch(heavy ? -5 : -1.5f);
        }

        void Deal(Enemy e, float damage, bool heavy)
        {
            var rank = SaveSystem.Data.weaponRank[Slot];
            bool critical = Random.value < 0.1f + Combo * 0.005f;
            float amount = damage * PlayerStats.I.DamageBonus * Wardrobe.Perks.damage * Weapon.RankBonus(rank) * (critical ? 1.6f : 1);
            var at = e.transform.position + Vector3.up * 1.15f;
            bool blocked = e.Hurt(amount, heavy);
            Vfx.Slash(at, (e.transform.position - transform.position).normalized + Vector3.up * 0.2f, blocked ? Palette.Cream : Weapon.color);
            Audio.Play(blocked ? Sfx.Parry : heavy ? Sfx.Heavy : Sfx.Hit, blocked ? 0.4f : 0.8f);
            if (blocked) return;
            Hud.I.Number(at + Vector3.up * 0.8f, amount, critical);
            AddCombo();
        }

        void Deal(Animal a, float damage)
        {
            float amount = damage * PlayerStats.I.DamageBonus * Weapon.RankBonus(SaveSystem.Data.weaponRank[Slot]);
            Vfx.Slash(a.Chest, a.Chest - transform.position, Weapon.color);
            Audio.Play(Sfx.Hit, 0.8f);
            Hud.I.Number(a.Chest + Vector3.up * 0.6f, a.Hurt(amount, transform.position), false);
        }

        void AddCombo()
        {
            Combo++;
            if (Combo is 12 or 25 or 40) Audio.Play(Sfx.Level, 0.3f);
            comboUntil = Time.time + 3.5f;
            PlayerStats.I.AddEnergy(4);
        }

        /// <summary>Best enemy in the direction the player is pushing, or facing when idle.</summary>
        Enemy Target(float further = 0)
        {
            float range = SnapRange + further;
            if (Locked && Flat(Locked.transform.position - transform.position).magnitude < range) return Locked;
            var wish = motor.Wish();
            var aim = wish.sqrMagnitude > 0.05f ? wish.normalized : transform.forward;
            Enemy best = null;
            float bestScore = float.MaxValue;
            foreach (var e in EnemyDirector.I.Alive())
            {
                var to = e.transform.position - transform.position;
                float distance = Flat(to).magnitude;
                if (distance > range || Mathf.Abs(to.y) > 1.8f) continue;
                float score = distance + Vector3.Angle(aim, Flat(to)) * 0.045f;
                if (score >= bestScore) continue;
                best = e;
                bestScore = score;
            }
            return best;
        }

        // ---- Counters and executions ------------------------------------------------------

        void Parry()
        {
            if (Time.time < nextParry) return;
            var threat = EnemyDirector.I.Threat(transform.position);
            if (threat)
            {
                Counter(threat);
                return;
            }
            Cancel();
            nextParry = Time.time + 0.5f;
            parryUntil = Time.time + ParryWindow;
            swing = StartCoroutine(Hold());

            IEnumerator Hold()
            {
                motor.HoldForAttack();
                motor.Anim.Play("Block", 0.04f, 1, true);
                yield return new WaitForSeconds(ParryWindow + 0.08f);
                swing = null;
                motor.Release();
            }
        }

        /// <summary>Called by an enemy on its strike frame. Returns true when the player turned it aside.</summary>
        public bool TryDeflect(Enemy attacker)
        {
            if (Time.time > parryUntil) return false;
            if (attacker) Counter(attacker);
            else
            {
                Audio.Play(Sfx.Parry);
                PlayerStats.I.AddEnergy(10);
            }
            return true;
        }

        void Counter(Enemy e)
        {
            Cancel();
            Audio.Play(Sfx.Parry);
            Vfx.Burst(Vector3.Lerp(transform.position, e.transform.position, 0.5f) + Vector3.up * 1.3f, Palette.Gold, 22, 8, 0.1f, 0.3f);
            GameManager.I.SlowMotion(0.55f);
            CameraRig.I.Shake(0.3f);
            PlayerStats.I.AddEnergy(12);
            AddCombo();
            streakUntil = Time.time + StreakWindow;
            var stand = e.transform.position - Flat(e.transform.position - transform.position).normalized * 1.25f;
            motor.Strike("Counter", OnGround(stand), e.transform.position - transform.position, 0.2f, 0.75f);
            e.Countered(Weapon.damage * 3 * PlayerStats.I.DamageBonus, 0.42f);
        }

        void Execute(Enemy e)
        {
            Cancel();
            streakUntil = Time.time + StreakWindow;
            AddCombo();
            PlayerStats.I.AddEnergy(8);
            var stand = e.transform.position - Flat(e.transform.position - transform.position).normalized * 1.2f;
            motor.Strike("Counter", OnGround(stand), e.transform.position - transform.position, 0.22f, 0.6f);
            Draw(true);
            e.Execute(0.4f);
            // The last one standing gets a closer look.
            if (EnemyDirector.I.Hunting <= 1) CameraRig.I.Finish(1.1f);
        }

        // ---- Assassination ------------------------------------------------------------------

        /// <summary>An unaware enemy close behind cover, or directly below the player.</summary>
        public Enemy AssassinationTarget()
        {
            Enemy best = null;
            float bestDistance = float.MaxValue;
            foreach (var e in EnemyDirector.I.Alive())
            {
                if (!e.CanBeAssassinated) continue;
                var to = e.transform.position - transform.position;
                float flat = Flat(to).magnitude;
                bool above = to.y < -1.6f && to.y > -14 && flat < 4.5f;
                bool close = Mathf.Abs(to.y) < 1.4f && flat < (motor.Hidden ? 3.6f : 2.6f);
                if (!(above || close) || flat >= bestDistance) continue;
                best = e;
                bestDistance = flat;
            }
            return best;
        }

        public void Assassinate(Enemy e)
        {
            Cancel();
            bool air = transform.position.y - e.transform.position.y > 1.6f;
            var away = Flat(transform.position - e.transform.position);
            if (away.sqrMagnitude < 0.01f) away = -e.transform.forward;
            var stand = e.transform.position + away.normalized * 0.9f;
            float travel = air ? 0.42f : 0.3f;
            motor.Strike("Assassinate", OnGround(stand), e.transform.position - transform.position, travel, 0.95f);
            GameManager.I.SlowMotion(0.7f, 0.45f);
            PlayerStats.I.AddEnergy(20);
            e.Assassinated(travel);
            CameraRig.I.Finish(0.9f);
            Hud.I.Float(air ? Loc.T("Terkaman udara", "Air assassination") : Loc.T("Sirep senyap", "Silent kill"), Palette.Cream);
        }

        static Vector3 OnGround(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var hit, 4, Layers.World) ? hit.point + Vector3.up * 0.03f : p;

        // ---- Akik powers --------------------------------------------------------------------

        void UsePower()
        {
            if (!PlayerStats.I.SpendEnergy(Weapons.PowerCost))
            {
                Hud.I.Float(Loc.T("Tenaga batu belum cukup", "Not enough stone energy"), Palette.Fog);
                return;
            }
            Cancel();
            swing = StartCoroutine(Cast());
        }

        IEnumerator Cast()
        {
            motor.HoldForAttack();
            var aim = Target();
            if (aim) motor.FaceNow(aim.transform.position - transform.position);
            bool wide = Weapon.power is Power.Akar or Power.LimaWarna;
            motor.Anim.Play(wide ? "Burst" : "Cast", 0.06f, wide ? 1.9f : 1.3f, true);
            float windup = wide ? 0.42f : 0.28f;
            for (float t = 0; t < windup; t += Time.deltaTime)
            {
                var out_ = Random.onUnitSphere;
                Vfx.Mote(transform.position + Vector3.up * 1.1f + out_ * 1.6f, out_ * -4, Weapon.color, 0.14f, 0.35f);
                yield return null;
            }
            Vfx.Flash(transform.position + Vector3.up * 1.5f + transform.forward * 0.5f, Weapon.color, 16);
            CameraRig.I.Punch(6);
            Audio.Play(Sfx.Power);
            CameraRig.I.Shake(0.5f);
            float power = PlayerStats.I.DamageBonus * Weapon.RankBonus(SaveSystem.Data.weaponRank[Slot]);
            switch (Weapon.power)
            {
                case Power.Akar: Roots(power); break;
                case Power.GeniSawal: yield return Fire(power); break;
                case Power.Kilat: yield return Lightning(power); break;
                case Power.LimaWarna: FiveStones(power); break;
            }
            yield return new WaitForSeconds(0.25f);
            swing = null;
            motor.Release();
        }

        void Roots(float power)
        {
            const float radius = 7;
            PlayerStats.I.Heal(0.3f);
            Vfx.Ring(transform.position, Palette.Hijau, radius, 110);
            Vfx.Dust(transform.position, 6, 16);
            for (int i = 0; i < 26; i++)
            {
                var out_ = Quaternion.Euler(0, i * 137.5f, 0) * Vector3.forward * Mathf.Lerp(1.6f, radius, Mathf.Sqrt(i / 26f));
                Vfx.Sprout(OnGround(transform.position + out_), Random.Range(0.5f, 1.2f), Random.Range(1.1f, 2));
            }
            foreach (var e in EnemyDirector.I.Within(transform.position, radius))
            {
                for (int i = 0; i < 5; i++)
                    Vfx.Sprout(e.transform.position + Quaternion.Euler(0, i * 72, 0) * Vector3.forward * (e.Girth + 0.15f), Random.Range(1.3f, 1.9f), 3.3f);
                e.Root(3.5f);
                e.Hurt(16 * power, true);
            }
        }

        IEnumerator Fire(float power)
        {
            var origin = transform.position;
            var forward = transform.forward;
            var burned = new HashSet<Enemy>();
            for (int i = 1; i <= 6; i++)
            {
                float distance = i * 1.7f;
                for (int k = -2; k <= 2; k++) Vfx.Fire(OnGround(origin + Quaternion.Euler(0, k * 15, 0) * forward * distance), 1 + 0.12f * i);
                Vfx.Flash(origin + forward * distance + Vector3.up, Palette.Merah, 14);
                foreach (var e in EnemyDirector.I.Within(origin, distance + 1))
                {
                    if (Vector3.Angle(forward, Flat(e.transform.position - origin)) > 50 || !burned.Add(e)) continue;
                    e.Burn(12 * power, 4);
                    e.Hurt(45 * power, true);
                }
                yield return new WaitForSeconds(0.05f);
            }
        }

        IEnumerator Lightning(float power)
        {
            for (int i = 0; i < 5; i++)
            {
                Enemy next = null;
                float best = 11;
                foreach (var e in EnemyDirector.I.Alive())
                {
                    float d = Vector3.Distance(e.transform.position, transform.position) + e.TimesFlashed(i) * 4;
                    if (d >= best) continue;
                    next = e;
                    best = d;
                }
                if (!next) break;
                var left = transform.position + Vector3.up;
                var side = Quaternion.Euler(0, Random.Range(-50, 50), 0) * -Flat(next.transform.position - transform.position).normalized;
                var to = OnGround(next.transform.position + side * 1.1f);
                motor.Push(to - transform.position);
                motor.FaceNow(next.transform.position - transform.position);
                motor.Anim.Play(Chain[i % 2].clip, 0.02f, 2.4f, true);
                next.Flash();
                Vfx.Lightning(left, next.transform.position + Vector3.up * 1.2f, Palette.Kalimaya);
                Vfx.Lightning(next.transform.position + Vector3.up * 9 + Random.insideUnitSphere * 2, next.transform.position + Vector3.up, Palette.Kalimaya);
                Deal(next, 26 * power, true);
                GameManager.I.HitStop(0.04f);
                yield return new WaitForSeconds(0.13f);
            }
        }

        void FiveStones(float power)
        {
            Vfx.Ring(transform.position, Palette.Pancawarna, 3, 60);
            Color[] colors = { Palette.Hijau, Palette.Merah, Palette.Kalimaya, Palette.Pancawarna, Palette.Cream };
            for (int i = 0; i < colors.Length; i++)
            {
                var out_ = Quaternion.Euler(0, (i - 2) * 38, 0) * transform.forward + Vector3.up * 0.7f;
                Projectile.Launch(transform.position + Vector3.up * 1.4f, out_ * 9, colors[i], 24 * power, true);
            }
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);
    }
}
