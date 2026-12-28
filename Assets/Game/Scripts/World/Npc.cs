using UnityEngine;

namespace Akik
{
    /// <summary>Someone with things to say. The quest line decides what.</summary>
    [RequireComponent(typeof(CharacterAnim))]
    public class Npc : Interactable
    {
        public string id;
        /// <summary>First story step in which this person is around.</summary>
        public int appears;

        CharacterAnim anim;

        public override bool Available => SaveSystem.Data.quest >= appears;
        public override string Prompt => Loc.T("Bicara dengan ", "Talk to ") + Story.NameOf(id);

        void Awake() => anim = GetComponent<CharacterAnim>();

        void Update()
        {
            anim.Animator.gameObject.SetActive(Available);
            if (!Available) return;
            bool talking = GameManager.I.State == GameState.Dialogue && DialogueBox.I.Speaker == id;
            anim.Play(talking ? "Talk" : "Idle", 0.3f);
            if (!talking) return;
            var to = PlayerController.I.transform.position - transform.position;
            to.y = 0;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 6 * Time.deltaTime);
        }

        public override void Use()
        {
            PlayerController.I.FaceNow(transform.position - PlayerController.I.transform.position);
            // A shoulder view from the side, so both faces are in frame.
            CameraRig.I.Aim(PlayerController.I.transform.eulerAngles.y + 48, 6);
            QuestLine.I.Talk(id);
        }
    }
}
