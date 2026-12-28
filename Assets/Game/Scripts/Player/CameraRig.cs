using Unity.Cinemachine;
using UnityEngine;

namespace Akik
{
    /// <summary>Turns an orbit pivot from player input; Cinemachine follows, avoids walls and shakes.</summary>
    public class CameraRig : MonoBehaviour
    {
        static readonly int RakaAt = Shader.PropertyToID("_RakaAt");
        public static CameraRig I { get; private set; }
        public static float Sensitivity = 1;

        [SerializeField] CinemachineCamera cam;
        const float Eyes = 1.45f;
        /// <summary>How far to the right of Petruk and above him the camera looks past him in flight.</summary>
        static readonly Vector2 FlightArm = new(1.1f, 0.9f);

        [SerializeField] CinemachineThirdPersonFollow follow;
        [SerializeField] CinemachineImpulseSource impulse;

        public float Yaw { get; private set; } = 0;
        /// <summary>Camera distance during a landmark shot; 0 returns to the normal framing.</summary>
        public float Reach { get; set; }
        public float Pitch => pitch;
        float pitch = 14, idleLook, steady = 56, height = Eyes;
        float punch, finishUntil;
        PlayerBow bow;

        public void Bind(CinemachineCamera camera, CinemachineThirdPersonFollow body, CinemachineImpulseSource source)
        {
            cam = camera;
            follow = body;
            impulse = source;
        }

        void Awake() => I = this;

        public void Aim(float yaw, float newPitch)
        {
            Yaw = yaw;
            pitch = newPitch;
        }

        void Start()
        {
            bow = PlayerController.I.GetComponent<PlayerBow>();
        }

        /// <summary>A jolt of the lens in degrees: below zero pulls the fight closer.</summary>
        public void Punch(float degrees) => punch = Mathf.Abs(degrees) > Mathf.Abs(punch) ? degrees : punch;

        /// <summary>Moves in and circles while a killing blow plays.</summary>
        public void Finish(float seconds) => finishUntil = Time.time + seconds;

        void LateUpdate()
        {
            var player = PlayerController.I;
            var state = GameManager.I.State;
            float dt = Time.unscaledDeltaTime;
            if (state == GameState.Title) Yaw += 4 * dt;
            else if (state == GameState.Wardrobe)
            {
                // Petruk's front, turning slowly, on the free half of the screen.
                Yaw = Mathf.LerpAngle(Yaw, player.transform.eulerAngles.y + 180 + 50 * Mathf.Sin(Time.unscaledTime * 0.45f), 5 * dt);
                pitch = Mathf.Lerp(pitch, 6, 5 * dt);
            }
            else if (state is GameState.Playing or GameState.Dialogue)
            {
                var look = GameInput.Look * (bow.Aiming ? Sensitivity * 0.55f : Sensitivity);
                if (Kunci.I.Target == null) Yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, Siege.On ? -65 : -35, Siege.On ? 78 : 68);
                idleLook = look.sqrMagnitude > 0.0001f ? 0 : idleLook + dt;
                if (Kunci.I.Target is { } foe)
                {
                    // In the air the crosshair itself has to rest on it.
                    var to = foe.Core - (Siege.On ? cam.State.GetFinalPosition() : player.transform.position + Vector3.up);
                    float ease = 1 - Mathf.Exp((Siege.On ? -9 : -7) * dt);
                    Yaw = Mathf.LerpAngle(Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, ease);
                    pitch = Mathf.Lerp(pitch, Siege.On ? Mathf.Clamp(-Mathf.Asin(to.normalized.y) * Mathf.Rad2Deg, -65, 78) : Mathf.Clamp(13 - to.y * 2, -20, 40), ease);
                }
                // Drift behind a running player once the mouse rests.
                if (!Siege.On && idleLook > 1.2f && player.Speed > 4 && GameInput.Move.y > -0.2f)
                    Yaw = Mathf.LerpAngle(Yaw, player.transform.eulerAngles.y, 0.7f * dt);
            }

            bool fight = EnemyDirector.I.InCombat;
            bool finish = Time.time < finishUntil && state == GameState.Playing;
            if (finish) Yaw += 38 * dt;
            punch = Mathf.Lerp(punch, 0, 1 - Mathf.Exp(-9 * dt));
            float distance = Reach > 0 ? Reach : finish ? 3 : state == GameState.Title ? 7.5f : state == GameState.Dialogue ? 3.4f : state == GameState.Wardrobe ? 3.1f
                : bow.Aiming ? 1.9f : player.Motion == Motion.Climb ? 5.6f : fight ? 6.2f : player.Speed > 7 ? 5.4f : 4.7f;
            float rush = Siege.On && state != GameState.Ended ? Mathf.InverseLerp(12, 42, Flight.I.Speed) : 0;
            if (Siege.On) distance = Mathf.Lerp(5.2f, 7.8f, rush);
            // The flyer stays below and left of the crosshair, unless a roof or a wall leaves no room for that.
            var chest = player.transform.position + Vector3.up;
            bool aloft = Siege.On && !Physics.CheckCapsule(chest, chest + Vector3.up * (Eyes - 1 + FlightArm.y) + transform.right * FlightArm.x, 0.25f, Layers.World);
            follow.CameraDistance = Mathf.Lerp(follow.CameraDistance, distance, (bow.Aiming || finish ? 9 : 3) * dt);
            follow.ShoulderOffset.x = Mathf.Lerp(follow.ShoulderOffset.x, state == GameState.Wardrobe ? -0.95f : aloft ? FlightArm.x : bow.Aiming ? 0.6f : 0.35f, 9 * dt);
            float fov = bow.Aiming ? 44 : player.Speed > 7 && state == GameState.Playing ? 64 : 56;
            if (Siege.On) fov = Mathf.Lerp(60, 82, rush);
            follow.VerticalArmLength = Mathf.Lerp(follow.VerticalArmLength, aloft ? FlightArm.y : 0.15f, 9 * dt);
            steady = Mathf.Lerp(steady, fov, (bow.Aiming ? 8 : 4) * dt);
            cam.Lens.FieldOfView = steady + punch;
            // The horizon tips with the flyer.
            cam.Lens.Dutch = Mathf.Lerp(cam.Lens.Dutch, Siege.On && state == GameState.Playing ? Flight.I.Bank * 0.2f : 0, 5 * dt);

            // Squeezed against a wall, the lens would end up inside the hood.
            height = Mathf.Lerp(height, state == GameState.Wardrobe || Siege.On && !aloft ? 1 : Eyes, 9 * dt);
            var pivot = player.transform.position + Vector3.up * height;
            player.Visible = (cam.State.GetFinalPosition() - pivot).sqrMagnitude > 0.9f * 0.9f;

            Shader.SetGlobalVector(RakaAt, pivot);
            transform.SetPositionAndRotation(pivot, Quaternion.Euler(pitch, Yaw, 0));
        }

        public void Shake(float force) => impulse.GenerateImpulse(new Vector3(Random.Range(-0.4f, 0.4f), -1, 0) * force);
    }
}
