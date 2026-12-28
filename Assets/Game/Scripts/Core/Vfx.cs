using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>
    /// Every effect in one place: shared particle systems that throw sparks, smoke and rubble on request,
    /// marks projected on the ground, flashes of light, lightning, and roots that break out of the earth.
    /// </summary>
    public class Vfx : MonoBehaviour
    {
        class Mark
        {
            public Transform box;
            public Renderer renderer;
            public Transform follow;
            public Color color;
            public float age, life;
            public int kind;
        }

        class Bolt
        {
            public LineRenderer line;
            public float until;
        }

        class Root
        {
            public Transform body;
            public float age, life, size;
        }

        enum Kind { Wave, Danger, Scorch, Lock }

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Age = Shader.PropertyToID("_Age"), KindOf = Shader.PropertyToID("_Kind");
        static Vfx instance;
        static Vfx I => instance ? instance : instance = new GameObject("Vfx").AddComponent<Vfx>();

        ParticleSystem sparks, glow, smoke, rubble, ripples;
        readonly List<Mark> marks = new();
        readonly List<Bolt> bolts = new();
        readonly List<Root> roots = new();
        Light flash;
        float flashStrength;
        MaterialPropertyBlock block;
        Mesh cube, thorn;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube = box.GetComponent<MeshFilter>().sharedMesh;
            Destroy(box);
            thorn = Thorn();

            sparks = Emitter("Percik", GameAssets.I.glow, 1.5f, 600);
            var streak = sparks.GetComponent<ParticleSystemRenderer>();
            streak.renderMode = ParticleSystemRenderMode.Stretch;
            streak.velocityScale = 0.035f;
            streak.lengthScale = 1.4f;
            Drag(sparks, 0.08f, 3);
            glow = Emitter("Bara", GameAssets.I.glow, 0, 900);
            Drag(glow, 0.06f, 0.6f);
            var wander = glow.noise;
            wander.enabled = true;
            wander.strength = 0.5f;
            wander.frequency = 0.7f;
            smoke = Emitter("Asap", GameAssets.I.smoke, 0, 260);
            Drag(smoke, 0.07f, 0.4f);
            var growth = smoke.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 0.45f, 1, 1.6f));
            smoke.GetComponent<ParticleSystemRenderer>().sortMode = ParticleSystemSortMode.Distance;
            rubble = Emitter("Kerikil", GameAssets.I.earth, 2.2f, 160);
            var stones = rubble.GetComponent<ParticleSystemRenderer>();
            stones.renderMode = ParticleSystemRenderMode.Mesh;
            stones.mesh = cube;
            var tumble = rubble.rotationOverLifetime;
            tumble.enabled = true;
            tumble.z = 7;

            ripples = Emitter("Riak", new Material(GameAssets.I.trail) { mainTexture = UiKit.Ring.texture }, 0, 120);
            ripples.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            var widen = ripples.sizeOverLifetime;
            widen.enabled = true;
            widen.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 0.1f, 1, 1));

            flash = new GameObject("Kilat").AddComponent<Light>();
            flash.transform.SetParent(transform);
            flash.type = LightType.Point;
            flash.range = 9;
            flash.enabled = false;
        }

        // ---- Requests ------------------------------------------------------------------

        public static void Burst(Vector3 at, Color color, int count = 14, float speed = 5, float size = 0.12f, float life = 0.45f, float gravity = 1.2f)
        {
            // Light things float, heavy things fly and drop.
            var system = gravity > 0.5f ? I.sparks : I.glow;
            for (int i = 0; i < count; i++)
                Throw(system, at + Random.insideUnitSphere * 0.15f, Random.onUnitSphere * (speed * Random.Range(0.35f, 1)) + Vector3.up * (gravity < 0 ? 1.5f : 0), color, size * Random.Range(1.2f, 2.4f), life * Random.Range(0.6f, 1.2f));
        }

        public static void Fog(Vector3 at, Color color, int count = 24)
        {
            for (int i = 0; i < count / 2; i++)
            {
                var out_ = Random.insideUnitSphere;
                Throw(I.smoke, at + out_ * 0.5f, out_ * 1.6f + Vector3.up * 0.5f, color.Alpha(Random.Range(0.45f, 0.75f)), Random.Range(0.9f, 1.8f), Random.Range(1, 2.1f));
            }
        }

        /// <summary>Kicked-up earth.</summary>
        public static void Dust(Vector3 at, float force, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var out_ = Quaternion.Euler(0, Random.Range(0, 360), 0) * Vector3.forward;
                Throw(I.smoke, at + out_ * 0.2f + Vector3.up * 0.1f, out_ * (force * Random.Range(0.4f, 1)) + Vector3.up * (force * 0.22f), Soil.Alpha(Random.Range(0.35f, 0.6f)), (0.35f + force * 0.16f) * Random.Range(0.7f, 1.3f), Random.Range(0.5f, 1.1f));
            }
        }

        /// <summary>A ring that widens on the water.</summary>
        public static void Ripple(Vector3 at, float width) => Throw(I.ripples, at + Vector3.up * 0.03f, Vector3.zero, Palette.Cream.Alpha(0.22f), width, 1.4f);

        /// <summary>Drops thrown up from the water, with rings around them. A force of 1 is a jumping fish.</summary>
        public static void Splash(Vector3 at, float force)
        {
            for (int i = 0; i < 4 + 16 * force; i++)
            {
                var out_ = Quaternion.Euler(0, Random.Range(0, 360), 0) * Vector3.forward;
                Throw(I.sparks, at + out_ * 0.1f, (out_ * Random.Range(0.3f, 1.5f) + Vector3.up * Random.Range(1, 3.6f)) * (0.5f + force * 0.7f), Foam, Random.Range(0.02f, 0.06f), Random.Range(0.25f, 0.6f));
            }
            Ripple(at, 0.8f + 1.6f * force);
            if (force > 0.4f) Ripple(at, 0.4f + 0.9f * force);
        }

        static readonly Color Foam = Palette.Hex("DCE9EE").Alpha(0.55f);

        static readonly Color Soil = Palette.Hex("B59A7C");

        /// <summary>A blow that lands: sparks along the cut, a flash and a puff.</summary>
        public static void Slash(Vector3 at, Vector3 direction, Color color)
        {
            direction.Normalize();
            for (int i = 0; i < 14; i++)
                Throw(I.sparks, at, (direction + Random.insideUnitSphere * 0.75f).normalized * Random.Range(4, 13), Color.Lerp(color, Palette.Cream, Random.value * 0.6f), Random.Range(0.05f, 0.13f), Random.Range(0.18f, 0.42f));
            Throw(I.glow, at, Vector3.zero, color, 1.5f, 0.12f);
            Flash(at, color, 7);
        }

        /// <summary>A star of light on an enemy who is about to strike: gold can be parried, red cannot.</summary>
        public static void Glint(Vector3 at, Color color)
        {
            Throw(I.glow, at, Vector3.zero, color, 1.1f, 0.3f);
            Throw(I.glow, at, Vector3.zero, Color.white, 0.5f, 0.22f);
            for (int i = 0; i < 6; i++) Throw(I.sparks, at, Random.onUnitSphere * 4, color, 0.06f, 0.25f);
        }

        /// <summary>A ring that races outward over the ground.</summary>
        public static void Ring(Vector3 at, Color color, float radius, int count = 70)
        {
            I.Place(Kind.Wave, at, color, radius, 0.75f);
            for (int i = 0; i < count / 3; i++)
            {
                var out_ = Quaternion.Euler(0, Random.Range(0, 360), 0) * Vector3.forward;
                Throw(I.glow, at + out_ * (radius * Random.Range(0.1f, 0.5f)) + Vector3.up * 0.2f, out_ * (radius * 0.9f) + Vector3.up * Random.Range(0.2f, 1.6f), color, Random.Range(0.08f, 0.2f), Random.Range(0.4f, 0.9f));
            }
        }

        /// <summary>A tongue of fire that leaves smoke and a scorched patch.</summary>
        public static void Fire(Vector3 at, float size)
        {
            for (int i = 0; i < 7; i++)
                Throw(I.glow, at + Random.insideUnitSphere * (0.35f * size), Vector3.up * Random.Range(1.5f, 6) + Random.insideUnitSphere, Color.Lerp(Flame, Palette.Gold, Random.value * 0.5f) * 0.4f, Random.Range(0.4f, 1.1f) * size, Random.Range(0.25f, 0.65f));
            for (int i = 0; i < 5; i++) Throw(I.sparks, at, Random.insideUnitSphere * 5 + Vector3.up * 6, Palette.Gold, 0.07f, 0.8f);
            Throw(I.smoke, at + Vector3.up * 0.8f, Vector3.up * 2, Soot, 1.3f * size, 1.6f);
            I.Place(Kind.Scorch, at, Flame * 2, size, 5);
        }

        static readonly Color Flame = Palette.Hex("FF5A1E"), Soot = Palette.Hex("3A3230").Alpha(0.5f);

        /// <summary>Something heavy hits the ground: wave, rubble, dust and a scorched patch.</summary>
        public static void Slam(Vector3 at, Color color, float radius)
        {
            I.Place(Kind.Wave, at, color, radius, 0.7f);
            I.Place(Kind.Scorch, at, color, radius * 0.62f, 6);
            Dust(at, radius * 1.1f, 22);
            for (int i = 0; i < 24; i++)
            {
                var out_ = Quaternion.Euler(0, Random.Range(0, 360), 0) * Vector3.forward;
                Throw(I.rubble, at + out_ * Random.Range(0.2f, 0.8f), out_ * Random.Range(1.5f, 5) + Vector3.up * Random.Range(3, 8), Color.white, Random.Range(0.05f, 0.2f), Random.Range(0.6f, 1.1f));
            }
            Burst(at + Vector3.up * 0.3f, color, 26, 9, 0.09f, 0.5f);
            Flash(at + Vector3.up, color, 16);
        }

        /// <summary>Warns that the marked circle will be struck after some seconds.</summary>
        public static void Danger(Vector3 at, float radius, float seconds) => I.Place(Kind.Danger, at, Palette.Red * 1.5f, radius, seconds);

        /// <summary>The ring that stays under a locked enemy; call every frame.</summary>
        public static void LockRing(Transform under, float radius)
        {
            var mark = I.marks.Find(m => m.kind == (int)Kind.Lock) ?? I.Place(Kind.Lock, under.position, Palette.Gold, radius, 0.1f);
            mark.follow = under;
            mark.box.localScale = new Vector3(radius * 2, 1.6f, radius * 2);
            mark.box.gameObject.SetActive(true);
            mark.age = 0;
        }

        public static void Flash(Vector3 at, Color color, float strength)
        {
            I.flash.transform.position = at;
            I.flash.color = Color.Lerp(color, Color.white, 0.25f);
            I.flashStrength = Mathf.Max(strength, I.flashStrength * 0.5f);
            I.flash.enabled = true;
        }

        /// <summary>Threads of vapour behind a hand, a foot or the tip of a wing.</summary>
        public static TrailRenderer Trail(Transform on, Vector3 at, Color color, float width, float seconds)
        {
            var trail = new GameObject("Jejak").AddComponent<TrailRenderer>();
            trail.transform.SetParent(on, false);
            trail.transform.localPosition = at;
            trail.sharedMaterial = GameAssets.I.wisp;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.time = seconds;
            trail.minVertexDistance = 0.12f;
            trail.numCornerVertices = 4;
            trail.widthCurve = new AnimationCurve(new Keyframe(0, 0.35f), new Keyframe(0.12f, 1), new Keyframe(1, 0.15f));
            trail.widthMultiplier = width;
            trail.startColor = trail.endColor = color;
            return trail;
        }

        /// <summary>A jagged arc of light between two points.</summary>
        public static void Lightning(Vector3 from, Vector3 to, Color color)
        {
            for (int k = 0; k < 2; k++)
            {
                var bolt = I.bolts.Find(b => !b.line.enabled) ?? I.NewBolt();
                const int joints = 14;
                bolt.line.positionCount = joints;
                float wild = Vector3.Distance(from, to) * 0.09f;
                for (int i = 0; i < joints; i++)
                {
                    float t = i / (joints - 1f);
                    bolt.line.SetPosition(i, Vector3.Lerp(from, to, t) + Random.insideUnitSphere * (wild * Mathf.Sin(t * Mathf.PI)));
                }
                bolt.line.startColor = bolt.line.endColor = color;
                bolt.line.widthMultiplier = k == 0 ? 0.4f : 0.2f;
                bolt.line.enabled = true;
                bolt.until = Time.time + 0.14f + 0.08f * k;
            }
            Flash(to, color, 18);
        }

        /// <summary>A twisted root shoots out of the ground, stands for a while and sinks back.</summary>
        public static void Sprout(Vector3 at, float height, float seconds)
        {
            var go = new GameObject("Akar", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(I.transform);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(Random.Range(-24, 24), Random.Range(0, 360), Random.Range(-24, 24)));
            go.GetComponent<MeshFilter>().sharedMesh = I.thorn;
            go.GetComponent<Renderer>().sharedMaterial = GameAssets.I.wood;
            go.transform.localScale = Vector3.zero;
            I.roots.Add(new Root { body = go.transform, life = seconds, size = height });
        }

        /// <summary>One loose grain, for effects that lay out their own shape.</summary>
        public static void Mote(Vector3 at, Vector3 velocity, Color color, float size, float life) => Throw(I.glow, at, velocity, color, size, life);

        // ---- Machinery -----------------------------------------------------------------

        static void Throw(ParticleSystem system, Vector3 at, Vector3 velocity, Color color, float size, float life) => system.Emit(new ParticleSystem.EmitParams
        {
            position = at, velocity = velocity, startColor = color, startSize = size, startLifetime = life, rotation = system == I.sparks ? 0 : Random.Range(0, 360),
        }, 1);

        ParticleSystem Emitter(string label, Material material, float gravity, int most)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform);
            var system = go.AddComponent<ParticleSystem>();
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.maxParticles = most;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.8f, 0.35f), new GradientAlphaKey(0, 1) });
            if (material != GameAssets.I.earth) fade.color = g;
            else fade.enabled = false;
            system.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            return system;
        }

        static void Drag(ParticleSystem system, float dampen, float limit)
        {
            var drag = system.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.dampen = dampen;
            drag.limit = limit;
        }

        Mark Place(Kind kind, Vector3 at, Color color, float radius, float life)
        {
            var mark = marks.Find(m => !m.box.gameObject.activeSelf && m.kind == (int)kind);
            if (mark == null)
            {
                var go = new GameObject("Tanda", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform);
                go.GetComponent<MeshFilter>().sharedMesh = cube;
                mark = new Mark { box = go.transform, renderer = go.GetComponent<Renderer>(), kind = (int)kind };
                mark.renderer.sharedMaterial = GameAssets.I.wave;
                marks.Add(mark);
            }
            mark.box.position = at;
            mark.box.localScale = new Vector3(radius * 2, 1.6f, radius * 2);
            mark.color = kind == Kind.Wave ? color * 2.4f : color;
            mark.age = 0;
            mark.life = life;
            Paint(mark);
            mark.box.gameObject.SetActive(true);
            return mark;
        }

        void Paint(Mark mark)
        {
            block.SetColor(BaseColor, mark.color);
            block.SetFloat(Age, Mathf.Clamp01(mark.age / mark.life));
            block.SetFloat(KindOf, mark.kind);
            mark.renderer.SetPropertyBlock(block);
        }

        Bolt NewBolt()
        {
            var line = new GameObject("Petir").AddComponent<LineRenderer>();
            line.transform.SetParent(transform);
            line.sharedMaterial = GameAssets.I.beam;
            line.textureMode = LineTextureMode.Tile;
            line.numCornerVertices = 2;
            var bolt = new Bolt { line = line };
            bolts.Add(bolt);
            return bolt;
        }

        void Update()
        {
            foreach (var mark in marks)
            {
                if (!mark.box.gameObject.activeSelf) continue;
                mark.age += Time.deltaTime;
                if (mark.age >= mark.life || mark.kind == (int)Kind.Lock && !mark.follow)
                {
                    mark.box.gameObject.SetActive(false);
                    continue;
                }
                if (mark.follow) mark.box.position = mark.follow.position;
                Paint(mark);
            }
            foreach (var bolt in bolts)
                if (Time.time > bolt.until)
                    bolt.line.enabled = false;
            for (int i = roots.Count - 1; i >= 0; i--)
            {
                var root = roots[i];
                root.age += Time.deltaTime;
                float up = Ease.OutBack(Mathf.Clamp01(root.age / 0.22f)) * Mathf.Clamp01((root.life - root.age) / 0.5f);
                root.body.localScale = new Vector3(0.75f + 0.25f * up, up, 0.75f + 0.25f * up) * root.size;
                if (root.age < root.life) continue;
                Destroy(root.body.gameObject);
                roots.RemoveAt(i);
            }
            flashStrength = Mathf.MoveTowards(flashStrength, 0, flashStrength * 14 * Time.deltaTime + 0.1f);
            flash.intensity = flashStrength;
            if (flashStrength <= 0) flash.enabled = false;
        }

        /// <summary>A curled spike one metre tall.</summary>
        static Mesh Thorn()
        {
            const int rings = 9, sides = 7;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings, thick = 0.11f * Mathf.Pow(1 - t, 0.8f);
                var middle = new Vector3(0.24f * t * t, t - 0.08f, 0.05f * Mathf.Sin(t * 7));
                for (int s = 0; s <= sides; s++)
                {
                    float a = (s / (float)sides + t * 0.35f) * 2 * Mathf.PI, knot = 1 + 0.2f * Mathf.Sin(a * 3 + t * 11);
                    vertices.Add(middle + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (thick * knot));
                    uv.Add(new Vector2(s / (float)sides, t * 2));
                    if (r == rings || s == sides) continue;
                    int b = r * (sides + 1) + s, above = b + sides + 1;
                    triangles.AddRange(new[] { b, above, b + 1, b + 1, above, above + 1 });
                }
            }
            var mesh = new Mesh { name = "Akar" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
