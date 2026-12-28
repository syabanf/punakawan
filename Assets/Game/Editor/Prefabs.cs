using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

namespace Akik.EditorTools
{
    /// <summary>Builds the animator, fonts, character prefabs and the GameAssets index.</summary>
    public static class Prefabs
    {
        const string Folder = "Assets/Game/Prefabs/";

        public static GameObject Model(string name)
        {
            var m = AssetDatabase.LoadAssetAtPath<GameObject>(ModelImport.Models + name + ".fbx");
            return m ? m : throw new FileNotFoundException(name);
        }

        public static GameObject Load(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab");

        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory("Assets/Game/Resources");
            var assets = AssetDatabase.LoadAssetAtPath<GameAssets>("Assets/Game/Resources/GameAssets.asset");
            if (!assets)
            {
                assets = ScriptableObject.CreateInstance<GameAssets>();
                AssetDatabase.CreateAsset(assets, "Assets/Game/Resources/GameAssets.asset");
            }
            assets.humanoid = Animator();
            assets.trail = Materials.Get("Trail");
            assets.wisp = Materials.Get("Jejak");
            assets.spiritSight = Materials.Get("SpiritSight");
            assets.hitFlash = Materials.Get("Kilat Luka");
            assets.glow = Materials.Get("Percik");
            assets.smoke = Materials.Get("Asap");
            assets.leaf = Materials.Get("Daun");
            assets.bird = Materials.Get("Burung");
            assets.ribbon = Materials.Get("Sabet");
            assets.wave = Materials.Get("Gelombang");
            assets.earth = Materials.Get("Cadas");
            assets.wood = Materials.Get("Kayu");
            assets.dissolve = Materials.Get("Lebur");
            assets.beam = Materials.Get("Sinar");
            assets.shield = Materials.Get("Perisai");
            assets.bodyFont = Font("Inter-Medium");
            assets.titleFont = Font("Cinzel-ExtraBold");

            var tools = Weapons.All.Select(w => w.prefab).Concat(new[] { "Busur", "Panah", "Bumbung", "GolokKabut", "KujangKabut", "Gada", "Joran", "Tawes", "Kancra", "Gabus" }).Select(Tool).ToArray();
            var made = new List<GameObject>(tools)
            {
                Player(assets),
                Spirit(assets, "JurigKabut", "GolokKabut", EnemyKind.Grunt, 60, 11, 4.4f, 2.4f, 0.45f, 1, 3, 14, 1),
                Spirit(assets, "JurigButa", "Gada", EnemyKind.Brute, 180, 24, 3.4f, 3, 0.7f, 0.8f, 3, 34, 2),
                Spirit(assets, "JurigDukun", null, EnemyKind.Caster, 45, 12, 3.8f, 2.4f, 0.45f, 1, 3, 20, 1),
                Spirit(assets, "DalemKabut", "KujangKabut", EnemyKind.Boss, 2400, 22, 4.6f, 3.2f, 0.6f, 1, 8, 200, 6),
                Spirit(assets, "Wadya", "Golok", EnemyKind.Grunt, 70, 12, 4.3f, 2.5f, 0.45f, 1, 3, 16, 1),
                Spirit(assets, "Senapati", "GolokKabut", EnemyKind.Boss, 2700, 24, 5, 2.8f, 0.5f, 1.1f, 9, 260, 8, "Pitar"),
                Tiger(),
                Bat(),
                Tool("Obelisk"),
                Tool("NagaKepala"),
                Tool("NagaRuas"),
                Warrior(assets, "KesatriaHideung", "Hanoman", false),
                Warrior(assets, "KesatriaBeureum", "GatotKaca", true),
                Bolt(),
                Bobber(),
                Beast("Rusa", "Rusa", 1, true, null, 75, 3, 1, 16, 0.75f, 0.34f, 0.98f, 1.2f, 10.4f, 1.28f, 12.76f, 0),
                Beast("RusaBikang", "Rusa", 0.88f, false, null, 60, 2, 1, 12, 0.66f, 0.3f, 0.86f, 1.1f, 10.2f, 1.28f, 12.76f, 0),
                Beast("Mencek", "Rusa", 0.56f, false, "Mencek", 34, 1, 1, 10, 0.42f, 0.22f, 0.55f, 0.8f, 9.2f, 1.28f, 12.76f, 0),
                Beast("Bagong", "Bagong", 1.08f, true, null, 130, 4, 1, 26, 0.6f, 0.36f, 0.55f, 0.7f, 7.8f, 0.57f, 3.41f, 19),
                Duck(),
            };
            foreach (var name in new[] { "KiWira", "Prabu", "WargaA", "WargaB", "WargaC", "Pitar" })
            {
                var go = Character(assets, name, name);
                made.Add(Save(go, name));
            }
            assets.prefabs = made.Select(p => new GameAssets.Entry { name = p.name, prefab = p }).ToList();
            EditorUtility.SetDirty(assets);
            AssetDatabase.SaveAssets();
        }

