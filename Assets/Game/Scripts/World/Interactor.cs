using UnityEngine;

namespace Akik
{
    /// <summary>On the player: picks what F does right now. An unaware enemy in reach comes first.</summary>
    [RequireComponent(typeof(PlayerController), typeof(PlayerCombat))]
    public class Interactor : MonoBehaviour
    {
        PlayerController motor;
        PlayerCombat combat;

        public string Prompt { get; private set; }

        void Awake()
        {
            motor = GetComponent<PlayerController>();
            combat = GetComponent<PlayerCombat>();
        }

        void Update()
        {
            Prompt = null;
            if (!GameManager.Playing || motor.Motion is not (Motion.Ground or Motion.Air or Motion.Climb)) return;
            if (combat.AssassinationTarget() is { } victim)
            {
                Prompt = Loc.T("Sirep", "Assassinate");
                if (GameInput.Down(Act.Interact)) combat.Assassinate(victim);
                return;
            }
            if (motor.Motion == Motion.Ground && motor.Crouching && GameInput.Down(Act.Whistle))
            {
                Audio.Play(Sfx.Whistle);
                Vfx.Ring(transform.position, Palette.Cream, 5, 30);
                EnemyDirector.I.Noise(transform.position, 17);
            }
            if (motor.Motion != Motion.Ground || EnemyDirector.I.InCombat) return;
            foreach (var item in Interactable.All)
            {
                if (!item.Reaches(transform.position)) continue;
                Prompt = item.Prompt;
                if (GameInput.Down(Act.Interact)) item.Use();
                return;
            }
        }
    }
}
