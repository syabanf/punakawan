using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Akik
{
    /// <summary>Photographs models for the interface: Petruk's portrait and the weapon icons.</summary>
    public static class Snapshot
    {
        /// <summary>A layer nothing else uses, so a photograph shows its subject alone.</summary>
        const int Studio = 30;

        static readonly Dictionary<string, Texture2D> icons = new();

        /// <summary>Petruk's head and collar in what he wears now.</summary>
        public static Texture2D Portrait(Transform player)
        {
            var head = Kain.Find(player, "head");
            var renderers = player.GetComponentsInChildren<SkinnedMeshRenderer>();
            // How the pose of this moment has turned the head away from the way the model faces.
            var skin = System.Array.Find(renderers, r => r.name == "Badan");
            var turn = head.rotation * skin.sharedMesh.bindposes[System.Array.IndexOf(skin.bones, head)].rotation * Quaternion.Inverse(skin.transform.rotation);
            var model = player.GetComponentInChildren<Animator>().transform;
            // The figures come out of the import facing backwards, and the prefab turns them round.
            var up = turn * model.up;
            var layers = new int[renderers.Length];
            for (int i = 0; i < layers.Length; i++)
            {
                layers[i] = renderers[i].gameObject.layer;
                renderers[i].gameObject.layer = Studio;
            }
            var look = head.position + up * 0.05f;
            var from = Quaternion.AngleAxis(24, up) * (turn * -model.forward);
            var picture = Shoot(look, look + from * 1.5f, 16, 256, 1.7f, up);
            for (int i = 0; i < layers.Length; i++) renderers[i].gameObject.layer = layers[i];
            return picture;
        }

        /// <summary>A weapon lying across the frame.</summary>
        public static Texture2D Icon(string prefab)
        {
            if (icons.TryGetValue(prefab, out var known) && known) return known;
            // Far below the ground, where no light but the studio's own reaches it.
            var stage = new Vector3(0, -500, 0);
            var thing = Object.Instantiate(GameAssets.Prefab(prefab), stage, Quaternion.identity);
            var bounds = new Bounds();
            foreach (var r in thing.GetComponentsInChildren<Renderer>())
            {
                r.gameObject.layer = Studio;
                if (bounds.size == Vector3.zero) bounds = r.bounds;
                else bounds.Encapsulate(r.bounds);
            }
            // The camera looks along the thinnest side, so the silhouette is the widest one.
            var size = bounds.size;
            var along = size.x <= size.y && size.x <= size.z ? Vector3.right : size.y <= size.z ? Vector3.up : Vector3.forward;
            float reach = Mathf.Max(size.x, size.y, size.z);
            var up = Mathf.Approximately(reach, size.y) ? Vector3.up : Mathf.Approximately(reach, size.x) ? Vector3.right : Vector3.forward;
            var picture = Shoot(bounds.center, bounds.center + along * reach * 4, 11, 192, 3.2f, Quaternion.AngleAxis(45, along) * up);
            Object.DestroyImmediate(thing);
            return icons[prefab] = picture;
        }

        static Texture2D Shoot(Vector3 at, Vector3 from, float angle, int size, float strength, Vector3? up = null)
        {
            var film = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var go = new GameObject("Studio");
            go.transform.position = from;
            go.transform.rotation = Quaternion.LookRotation(at - from, up ?? Vector3.up);
            var camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.cullingMask = 1 << Studio;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.fieldOfView = angle;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 50;
            camera.allowHDR = false;
            camera.targetTexture = film;
            camera.GetUniversalAdditionalCameraData().renderShadows = false;
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 60;
            float distance = Vector3.Distance(at, from);
            lamp.intensity = strength * distance * distance;
            lamp.color = Palette.SunWarm;
            lamp.cullingMask = 1 << Studio;
            lamp.transform.position = from + go.transform.rotation * new Vector3(-0.35f, 0.4f, 0) * distance;
            camera.Render();
            // The picture has to be read before the camera goes: destroying it drops what it drew.
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            RenderTexture.active = film;
            picture.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            picture.Apply();
            RenderTexture.active = null;
            Object.DestroyImmediate(lamp.gameObject);
            Object.DestroyImmediate(go);
            RenderTexture.ReleaseTemporary(film);
            return picture;
        }
    }
}
