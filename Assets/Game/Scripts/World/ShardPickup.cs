using UnityEngine;

namespace Akik
{
    /// <summary>A floating akik shard, collected once per save.</summary>
    public class ShardPickup : MonoBehaviour
    {
        public string id;
        Vector3 rest;

        void Start()
        {
            rest = transform.position;
            QuestLine.I.Started += HideIfTaken;
        }

        void HideIfTaken() => gameObject.SetActive(!SaveSystem.Data.collected.Contains(id));

        void Update()
        {
            transform.position = rest + Vector3.up * (0.15f * Mathf.Sin(Time.time * 2 + rest.x));
            transform.Rotate(0, 90 * Time.deltaTime, 0, Space.World);
            if (!GameManager.Playing || (PlayerController.I.transform.position + Vector3.up - rest).sqrMagnitude > 1.7f * 1.7f) return;
            SaveSystem.Data.collected.Add(id);
            PlayerStats.I.AddShards(1);
            PlayerStats.I.AddXp(8);
            Vfx.Burst(rest, Palette.Pancawarna, 24, 4, 0.14f, 0.6f);
            gameObject.SetActive(false);
        }
    }
}
