using System.Collections;
using UnityEngine;

namespace Akik
{
    /// <summary>The filmed moments of the story.</summary>
    public static class Scenes
    {
        public static IEnumerator Opening()
        {
            var raka = PlayerController.I.transform;
            yield return Cinema.I.Play(
                new Shot { from = new(34, 40, -214), to = new(14, 27, -168), look = new(0, 14, -40), seconds = 6, fov = 46, title = new("TANAH GALUH, 1371", "THE LAND OF GALUH, 1371"), sub = new("Empat belas tahun sesudah Bubat", "Fourteen years after Bubat") },
                new Shot { from = new(-13, 3.2f, -76), to = new(-3, 5, -64), look = new(0, 5, -44), seconds = 4.5f, fov = 52, sub = new("Kabut datang ke Kawali, dan orang mulai lupa nama ayahnya.", "Fog came to Kawali, and people began to forget their fathers' names.") },
                new Shot { from = new(-30, 20, 56), to = new(-12, 15, 64), look = new(0, 7, 96), seconds = 4.5f, fov = 48, sub = new("Di keraton Surawisesa, para prajurit menjaga raja yang tidak mereka kenali lagi.", "In the Surawisesa palace, soldiers guard a king they no longer recognise.") },
                new Shot { from = new(-18, 8, 150), to = new(-27, 4, 160), look = new(-38, 2.5f, 178), seconds = 4.5f, fov = 44, sub = new("Hanya batu yang digosok dengan tangan masih menyimpan cahaya.", "Only stones polished by hand still hold their light.") },
                new Shot { from = raka.position + raka.rotation * new Vector3(5, 4, 11), to = raka.position + raka.rotation * new Vector3(1.1f, 1.7f, 3), look = raka.position + Vector3.up * 1.35f, seconds = 5, fov = 38, title = new("AKIK", "AKIK"), sub = new("Kabut Parahyangan", "Fog over Parahyangan") });
            GameManager.I.Set(GameState.Playing);
        }

        public static IEnumerator Boss(Enemy boss)
        {
            string who = boss.GetComponent<BossMoves>().who;
            Transform it = boss.transform, raka = PlayerController.I.transform;
            var toRaka = raka.position - it.position;
            toRaka.y = 0;
            it.rotation = Quaternion.LookRotation(toRaka);
            Vector3 front = it.forward, side = it.right;
            Vfx.Fog(it.position + Vector3.up, Palette.FogDeep, 40);
            Vfx.Ring(it.position, Palette.Kabut, 9);
            Audio.Play(Sfx.Kill);
            yield return Cinema.I.Play(
                new Shot { from = it.position + front * 3 + Vector3.up * 0.3f, to = it.position + front * 3.6f + Vector3.up * 0.9f, look = it.position + Vector3.up * 0.5f, lookTo = it.position + Vector3.up * 2, seconds = 3, fov = 42 },
                new Shot { from = it.position + front * 6 + side * 3 + Vector3.up * 1.2f, to = it.position + front * 5 - side * 2.5f + Vector3.up * 1.5f, look = it.position + Vector3.up * 1.5f, seconds = 4, fov = 40, title = Story.Epithet(who).title, sub = Story.Epithet(who).sub });
        }

        public static IEnumerator Ending() => Cinema.I.Play(
            new Shot { from = new(-30, 6, 160), to = new(-22, 14, 146), look = new(-38, 3, 176), lookTo = new(-30, 6, 176), seconds = 6, fov = 48, sub = new("Kabut terangkat dari Astana Gede.", "The fog lifts from Astana Gede.") },
            new Shot { from = new(-14, 18, 58), to = new(16, 34, 30), look = new(0, 7, 96), lookTo = new(0, 14, 130), seconds = 7, fov = 50, title = new("KAWALI INGAT", "KAWALI REMEMBERS"), sub = new("Tetapi di timur, di atas Ci Tanduy, kabutnya belum pergi.", "But in the east, above Ci Tanduy, the fog has not gone.") });

        public static IEnumerator Dawn() => Cinema.I.Play(
            new Shot { from = new(290, 5, 92), to = new(286, 17, 84), look = new(290, 2, 126), lookTo = new(290, 5, 140), seconds = 6, fov = 50, sub = new("Kawah itu kembali jernih.", "The crater runs clear again.") },
            new Shot { from = new(196, 5, 104), to = new(198, 9, 98), look = new(214, 6, 138), seconds = 5, fov = 48, sub = new("Ci Tanduy membawa airnya turun ke lembur, dan orang-orang ikut mengulang nama-nama itu.", "Ci Tanduy carries its water down to the village, and people repeat the names.") },
            new Shot { from = new(150, 13, -4), to = new(158, 20, -16), look = new(144, 3, 44), lookTo = new(144, 7, 60), seconds = 7, fov = 48, title = new("NAMA MEREKA DISEBUT", "THEIR NAMES ARE SPOKEN"), sub = new("Semoga ada yang kemudian berbuat kebajikan", "May those who come after do good") });
    }
}
