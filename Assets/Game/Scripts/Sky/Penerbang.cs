using System;
using System.Collections;
using UnityEngine;

namespace Akik
{
    /// <summary>A foe that fights in the air: health, the flash of a blow, steering over roofs and ridges, and a fall at the end.</summary>
    public abstract class Penerbang : MonoBehaviour, IFoe
    {
        public virtual Vector3 Core => transform.position;
        public float Girth { get; protected set; }
        public float Share => health / full;
        /// <summary>Named foes get a bar at the top of the screen.</summary>
        public virtual string Title => null;
        public event Action<Penerbang> Died;

        protected float health, full;
        protected Vector3 velocity;
        protected bool dead;
        protected float stunnedUntil;
        float flashUntil;
        GlowShell[] shells;

        protected static Vector3 Player => PlayerController.I.transform.position + Vector3.up;
        protected bool Stunned => Time.time < stunnedUntil;
        protected bool Flashing => !dead && Time.unscaledTime < flashUntil;

        protected virtual void Awake() => shells = Array.ConvertAll(GetComponentsInChildren<SkinnedMeshRenderer>(), r => new GlowShell(r));

        protected virtual void OnEnable() => EnemyDirector.I.Foes.Add(this);
        protected virtual void OnDisable() => EnemyDirector.I.Foes.Remove(this);

        protected virtual void Update()
        {
            foreach (var shell in shells) shell.Wear(Flashing ? GameAssets.I.hitFlash : null);
            if (!dead && GameManager.Playing) Fly();
        }

        /// <summary>Every frame while the fight runs.</summary>
        protected abstract void Fly();
        protected abstract IEnumerator Fall();
        /// <summary>A heavy blow landed.</summary>
        protected virtual void Shoved() { }

        /// <summary>Turns the flight towards a place, over roofs, trees and ridges.</summary>
        protected void Steer(Vector3 goal, float pace, float grip = 2.4f)
        {
            goal.y = Mathf.Max(goal.y, Siege.Ground(goal).y + 3 + Girth);
            var wish = Vector3.ClampMagnitude((goal - transform.position) * 1.5f, pace);
            if (Physics.SphereCast(transform.position, Girth * 0.6f, velocity.normalized, out _, 5 + Girth * 2, Layers.World)) wish.y = pace;
            velocity = Vector3.Lerp(velocity, wish, 1 - Mathf.Exp(-grip * Time.deltaTime));
        }

        /// <summary>The body reaches Petruk. A raised shield throws it back and leaves it stunned.</summary>
        protected void Ram(float damage, float backlash, float stun)
        {
            if (Flight.Shielded)
            {
                Audio.Play(Sfx.Parry);
                Vfx.Burst(Player, Palette.Hijau, 26, 10, 0.12f, 0.4f);
                stunnedUntil = Time.time + stun;
                Strike(backlash, true);
                return;
            }
            if (PlayerController.I.Invulnerable) return;
            CameraRig.I.Shake(0.7f);
            Vfx.Slash(Player, velocity, Palette.Red);
            PlayerStats.I.Hurt(damage);
        }

        public void Strike(float amount, bool heavy)
        {
            if (dead) return;
            // The beam strikes ten times a second, so its flash is only a flicker.
            flashUntil = Time.unscaledTime + (heavy ? 0.07f : 0.02f);
            health -= amount;
            if (heavy)
            {
                Hud.I.Number(Core, amount, amount > 100);
                Shoved();
            }
            if (health > 0) return;
            dead = true;
            health = 0;
            EnemyDirector.I.Foes.Remove(this);
            StopAllCoroutines();
            Died?.Invoke(this);
            StartCoroutine(Fall());
        }
    }
}
