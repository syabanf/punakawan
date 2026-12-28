using UnityEngine;

namespace Akik
{
    /// <summary>Hold to aim over the shoulder, attack to loose. The bow rides on the back when it is not in use.</summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerBow : MonoBehaviour
    {
        public const int MaxArrows = 20;
        const float DrawSeconds = 0.55f, Recovery = 0.4f, Range = 90, Damage = 36;

        const int Shown = 6;
        static readonly Vector3 TopNock = new(0.01f, 0.685f, -0.137f), BottomNock = new(0.01f, -0.685f, -0.137f);

        [SerializeField] Transform rightSocket, leftSocket;

        PlayerController motor;
        PlayerCombat combat;
        Fishing fishing;
        Panjat climb;
        Transform chest, bow, nocked;
        readonly Transform[] spare = new Transform[Shown];
        GameObject quiver;
        LineRenderer cord;
        float recoverUntil;
        /// <summary>Where the slung bow sits, relative to the chest bone.</summary>
        Vector3 backOffset;
        Quaternion backTurn;
        Vector3 point;

        /// <summary>Ki Wira hands the bow over in the third story step.</summary>
        public static bool Learned => SaveSystem.Data.quest > 2;
        public bool Aiming { get; private set; }
        /// <summary>0..1, how far the string is pulled.</summary>
        public float Draw { get; private set; }
        public bool OnTarget { get; private set; }

        public void Bind(Transform right, Transform left)
        {
            rightSocket = right;
            leftSocket = left;
        }

        public static void AddArrows(int count)
        {
            SaveSystem.Data.arrows = Mathf.Min(MaxArrows, SaveSystem.Data.arrows + count);
            Audio.Play(Sfx.Pickup, 0.5f);
        }

        void Awake()
        {
            motor = GetComponent<PlayerController>();
            combat = GetComponent<PlayerCombat>();
            fishing = GetComponent<Fishing>();
            climb = GetComponent<Panjat>();
        }

        void Start()
        {
            chest = Kain.Find(transform, "chest");
            quiver = new GameObject("Bumbung");
            quiver.transform.SetParent(chest, false);
            Sling(quiver.transform, new Vector3(-0.06f, -0.36f, -0.2f), Quaternion.LookRotation(Vector3.back, new Vector3(0.42f, 1, -0.05f)));
            var s = chest.lossyScale;
            quiver.transform.localScale = new Vector3(1 / s.x, 1 / s.y, 1 / s.z);
            Instantiate(GameAssets.Prefab("Bumbung"), quiver.transform, false);
            for (int i = 0; i < Shown; i++)
            {
                spare[i] = Instantiate(GameAssets.Prefab("Panah"), quiver.transform, false).transform;
                float a = i * 2.4f;
                // Points down in the quiver, feathers a hand's width above its mouth.
                spare[i].localPosition = new Vector3(Mathf.Cos(a) * 0.022f, 0.81f + i % 3 * 0.015f, Mathf.Sin(a) * 0.012f);
                spare[i].localRotation = Quaternion.LookRotation(new Vector3(-Mathf.Cos(a) * 0.012f, -1, 0), Quaternion.Euler(0, i * 50, 0) * Vector3.forward);
            }

            // Flat against the back: the limbs run from the left shoulder to the right hip and the string lies beside them.
            var limbs = new Vector3(-0.55f, 0.835f, 0);
            bow = Instantiate(GameAssets.Prefab("Busur"), transform).transform;
            Sling(bow, new Vector3(0.02f, -0.12f, -0.27f), Quaternion.LookRotation(Vector3.Cross(Vector3.back, limbs), limbs));
            backOffset = chest.InverseTransformPoint(bow.position);
            backTurn = Quaternion.Inverse(chest.rotation) * bow.rotation;

            nocked = Instantiate(GameAssets.Prefab("Panah"), transform).transform;
            cord = bow.gameObject.AddComponent<LineRenderer>();
            cord.sharedMaterial = GameAssets.I.trail;
            cord.startColor = cord.endColor = Palette.Cream;
            cord.widthMultiplier = 0.006f;
            cord.positionCount = 3;
        }

        /// <summary>Places something on the back in the body's own directions: x right, y up, z forward.</summary>
        void Sling(Transform item, Vector3 offset, Quaternion turn) =>
            item.SetPositionAndRotation(chest.position + transform.rotation * offset, transform.rotation * turn);

        void Update()
        {
            Aiming = Learned && GameManager.Playing && motor.Motion == Motion.Ground && GameInput.Aim;
            if (!Aiming)
            {
                Draw = 0;
                OnTarget = false;
                return;
            }
            bool ready = Time.time > recoverUntil && SaveSystem.Data.arrows > 0;
            if (ready && Draw == 0) Audio.Play(Sfx.Draw, 0.5f);
            Draw = ready ? Mathf.MoveTowards(Draw, 1, Time.deltaTime / DrawSeconds) : 0;
            FindPoint();
            motor.FaceNow(point - transform.position);
            if (!GameInput.Down(Act.Attack)) return;
            if (SaveSystem.Data.arrows == 0) Hud.I.Float(Loc.T("Anak panah habis", "Out of arrows"), Palette.Fog);
            else if (Draw > 0.4f) Loose();
        }

        /// <summary>Whatever the middle of the screen covers, beyond the player.</summary>
        void FindPoint()
        {
            var view = Camera.main.transform;
            var from = view.position + view.forward * (Vector3.Distance(view.position, transform.position) + 0.3f);
            point = Physics.Raycast(from, view.forward, out var hit, Range, Layers.World) ? hit.point : from + view.forward * Range;
            var enemy = EnemyDirector.I.FirstStruck(from, point, out var at, out _);
            var animal = Animal.FirstStruck(from, enemy ? at : point, out var place, out _);
            if (animal) at = place;
            // The arrow leaves from the bow, lower than the camera: a rock in between stops it.
            OnTarget = (enemy || animal) && !Physics.Linecast(bow.position, at, Layers.World);
            // Aimed at someone on the move, the arrow meets them where they will be.
            if (OnTarget) point = at + (animal ? animal.Velocity : enemy.Velocity) * ((at - transform.position).magnitude / Arrow.Speed);
        }

        void Loose()
        {
            Arrow.Shoot(bow.position, point, Damage * Draw * PlayerStats.I.DamageBonus);
            SaveSystem.Data.arrows--;
            recoverUntil = Time.time + Recovery;
            Draw = 0;
            Audio.Play(Sfx.Loose, 0.8f);
            CameraRig.I.Shake(0.12f);
        }

        public string Clip(bool moving) =>
            Time.time < recoverUntil ? motor.Crouching ? "CrouchLoose" : "Loose" : motor.Crouching ? "CrouchDraw" : moving ? "AimWalk" : "Draw";

        void LateUpdate()
        {
            bow.gameObject.SetActive(Learned);
            quiver.SetActive(Learned);
            nocked.gameObject.SetActive(false);
            combat.Sheathe(Aiming || fishing.Busy || climb.Holding);
            if (!Learned) return;
            bool drawn = Aiming && Draw > 0;
            // One arrow in the quiver stands for about four carried.
            int inside = Mathf.CeilToInt((SaveSystem.Data.arrows - (drawn ? 1 : 0)) / (float)MaxArrows * Shown);
            for (int i = 0; i < Shown; i++) spare[i].gameObject.SetActive(i < inside);
            nocked.gameObject.SetActive(drawn);
            if (Aiming)
            {
                chest.rotation = Quaternion.AngleAxis(CameraRig.I.Pitch * 0.8f, transform.right) * chest.rotation;
                bow.SetPositionAndRotation(leftSocket.position, Quaternion.LookRotation(point - leftSocket.position));
            }
            else bow.SetPositionAndRotation(chest.TransformPoint(backOffset), chest.rotation * backTurn);

            // The string runs tip to tip, bent at the drawing hand.
            Vector3 top = bow.TransformPoint(TopNock), bottom = bow.TransformPoint(BottomNock);
            var hand = Vector3.Lerp((top + bottom) / 2, rightSocket.position, drawn ? Mathf.Clamp01(Draw * 1.6f) : 0);
            cord.SetPosition(0, top);
            cord.SetPosition(1, hand);
            cord.SetPosition(2, bottom);
            if (drawn) nocked.SetPositionAndRotation(hand, Quaternion.LookRotation(bow.position - hand));
        }
    }
}
