using System.Collections;
using UnityEngine;

namespace Akik
{
    public enum FishingPhase { None, Cast, Wait, Bite, Reel, Show }

    /// <summary>
    /// On the player: casts from a fishing spot, waits for the float to go under, then plays the fish. Pulling brings it in and
    /// strains the line, letting go eases the line and gives the fish its way.
    /// </summary>
    [RequireComponent(typeof(PlayerController), typeof(PlayerCombat))]
    public class Fishing : MonoBehaviour
    {
        const float View = -30, BiteSeconds = 0.95f, SnapSeconds = 0.45f, SlipSeconds = 1.8f;

        [SerializeField] Transform hand;

        PlayerController motor;
        PlayerCombat combat;
        Rod rod;
        Transform bob;
        GameObject fish;
        Coroutine run;
        /// <summary>Degrees the rod points above the horizon.</summary>
        float lift = 30;
        bool struck;
        /// <summary>From the middle of the fish to its mouth.</summary>
        float mouth;

        public FishingPhase Phase { get; private set; }
        public bool Busy => Phase != FishingPhase.None;
        /// <summary>0..1, the line snaps at 1.</summary>
        public float Tension { get; private set; }
        /// <summary>1 when the fish is as far out as at the bite, 0 when it is landed.</summary>
        public float Away { get; private set; }
        /// <summary>The fish is making a run.</summary>
        public bool Surging { get; private set; }

        public void Bind(Transform rightHand) => hand = rightHand;

        void Awake()
        {
            motor = GetComponent<PlayerController>();
            combat = GetComponent<PlayerCombat>();
        }

        void Start() => PlayerStats.I.Damaged += () => struck = true;

        public void Begin(FishingSpot spot)
        {
            struck = false;
            run = StartCoroutine(Run(spot));
        }

        void Update()
        {
            if (!Busy || !GameManager.Playing) return;
            bool walksOff = Phase != FishingPhase.Reel && GameInput.Move.sqrMagnitude > 0.4f;
            bool quits = GameInput.Down(Act.Dodge) || GameInput.Down(Act.Crouch) || GameInput.Down(Act.Jump);
            if (struck || walksOff || quits || motor.Motion != Motion.Attack || EnemyDirector.I.InCombat) Stop();
        }

        void Stop()
        {
            StopCoroutine(run);
            Phase = FishingPhase.None;
            CameraRig.I.Reach = 0;
            Destroy(rod.gameObject);
            Destroy(bob.gameObject);
            if (fish) Destroy(fish);
            combat.Sheathe(false);
            motor.Release();
        }

        void LateUpdate()
        {
            if (!Busy) return;
            rod.transform.SetPositionAndRotation(hand.position, transform.rotation * Quaternion.Euler(-lift, 0, 0));
            rod.End = fish ? fish.transform.position + fish.transform.forward * mouth : bob.position;
        }

        IEnumerator Run(FishingSpot spot)
        {
            Phase = FishingPhase.Cast;
            motor.HoldForAttack();
            combat.Sheathe(true);
            motor.FaceNow(spot.cast - transform.position);
            float yaw = transform.eulerAngles.y;
            CameraRig.I.Aim(yaw + View, 21);
            rod = Instantiate(GameAssets.Prefab("Joran"), hand.position, transform.rotation).AddComponent<Rod>();
            bob = Instantiate(GameAssets.Prefab("Kukumbul"), hand.position, Quaternion.identity).transform;

            // Back over the shoulder, then forward; the float flies out on the forward swing.
            motor.Anim.Play("Staff1", 0.12f, 0.6f, true);
            yield return Sweep(0.45f, 30, 118);
            Audio.Play(Sfx.Swing, 0.5f);
            StartCoroutine(Sweep(0.22f, 118, 24));
            var from = rod.Tip;
            for (float t = 0; t < 1; t += Time.deltaTime / 0.75f)
            {
                bob.position = Vector3.Lerp(from, spot.cast, t) + Vector3.up * (2.2f * 4 * t * (1 - t) * 0.5f);
                rod.Slack = -0.5f * t * (1 - t);
                yield return null;
            }
            motor.Anim.Play("StaffGuard", 0.35f);
            bob.position = spot.cast;
            Vfx.Splash(spot.cast, 0.5f);
            Audio.Play(Sfx.Splash, 0.5f);

            while (Phase != FishingPhase.Bite) yield return Wait(spot);
            var kind = Fish.All[Fish.IndexOf(spot.fish[Random.Range(0, spot.fish.Length)])];
            float length = kind.Length();
            yield return Reel(spot, kind, length);
            if (Phase == FishingPhase.Reel) yield return Land(kind, length, yaw);
            Stop();
        }

