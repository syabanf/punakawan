using System;
using System.Collections;
using UnityEngine;

namespace Akik
{
    public enum Motion { Ground, Air, Climb, Dodge, Attack, Scripted, Dead, Fly }

    /// <summary>Freerunning: run, sprint, vault, climb any wall, mantle ledges, leap of faith, dodge roll.</summary>
    [RequireComponent(typeof(CharacterController), typeof(CharacterAnim), typeof(PlayerBow)), RequireComponent(typeof(Panjat), typeof(Kunci))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController I { get; private set; }

        [Header("Speed")]
        [SerializeField] float run = 5.4f;
        [SerializeField] float sprint = 8.8f, sneak = 2.1f, aimWalk = 1.3f, climb = 1.9f, acceleration = 24, braking = 32, turn = 11;
        [Header("Air")]
        [SerializeField] float gravity = 24;
        [SerializeField] float jumpHeight = 1.7f, safeFall = 11;

        public Motion Motion { get; private set; } = Motion.Ground;
        public bool Crouching { get; private set; }
        public bool Invulnerable => Motion is Motion.Scripted or Motion.Dead || Time.time < invulnerableUntil;
        /// <summary>Crouched in tall grass: enemies have to step on the player to notice.</summary>
        public bool Hidden => Crouching && Motion is Motion.Ground && HideSpot.Covers(transform.position);
        /// <summary>Speed over the ground; enemies hear a sprint from further away.</summary>
        public float Speed => new Vector3(planar.x, 0, planar.z).magnitude;
        /// <summary>A light attack now comes out of the dodge.</summary>
        public bool JustDodged => Time.time - dodgedAt < 0.75f && Motion is Motion.Ground;
        /// <summary>The dodge began a moment ago, so a blow that lands now was read in time.</summary>
        public bool DodgeFresh => Motion == Motion.Dodge && Time.time - dodgedAt < 0.27f;
        /// <summary>Enough air below for a plunging blow.</summary>
        public bool HighEnough => !Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, 1.5f, Layers.World);
        public CharacterAnim Anim { get; private set; }
        public bool Visible
        {
            set { foreach (var r in GetComponentsInChildren<Renderer>()) r.forceRenderingOff = !value; }
        }

        const float Radius = 0.32f, WallGap = 0.42f;

        CharacterController body;
        PlayerCombat combat;
        PlayerBow bow;
        Panjat grip;
        Vector3 planar, lastPlanar, wallNormal, checkpoint;
        Vector2 lean;
        float vertical, fallStart, lastGrounded, invulnerableUntil, blockedTime, stepTimer, climbLock, pull, landedUntil, dodgedAt = -9;
        /// <summary>Metres of water over the feet.</summary>
        float wading;
        Coroutine scripted;

        void Awake()
        {
            I = this;
            body = GetComponent<CharacterController>();
            combat = GetComponent<PlayerCombat>();
            bow = GetComponent<PlayerBow>();
            grip = GetComponent<Panjat>();
            Anim = GetComponent<CharacterAnim>();
            checkpoint = transform.position;
        }

        void Update()
        {
            if (!GameManager.Playing)
            {
                if (Motion == Motion.Ground) Anim.Play("Idle", 0.2f);
                return;
            }
            switch (Motion)
            {
                case Motion.Ground: Ground(); break;
                case Motion.Air: Air(); break;
                case Motion.Climb: Climb(); break;
                case Motion.Dodge or Motion.Attack: Fall(); break;
            }
            if (transform.position.y < -20) Teleport(checkpoint);
        }

        /// <summary>Stick input turned into a world direction relative to the camera.</summary>
        public Vector3 Wish()
        {
            var m = GameInput.Move;
            return Quaternion.Euler(0, CameraRig.I.Yaw, 0) * new Vector3(m.x, 0, m.y);
        }

