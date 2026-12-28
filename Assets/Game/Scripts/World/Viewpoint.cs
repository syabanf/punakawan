using System.Collections;
using UnityEngine;

namespace Akik
{
    /// <summary>
    /// A perch above a landmark. Synchronising restores the place's memory and tells its story;
    /// afterwards the player can dive into the hay below.
    /// </summary>
    public class Viewpoint : Interactable
    {
        public string id;
        public Transform hay;

        public bool Synced => SaveSystem.Data.synced.Contains(id);

        public override string Prompt => Synced ? Loc.T("Lompat ke jerami", "Leap of faith") : Loc.T("Sinkronkan ingatan", "Synchronise memory");

        public override void Use()
        {
            if (Synced) PlayerController.I.LeapOfFaith(hay.position);
            else StartCoroutine(Sync());
        }

        IEnumerator Sync()
        {
            var player = PlayerController.I;
            GameManager.I.Set(GameState.Dialogue);
            player.Teleport(transform.position);
            player.FaceNow(hay.position - transform.position);
            player.Anim.Play("Perch", 0.2f);
            var story = Story.Landmark(id);
            Audio.Play(Sfx.Sync);
            Cinema.I.Bars(1);
            CameraRig.I.Reach = 11;
            float yaw = CameraRig.I.Yaw;
            SaveSystem.Data.synced.Add(id);
            WorldMemory.I.Restore();
            Vfx.Ring(transform.position, Palette.Gold, 14, 120);
            Hud.I.Banner(story.title, Loc.T("Ingatan kembali", "Memory restored"), Palette.Gold);
            yield return Ease.Tween(5, t =>
            {
                CameraRig.I.Aim(yaw + 300 * t, Mathf.Lerp(14, 8, t));
                player.Anim.Play("Perch", 0.2f);
            }, Ease.InOut);
            CameraRig.I.Reach = 0;
            Cinema.I.Bars(0);
            yield return DialogueBox.I.Show(id, story.lines);
            player.SetCheckpoint(transform.position);
            PlayerStats.I.AddXp(40);
            GameManager.I.Set(GameState.Playing);
            QuestLine.I.Synced(id);
            SaveSystem.Write();
        }
    }
}