        static GameObject Save(GameObject go, string name)
        {
            var p = PrefabUtility.SaveAsPrefabAsset(go, Folder + name + ".prefab");
            Object.DestroyImmediate(go);
            return p;
        }

        /// <summary>A model file carries its own turn on the root, so scripts get a plain parent whose +Z is the way a blade or arrow points.</summary>
        static GameObject Tool(string name)
        {
            var go = new GameObject(name);
            var model = ((GameObject)PrefabUtility.InstantiatePrefab(Model(name), go.transform)).transform;
            model.localRotation = Quaternion.Euler(0, WorldBuilder.ModelTurn, 0) * model.localRotation;
            return Save(go, name);
        }

        static AnimatorController Animator()
        {
            const string path = "Assets/Game/Prefabs/Humanoid.controller";
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (!c) c = AnimatorController.CreateAnimatorControllerAtPath(path);
            States(c, "Raka", "Idle");
            return c;
        }

        /// <summary>One state for every clip in a model file.</summary>
        static void States(AnimatorController c, string model, string start)
        {
            var machine = c.layers[0].stateMachine;
            foreach (var s in machine.states) machine.RemoveState(s.state);
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(ModelImport.Models + model + ".fbx").OfType<AnimationClip>())
            {
                if (clip.name.StartsWith("__preview__")) continue;
                var state = machine.AddState(clip.name);
                state.motion = clip;
                if (clip.name == start) machine.defaultState = state;
            }
        }

        static TMP_FontAsset Font(string name)
        {
            string path = "Assets/Game/Fonts/" + name + " SDF.asset";
            var f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (f) return f;
            f = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Fonts/" + name + ".ttf"));
            AssetDatabase.CreateAsset(f, path);
            f.material.name = name + " Material";
            f.atlasTexture.name = name + " Atlas";
            AssetDatabase.AddObjectToAsset(f.material, f);
            AssetDatabase.AddObjectToAsset(f.atlasTexture, f);
            return f;
        }