        void Ground()
        {
            var wish = Wish();
            bool moving = wish.sqrMagnitude > 0.02f;
            bool sprinting = GameInput.Sprint && moving && !bow.Aiming;
            if (sprinting) Crouching = false;
            float speed = bow.Aiming ? aimWalk : Crouching ? sneak : (sprinting ? sprint : run) * Wardrobe.Perks.speed;
            wading = Waters.Depth(transform.position);
            speed *= Mathf.Lerp(1, 0.5f, wading / 0.9f);
            planar = Vector3.MoveTowards(planar, wish * speed, (moving ? acceleration : braking) * Time.deltaTime);
            if (!bow.Aiming) Face(wish);
            body.Move((planar + Vector3.down * 5) * Time.deltaTime);

            if (body.isGrounded) lastGrounded = Time.time;
            else if (Time.time - lastGrounded > 0.1f)
            {
                vertical = 0;
                EnterAir();
                return;
            }

            if (GameInput.Down(Act.Crouch)) Crouching = !Crouching;
            if (GameInput.Down(Act.Dodge)) StartDodge(moving ? wish.normalized : -transform.forward);
            else if (GameInput.Down(Act.Jump))
            {
                if (!TryParkour(moving ? wish.normalized : transform.forward)) Jump();
            }
            else if (sprinting) TryParkour(wish.normalized);
            if (Motion == Motion.Ground) AnimateGround(moving, sprinting);
        }

        void AnimateGround(bool moving, bool sprinting)
        {
            float s = Speed;
            if (Time.time < landedUntil && !moving && s < 2) return;
            if (bow.Aiming) Anim.Play(bow.Clip(moving), 0.12f);
            else if (!moving && s < 0.6f)
                Anim.Play(Crouching ? "CrouchIdle" : EnemyDirector.I.InCombat ? combat.Weapon.Guard : "Idle", 0.22f);
            else Anim.Step(Crouching ? "CrouchWalk" : sprinting && s > run ? "Sprint" : s < 1.9f ? "Walk" : "Run", s);

            stepTimer -= s * Time.deltaTime;
            if (stepTimer > 0 || s < 1) return;
            stepTimer = 2.1f;
            if (wading > 0.1f)
            {
                Audio.Play(Sfx.Splash, Crouching ? 0.1f : 0.35f);
                Vfx.Splash(transform.position + Vector3.up * wading, Crouching ? 0.15f : 0.45f);
                return;
            }
            Audio.Play(Sfx.Step, Crouching ? 0.12f : 0.4f);
            if (sprinting) Vfx.Dust(transform.position, 0.8f, 2);
        }