        IEnumerator Sweep(float seconds, float a, float b) => Ease.Tween(seconds, t => lift = Mathf.Lerp(a, b, t), Ease.InOut, false);

        /// <summary>Nibbles, then a bite. Leaves the phase at Bite when the hook was set in time, otherwise at Wait.</summary>
        IEnumerator Wait(FishingSpot spot)
        {
            Phase = FishingPhase.Wait;
            GameInput.Down(Act.Attack);
            float bite = Random.Range(3.5f, 9) * (1 - 0.45f * Cuaca.I.Rain), nibble = Random.Range(1.2f, 3), dip = 0;
            for (float t = 0; t < bite; t += Time.deltaTime)
            {
                if (t > nibble && bite - t > 1)
                {
                    nibble = t + Random.Range(1.2f, 3);
                    dip = 0.05f;
                    Vfx.Ripple(spot.cast, 0.7f);
                }
                dip = Mathf.MoveTowards(dip, 0, 0.12f * Time.deltaTime);
                Float(spot, -dip);
                if (GameManager.Playing && GameInput.Down(Act.Attack))
                {
                    Hud.I.Float(Loc.T("Terlalu cepat, umpannya lepas", "Too soon, the bait came off"), Palette.Fog);
                    Vfx.Splash(spot.cast, 0.3f);
                    yield break;
                }
                yield return null;
            }
            Phase = FishingPhase.Bite;
            Vfx.Splash(spot.cast, 0.9f);
            Audio.Play(Sfx.Splash, 0.9f);
            Audio.Play(Sfx.Alert, 0.3f);
            for (float t = 0; t < BiteSeconds; t += Time.deltaTime)
            {
                Float(spot, -0.22f);
                rod.Bend = 0.5f;
                if (GameManager.Playing && GameInput.Down(Act.Attack)) yield break;
                yield return null;
            }
            rod.Bend = 0;
            Hud.I.Float(Loc.T("Ikannya lolos", "It got away"), Palette.Fog);
            Phase = FishingPhase.Wait;
        }

        void Float(FishingSpot spot, float height)
        {
            bob.position = spot.cast + Vector3.up * (height + 0.012f * Mathf.Sin(Time.time * 2.3f));
            bob.rotation = Quaternion.Euler(6 * Mathf.Sin(Time.time * 1.7f), 0, 5 * Mathf.Sin(Time.time * 2.1f));
            rod.Slack = 0.35f;
        }

