using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>
    /// A cape of real cloth: a net of points that falls, catches the air, flaps, and slides over the body under it.
    /// On Petruk it also tells the shader of the skirts how the air streams past him.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class Kain : MonoBehaviour
    {
        const int Across = 15, Down = 20, Count = Across * Down;
        const float Length = 1.16f, Step = 1 / 90f, Gravity = 9.8f, Seen = 60, Tile = 0.32f;
        static readonly int Hips = Shader.PropertyToID("_Pinggang"), Below = Shader.PropertyToID("_Turun"), Stream = Shader.PropertyToID("_Angin"),
            BaseColor = Shader.PropertyToID("_BaseColor"), Flutter = Shader.PropertyToID("_Kibar");

        struct Link { public int a, b; public float rest, give; }

        class Limb { public Transform from, to; public float radius; }

        /// <summary>Where the top edge is sewn on, in the space of the chest bone.</summary>
        [SerializeField] Vector3[] pins;
        [SerializeField] Material cloth, hem;
        [SerializeField] bool raka;

        readonly Vector3[] now = new Vector3[Count], before = new Vector3[Count], normals = new Vector3[Count];
        readonly Vector4[] tangents = new Vector4[Count];
        readonly List<Link> links = new();
        Limb[] limbs;
        Transform chest, hips;
        Mesh mesh;
        MeshRenderer view;
        Vector3 previous, air;
        float owed;
        bool laid;

        /// <summary>Whether the cape hangs on the shoulders at all.</summary>
        public bool Worn { get; set; } = true;

        /// <summary>Sews the cape on while the body stands in its bind pose.</summary>
        public void Sew(Material cloth, Material hem, bool raka)
        {
            (this.cloth, this.hem, this.raka) = (cloth, hem, raka);
            var bone = Find(transform, "chest");
            var nape = transform.InverseTransformPoint(Find(transform, "cape1").position);
            pins = new Vector3[Across];
            for (int i = 0; i < Across; i++)
            {
                float s = Share(i) * 2 - 1;
                // Gathered in folds, and drawn a little forward and down over the shoulders.
                var at = nape + new Vector3(s * 0.19f, 0.01f - 0.035f * s * s, -0.05f + 0.045f * s * s + 0.018f * Mathf.Sin(s * 14));
                pins[i] = bone.InverseTransformPoint(transform.TransformPoint(at));
            }
        }

        /// <summary>The first and last columns are the hem, narrower than the others.</summary>
        static float Share(int column) => column == 0 ? 0 : column == Across - 1 ? 1 : Mathf.Lerp(0.045f, 0.955f, (column - 1) / (Across - 3f));

        static float Fall(int row) => row == Down - 1 ? 1 : 0.965f * row / (Down - 2);

        static Vector2 Flat(int column, int row) => new((Share(column) - 0.5f) * Mathf.Lerp(0.56f, 1.2f, Mathf.Pow(Fall(row), 0.8f)), -Fall(row) * Length);

        void Awake()
        {
            chest = Find(transform, "chest");
            hips = Find(transform, "hips");
            Limb Bone(string from, string to, float radius) => new() { from = Find(transform, from), to = Find(transform, to), radius = radius };
            limbs = new[]
            {
                Bone("hips", "chest", 0.15f), Bone("chest", "neck", 0.14f), Bone("thigh.L", "shin.L", 0.105f), Bone("thigh.R", "shin.R", 0.105f), Bone("shin.L", "foot.L", 0.075f),
                Bone("shin.R", "foot.R", 0.075f), Bone("upperarm.L", "forearm.L", 0.075f), Bone("upperarm.R", "forearm.R", 0.075f), Bone("thigh.L", "thigh.R", 0.12f),
            };
            for (int y = 0; y < Down; y++)
                for (int x = 0; x < Across; x++)
                {
                    Tie(x, y, 1, 0, 1);
                    Tie(x, y, 0, 1, 1);
                    Tie(x, y, 1, 1, 0.35f);
                    Tie(x, y, -1, 1, 0.35f);
                    Tie(x, y, 2, 0, 0.06f);
                    Tie(x, y, 0, 2, 0.12f);
                }
            Weave();
            previous = transform.position;
        }

        void Tie(int x, int y, int right, int down, float give)
        {
            if (x + right < 0 || x + right >= Across || y + down >= Down) return;
            links.Add(new Link { a = y * Across + x, b = (y + down) * Across + x + right, rest = Vector2.Distance(Flat(x, y), Flat(x + right, y + down)), give = give });
        }

        void Weave()
        {
            var uv = new Vector2[Count];
            List<int> inner = new(), edge = new();
            for (int i = 0; i < Count; i++)
            {
                int x = i % Across, y = i / Across;
                uv[i] = Flat(x, y) / Tile;
                if (x == Across - 1 || y == Down - 1) continue;
                (x == 0 || x == Across - 2 || y == Down - 2 ? edge : inner).AddRange(new[] { i, i + 1, i + Across + 1, i, i + Across + 1, i + Across });
            }
            mesh = new Mesh { name = "Kain", vertices = now, uv = uv, subMeshCount = 2 };
            mesh.MarkDynamic();
            mesh.SetTriangles(inner, 0);
            mesh.SetTriangles(edge, 1);
            // The points live in the world, so the cape is no child of its wearer.
            var go = new GameObject("Kain " + name, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            view = go.GetComponent<MeshRenderer>();
            view.sharedMaterials = new[] { cloth, hem };
        }

        public void Dye(Color main, Color accent)
        {
            var block = new MaterialPropertyBlock();
            block.SetFloat(Flutter, 0);
            // Batik is dark between its lines, and a cape is mostly seen from its shaded side.
            block.SetColor(BaseColor, (main * 2.1f).Alpha(1));
            view.SetPropertyBlock(block, 0);
            block.SetColor(BaseColor, accent);
            view.SetPropertyBlock(block, 1);
        }

        void OnDisable()
        {
            if (view) view.enabled = false;
        }

        void OnDestroy()
        {
            if (view) Destroy(view.gameObject);
            Destroy(mesh);
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            if (dt <= 0) return;
            var travel = transform.position - previous;
            previous = transform.position;
            if (travel.sqrMagnitude > 9)
            {
                laid = false;
                travel = Vector3.zero;
            }
            air = Vector3.Lerp(air, Cuaca.I.Wind - travel / dt, 1 - Mathf.Exp(-9 * dt));
            if (raka)
            {
                Shader.SetGlobalVector(Hips, hips.position);
                Shader.SetGlobalVector(Below, (hips.position - chest.position).normalized);
                Shader.SetGlobalVector(Stream, air);
            }
            view.enabled = Worn && (raka || (transform.position - Camera.main.transform.position).sqrMagnitude < Seen * Seen);
            if (!view.enabled)
            {
                laid = false;
                return;
            }
            if (!laid) Lay();
            // The net travels along with the body, and the air it flies through pulls at it.
            for (int i = 0; i < Count; i++)
            {
                now[i] += travel;
                before[i] += travel;
            }
            for (owed += dt; owed >= Step; owed -= Step) Move();
            Show();
        }

        /// <summary>Hangs the cape straight down and lets it settle.</summary>
        void Lay()
        {
            laid = true;
            for (int i = 0; i < Count; i++)
            {
                var flat = Flat(i % Across, i / Across);
                now[i] = before[i] = chest.TransformPoint(pins[i % Across]) + transform.right * (flat.x * 0.4f * Fall(i / Across)) + Vector3.up * flat.y - transform.forward * 0.06f;
            }
            Bend();
            for (int i = 0; i < 40; i++) Move();
        }

        void Move()
        {
            float pace = air.magnitude;
            var way = pace > 0.1f ? air / pace : Vector3.zero;
            // Past a gale the cloth is stretched out already; more would only tear at the net.
            float gale = 17 * (1 - Mathf.Exp(-pace / 17));
            float time = Time.time;
            for (int i = Across; i < Count; i++)
            {
                var speed = (now[i] - before[i]) / Step;
                // Eddies run down the cloth and throw it from side to side.
                float along = Vector3.Dot(now[i] - now[i % Across], way), column = i % Across * 0.21f;
                float eddy = Mathf.Sin(along * 6.5f - time * (4 + gale * 0.75f) + column) + 0.6f * Mathf.Sin(along * 11 - time * (7 + gale * 1.3f) - column * 2.3f);
                var push = way * gale - speed;
                var normal = normals[i];
                var force = normal * (Vector3.Dot(normal, push) * 3.4f + eddy * gale * 0.85f * Fall(i / Across)) + push * 1.1f + Vector3.down * Gravity;
                before[i] = now[i];
                now[i] += (speed + force * Step) * Step;
            }
            for (int i = 0; i < Across; i++) now[i] = before[i] = chest.TransformPoint(pins[i]);
            for (int pass = 0; pass < 6; pass++)
            {
                foreach (var link in links) Pull(link);
                if (pass % 2 == 1) Part();
            }
            Bend();
        }

        void Pull(Link link)
        {
            var span = now[link.b] - now[link.a];
            float length = span.magnitude;
            if (length < 1e-5f) return;
            span *= (length - link.rest) / length * link.give;
            // The top edge is sewn on and gives nothing.
            if (link.a < Across)
            {
                if (link.b >= Across) now[link.b] -= span;
                return;
            }
            now[link.a] += span * 0.5f;
            now[link.b] -= span * 0.5f;
        }

        /// <summary>Keeps the cloth outside the body, above the ground, and no longer than it was cut.</summary>
        void Part()
        {
            float ground = transform.position.y + 0.02f;
            foreach (var limb in limbs)
            {
                Vector3 from = limb.from.position, bone = limb.to.position - from;
                float square = bone.sqrMagnitude;
                for (int i = Across; i < Count; i++)
                {
                    var off = now[i] - from;
                    off -= bone * Mathf.Clamp01(Vector3.Dot(off, bone) / square);
                    float far = off.sqrMagnitude;
                    if (far >= limb.radius * limb.radius || far < 1e-8f) continue;
                    now[i] += off * (limb.radius / Mathf.Sqrt(far) - 1);
                    // Cloth clings a little to what it rubs on.
                    before[i] = Vector3.Lerp(before[i], now[i], 0.15f);
                }
            }
            bool stands = !raka || !Siege.On;
            for (int i = Across; i < Count; i++)
            {
                var pin = now[i % Across];
                now[i] = pin + Vector3.ClampMagnitude(now[i] - pin, Fall(i / Across) * Length * 1.04f + 0.05f);
                if (stands && now[i].y < ground) now[i].y = ground;
            }
        }

        void Bend()
        {
            for (int i = 0; i < Count; i++)
            {
                int x = i % Across, y = i / Across;
                var right = now[x < Across - 1 ? i + 1 : i] - now[x > 0 ? i - 1 : i];
                var down = now[y < Down - 1 ? i + Across : i] - now[y > 0 ? i - Across : i];
                normals[i] = Vector3.Cross(right, down).normalized;
                right.Normalize();
                tangents[i] = new Vector4(right.x, right.y, right.z, -1);
            }
        }

        void Show()
        {
            mesh.vertices = now;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.RecalculateBounds();
        }

        public static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>())
                if (t.name == name)
                    return t;
            return null;
        }
    }
}
