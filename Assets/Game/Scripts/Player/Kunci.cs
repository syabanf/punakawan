using UnityEngine;

namespace Akik
{
    /// <summary>
    /// The lock on one enemy, on the ground and in the air. The camera, the blows and the stone stay on it; a flick of the mouse
    /// or the hand, or a turn of the wheel passes it to the neighbour on that side, and a kill passes it to the next one.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class Kunci : MonoBehaviour
    {
        public static Kunci I { get; private set; }

        /// <summary>Degrees of mouse travel that count as a flick, and how fast a slow drift is forgotten.</summary>
        const float Flick = 9, Forget = 22;

        public IFoe Target { get; private set; }

        static float Range => Siege.On ? 130 : 20;

        PlayerController motor;
        Transform view;
        float drift, nextPass;

        void Awake()
        {
            I = this;
            motor = GetComponent<PlayerController>();
            view = Camera.main.transform;
        }

        void Update()
        {
            if (!GameManager.Playing) return;
            if (GameInput.Down(Act.Lock)) Hold(Target == null ? Best(0) : null);
            if (Target == null)
            {
                // Hands are too coarse to aim with, so they always have a target.
                if (Tangan.Flying && motor.Motion != Motion.Dead && Best(0) is { } first) Hold(first);
                return;
            }
            if (motor.Motion == Motion.Dead) Hold(null);
            else if (!EnemyDirector.I.Foes.Contains(Target)) Hold(Best(0));
            else if (Far(Target) > Range * 1.35f) Hold(null);
            else Pass();
        }

        void Hold(IFoe foe)
        {
            if (foe == null && Target == null) Hud.I.Float(Loc.T("Tidak ada musuh di depan", "No enemy ahead"), Palette.Fog);
            Target = foe;
            drift = 0;
            if (foe != null) Audio.Play(Sfx.Alert, 0.25f);
        }

        void Pass()
        {
            drift = Mathf.MoveTowards(drift + GameInput.Look.x, 0, Forget * Time.deltaTime);
            int side = GameInput.Scroll != 0 ? GameInput.Scroll : Tangan.Flick != 0 ? Tangan.Flick : Mathf.Abs(drift) > Flick ? (int)Mathf.Sign(drift) : 0;
            if (side == 0 || Time.time < nextPass) return;
            nextPass = Time.time + 0.35f;
            drift = 0;
            if (Best(side) is { } next) Hold(next);
        }

        float Far(IFoe foe) => Vector3.Distance(foe.Core, transform.position);

        /// <summary>The enemy closest to the middle of the view, or the nearest one left (-1) or right (1) of the current one.</summary>
        IFoe Best(int side)
        {
            IFoe best = null;
            float least = float.MaxValue, from = side == 0 ? 0 : Turn(Target);
            foreach (var foe in EnemyDirector.I.Foes)
            {
                float far = Far(foe), turn = Turn(foe);
                if (foe == Target || far > Range || Mathf.Abs(turn) > 100) continue;
                float beside = (turn - from) * side;
                if (side != 0 && beside <= 0) continue;
                float score = (side == 0 ? Vector3.Angle(view.forward, foe.Core - view.position) : beside) + far / Range * 40;
                if (score >= least) continue;
                least = score;
                best = foe;
            }
            return best;
        }

        /// <summary>Degrees to the right of the view.</summary>
        float Turn(IFoe foe)
        {
            var to = foe.Core - view.position;
            return Vector3.SignedAngle(new Vector3(view.forward.x, 0, view.forward.z), new Vector3(to.x, 0, to.z), Vector3.up);
        }
    }
}
