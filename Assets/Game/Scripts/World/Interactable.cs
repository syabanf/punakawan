using System.Collections.Generic;
using UnityEngine;

namespace Akik
{
    /// <summary>Something the player can use with F when standing close.</summary>
    public abstract class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new();

        [SerializeField] protected float range = 2.4f;

        public virtual bool Available => true;
        public abstract string Prompt { get; }
        public abstract void Use();

        protected virtual void OnEnable() => All.Add(this);
        protected virtual void OnDisable() => All.Remove(this);

        public bool Reaches(Vector3 player) => Available && (player - transform.position).sqrMagnitude < range * range;
    }
}
