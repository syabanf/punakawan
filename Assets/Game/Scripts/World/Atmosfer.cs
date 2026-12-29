using UnityEngine;
using UnityEngine.Rendering;

namespace Akik
{
    /// <summary>
    /// Works out the sky. The air scatters the light of the sun into a small picture, redrawn when the sun moves.
    /// Clouds are marched through in depth into a picture of the dome, a sixteenth of it each frame, so they cost the same on any screen.
    /// Every finished dome fades in over the last one, and a small cube of it lights the reflections.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class Atmosfer : MonoBehaviour
    {
        const int Slices = 16, Mirror = 64;
        const float SunStrength = 11;

        static readonly int SkyMap = Shader.PropertyToID("_PetaLangit"), Before = Shader.PropertyToID("_AwanTadi"), Latest = Shader.PropertyToID("_AwanKini"), Fade = Shader.PropertyToID("_AwanGeser");
        static readonly int Sun = Shader.PropertyToID("_Surya"), Size = Shader.PropertyToID("_Ukuran"), Strength = Shader.PropertyToID("_Cahaya"), Clouds = Shader.PropertyToID("_Awan"), Side = Shader.PropertyToID("_Sisi"), Turns = Shader.PropertyToID("_Putaran");

        [SerializeField] Material scatter;

        readonly RenderTexture[] domes = new RenderTexture[3];
        RenderTexture sky, cube;
        CommandBuffer work;
        Vector3 drawnSun;
        Vector2 drift;
        int slice, turns;

        public void Bind(Material m) => scatter = m;

        void Start()
        {
            work = new CommandBuffer { name = "Atmosfer" };
            sky = Picture(256, 128);
            sky.wrapModeU = TextureWrapMode.Repeat;
            for (int i = 0; i < domes.Length; i++) domes[i] = Picture(1024, 1024);
            cube = new RenderTexture(Mirror, Mirror, 0, RenderTextureFormat.ARGBHalf) { dimension = TextureDimension.Cube, useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear };
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = cube;
        }

        static RenderTexture Picture(int width, int height) => new(width, height, 0, RenderTextureFormat.ARGBHalf) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        void OnDestroy()
        {
            work.Release();
            sky.Release();
            cube.Release();
            foreach (var dome in domes) dome.Release();
        }

        void LateUpdate()
        {
            var wind = Cuaca.I.Wind;
            // Up there the wind blows harder, and a cloud that crawls looks painted.
            drift -= new Vector2(wind.x, wind.z) * (0.004f * Time.deltaTime);

            var sun = -RenderSettings.sun.transform.forward;
            bool first = drawnSun == Vector3.zero;
            if (Vector3.Distance(sun, drawnSun) > 0.002f)
            {
                drawnSun = sun;
                Shader.SetGlobalVector(Sun, sun);
                Shader.SetGlobalFloat(Strength, SunStrength);
                Aim(sky);
                Draw(0);
                Shader.SetGlobalTexture(SkyMap, sky);
            }

            if (slice == 0)
            {
                // The sky closes before the light is gone.
                float gloom = Mathf.SmoothStep(0, 1, Cuaca.I.Gloom * 1.8f);
                Shader.SetGlobalVector(Clouds, new Vector4(drift.x, drift.y, Mathf.Lerp(0.55f, 0.97f, gloom), gloom));
            }
            if (first)
                for (int i = 0; i < 2; i++)
                {
                    Aim(domes[2]);
                    Draw(1);
                    Turn();
                }
            var next = domes[2];
            Aim(next);
            int rows = next.height / Slices;
            work.EnableScissorRect(new Rect(0, slice * rows, next.width, rows));
            Draw(1);
            slice = (slice + 1) % Slices;
            if (slice == 0) Turn();
            Shader.SetGlobalFloat(Fade, slice / (float)Slices);
        }

        /// <summary>The dome that was just finished becomes the newest, and the oldest is drawn over next.</summary>
        void Turn()
        {
            (domes[0], domes[1], domes[2]) = (domes[1], domes[2], domes[0]);
            Shader.SetGlobalTexture(Before, domes[0]);
            Shader.SetGlobalTexture(Latest, domes[1]);
            Shader.SetGlobalFloat(Fade, 0);
            Shader.SetGlobalInteger(Turns, ++turns % 8);
            for (int side = 0; side < 6; side++)
            {
                Aim(cube, (CubemapFace)side);
                work.SetGlobalFloat(Side, side);
                Draw(2);
            }
            cube.GenerateMips();
        }

        void Aim(RenderTexture target, CubemapFace side = CubemapFace.Unknown)
        {
            work.SetRenderTarget(target, 0, side);
            work.SetGlobalVector(Size, new Vector4(target.width, target.height, 1f / target.width, 1f / target.height));
        }

        void Draw(int pass)
        {
            work.DrawProcedural(Matrix4x4.identity, scatter, pass, MeshTopology.Triangles, 3);
            work.DisableScissorRect();
            Graphics.ExecuteCommandBuffer(work);
            work.Clear();
        }
    }
}