        static GameObject Character(GameAssets assets, string name, string look)
        {
            var go = new GameObject(name);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Model(look), go.transform);
            model.transform.localRotation = Quaternion.Euler(0, WorldBuilder.ModelTurn, 0);
            var animator = model.TryGetComponent<Animator>(out var a) ? a : model.AddComponent<Animator>();
            animator.runtimeAnimatorController = assets.humanoid;
            animator.applyRootMotion = false;
            Stand(model);
            go.AddComponent<CharacterAnim>();
            go.AddComponent<Luwes>();
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                r.localBounds = new Bounds(r.localBounds.center, r.localBounds.size + Vector3.one * 1.5f);
            return go;
        }

        /// <summary>Puts the bones back where the skin was bound to them: a file with clips keeps the pose of its last clip.</summary>
        static void Stand(GameObject model)
        {
            var bound = new Dictionary<Transform, Matrix4x4>();
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                for (int i = 0; i < skin.bones.Length; i++)
                    bound[skin.bones[i]] = skin.transform.localToWorldMatrix * skin.sharedMesh.bindposes[i].inverse;
            // Parents come before their children in this list.
            foreach (var bone in model.GetComponentsInChildren<Transform>())
                if (bound.TryGetValue(bone, out var at)) bone.SetPositionAndRotation(at.GetPosition(), at.rotation);
        }

        static Transform Socket(GameObject go, string bone)
        {
            var hand = Kain.Find(go.transform, bone);
            var socket = new GameObject("Socket").transform;
            socket.SetParent(hand, false);
            socket.rotation = go.transform.rotation;
            // The weapon keeps its real size whatever scale the rig imported with.
            var s = hand.lossyScale;
            socket.localScale = new Vector3(1 / s.x, 1 / s.y, 1 / s.z);
            return socket;
        }

        static GameObject Player(GameAssets assets)
        {
            var go = Character(assets, "Raka", "Raka");
            go.layer = Layers.Player;
            go.tag = "Player";
            var body = go.AddComponent<CharacterController>();
            body.height = 1.75f;
            body.radius = 0.32f;
            body.center = Vector3.up * 0.9f;
            body.stepOffset = 0.38f;
            body.slopeLimit = 55;
            body.skinWidth = 0.03f;
            go.AddComponent<PlayerController>();
            go.AddComponent<PlayerStats>();
            Transform right = Socket(go, "weapon.R"), left = Socket(go, "weapon.L");
            // Petruk's fists close this far inside the wrist.
            right.position += new Vector3(-0.033f, -0.012f, 0);
            left.position += new Vector3(0.033f, -0.012f, 0);
            go.AddComponent<PlayerCombat>().Bind(right, left);
            go.GetComponent<PlayerBow>().Bind(right, left);
            go.AddComponent<Fishing>().Bind(right);
            go.AddComponent<Interactor>();
            go.AddComponent<Kain>().Sew(Materials.Get("Raka__KainLereng"), Materials.Get("Raka__KainTepi"), true);
            go.AddComponent<Wardrobe>();
            go.AddComponent<Wajah>();
            go.AddComponent<Kuncir>();
            return Save(go, "Raka");
        }

        static GameObject Spirit(GameAssets assets, string name, string weapon, EnemyKind kind, float health, float damage, float speed,
            float reach, float radius, float rate, float poise, int xp, int shards, string look = null)
        {
            var go = Character(assets, name, look ?? name);
            // Same skeleton for everyone: size tells the brute and the lord of the fog from the rest.
            float size = name == "DalemKabut" ? 1.3f : kind == EnemyKind.Brute ? 1.2f : 1;
            go.transform.GetChild(0).localScale *= size;
            Darken(go, kind == EnemyKind.Boss);
            if (weapon != null) ((GameObject)PrefabUtility.InstantiatePrefab(Load(weapon), Socket(go, "weapon.R"))).transform.localPosition = Vector3.zero;
            if (kind == EnemyKind.Boss) go.AddComponent<BossMoves>().who = name;
            return Fighter(go, kind, health, damage, speed, reach, radius, rate, poise, xp, shards, 1.9f * size);
        }

        /// <summary>A tiger the fog has taken. It fights like the soldiers do, on its own legs and with its own clips.</summary>
        static GameObject Tiger()
        {
            var go = Creature("Maung", "Maung", 1, "Idle");
            go.AddComponent<CharacterAnim>().stride = 0.8f;
            return Fighter(go, EnemyKind.Grunt, 110, 15, 6.2f, 2.6f, 0.6f, 1.15f, 3, 24, 1, 1.1f);
        }

        /// <summary>A flying hero of the wayang, raised by the fog: Hanoman, or Gatotkaca who leads.</summary>
        static GameObject Warrior(GameAssets assets, string name, string look, bool elite)
        {
            var go = Character(assets, name, look);
            go.layer = Layers.Enemy;
            Darken(go, elite);
            go.AddComponent<Kain>().Sew(Materials.Tainted(Materials.Get("Raka__KainLereng"), elite), Materials.Tainted(Materials.Get("Raka__KainTepi"), elite), false);
            var fighter = go.AddComponent<Kesatria>();
            if (elite) fighter.Lead();
            return Save(go, name);
        }

        /// <summary>The cloths that a figure borrows from Raka take the colour of the fog. Face, vest and gold stay as they were carved.</summary>
        static void Darken(GameObject go, bool elite)
        {
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                r.sharedMaterials = r.sharedMaterials.Select(m => m.name.StartsWith("Raka__Kain") ? Materials.Tainted(m, elite) : m).ToArray();
        }

        static GameObject Bat()
        {
            var go = Creature("Kalong", "Kalong", 1);
            go.AddComponent<Kalong>();
            return Save(go, "Kalong");
        }

        static GameObject Fighter(GameObject go, EnemyKind kind, float health, float damage, float speed, float reach, float radius, float rate, float poise, int xp, int shards, float tall)
        {
            go.layer = Layers.Enemy;
            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = radius;
            agent.height = tall;
            agent.acceleration = 20;
            agent.angularSpeed = 0;
            agent.stoppingDistance = 0.2f;
            go.AddComponent<Enemy>().Configure(kind, health, damage, speed, reach, radius, rate, poise, xp, shards, go.name.StartsWith("Jurig"), tall);
            return Save(go, go.name);
        }

        /// <summary>A model with one state per clip of its own.</summary>
        static GameObject Creature(string name, string model, float scale, string start = "Diam")
        {
            string path = Folder + model + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            States(controller, model, start);
            var go = new GameObject(name) { layer = Layers.Enemy };
            var body = (GameObject)PrefabUtility.InstantiatePrefab(Model(model), go.transform);
            body.transform.localRotation = Quaternion.Euler(0, WorldBuilder.ModelTurn, 0);
            body.transform.localScale *= scale;
            var animator = body.TryGetComponent<Animator>(out var a) ? a : body.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullCompletely;
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                r.localBounds = new Bounds(r.localBounds.center, r.localBounds.size * 1.6f);
            return go;
        }

        static GameObject Beast(string name, string model, float scale, bool antlers, string coat, float health, int meat, int hide, int xp,
            float halfLength, float thickness, float middle, float walk, float run, float walkStride, float runStride, float damage)
        {
            var go = Creature(name, model, scale);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r.name.StartsWith("Tanduk")) r.gameObject.SetActive(antlers);
                if (coat != null) r.sharedMaterials = r.sharedMaterials.Select(m => m.name is "Rusa__Deer_Head" or "Rusa__Deer_Body" ? Materials.Get(coat + m.name["Rusa__Deer".Length..].Replace('_', ' ')) : m).ToArray();
            }
            var agent = go.AddComponent<NavMeshAgent>();
            // Beast switches it on: the walkable map loads after the scene has woken up.
            agent.enabled = false;
            agent.radius = thickness;
            agent.height = middle * 1.6f;
            agent.acceleration = 26;
            agent.angularSpeed = 0;
            agent.stoppingDistance = 0.2f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            var beast = go.AddComponent<Beast>();
            beast.Configure(name == "RusaBikang" ? "Rusa" : name, health, meat, hide, xp, halfLength, thickness, middle);
            beast.Move(walk, run, walkStride * scale, runStride * scale, damage);
            return Save(go, name);
        }

        static GameObject Duck()
        {
            var go = Creature("Meri", "Meri", 1);
            go.AddComponent<Duck>().Configure("Meri", 10, 1, 0, 6, 0.2f, 0.17f, 0.2f);
            return Save(go, "Meri");
        }

        /// <summary>The float on a fishing line.</summary>
        static GameObject Bobber()
        {
            var go = new GameObject("Kukumbul");
            foreach (var (at, size, material) in new[] { (0.03f, new Vector3(0.1f, 0.1f, 0.1f), "Kukumbul"), (0.11f, new Vector3(0.018f, 0.16f, 0.018f), "Kayu") })
            {
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(ball.GetComponent<Collider>());
                ball.transform.SetParent(go.transform, false);
                ball.transform.localPosition = Vector3.up * at;
                ball.transform.localScale = size;
                ball.GetComponent<Renderer>().sharedMaterial = Materials.Get(material);
            }
            return Save(go, "Kukumbul");
        }

        static GameObject Bolt()
        {
            var go = new GameObject("Bolt");
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(ball.GetComponent<Collider>());
            ball.transform.SetParent(go.transform, false);
            ball.transform.localScale = Vector3.one * 0.13f;
            ball.GetComponent<Renderer>().sharedMaterial = Materials.Get("Bolt");
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = Materials.Get("Jejak");
            trail.time = 0.3f;
            trail.widthCurve = AnimationCurve.Linear(0, 0.45f, 1, 0);
            return Save(go, "Bolt");
        }
    }
}
