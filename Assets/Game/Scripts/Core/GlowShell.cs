using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Akik
{
    /// <summary>A second skin over a body that draws one material: the outline Mata Batin shows through walls, or the flash of a blow.</summary>
    public class GlowShell
    {
        readonly SkinnedMeshRenderer shell;
        readonly int parts;

        public GlowShell(SkinnedMeshRenderer body)
        {
            parts = body.sharedMaterials.Length;
            shell = Object.Instantiate(body, body.transform.parent);
            shell.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shell.enabled = false;
        }

        /// <summary>Null takes it off.</summary>
        public void Wear(Material glow)
        {
            if (shell.enabled == glow && (!glow || shell.sharedMaterial == glow)) return;
            shell.enabled = glow;
            if (!glow) return;
            var all = new Material[parts];
            Array.Fill(all, glow);
            shell.sharedMaterials = all;
        }
    }
}
