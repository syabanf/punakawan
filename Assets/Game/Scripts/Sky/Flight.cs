using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>
    /// Petruk carried by the stone, for the sky mode: flight with weight along the camera, blows at close quarters, a held beam,
    /// sparks that seek, a shield that turns bolts around, a rolling dash, and a dive that breaks the ground.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class Flight : MonoBehaviour
    {
        public static Flight I { get; private set; }

        const float Cruise = 15, Rush = 34, Top = 46, Sonic = 31, Firing = 9, Climb = 13;
        const float Range = 120, BeamDamage = 105, BeamCost = 15, Recovery = 14;
        const float SparkCost = 8, ShieldCost = 14, SlamCost = Weapons.PowerCost;
        const float SlamRadius = 13, SlamDamage = 190;
        const float Reach = 10, RollSeconds = 0.5f;
        /// <summary>The chain of blows on the left button, and the kick on the right: clip, frame of contact, last frame, damage.</summary>
        static readonly (string clip, float contact, float end, float damage)[] Blows = { ("Jotos", 8, 22, 55), ("JotosKiri", 8, 22, 60), ("Godam", 11, 26, 110) };
        static readonly (string clip, float contact, float end, float damage) Kick = ("Tumit", 9, 24, 95);

        public static bool Shielded => I && Time.time < I.shieldUntil;
        public float Speed => velocity.magnitude;
        public Vector3 Velocity => velocity;
        /// <summary>Degrees the body leans forward.</summary>
        public float Tilt { get; private set; }
        /// <summary>Degrees the body rolls into a turn.</summary>
        public float Bank { get; private set; }
        /// <summary>What the crosshair rests on.</summary>
        public IFoe Target { get; private set; }
        public bool Beaming { get; private set; }
        /// <summary>The beam ran dry and waits for some energy.</summary>
        public bool Spent { get; private set; }

        /// <summary>His hands are busy: he strikes, fires or guards.</summary>
        public bool Fighting => busy || Beaming || Time.time < poseUntil;

        PlayerController motor;
        Transform hand, view;
        Shaft beam;
        /// <summary>Where the beam lands.</summary>
        Vector3 touch;
        GameObject shield;
        Vector3 velocity, aim;
        TrailRenderer[] trails;
        float shieldUntil, nextSpark, nextDash, dashUntil, nextTick, poseUntil, nextHum, nextSkim, surge, rollUntil, rollSide, chainUntil;
        int blow;
        bool busy, boomed;

        void Awake()
        {
            I = this;
            motor = GetComponent<PlayerController>();
            hand = Kain.Find(transform, "weapon.R");
            view = Camera.main.transform;
            beam = Shaft.Make("Sinar akik", null, Palette.Hijau, 1.1f, true);
            trails = System.Array.ConvertAll(new[] { "hand.L", "hand.R", "foot.L", "foot.R" }, bone => Vfx.Trail(Kain.Find(transform, bone), Vector3.zero, Palette.Hijau.Alpha(0.6f), 0, 0.5f));
            PlayerStats.I.Damaged += Struck;
            shield = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(shield.GetComponent<Collider>());
            shield.transform.SetParent(transform, false);
            shield.transform.localPosition = Vector3.up;
            shield.GetComponent<Renderer>().sharedMaterial = GameAssets.I.shield;
            shield.SetActive(false);
        }

        void OnDestroy() => PlayerStats.I.Damaged -= Struck;

        void Update()
        {
            Beaming = false;
            if (motor.Motion == Motion.Dead) Sink();
            else if (motor.Motion == Motion.Fly && GameManager.Playing && !busy) Fly();
            if (!Beaming) beam.Hide();
            float open = Mathf.Clamp01((shieldUntil - Time.time) * 6);
            shield.SetActive(open > 0);
            shield.transform.localScale = Vector3.one * (2.9f * open);
        }

        /// <summary>After the pose of this frame, or the beam would trail behind the hand.</summary>
        void LateUpdate()
        {
            if (Beaming) beam.Show(hand.position, touch);
        }

        void Fly()
        {
            Aim();
            bool dashing = Time.time < dashUntil;
            if (GameInput.AttackHeld && !dashing && !Shielded && Time.time > poseUntil - 0.12f && Prey() is { } foe)
            {
                if (Time.time > chainUntil) blow = 0;
                StartCoroutine(Lunge(foe, Blows[blow], blow == Blows.Length - 1));
                blow = (blow + 1) % Blows.Length;
                return;
            }
            Beaming = GameInput.AttackHeld && !Spent && !dashing && !Shielded && Time.time > poseUntil;
            var energy = PlayerStats.I;
            if (Beaming)
            {
                energy.SpendEnergy(Mathf.Min(energy.Energy, BeamCost * Time.deltaTime));
                Spent = energy.Energy < 1;
                Beam();
            }
            else
            {
                energy.AddEnergy(Recovery * Time.deltaTime);
                if (energy.Energy > 18) Spent = false;
            }

            var move = GameInput.Move;
            var wish = view.rotation * new Vector3(move.x, 0, move.y);
            bool rushing = GameInput.Sprint && move.sqrMagnitude > 0.1f && !Beaming;
            if (!dashing) Steer(wish, rushing);
            velocity = Siege.I.Contain(transform.position, velocity);
            // The wind carries him along, and he never hangs quite still.
            var drift = Cuaca.I.Wind * 0.3f + Vector3.up * (0.35f * Mathf.Cos(Time.time * 1.9f));
            motor.Glide(velocity + (Beaming || Shielded ? Vector3.zero : drift));
            Pose(rushing);
            Wake();

            if (GameInput.Down(Act.Heavy))
            {
                if (Prey() is { } near) StartCoroutine(Lunge(near, Kick, true));
                else Sparks();
            }
            if (GameInput.Down(Act.Counter)) Shield();
            if (GameInput.Down(Act.Dodge)) Dash(wish.sqrMagnitude > 0.05f ? wish.normalized : -Flat(view.forward));
            if (GameInput.Down(Act.Power)) StartCoroutine(Slam());
        }

        /// <summary>Slow flight obeys at once. Fast flight has weight: it gathers speed, and turns in an arc.</summary>
        void Steer(Vector3 wish, bool rushing)
        {
            float dt = Time.deltaTime, speed = Speed;
            var climb = Vector3.up * (GameInput.Rise * Climb);
            surge = Mathf.MoveTowards(surge, rushing && speed > Rush - 3 ? 1 : 0, (rushing ? 0.4f : 1.5f) * dt);
            var goal = wish * (Beaming || Shielded ? Firing : rushing ? Mathf.Lerp(Rush, Top, surge) : Cruise) + climb;
            if (speed > Cruise + 2 && goal.sqrMagnitude > 1)
            {
                var way = Vector3.RotateTowards(velocity, goal, Mathf.Lerp(3.6f, 1.9f, Mathf.InverseLerp(Cruise, Top, speed)) * dt, 0);
                velocity = way.normalized * Mathf.MoveTowards(speed, goal.magnitude, (goal.magnitude > speed ? 26 : 34) * dt);
            }
            else velocity = Vector3.Lerp(velocity, goal, 1 - Mathf.Exp(-(goal.sqrMagnitude > 1 ? 3.6f : 3) * dt));

            if (speed > Sonic && !boomed) Boom();
            else if (speed < Sonic - 8) boomed = false;
            if (speed > 21 && goal.sqrMagnitude < 1 && Time.time > poseUntil) Brake();
        }

        /// <summary>Breaking into a rush: a ring of vapour stands in the air behind him.</summary>
        void Boom()
        {
            boomed = true;
            CameraRig.I.Punch(10);
            CameraRig.I.Shake(0.5f);
            Audio.Play(Sfx.Heavy, 0.45f);
            var turn = Quaternion.LookRotation(velocity);
            var at = transform.position + Vector3.up;
            for (int i = 0; i < 46; i++)
            {
                var out_ = turn * Quaternion.Euler(0, 0, i * 360 / 46f) * Vector3.right;
                Vfx.Mote(at + out_ * 0.8f, out_ * Random.Range(11f, 15f) + velocity * 0.12f, i % 3 == 0 ? Palette.Hijau : Palette.Cream.Alpha(0.6f), Random.Range(0.25f, 0.55f), Random.Range(0.4f, 0.7f));
            }
        }

        /// <summary>Arms and legs thrown forward against the air.</summary>
        void Brake()
        {
            poseUntil = Time.time + 0.55f;
            motor.Anim.Play("Rem", 0.08f, 1.25f, true);
            CameraRig.I.Punch(-6);
            Audio.Play(Sfx.Swing, 0.5f);
            for (int i = 0; i < 14; i++)
                Vfx.Mote(transform.position + Vector3.up + Random.insideUnitSphere * 0.7f, velocity * Random.Range(0.4f, 0.8f) + Random.insideUnitSphere * 3, Palette.Cream.Alpha(0.5f), 0.4f, 0.5f);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z).normalized;

        void Pose(bool rushing)
        {
            float dt = Time.deltaTime, speed = Speed;
            bool acting = Time.time < poseUntil, faceAim = Beaming || Shielded || acting || speed < 4;
            var ahead = faceAim ? Flat(view.forward) : Flat(velocity);
            float turned = Vector3.SignedAngle(transform.forward, ahead, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(ahead), (faceAim ? 14 : 8) * dt);

            // The head points where he flies: level flight lays him flat, a climb stands him up, a dive tips him over.
            float level = speed < 1 ? 0 : 90 - Mathf.Asin(velocity.y / speed) * Mathf.Rad2Deg;
            float goal = Beaming || Shielded ? 10 + 1.2f * Vector3.Dot(velocity, transform.forward) : acting ? 12 : level * Mathf.InverseLerp(3, Rush * 0.75f, speed) * 0.9f;
            Tilt = Mathf.Lerp(Tilt, goal, (acting ? 9 : 5) * dt);
            // He rolls into a turn before the turn itself, and into a sideways slip.
            float swing = -turned * 1.5f - Vector3.Dot(velocity, transform.right) * (faceAim ? 1.4f : 0);
            Bank = Mathf.Lerp(Bank, Mathf.Clamp(swing, -62, 62), 4.5f * dt);
            float roll = Time.time < rollUntil ? 360 * rollSide * Mathf.SmoothStep(0, 1, 1 - (rollUntil - Time.time) / RollSeconds) : 0;
            motor.Anim.Lean(Tilt, Bank + roll, 1);

            if (acting) return;
            motor.Anim.Play(Shielded ? "Perisai" : Beaming ? "Sinar" : speed < 5 ? "Layang" : speed < 20 ? "Luncur" : velocity.y < -0.75f * speed ? "Tukik" : "Terbang", 0.28f, speed > 20 ? 1.3f : 1);
            if (rushing && Random.value < 40 * dt)
                Vfx.Mote(transform.position + Vector3.up + Random.insideUnitSphere * 0.5f, velocity * 0.3f, Palette.Hijau, 0.16f, 0.5f);
        }

        /// <summary>Threads of vapour from hands and feet, and spray or dust where he skims a surface.</summary>
        void Wake()
        {
            float strength = Mathf.InverseLerp(14, Rush, Speed);
            foreach (var trail in trails)
            {
                trail.emitting = strength > 0;
                trail.widthMultiplier = 0.05f + 0.1f * strength;
            }
            if (strength < 0.4f || Time.time < nextSkim) return;
            nextSkim = Time.time + 0.05f;
            if (transform.position.y < Siege.Sea + 6 && Siege.OverSea(transform.position)) Vfx.Splash(Siege.Ground(transform.position), 1.1f);
            if (!Physics.Raycast(transform.position, Vector3.down, out var below, 5, Layers.World) || below.point.y < Siege.Sea) return;
            Vfx.Dust(below.point, 2.6f, 2);
        }

        // ---- Hand to hand ------------------------------------------------------------------

        /// <summary>The foe within reach of a lunge, preferring the one he looks at.</summary>
        IFoe Prey()
        {
            if (Kunci.I.Target is { } held) return Vector3.Distance(held.Core, transform.position) - held.Girth < Reach + 4 ? held : null;
            IFoe best = null;
            float least = Reach;
            foreach (var foe in EnemyDirector.I.Foes)
            {
                var to = foe.Core - (transform.position + Vector3.up);
                float gap = to.magnitude - foe.Girth + Vector3.Angle(view.forward, to) * 0.06f;
                if (gap >= least || Vector3.Dot(view.forward, to) < 0) continue;
                least = gap;
                best = foe;
            }
            return best;
        }

        /// <summary>Flies at the foe and lands the blow on its contact frame. The last one of a chain throws both apart.</summary>
        IEnumerator Lunge(IFoe foe, (string, float, float, float) strike, bool last)
        {
            busy = true;
            var (clip, contact, end, damage) = strike;
            const float rate = 1.35f;
            motor.Anim.Play(clip, 0.06f, rate, true);
            motor.Protect((contact + 2) / 30 / rate);
            Audio.Play(Sfx.Swing, 0.8f);
            poseUntil = Time.time + end / 30 / rate;
            float hit = contact / 30 / rate;
            for (float t = 0; t < hit; t += Time.deltaTime)
            {
                var to = foe.Core - (transform.position + Vector3.up);
                float left = Mathf.Max(0, to.magnitude - foe.Girth * 0.8f - 0.7f);
                velocity = Vector3.ClampMagnitude(to.normalized * (left / Mathf.Max(hit - t, 0.03f)), 70);
                motor.Glide(velocity);
                motor.FaceNow(to);
                Tilt = Mathf.Lerp(Tilt, Mathf.Clamp(-Mathf.Asin(to.normalized.y) * Mathf.Rad2Deg, -50, 60) + 14, 14 * Time.deltaTime);
                motor.Anim.Lean(Tilt, Bank = Mathf.Lerp(Bank, 0, 10 * Time.deltaTime), 1);
                Wake();
                yield return null;
            }
            var gap = foe.Core - (transform.position + Vector3.up);
            if (EnemyDirector.I.Foes.Contains(foe) && gap.magnitude < foe.Girth + 2.6f)
            {
                var at = foe.Core - gap.normalized * (foe.Girth * 0.7f);
                foe.Strike(damage, true);
                PlayerStats.I.AddEnergy(5);
                Audio.Play(last ? Sfx.Heavy : Sfx.Hit);
                Vfx.Slash(at, gap, last ? Palette.Gold : Palette.Hijau);
                Vfx.Burst(at, Palette.Cream, last ? 34 : 16, last ? 15 : 9, 0.1f, 0.35f);
                CameraRig.I.Shake(last ? 0.9f : 0.4f);
                CameraRig.I.Punch(last ? -11 : -5);
                // The blow bites: time stops for a blink.
                GameManager.I.SlowMotion(last ? 0.13f : 0.07f, 0.05f);
                velocity = last ? -gap.normalized * 5 : velocity * 0.15f;
            }
            else velocity *= 0.4f;
            for (float t = hit; t < end / 30 / rate * 0.8f; t += Time.deltaTime)
            {
                velocity *= Mathf.Exp(-5 * Time.deltaTime);
                motor.Glide(velocity);
                motor.Anim.Lean(Tilt = Mathf.Lerp(Tilt, 8, 6 * Time.deltaTime), Bank, 1);
                yield return null;
            }
            chainUntil = Time.time + 0.7f;
            busy = false;
        }

        /// <summary>A hit in the air folds the body and knocks it back.</summary>
        void Struck()
        {
            if (busy || motor.Motion != Motion.Fly) return;
            poseUntil = Time.time + 0.42f;
            motor.Anim.Play("Kena", 0.05f, 1.3f, true);
            motor.GetComponent<Luwes>().Jolt(-transform.forward, 1.6f);
            velocity = velocity * 0.35f - transform.forward * 7;
        }

        // ---- The stone ---------------------------------------------------------------------

        /// <summary>Finds the foe closest to the crosshair and the point the hand should aim for.</summary>
        void Aim()
        {
            var ray = new Ray(view.position, view.forward);
            Target = Kunci.I.Target is { } held && (held.Core - ray.origin).magnitude < Range ? held : null;
            float best = Target == null ? 1 : 0;
            foreach (var foe in EnemyDirector.I.Foes)
            {
                var to = foe.Core - ray.origin;
                float along = Vector3.Dot(to, ray.direction);
                if (along < 3 || along > Range) continue;
                // How far off the line it is, against its size and a little help that grows with distance.
                float off = Vector3.Cross(ray.direction, to).magnitude / (foe.Girth + 0.4f + along * 0.045f);
                if (off >= best || Physics.Linecast(ray.origin, foe.Core - to.normalized * foe.Girth, Layers.World)) continue;
                best = off;
                Target = foe;
            }
            aim = Target != null ? Target.Core : Physics.Raycast(ray, out var hit, Range, Layers.World) ? hit.point : ray.GetPoint(Range);
        }

        void Beam()
        {
            var from = hand.position;
            var way = aim - from;
            var end = aim;
            bool blocked = Physics.Raycast(from, way.normalized, out var wall, way.magnitude - (Target?.Girth ?? 0), Layers.World);
            if (blocked) end = wall.point;
            else if (Target != null) end = aim - way.normalized * (Target.Girth * 0.5f);
            beam.Width = 0.95f + 0.35f * Mathf.PerlinNoise(Time.time * 14, 0);
            touch = end;
            Vfx.Flash(end, Palette.Hijau, 9);
            Vfx.Mote(end, Vector3.zero, Color.Lerp(Palette.Hijau, Color.white, 0.4f), Random.Range(1.1f, 1.8f), 0.05f);
            Vfx.Mote(from, way.normalized * 3, Palette.Hijau, 0.3f + 0.12f * Random.value, 0.05f);
            if (Time.time > nextHum)
            {
                nextHum = Time.time + 0.32f;
                Audio.Play(Sfx.Power, 0.16f);
            }
            if (Time.time < nextTick) return;
            const float tick = 0.1f;
            nextTick = Time.time + tick;
            Vfx.Burst(end, Palette.Hijau, 5, 7, 0.09f, 0.35f);
            CameraRig.I.Shake(0.07f);
            if (blocked) Vfx.Dust(end, 0.8f, 1);
            else Target?.Strike(BeamDamage * tick, false);
        }

        static bool Pay(float energy)
        {
            if (PlayerStats.I.SpendEnergy(energy)) return true;
            Hud.I.Float(Loc.T("Tenaga batu belum cukup", "Not enough stone energy"), Palette.Fog);
            return false;
        }

        void Sparks()
        {
            if (Time.time < nextSpark || !Pay(SparkCost)) return;
            nextSpark = Time.time + 0.75f;
            poseUntil = Time.time + 0.5f;
            motor.Anim.Play("Tebar", 0.05f, 1.4f, true);
            Audio.Play(Sfx.Loose);
            var from = transform.position + Vector3.up * 1.3f + view.forward;
            for (int i = 0; i < 5; i++)
            {
                var spread = Quaternion.AngleAxis(i * 72, Vector3.forward) * Quaternion.Euler(14, 0, 0);
                Projectile.Launch(from, Quaternion.LookRotation(aim - from) * spread * Vector3.forward * 36, Palette.Hijau, 30, true);
            }
        }

        void Shield()
        {
            if (Shielded || !Pay(ShieldCost)) return;
            const float seconds = 1.9f;
            shieldUntil = Time.time + seconds;
            motor.Protect(seconds);
            Audio.Play(Sfx.Parry, 0.7f);
            Vfx.Burst(transform.position + Vector3.up, Palette.Hijau, 24, 8, 0.1f, 0.4f, 0);
        }

        void Dash(Vector3 way)
        {
            if (Time.time < nextDash) return;
            nextDash = Time.time + 0.9f;
            dashUntil = Time.time + 0.28f;
            velocity = way * 46;
            rollUntil = Time.time + RollSeconds;
            rollSide = Vector3.Dot(way, transform.right) > 0 ? -1 : 1;
            poseUntil = Time.time + RollSeconds;
            motor.Anim.Play("Putar", 0.06f, 18 / 30f / RollSeconds, true);
            motor.Protect(0.4f);
            CameraRig.I.Punch(9);
            Audio.Play(Sfx.Swing);
            Vfx.Burst(transform.position + Vector3.up, Palette.Hijau, 22, 6, 0.14f, 0.5f, 0);
        }

        /// <summary>Rises for a moment, then falls like a stone on the ground under the crosshair.</summary>
        IEnumerator Slam()
        {
            if (!Pay(SlamCost)) yield break;
            busy = true;
            motor.Protect(3);
            var ground = Siege.Ground(aim) + Vector3.up * 0.2f;
            Vfx.Danger(ground, SlamRadius, 0.9f);
            motor.Anim.Play("Mekar", 0.08f, 1.15f, true);
            motor.FaceNow(ground - transform.position);
            Audio.Play(Sfx.Power);
            for (float t = 0; t < 0.42f; t += Time.deltaTime)
            {
                motor.Glide(Vector3.up * (16 * (1 - t / 0.42f)));
                Tilt = Mathf.Lerp(Tilt, 0, 8 * Time.deltaTime);
                motor.Anim.Lean(Tilt, 0, 1);
                yield return null;
            }
            CameraRig.I.Punch(14);
            motor.Anim.Play("Tukik", 0.12f, 1.5f);
            for (float t = 0; t < 2.4f; t += Time.deltaTime)
            {
                var way = ground - transform.position;
                if (way.magnitude < 1.5f) break;
                // Roofs and walls on the way stop the dive.
                if (motor.Glide(Vector3.ClampMagnitude(way.normalized * 85, way.magnitude / Time.deltaTime)) != CollisionFlags.None && t > 0.1f) break;
                // Head first, all the way down.
                Tilt = Mathf.Lerp(Tilt, 90 - Mathf.Asin(way.normalized.y) * Mathf.Rad2Deg, 12 * Time.deltaTime);
                motor.Anim.Lean(Tilt, 0, 1);
                Vfx.Mote(transform.position + Vector3.up + Random.insideUnitSphere * 0.6f, -way.normalized * 5, Palette.Gold, 0.5f, 0.4f);
                Vfx.Mote(transform.position + Vector3.up + Random.insideUnitSphere * 0.4f, -way.normalized * 3, Palette.Hijau, 0.35f, 0.5f);
                yield return null;
            }
            motor.Anim.Lean(Tilt = Bank = 0, 0, 1);
            Land();
            yield return new WaitForSeconds(0.45f);
            velocity = Vector3.up * 10;
            busy = false;
        }

        void Land()
        {
            var at = transform.position;
            motor.Anim.Play("PlungeLand", 0.04f, 1, true);
            Audio.Play(Sfx.Heavy);
            Audio.Play(Sfx.Kill, 0.8f);
            CameraRig.I.Shake(1.4f);
            GameManager.I.SlowMotion(0.35f);
            Vfx.Slam(at, Palette.Gold, SlamRadius);
            Vfx.Ring(at, Palette.Hijau, SlamRadius * 0.7f);
            for (int i = 0; i < 14; i++)
            {
                float out_ = i < 5 ? 3.5f : 8.5f, turn = i < 5 ? i * 72 : i * 40;
                Vfx.Fire(Siege.Ground(at + Quaternion.Euler(0, turn, 0) * Vector3.forward * out_), 1.7f);
            }
            foreach (var foe in new List<IFoe>(EnemyDirector.I.Foes))
            {
                float gap = Vector3.Distance(foe.Core, at) - foe.Girth;
                if (gap < SlamRadius) foe.Strike(SlamDamage * Mathf.Lerp(1, 0.5f, gap / SlamRadius), true);
            }
        }

        /// <summary>A beaten Petruk drifts down.</summary>
        void Sink()
        {
            velocity = Vector3.zero;
            Tilt = 0;
            motor.Anim.Lean(0, 0, 1);
            var ground = Siege.Ground(transform.position);
            transform.position = Vector3.MoveTowards(transform.position, ground, 14 * Time.deltaTime);
        }

        /// <summary>A ring of light throws him forward.</summary>
        public void Boost()
        {
            surge = 1;
            velocity = velocity.normalized * Top;
            PlayerStats.I.AddEnergy(20);
            CameraRig.I.Punch(9);
            Audio.Play(Sfx.Pickup);
        }

        /// <summary>Back into the air with a moment of safety.</summary>
        public void Rise(Vector3 at)
        {
            StopAllCoroutines();
            busy = Spent = false;
            motor.Teleport(at);
            motor.TakeOff();
            motor.Protect(3);
            PlayerStats.I.Refill();
            PlayerStats.I.AddEnergy(PlayerStats.MaxEnergy);
        }
    }
}