        /// <summary>Tips the body into turns and starts, measured from how the velocity changes.</summary>
        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0 || Siege.On) return;
            var change = transform.InverseTransformDirection((planar - lastPlanar) / dt);
            lastPlanar = planar;
            bool upright = Motion != Motion.Ground || bow.Aiming;
            var goal = upright ? Vector2.zero : new Vector2(Mathf.Clamp(change.z * 0.5f, -9, 9), Mathf.Clamp(-change.x * 0.45f, -13, 13));
            lean = Vector2.Lerp(lean, goal, 1 - Mathf.Exp(-9 * dt));
            Anim.Lean(lean.x, lean.y);
        }

        void Face(Vector3 direction)
        {
            if (direction.sqrMagnitude < 0.02f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), turn * Time.deltaTime);
        }

        public void FaceNow(Vector3 direction)
        {
            direction.y = 0;
            if (direction.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(direction);
        }

        void Jump()
        {
            vertical = Mathf.Sqrt(2 * gravity * jumpHeight);
            Crouching = false;
            Audio.Play(Sfx.Jump);
            EnterAir("Jump");
        }

        void EnterAir(string clip = "Fall")
        {
            Motion = Motion.Air;
            fallStart = transform.position.y;
            Anim.Play(clip, 0.12f, 1, clip == "Jump");
        }

        void Air()
        {
            var wish = Wish();
            planar = Vector3.MoveTowards(planar, wish * Mathf.Max(run, Speed), 12 * Time.deltaTime);
            Face(wish);
            vertical -= gravity * Time.deltaTime;
            fallStart = Mathf.Max(fallStart, transform.position.y);
            var flags = body.Move((planar + Vector3.up * vertical) * Time.deltaTime);
            if ((flags & CollisionFlags.Above) != 0) vertical = Mathf.Min(vertical, 0);
            if (vertical < -3) Anim.Play("Fall", 0.25f);

            if (body.isGrounded && vertical < 0)
            {
                Land(fallStart - transform.position.y);
                return;
            }
            if (Time.time > climbLock && wish.sqrMagnitude > 0.2f && WallAhead(wish.normalized, 0.75f, out var hit)) Grab(hit);
        }

        void Land(float drop)
        {
            Motion = Motion.Ground;
            lastGrounded = Time.time;
            Audio.Play(Sfx.Land, Mathf.Clamp01(0.3f + drop * 0.1f));
            if (drop > 1.5f) Vfx.Dust(transform.position, Mathf.Min(1 + drop * 0.3f, 4), 8);
            if (drop > safeFall)
            {
                CameraRig.I.Shake(0.5f);
                PlayerStats.I.Hurt((drop - safeFall) * 7);
            }
            else if (drop > 3.5f && Speed > 3) StartDodge(planar.normalized);
            if (Motion != Motion.Ground || drop < 0.8f || Speed > 2) return;
            landedUntil = Time.time + 0.4f;
            Anim.Play("Land", 0.05f, 1, true);
        }

        // ---- Parkour ----------------------------------------------------------------

        /// <summary>Picks the move that fits the obstacle ahead: vault, mantle or climb.</summary>
        bool TryParkour(Vector3 direction)
        {
            var feet = transform.position;
            if (!Physics.Raycast(feet + Vector3.up * 0.45f, direction, out var low, 1.1f, Layers.World) || Mathf.Abs(low.normal.y) > 0.4f)
                return false;
            var into = -Flat(low.normal);
            if (Vector3.Dot(into, direction) < 0.5f) return false;

            var probe = feet + into * (low.distance + 0.3f) + Vector3.up * 2.5f;
            if (Physics.Raycast(probe, Vector3.down, out var top, 2.2f, Layers.World) && top.normal.y > 0.6f)
            {
                float height = top.point.y - feet.y;
                if (height < body.stepOffset) return false;
                var beyond = feet + into * (low.distance + 1.7f) + Vector3.up * (height + 0.6f);
                bool thin = Physics.Raycast(beyond, Vector3.down, out var far, height + 1.2f, Layers.World) && far.point.y < top.point.y - 0.3f;
                if (height < 1.35f && thin && Fits(far.point))
                {
                    var over = top.point + Vector3.up * 0.15f;
                    Script(Travel("Vault", 0.44f, into * sprint * 0.8f, over, far.point));
                    return true;
                }
                if (Fits(top.point))
                {
                    float seconds = height < 1.35f ? 0.42f : 0.7f;
                    grip.Ledge(new Vector3(low.point.x, top.point.y, low.point.z), -into, seconds * 0.7f);
                    Script(Travel("Mantle", seconds, into * 2, Above(top.point), top.point));
                    return true;
                }
            }
            if (!WallAhead(into, 1.1f, out var wall)) return false;
            Grab(wall);
            return true;
        }

        bool WallAhead(Vector3 direction, float distance, out RaycastHit hit) =>
            Feel(transform.position + Vector3.up * 1.2f - direction * 0.2f, 0.18f, direction, distance + 0.2f, out hit)
            && Mathf.Abs(hit.normal.y) < 0.35f && Vector3.Dot(-hit.normal, direction) > 0.5f;

        /// <summary>A sphere cast that reports the surface itself: the sphere alone takes the edge of a beam for a slope.</summary>
        static bool Feel(Vector3 origin, float radius, Vector3 direction, float distance, out RaycastHit hit)
        {
            if (!Physics.SphereCast(origin, radius, direction, out hit, distance, Layers.World)) return false;
            if (Physics.Raycast(hit.point - direction * 0.1f, direction, out var face, 0.35f, Layers.World)) hit = face;
            return true;
        }

        void Grab(RaycastHit wall)
        {
            Motion = Motion.Climb;
            Crouching = false;
            wallNormal = Flat(wall.normal);
            planar = Vector3.zero;
            blockedTime = 0;
            Audio.Play(Sfx.Land, 0.3f);
            Anim.Play("Climb", 0.12f, 0);
            grip.Grab(wallNormal);
        }

        void Climb()
        {
            var input = GameInput.Move;
            if (GameInput.Down(Act.Crouch) || GameInput.Down(Act.Dodge))
            {
                LeaveWall(wallNormal * 1.5f, 0);
                return;
            }
            if (GameInput.Down(Act.Jump) && input.y < 0.3f)
            {
                FaceNow(wallNormal);
                LeaveWall(wallNormal * 6.5f, 7.5f);
                return;
            }

            var origin = transform.position + Vector3.up * 1.05f + wallNormal * 0.25f;
            bool wall = Feel(origin, 0.16f, -wallNormal, 1.5f, out var hit) && Mathf.Abs(hit.normal.y) < 0.5f;
            if (!wall)
            {
                if (!TryLedge()) LeaveWall(Vector3.zero, 0);
                return;
            }

            wallNormal = Vector3.Slerp(wallNormal, Flat(hit.normal), 10 * Time.deltaTime).normalized;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(-wallNormal), 14 * Time.deltaTime);
            var side = Vector3.Cross(Vector3.up, -wallNormal);
            if (Mathf.Abs(input.x) > 0.1f && !Physics.Raycast(origin + side * (Mathf.Sign(input.x) * 0.45f), -wallNormal, 1.6f, Layers.World)) input.x = 0;

            float gap = Vector3.Dot(transform.position - hit.point, wallNormal);
            var stick = wallNormal * Mathf.Clamp((WallGap - gap) * 8, -4, 4);
            // The body lags while a hand reaches and surges when both arms pull.
            pull = Mathf.Lerp(pull, grip.Pulling ? 1.45f : 0.8f, 12 * Time.deltaTime);
            float speed = climb * pull * (GameInput.Sprint ? 1.5f : 1);
            float before = transform.position.y;
            var flags = body.Move((Vector3.up * (input.y * speed) + side * (input.x * speed) + stick) * Time.deltaTime);

            grip.Climb(wallNormal);
            stepTimer -= input.magnitude * speed * Time.deltaTime;
            if (stepTimer < 0)
            {
                stepTimer = Panjat.Cycle / 2;
                Audio.Play(Sfx.Step, 0.35f);
            }

            if (input.y > 0.1f)
            {
                bool stalled = transform.position.y - before < input.y * speed * Time.deltaTime * 0.3f;
                blockedTime = stalled ? blockedTime + Time.deltaTime : 0;
                bool nearTop = !Physics.Raycast(transform.position + Vector3.up * 1.75f, -wallNormal, 1.3f, Layers.World);
                if ((nearTop || blockedTime > 0.06f) && !TryLedge() && blockedTime > 0.06f) TryOverhang();
            }
            else if (input.y < -0.1f && (flags & CollisionFlags.Below) != 0)
            {
                Motion = Motion.Ground;
                lastGrounded = Time.time;
            }
        }

        void LeaveWall(Vector3 push, float up)
        {
            planar = push;
            vertical = up;
            climbLock = Time.time + 0.35f;
            EnterAir(up > 0 ? "Jump" : "Fall");
        }

        /// <summary>Finds standing room above, on the roof behind the wall or on eaves that overhang it.</summary>
        bool TryLedge()
        {
            var feet = transform.position;
            foreach (float inward in new[] { 0.9f, 1.3f, 0.5f, 0.1f, -0.3f, -0.8f })
            {
                var column = feet - wallNormal * (WallGap + inward);
                if (!Physics.Raycast(column + Vector3.up * 3.3f, Vector3.down, out var top, 2.8f, Layers.World)) continue;
                if (top.normal.y < 0.55f || !Fits(top.point)) continue;
                float outward = Mathf.Max(0.2f, 0.9f - inward);
                var swing = feet + wallNormal * outward + Vector3.up * (top.point.y - feet.y + 0.5f);
                if (Physics.Linecast(swing + Vector3.up * 0.6f, top.point + Vector3.up * 0.9f, Layers.World)) continue;
                float seconds = inward < 0.3f ? 0.85f : 0.75f;
                var face = feet - wallNormal * WallGap;
                grip.Ledge(new Vector3(face.x, top.point.y, face.z), wallNormal, seconds * 0.7f);
                Script(Travel("Mantle", seconds, -wallNormal * 2, swing, top.point));
                return true;
            }
            return false;
        }

        /// <summary>Swings out around a balcony or cornice and catches the wall face above it.</summary>
        void TryOverhang()
        {
            var feet = transform.position;
            for (float outward = 0.4f; outward < 3; outward += 0.2f)
                for (float up = 0.8f; up < 2.7f; up += 0.45f)
                {
                    var side = feet + wallNormal * outward;
                    var goal = side + Vector3.up * up;
                    if (!Fits(goal) || Physics.Linecast(side + Vector3.up, goal + Vector3.up * 1.7f, Layers.World)
                        || Physics.Linecast(feet + Vector3.up, side + Vector3.up, Layers.World)) continue;
                    if (!Feel(goal + Vector3.up * 1.05f, 0.16f, -wallNormal, 0.9f, out var face)
                        || Mathf.Abs(face.normal.y) > 0.4f) continue;
                    Script(Swing(side + Vector3.up * (up * 0.4f), goal));
                    return;
                }

            IEnumerator Swing(Vector3 through, Vector3 goal)
            {
                yield return Travel("Mantle", 0.55f, -wallNormal, through, goal);
                planar = Vector3.zero;
                blockedTime = 0;
                Motion = Motion.Climb;
            }
        }

        static bool Fits(Vector3 feet) =>
            !Physics.CheckCapsule(feet + Vector3.up * (Radius + 0.35f), feet + Vector3.up * 1.45f, Radius * 0.85f, Layers.Solid);

        Vector3 Above(Vector3 ledge) => new(transform.position.x, ledge.y + 0.1f, transform.position.z);
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z).normalized;

        // ---- Scripted moves ---------------------------------------------------------

        void Script(IEnumerator move)
        {
            if (scripted != null) StopCoroutine(scripted);
            Motion = Motion.Scripted;
            scripted = StartCoroutine(move);
        }

        /// <summary>Carries the body along a curve through the middle point, then hands control back.</summary>
        IEnumerator Travel(string clip, float seconds, Vector3 exitVelocity, Vector3 through, Vector3 end)
        {
            var start = transform.position;
            Anim.Play(clip, 0.06f, 0.66f / seconds, true);
            Audio.Play(Sfx.Jump, 0.6f);
            FaceNow(exitVelocity);
            body.enabled = false;
            // A quadratic curve that passes through the middle point at t = 0.5.
            var control = 2 * through - (start + end) / 2;
            for (float time = 0; time < 1; time += Time.deltaTime / seconds)
            {
                // Arms take a moment to lift a body; a run carries it over at once.
                float t = clip == "Mantle" ? Mathf.Lerp(time, Mathf.SmoothStep(0, 1, time), 0.7f) : time;
                transform.position = Vector3.Lerp(Vector3.Lerp(start, control, t), Vector3.Lerp(control, end, t), t);
                yield return null;
            }
            transform.position = end + Vector3.up * 0.03f;
            body.enabled = true;
            planar = exitVelocity;
            vertical = 0;
            lastGrounded = Time.time;
            Motion = Motion.Ground;
        }

        /// <summary>Swan dive from a viewpoint into a hay cart.</summary>
        public void LeapOfFaith(Vector3 hay)
        {
            Script(Leap(hay));

            IEnumerator Leap(Vector3 end)
            {
                var start = transform.position;
                float drop = Mathf.Max(4, start.y - end.y);
                float seconds = Mathf.Clamp(Mathf.Sqrt(2 * drop / 17), 1.1f, 2.6f);
                FaceNow(end - start);
                Anim.Play("Leap", 0.05f, 1.27f / seconds, true);
                Audio.Play(Sfx.Jump);
                body.enabled = false;
                for (float t = 0; t < 1; t += Time.deltaTime / seconds)
                {
                    var p = Vector3.Lerp(start, end, t);
                    p.y = start.y + 2.2f * Mathf.Sin(Mathf.PI * Mathf.Min(1, t * 2.2f)) * (1 - t) - drop * t * t;
                    transform.position = p;
                    yield return null;
                }
                Audio.Play(Sfx.Land);
                CameraRig.I.Shake(0.35f);
                Vfx.Burst(end + Vector3.up, Palette.Pancawarna, 40, 7, 0.2f, 0.9f);
                Anim.Play("CrouchIdle", 0.05f);
                yield return new WaitForSeconds(0.35f);
                var side = end + transform.forward * 2.2f;
                if (Physics.Raycast(side + Vector3.up * 3, Vector3.down, out var ground, 6, Layers.World)) side = ground.point;
                yield return Travel("Vault", 0.5f, transform.forward * 2, Vector3.Lerp(end, side, 0.5f) + Vector3.up, side);
            }
        }

        /// <summary>Slides to a victim and plays the kill. Used by assassinations and counters.</summary>
        public void Strike(string clip, Vector3 destination, Vector3 look, float travel, float total)
        {
            Script(Run());

            IEnumerator Run()
            {
                var start = transform.position;
                FaceNow(look);
                Anim.Play(clip, 0.05f, 1, true);
                body.enabled = false;
                float arc = Mathf.Max(0, start.y - destination.y) * 0.12f;
                for (float t = 0; t < 1; t += Time.deltaTime / travel)
                {
                    transform.position = Vector3.Lerp(start, destination, Ease.InOut(t)) + Vector3.up * (arc * Mathf.Sin(t * Mathf.PI));
                    yield return null;
                }
                transform.position = destination;
                body.enabled = true;
                yield return new WaitForSeconds(total - travel);
                planar = Vector3.zero;
                lastGrounded = Time.time;
                Motion = Motion.Ground;
            }
        }

        /// <summary>Hangs for a moment, then drives the blade into the ground. The callback gets the metres fallen.</summary>
        public void Plunge(Vector3 toward, Action<float> landed)
        {
            Script(Run());

            IEnumerator Run()
            {
                float top = Mathf.Max(fallStart, transform.position.y);
                FaceNow(toward - transform.position);
                Anim.Play("Plunge", 0.06f, 1, true);
                Audio.Play(Sfx.Swing);
                var drift = Vector3.ClampMagnitude(new Vector3(toward.x - transform.position.x, 0, toward.z - transform.position.z) * 0.75f, 5) / 0.4f;
                for (float t = 0; t < 0.16f; t += Time.deltaTime)
                {
                    body.Move((drift * 0.5f + Vector3.up * 1.5f) * Time.deltaTime);
                    yield return null;
                }
                for (float t = 0; t < 2.5f && !body.isGrounded; t += Time.deltaTime)
                {
                    body.Move(((t < 0.32f ? drift : Vector3.zero) + Vector3.down * Mathf.Lerp(14, 30, t * 3)) * Time.deltaTime);
                    yield return null;
                }
                Anim.Play("PlungeLand", 0.04f, 1, true);
                landed(top - transform.position.y);
                yield return new WaitForSeconds(0.5f);
                planar = Vector3.zero;
                vertical = 0;
                lastGrounded = Time.time;
                fallStart = transform.position.y;
                Motion = Motion.Ground;
            }
        }

        // ---- Dodge, attack lock, damage reactions ----------------------------------------

        public void StartDodge(Vector3 direction)
        {
            combat.Cancel();
            Crouching = false;
            Motion = Motion.Dodge;
            invulnerableUntil = Time.time + 0.42f;
            dodgedAt = Time.time;
            // With an enemy locked the feet do the work and the eyes stay on it.
            if (combat.Locked) FaceNow(combat.Locked.transform.position - transform.position);
            var local = transform.InverseTransformDirection(direction);
            bool step = combat.Locked && local.z < 0.6f;
            if (!step) FaceNow(direction);
            Anim.Play(!step ? "Dodge" : local.z < -0.6f ? "StepBack" : local.x < 0 ? "StepLeft" : "StepRight", 0.05f, 1.25f, true);
            Audio.Play(Sfx.Swing, 0.5f);
            Vfx.Dust(transform.position, 1.6f, 5);
            StartCoroutine(Roll());

            IEnumerator Roll()
            {
                const float seconds = 0.52f;
                for (float t = 0; t < 1 && Motion == Motion.Dodge; t += Time.deltaTime / seconds)
                {
                    planar = direction * Mathf.Lerp(11.5f, 3.5f, t);
                    body.Move(planar * Time.deltaTime);
                    yield return null;
                }
                if (Motion == Motion.Dodge) Motion = Motion.Ground;
            }
        }

        /// <summary>Combat holds the body while a swing plays; Release returns control.</summary>
        public void HoldForAttack()
        {
            Motion = Motion.Attack;
            Crouching = false;
            planar = Vector3.zero;
        }

        public void Release()
        {
            if (Motion == Motion.Attack) Motion = Motion.Ground;
        }

        public void Push(Vector3 delta)
        {
            if (body.enabled) body.Move(delta);
        }

        void Fall()
        {
            body.Move(Vector3.down * (7 * Time.deltaTime));
            if (body.isGrounded) lastGrounded = Time.time;
        }

        public void Die()
        {
            if (scripted != null) StopCoroutine(scripted);
            combat.Cancel();
            body.enabled = false;
            Motion = Motion.Dead;
            Anim.Play("Die", 0.1f, 1, true);
        }

        // ---- Flight ----------------------------------------------------------------------

        /// <summary>Hands the body to <see cref="Flight"/>.</summary>
        public void TakeOff()
        {
            Motion = Motion.Fly;
            Crouching = false;
        }

        public CollisionFlags Glide(Vector3 velocity)
        {
            planar = velocity;
            return body.Move(velocity * Time.deltaTime);
        }

        /// <summary>Nothing hurts for this many seconds.</summary>
        public void Protect(float seconds) => invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + seconds);

        public void SetCheckpoint(Vector3 at) => checkpoint = at;

        public void Respawn()
        {
            PlayerStats.I.Refill();
            Teleport(checkpoint);
        }

        public void Teleport(Vector3 to)
        {
            if (scripted != null) StopCoroutine(scripted);
            body.enabled = false;
            transform.position = to;
            body.enabled = true;
            planar = Vector3.zero;
            vertical = 0;
            lastGrounded = Time.time;
            fallStart = to.y;
            Motion = Motion.Ground;
            Anim.Play("Idle", 0, 1, true);
        }
    }
}
