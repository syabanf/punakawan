using System;
using System.Collections;
using UnityEngine;

namespace Akik
{
    /// <summary>A stake that pins the fog to the ground: a dark obelisk with a shaft of fog above it. It spits at whoever comes near.</summary>
    public class Pasak : MonoBehaviour, IFoe
    {
        const float Tall = 14, Full = 900, Sees = 60;

        public Vector3 Core => transform.position + Vector3.up * (Tall * 0.55f);
        public float Girth => 2;
        public float Share => health / Full;
        public event Action<Pasak> Severed;

        float health = Full, nextBolt, nextSpark;
        Shaft shaft;
        Transform stone;

        public static Pasak Raise(Vector3 at)
        {
            var stake = new GameObject("Pasak kabut").AddComponent<Pasak>();
            stake.transform.position = at;
            return stake;
        }

        void Awake()
        {
            stone = Instantiate(GameAssets.Prefab("Obelisk"), transform).transform;
            stone.localScale *= Tall / stone.GetComponentInChildren<Renderer>().bounds.size.y;
            // It stops a flying body but no beam: seen from above, the capsule hid its own core.
            gameObject.layer = Layers.Boundary;
            var body = gameObject.AddComponent<CapsuleCollider>();
            body.center = Vector3.up * (Tall / 2);
            body.height = Tall;
            body.radius = 2;
            shaft = Shaft.Make("Tiang kabut", transform, Palette.Kabut, 3.4f);
        }

        void Start()
        {
            nextBolt = Time.time + UnityEngine.Random.Range(1f, 3f);
            StartCoroutine(Grow());

            IEnumerator Grow()
            {
                var ground = transform.position;
                Vfx.Slam(ground, Palette.Kabut, 7);
                CameraRig.I.Shake(0.4f);
                yield return Ease.Tween(0.9f, t => transform.position = ground + Vector3.down * (Tall * (1 - t)), Ease.OutCubic);
                EnemyDirector.I.Foes.Add(this);
            }
        }

        void OnDisable() => EnemyDirector.I.Foes.Remove(this);

        void Update()
        {
            if (health <= 0) return;
            shaft.Width = 3.4f + 0.6f * Mathf.Sin(Time.time * 2.2f);
            shaft.Show(transform.position + Vector3.up * (Tall - 0.4f), transform.position + Vector3.up * 260);
            if (!GameManager.Playing || Time.time < nextBolt) return;
            var from = transform.position + Vector3.up * (Tall + 1.5f);
            var way = PlayerController.I.transform.position + Vector3.up + Flight.I.Velocity * 0.5f - from;
            nextBolt = Time.time + 2.2f;
            if (way.magnitude > Sees) return;
            Vfx.Glint(from, Palette.Kabut);
            for (int i = -1; i <= 1; i++) Projectile.Launch(from, Quaternion.Euler(0, i * 7, 0) * way.normalized * 25, Palette.Kabut, 8, false);
            Audio.Play(Sfx.Power, 0.3f);
        }

        public void Strike(float amount, bool heavy)
        {
            if (health <= 0) return;
            health -= amount;
            if (heavy) Hud.I.Number(Core, amount, amount > 100);
            if (Time.time > nextSpark)
            {
                nextSpark = Time.time + 0.12f;
                Vfx.Burst(Core + UnityEngine.Random.onUnitSphere * 1.4f, Palette.Kabut, 6, 8, 0.14f, 0.5f);
            }
            if (health > 0) return;
            health = 0;
            EnemyDirector.I.Foes.Remove(this);
            Severed?.Invoke(this);
            StartCoroutine(Break());
        }

        IEnumerator Break()
        {
            var ground = transform.position;
            GetComponent<Collider>().enabled = false;
            GameManager.I.SlowMotion(0.7f);
            CameraRig.I.Shake(1.6f);
            Audio.Play(Sfx.Heavy);
            Audio.Play(Sfx.Sync, 0.7f);
            Vfx.Burst(Core, Palette.Kabut, 80, 20, 0.4f, 1, 0);
            Vfx.Slam(ground, Palette.Gold, 15);
            for (int i = 0; i < 8; i++) Vfx.Fire(Siege.Ground(ground + Quaternion.Euler(0, i * 45, 0) * Vector3.forward * 4), 2);
            yield return Ease.Tween(1.6f, t =>
            {
                shaft.Width = 3.4f * (1 - t) + 9 * t * (1 - t);
                stone.localRotation = Quaternion.Euler(72 * t, 0, 0);
                transform.position = ground + Vector3.down * (3 * t * t);
            }, t => t * t);
            Vfx.Dust(ground, 8, 24);
            Vfx.Fog(ground + Vector3.up * 2, Palette.Fog, 40);
            Destroy(gameObject);
        }
    }
}
