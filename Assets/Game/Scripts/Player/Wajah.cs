using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>Petruk's face: he blinks, and frowns with bared teeth while he fights.</summary>
    [RequireComponent(typeof(CharacterAnim))]
    public class Wajah : MonoBehaviour
    {
        const float BlinkSeconds = 0.17f;

        readonly List<(SkinnedMeshRenderer skin, int shape)> lids = new(), brows = new();
        float blinkAt, grim, strain;

        void Start()
        {
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                for (int i = 0; i < r.sharedMesh.blendShapeCount; i++)
                    (r.sharedMesh.GetBlendShapeName(i).EndsWith("Kedip") ? lids : brows).Add((r, i));
            PlayerStats.I.Damaged += Wince;
        }

        void OnDestroy() => PlayerStats.I.Damaged -= Wince;

        void Wince()
        {
            strain = 1;
            blinkAt = Time.time;
        }

        void LateUpdate()
        {
            float t = (Time.time - blinkAt) / BlinkSeconds;
            if (t > 1 && Time.time > blinkAt + BlinkSeconds) blinkAt = Time.time + (Random.value < 0.15f ? 0.12f : Random.Range(1.6f, 5.5f));
            Set(lids, t is > 0 and < 1 ? Mathf.Sin(t * Mathf.PI) : 0);

            bool acting = Siege.On ? Flight.I.Fighting : PlayerController.I.Motion == Motion.Attack;
            strain = Mathf.MoveTowards(strain, acting ? 1 : 0, (acting ? 9 : 1.6f) * Time.deltaTime);
            grim = Mathf.Lerp(grim, Mathf.Max(strain, EnemyDirector.I.InCombat || Siege.On ? 0.35f : 0), 10 * Time.deltaTime);
            Set(brows, grim);
        }

        static void Set(List<(SkinnedMeshRenderer skin, int shape)> parts, float weight)
        {
            foreach (var (skin, shape) in parts) skin.SetBlendShapeWeight(shape, weight * 100);
        }
    }
}
