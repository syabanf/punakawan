using System.Collections;
using UnityEngine;

namespace Akik
{
    /// <summary>Attack patterns of the two regents of the fog. Each third of their health adds a move and calls help.</summary>
    public class BossMoves : MonoBehaviour
    {
        /// <summary>Name in the story: who this is and what is said when help comes.</summary>
        public string who;

        const float SlamRadius = 6.5f;

        int phase, turn;

        public IEnumerator Next(Enemy self)
        {
            int now = self.Health < self.MaxHealth * 0.34f ? 2 : self.Health < self.MaxHealth * 0.67f ? 1 : 0;
            if (now > phase)
            {
                phase = now;
                yield return Summon(self, now + 1);
                yield break;
            }
            turn++;
            float gap = (PlayerController.I.transform.position - self.transform.position).magnitude;
            if (phase >= 1 && turn % 3 == 0) yield return Volley(self, phase == 2 ? 7 : 5);
            else if (turn % 3 == 1 || phase == 0 && turn % 2 == 0) yield return Slam(self);
            else if (phase == 2 && turn % 2 == 0) yield return Ambush(self);
            else if (gap > 5) yield return self.Lunge();
            else
            {
                yield return self.Melee(1.05f);
                yield return self.Melee(1.3f);
                if (phase == 2) yield return self.Melee(1.45f);
            }
        }

        /// <summary>Ground slam that cannot be parried: roll out of the ring. In the last phase a second, wider one follows.</summary>
        IEnumerator Slam(Enemy self)
        {
            self.Stop();
            const float windup = 1.05f;
            for (int wave = 0; wave < (phase == 2 ? 2 : 1); wave++)
            {
                float radius = SlamRadius + wave * 2.5f;
                self.Play("Heavy", 0.42f);
                self.Warn(windup);
                Vfx.Danger(self.transform.position, radius, windup);
                for (float t = 0; t < windup; t += Time.deltaTime)
                {
                    self.FacePlayer(8);
                    yield return null;
                }
                Vfx.Slam(self.transform.position, Palette.Kabut, radius);
                Vfx.Fog(self.transform.position, Palette.FogDeep, 30);
                Audio.Play(Sfx.Heavy);
                CameraRig.I.Shake(0.8f);
                self.StrikePlayer(radius, 360, 30, false);
                yield return new WaitForSeconds(0.45f);
            }
            yield return new WaitForSeconds(0.55f);
        }

        /// <summary>Dissolves into fog and strikes from behind the player.</summary>
        IEnumerator Ambush(Enemy self)
        {
            for (int i = 0; i < 2; i++)
            {
                var player = PlayerController.I.transform;
                self.Vanish(player.position - player.forward * 2.6f);
                yield return new WaitForSeconds(0.35f);
                yield return self.Melee(1.25f);
            }
        }

        IEnumerator Volley(Enemy self, int bolts)
        {
            self.Stop();
            self.Play("Cast", 0.6f);
            for (float t = 0; t < 0.6f; t += Time.deltaTime)
            {
                self.FacePlayer(12);
                yield return null;
            }
            for (int i = 0; i < bolts; i++)
            {
                self.Bolt((i - (bolts - 1) / 2f) * 13);
                yield return new WaitForSeconds(0.07f);
            }
            yield return new WaitForSeconds(0.7f);
        }

        IEnumerator Summon(Enemy self, int count)
        {
            self.Stop();
            self.Play("Cast", 0.5f);
            Hud.I.Float(Story.Summons(who), Palette.Kabut);
            Vfx.Ring(self.transform.position, Palette.Kabut, 9, 120);
            Audio.Play(Sfx.Power);
            yield return new WaitForSeconds(0.9f);
            for (int i = 0; i < count; i++)
            {
                var at = self.transform.position + Quaternion.Euler(0, 360f / count * i + 60, 0) * Vector3.forward * 5;
                GetComponentInParent<EncounterZone>().Reinforce(i == 2 ? "JurigDukun" : "JurigKabut", at);
            }
            yield return new WaitForSeconds(0.6f);
        }
    }
}
