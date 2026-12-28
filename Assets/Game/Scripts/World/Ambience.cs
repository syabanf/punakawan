using UnityEngine;

namespace Akik
{
    /// <summary>Life in the air around the camera: falling leaves, drifting motes that glow, and birds far above.</summary>
    public class Ambience : MonoBehaviour
    {
        ParticleSystem leaves, motes, birds;

        void Start()
        {
            leaves = Drift("Daun", GameAssets.I.leaf, 1.7f, new(0.05f, 0.13f), 11, new(0.7f, -0.75f, 0.35f), new(26, 1, 26), 7);
            leaves.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
            var tumble = leaves.rotationOverLifetime;
            tumble.enabled = tumble.separateAxes = true;
            tumble.x = tumble.y = tumble.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);
            var main = leaves.main;
            main.startColor = new ParticleSystem.MinMaxGradient(Palette.Hex("8C7A2E"), Palette.Hex("B8752E"));

            motes = Drift("Kunang", GameAssets.I.glow, 7, new(0.02f, 0.06f), 7, new(0.15f, 0.06f, 0.1f), new(22, 5, 22), 1.5f);
            main = motes.main;
            main.startColor = Palette.Gold.Alpha(0.55f);

            birds = Drift("Burung", GameAssets.I.bird, 0.35f, new(1.1f, 1.7f), 34, new(5, 0, 2.5f), new(160, 14, 160), 46);
            main = birds.main;
            main.startColor = new ParticleSystem.MinMaxGradient(Color.black, Color.white);
        }

        ParticleSystem Drift(string label, Material material, float rate, Vector2 size, float life, Vector3 wind, Vector3 box, float height)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform);
            go.transform.localPosition = Vector3.up * height;
            var system = go.AddComponent<ParticleSystem>();
            system.Stop();
            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0;
            main.startLifetime = life;
            main.duration = life;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.prewarm = true;
            var emission = system.emission;
            emission.rateOverTime = rate;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = wind.x;
            velocity.y = wind.y;
            velocity.z = wind.z;
            if (material != GameAssets.I.bird)
            {
                var noise = system.noise;
                noise.enabled = true;
                noise.strength = 0.45f;
                noise.frequency = 0.35f;
            }
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.12f), new GradientAlphaKey(1, 0.85f), new GradientAlphaKey(0, 1) });
            fade.color = g;
            system.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            system.Play();
            return system;
        }

        void LateUpdate()
        {
            transform.position = Camera.main.transform.position;
            // Neither leaves nor birds under the cave roof.
            foreach (var system in new[] { leaves, birds })
            {
                var emission = system.emission;
                emission.enabled = Cave.Dark < 0.3f;
            }
        }
    }
}
