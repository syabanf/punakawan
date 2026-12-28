using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>
    /// Something to hunt. It can be struck by arrows and blades, leaves a carcass to skin with F, and another one takes its place
    /// at the same haunt once the player is far away.
    /// </summary>
    public abstract class Animal : Interactable
    {
        const float RespawnSeconds = 100, RespawnDistance = 55, RotSeconds = 150, AwakeRange = 80;

        [SerializeField] string species = "Rusa";
        [SerializeField] float maxHealth = 60;
        [SerializeField] int meat = 2, hide = 1, xp = 12;
        /// <summary>The body as a lying capsule: half its length, its thickness, and the height of its middle.</summary>
        [SerializeField] float halfLength = 0.6f, thickness = 0.32f, middle = 0.9f;

        static readonly List<Animal> living = new();

        protected Animator animator;
        protected Transform model;
        protected Vector3 home;
        GlowShell shell;
        Renderer[] looks;
        string clip = "";
        float flashUntil, gone;
        int arrows;
        bool taken;
        PlayerCombat eye;

        public bool Dead { get; private set; }
        public float Health { get; private set; }
        /// <summary>1 when unhurt, towards 0 near death.</summary>
        protected float Vigour => Health / maxHealth;
        public string Species => species;
        public virtual Vector3 Velocity => Vector3.zero;
        /// <summary>Where a hunter aims: the chest.</summary>
        public Vector3 Chest => transform.position + transform.up * middle + transform.forward * (halfLength * 0.5f);
        protected static Vector3 Hunter => PlayerController.I.transform.position;

        public override bool Available => Dead && !taken;
        public override string Prompt => (hide > 0 ? Loc.T("Kuliti ", "Skin the ") : Loc.T("Ambil ", "Take the ")) + NameOf(species);

        public static string NameOf(string species) => species switch
        {
            "Mencek" => Loc.T("mencek", "muntjac"),
            "Bagong" => Loc.T("bagong", "boar"),
            "Meri" => Loc.T("meri", "duck"),
            _ => Loc.T("rusa", "deer"),
        };

        public void Configure(string species, float health, int meat, int hide, int xp, float halfLength, float thickness, float middle)
        {
            this.species = species;
            maxHealth = health;
            this.meat = meat;
            this.hide = hide;
            this.xp = xp;
            this.halfLength = halfLength;
            this.thickness = thickness;
            this.middle = middle;
        }

        protected virtual void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            model = animator.transform;
            looks = GetComponentsInChildren<Renderer>();
            home = transform.position;
            Health = maxHealth;
        }

        protected virtual void Start()
        {
            eye = PlayerController.I.GetComponent<PlayerCombat>();
            // The largest part is the body; antlers are a part of their own.
            SkinnedMeshRenderer body = null;
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>())
                if (!body || r.sharedMesh.vertexCount > body.sharedMesh.vertexCount) body = r;
            shell = new GlowShell(body);
            animator.Update(Random.Range(0, 5f));
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            living.Add(this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            living.Remove(this);
        }

        void Update()
        {
            float away = (transform.position - Hunter).sqrMagnitude;
            shell.Wear(!Dead && Time.unscaledTime < flashUntil ? GameAssets.I.hitFlash : !Dead && eye.VisionLeft > 0 && away < 45 * 45 ? GameAssets.I.spiritSight : null);
            if (Dead)
            {
                Rot();
                return;
            }
            if (GameManager.Playing && away < AwakeRange * AwakeRange) Live();
        }

        /// <summary>One frame of the animal's life while the player is near enough to see it.</summary>
        protected abstract void Live();

        /// <summary>Something frightened it from this place.</summary>
        public abstract void Startle(Vector3 from);

        /// <summary>A sound it did not expect: it looks up.</summary>
        public abstract void Hear(Vector3 at);

        protected abstract void Fall();
        protected abstract void Rise();

        public static void Noise(Vector3 at, float radius)
        {
            foreach (var a in Within(at, radius)) a.Hear(at);
        }

        /// <summary>A copy, so callers can kill while looping.</summary>
        public static List<Animal> Within(Vector3 at, float radius) => living.FindAll(a => !a.Dead && (a.transform.position - at).sqrMagnitude < radius * radius);

        /// <summary>The first animal a straight flight touches, where, and whether it hit the heart or the head.</summary>
        public static Animal FirstStruck(Vector3 from, Vector3 to, out Vector3 at, out bool vital)
        {
            Animal first = null;
            at = to;
            vital = false;
            foreach (var a in living)
            {
                if (a.Dead || !a.Touches(from, to, out var p, out bool deep) || (p - from).sqrMagnitude > (at - from).sqrMagnitude) continue;
                first = a;
                at = p;
                vital = deep;
            }
            return first;
        }

        bool Touches(Vector3 from, Vector3 to, out Vector3 at, out bool vital)
        {
            Vector3 centre = transform.position + transform.up * middle, axis = transform.forward * halfLength, way = to - from;
            // Closest approach of the flight to the spine, by two rounds of projection.
            float along = 0, t = 0;
            for (int i = 0; i < 3; i++)
            {
                t = Mathf.Clamp01(Vector3.Dot(centre + axis * along - from, way) / Mathf.Max(1e-5f, way.sqrMagnitude));
                along = Mathf.Clamp(Vector3.Dot(from + way * t - centre, axis) / axis.sqrMagnitude, -1, 1);
            }
            at = from + way * t;
            vital = along > 0.25f;
            return (at - centre - axis * along).sqrMagnitude < thickness * thickness;
        }

        /// <summary>A wound. Returns the damage dealt.</summary>
        public float Hurt(float amount, Vector3 from, bool byArrow = false)
        {
            if (Dead) return 0;
            if (byArrow) arrows++;
            Health -= amount;
            flashUntil = Time.unscaledTime + 0.09f;
            foreach (var other in Within(transform.position, 14))
                if (other != this) other.Startle(from);
            if (Health > 0)
            {
                Startle(from);
                return amount;
            }
            Dead = true;
            gone = 0;
            Fall();
            Audio.Play(Sfx.Kill, 0.4f);
            PlayerStats.I.AddXp(xp);
            return amount;
        }

        public override void Use()
        {
            taken = true;
            gone = RotSeconds - 1;
            var save = SaveSystem.Data;
            save.meat += meat;
            save.hide += hide;
            save.hunted++;
            var player = PlayerController.I;
            player.Strike("Harvest", player.transform.position, transform.position - player.transform.position, 0.1f, 1.1f);
            if (arrows > 0) PlayerBow.AddArrows(arrows);
            arrows = 0;
            Audio.Play(Sfx.Pickup);
            Hud.I.Float($"+{meat} {Loc.T("daging", "meat")}" + (hide > 0 ? $"   +{hide} {Loc.T("kulit", "hide")}" : ""), Palette.Dusk);
            SaveSystem.Write();
        }

        void Rot()
        {
            gone += Time.deltaTime;
            if (gone < RotSeconds) return;
            Show(false);
            taken = true;
            if (gone < RotSeconds + RespawnSeconds || (home - Hunter).sqrMagnitude < RespawnDistance * RespawnDistance) return;
            Dead = taken = false;
            Health = maxHealth;
            arrows = 0;
            transform.position = home;
            Show(true);
            Rise();
        }

        void Show(bool on)
        {
            foreach (var r in looks) r.forceRenderingOff = !on;
        }

        protected void Play(string name, float rate = 1, float fade = 0.2f)
        {
            animator.speed = rate;
            if (name == clip) return;
            clip = name;
            animator.CrossFadeInFixedTime(name, fade);
        }

        protected static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);
    }
}