        /// <summary>The fight. Leaves the phase at Reel when the fish was brought in.</summary>
        IEnumerator Reel(FishingSpot spot, Fish kind, float length)
        {
            Phase = FishingPhase.Reel;
            Audio.Play(Sfx.Hit, 0.4f);
            CameraRig.I.Shake(0.15f);
            motor.Anim.Play("StaffGuard", 0.2f, 1.5f);
            fish = Instantiate(GameAssets.Prefab(kind.prefab), spot.cast, Quaternion.identity);
            fish.transform.localScale = Vector3.one * (length / 100 / kind.model);
            mouth = length / 200;
            // A long fish of a strong kind pulls hardest.
            float power = kind.pull * Mathf.Lerp(0.7f, 1.25f, Mathf.InverseLerp(kind.smallest, kind.largest, length));
            Vector3 shore = transform.position + Flat(spot.cast - transform.position).normalized * 1.6f, along = Flat(spot.cast - shore);
            float reach = along.magnitude, side = 0, sideGoal = 1, taut = 0, loose = 0, nextSurge = Time.time + 1.5f, surgeUntil = 0, nextSpray = 0;
            Tension = 0.35f;
            Away = 1;
            while (Away > 0)
            {
                if (Time.time > nextSurge)
                {
                    surgeUntil = Time.time + Random.Range(0.7f, 1.5f);
                    nextSurge = surgeUntil + Random.Range(1.3f, 3);
                    sideGoal = -Mathf.Sign(sideGoal) * Random.Range(0.5f, 1);
                    Vfx.Splash(fish.transform.position, 0.8f);
                    Audio.Play(Sfx.Splash, 0.7f);
                }
                Surging = Time.time < surgeUntil;
                float pull = power * (Surging ? 1.9f : 0.75f);
                bool hauling = GameInput.AttackHeld;
                Tension = Mathf.Clamp01(Tension + (hauling ? 0.2f + 0.42f * pull : 0.12f * pull - 0.62f) * Time.deltaTime);
                Away = Mathf.Min(1.4f, Away + (hauling ? -0.21f / (0.6f + pull * 0.55f) : 0.055f * pull) * Time.deltaTime);
                taut = Tension >= 1 ? taut + Time.deltaTime : 0;
                loose = Tension <= 0.02f ? loose + Time.deltaTime : 0;
                if (taut > SnapSeconds || loose > SlipSeconds)
                {
                    Hud.I.Float(taut > 0 ? Loc.T("Talinya putus!", "The line snapped!") : Loc.T("Tali kendur, kailnya lepas", "Slack line, the hook came off"), Palette.Red);
                    Audio.Play(taut > 0 ? Sfx.Loose : Sfx.Splash, 0.7f);
                    Phase = FishingPhase.None;
                    yield break;
                }

                side = Mathf.Lerp(side, sideGoal, (Surging ? 2.2f : 0.6f) * Time.deltaTime);
                var before = fish.transform.position;
                var at = shore + along * Away + Vector3.Cross(Vector3.up, along.normalized) * (side * Mathf.Min(1.6f, reach * 0.3f));
                at.y = spot.cast.y - 0.05f + 0.04f * Mathf.Sin(Time.time * 7);
                fish.transform.position = at;
                bob.position = at + Vector3.up * 0.08f - along.normalized * 0.4f;
                var heading = Surging ? Flat(at - before) : along;
                if (heading.sqrMagnitude > 1e-7f)
                    fish.transform.rotation = Quaternion.Slerp(fish.transform.rotation, Quaternion.LookRotation(heading) * Quaternion.Euler(0, 16 * Mathf.Sin(Time.time * (Surging ? 26 : 13)), 0), 9 * Time.deltaTime);
                if (Time.time > nextSpray)
                {
                    nextSpray = Time.time + (Surging ? 0.09f : 0.4f);
                    if (Surging) Vfx.Splash(at, 0.35f);
                    else Vfx.Ripple(at, 0.8f);
                }
                lift = Mathf.Lerp(lift, hauling ? 52 : 34, 4 * Time.deltaTime);
                rod.Bend = 0.15f + 1.35f * Tension;
                rod.Slack = 0.3f * (1 - Mathf.Clamp01(Tension * 4));
                yield return null;
            }
            Surging = false;
        }

        /// <summary>Petruk holds up the catch.</summary>
        IEnumerator Land(Fish kind, float length, float yaw)
        {
            Phase = FishingPhase.Show;
            int index = Fish.IndexOf(kind.prefab);
            var save = SaveSystem.Data;
            bool record = length > save.record[index];
            save.fish[index]++;
            save.record[index] = Mathf.Max(length, save.record[index]);
            SaveSystem.Write();

            Audio.Play(Sfx.Splash);
            Vfx.Splash(fish.transform.position, 1.2f);
            bob.gameObject.SetActive(false);
            rod.Bend = 0.3f;
            rod.Slack = 0;
            motor.Anim.Play("StaffGuard", 0.3f);
            CameraRig.I.Aim(yaw + 165, 5);
            CameraRig.I.Reach = 2.1f;
            // It hangs from the tip of the rod with its mouth up, swinging and flapping now and then.
            Vector3 from = fish.transform.position;
            var turned = fish.transform.rotation;
            var level = Quaternion.LookRotation(Vector3.up, -transform.right);
            void Hang(float swing, float t)
            {
                var at = rod.Tip + transform.right * (0.1f * swing);
                at.y = transform.position.y + 1.5f;
                fish.transform.SetPositionAndRotation(Vector3.Lerp(from, at, t), Quaternion.Slerp(turned, level * Quaternion.Euler(0, 7 * swing, 0), t));
            }
            for (float t = 0; t < 1; t += Time.deltaTime / 0.55f)
            {
                lift = Mathf.Lerp(lift, 90, 9 * Time.deltaTime);
                Hang(0, Ease.InOut(t));
                yield return null;
            }
            Hud.I.Banner(kind.name.ToString().ToUpperInvariant(), $"{length:0} cm" + (record ? Loc.T("   rekor baru", "   new record") : ""), record ? Palette.Gold : Palette.Kalimaya);
            Audio.Play(record ? Sfx.Level : Sfx.Pickup, 0.7f);
            PlayerStats.I.AddXp(6 + kind.worth * 4);
            for (float t = 0; t < 2.8f; t += Time.deltaTime)
            {
                Hang(Mathf.Sin(t * 3.4f) * Mathf.Exp(-t * 0.5f) + 0.6f * Mathf.Max(0, Mathf.Sin(t * 2.3f)) * Mathf.Sin(t * 30), 1);
                yield return null;
            }
            CameraRig.I.Aim(yaw + View, 21);
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);
    }
}
