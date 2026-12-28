using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Akik
{
    /// <summary>Everything shown while playing, plus the screen fade.</summary>
    public class Hud : MonoBehaviour
    {
        public static Hud I { get; private set; }

        const float Medal = 168;

        RectTransform root, gear, health, healthGhost, energy, bossFill, bossRoot, promptBox, coverBox, flaskBox, bowBox, powerBox;
        TextMeshProUGUI healthText, weaponName, stoneName, flasks, shards, level, objective, left, combo, comboLabel, prompt, banner, bannerSub, toast, power, arrows, cover, bossName;
        CanvasGroup bannerGroup, toastGroup, comboGroup;
        Image curtain, hurt, xpRing, reticle, stoneLine;
        RawImage face;
        PlayerBow bow;
        readonly Slot[] slots = new Slot[4];
        Interactor interactor;
        PlayerCombat combat;
        float hurtShown;
        float ghost = 1;
        int comboShown;
        /// <summary>The frame in which to take a new portrait: clothes need two frames to settle on the body.</summary>
        int portraitDue = 2;
        Coroutine bannerRun, toastRun;

        class Slot
        {
            public RectTransform root;
            public Image back, ring, sun;
            public RawImage icon;
        }

        void Awake()
        {
            I = this;
            Build();
        }

        void Start()
        {
            interactor = PlayerController.I.GetComponent<Interactor>();
            combat = PlayerController.I.GetComponent<PlayerCombat>();
            bow = PlayerController.I.GetComponent<PlayerBow>();
            PlayerStats.I.Damaged += () => hurtShown = 1;
            Wardrobe.I.Changed += () => portraitDue = Time.frameCount + 2;
            for (int i = 0; i < slots.Length; i++) slots[i].icon.texture = Snapshot.Icon(Weapons.All[i].prefab);
            Picture(bowBox, Snapshot.Icon("Busur"));
            StartCoroutine(Fade(0));
        }

        void Build()
        {
            var canvas = UiKit.Canvas("Hud", 5, transform);
            hurt = UiKit.Fill(canvas.transform, "Hurt").Paint(Palette.Red.Alpha(0), UiKit.Edge);
            root = UiKit.Fill(canvas.transform, "Playing");
            Vector2 bottomLeft = Vector2.zero, topLeft = new(0, 1), topRight = Vector2.one, bottomRight = new(1, 0), top = new(0.5f, 1), centre = new(0.5f, 0.5f), bottom = new(0.5f, 0);

            // Dark corners keep the text readable over bright walls.
            foreach (var corner in new[] { bottomLeft, topLeft, topRight, bottomRight })
            {
                var shade = UiKit.Box(root, "Shade", corner, Vector2.zero, new(1500, 560));
                shade.pivot = centre;
                shade.Paint(Palette.Ink.Alpha(0.75f), UiKit.Soft);
            }

            // Portrait in a ring of experience, with health and stone energy beside it.
            var medal = UiKit.Box(root, "Medal", bottomLeft, new(56, 56), new(Medal, Medal));
            Inset(medal, "Sun", -36).Paint(Palette.Gold, UiKit.Surya);
            Inset(medal, "Dark", 0).Paint(Palette.Ink, UiKit.Disc);
            var mask = Inset(medal, "Mask", 12);
            mask.Paint(Palette.Indigo, UiKit.Disc);
            mask.gameObject.AddComponent<Mask>();
            face = UiKit.Fill(mask, "Face").gameObject.AddComponent<RawImage>();
            face.raycastTarget = false;
            Inset(medal, "Track", 2).Paint(Palette.Cream.Alpha(0.18f), UiKit.Thin);
            xpRing = Inset(medal, "Xp", 2).Paint(Palette.Gold, UiKit.Thin);
            xpRing.type = Image.Type.Filled;
            xpRing.fillMethod = Image.FillMethod.Radial360;
            xpRing.fillOrigin = (int)Image.Origin360.Top;
            var badge = UiKit.Box(medal, "Level", new(0.5f, 0), new(0, -14), new(48, 48));
            badge.Paint(Palette.Gold, UiKit.Diamond);
            Inset(badge, "Inside", 4).Paint(Palette.Ink, UiKit.Diamond);
            level = UiKit.Fill(badge, "Number").Write("", 21, Palette.Cream, TextAlignmentOptions.Center, true);

            const float x = 48 + Medal + 44;
            UiKit.Box(root, "Name", bottomLeft, new(x + 2, 170), new(300, 38)).Write("PETRUK", 30, Palette.Cream, title: true).Gild();
            health = UiKit.Bar(root, "Health", bottomLeft, new(x, 128), new(430, 30), Palette.Red, true);
            healthGhost = Inset((RectTransform)health.parent, "Ghost", 3);
            healthGhost.Paint(Palette.Dusk.Alpha(0.8f));
            healthGhost.SetSiblingIndex(health.GetSiblingIndex());
            healthText = UiKit.Fill(health.parent, "Value").Write("", 18, Palette.Cream, TextAlignmentOptions.Center);
            energy = UiKit.Bar(root, "Energy", bottomLeft, new(x, 98), new(300, 16), Palette.Hijau, true);
            // One mark per use of the stone's power.
            for (float use = Weapons.PowerCost; use < PlayerStats.MaxEnergy; use += Weapons.PowerCost)
                UiKit.Box(energy.parent, "Mark", new(use / PlayerStats.MaxEnergy, 0.5f), Vector2.zero, new(3, 16)).Paint(Palette.Ink);
            powerBox = UiKit.Box(root, "Power", bottomLeft, new(x + 322, 91), new(420, 30));
            UiKit.Key(powerBox, "R", new(0, 0.5f), Vector2.zero, 28);
            power = UiKit.Box(powerBox, "Name", new(0, 0.5f), new(38, 0), new(380, 30)).Write("", 20, Palette.Cream);
            flaskBox = UiKit.Box(root, "Flasks", bottomLeft, new(x, 56), new(400, 32));
            UiKit.Key(flaskBox, "H", new(0, 0.5f), Vector2.zero, 28);
            flasks = UiKit.Box(flaskBox, "Count", new(0, 0.5f), new(38, 0), new(360, 32)).Write("", 20, Palette.Cream);

            // Weapons and purse, which the sky mode does without.
            gear = UiKit.Fill(root, "Gear");
            // Four weapons, the one in hand larger and lit by its stone.
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = UiKit.Box(gear, "Slot", bottomRight, new(-96 - (3 - i) * 106, 92), new(88, 88));
                slot.pivot = centre;
                slots[i] = new Slot
                {
                    root = slot, back = slot.Paint(Palette.Ink, UiKit.Disc),
                    sun = Inset(slot, "Sun", -13).Paint(Color.white, UiKit.Surya), ring = Inset(slot, "Ring", 0).Paint(Color.white, UiKit.Thin),
                    icon = Picture(slot, null),
                };
                UiKit.Key(slot, (i + 1).ToString(), new(0.5f, 0), new(0, -10), 24);
            }
            bowBox = UiKit.Box(gear, "Bow", bottomRight, new(-96 - 4 * 100 - 16, 92), new(88, 88));
            bowBox.pivot = centre;
            bowBox.Paint(Palette.Ink.Alpha(0.7f), UiKit.Disc);
            Inset(bowBox, "Ring", 0).Paint(Palette.Cream.Alpha(0.35f), UiKit.Thin);
            var count = UiKit.Box(bowBox, "Count", new(0.5f, 0), new(0, -10), new(46, 26));
            count.Paint(Palette.Gold, UiKit.Plate, 2.5f);
            arrows = UiKit.Fill(count, "Number").Write("", 18, Palette.Ink, TextAlignmentOptions.Center);
            weaponName = UiKit.Box(gear, "Weapon", bottomRight, new(-56, 204), new(500, 48)).Write("", 40, Palette.Cream, TextAlignmentOptions.Right, true).Gild();
            stoneName = UiKit.Box(gear, "Stone", bottomRight, new(-56, 172), new(500, 30)).Write("", 21, Palette.Hijau, TextAlignmentOptions.Right);
            stoneLine = UiKit.Box(gear, "Stone line", bottomRight, new(-56, 164), new(320, 2)).Paint(Color.white, UiKit.Sweep);
            stoneLine.rectTransform.localScale = new(-1, 1, 1);
            stoneLine.rectTransform.pivot = new(0, 0);

            coverBox = UiKit.Box(root, "Cover", bottom, new(0, 56), new(460, 46));
            coverBox.Paint(Palette.Ink.Alpha(0.9f), UiKit.Band);
            cover = UiKit.Fill(coverBox, "Text").Write("", 21, Palette.Cream, TextAlignmentOptions.Center);
            reticle = UiKit.Box(root, "Reticle", centre, Vector2.zero, new(64, 64)).Paint(Palette.Cream, UiKit.Ring);
            UiKit.Box(reticle.transform, "Dot", centre, Vector2.zero, new(6, 6)).Paint(Palette.Cream, UiKit.Round);
            var purse = UiKit.Box(gear, "Shards", topRight, new(-56, -40), new(180, 44));
            UiKit.Box(purse, "Stone", new(1, 0.5f), Vector2.zero, new(34, 34)).Paint(Palette.Pancawarna, UiKit.Diamond);
            UiKit.Box(purse, "Shine", new(1, 0.5f), new(-10, 5), new(12, 12)).Paint(Palette.Cream.Alpha(0.8f), UiKit.Diamond);
            shards = UiKit.Box(purse, "Count", new(1, 0.5f), new(-46, 0), new(130, 44)).Write("", 32, Palette.Cream, TextAlignmentOptions.Right, true);

            // A ribbon behind the words, which often stand against trees.
            var ribbon = UiKit.Box(root, "Objective ribbon", topLeft, new(40, -28), new(660, 158));
            ribbon.Paint(Palette.Ink.Alpha(0.88f), UiKit.Sweep);
            UiKit.Box(ribbon, "Spine", new(0, 0.5f), Vector2.zero, new(4, 158)).Paint(Palette.Gold);
            UiKit.Box(root, "Heading", topLeft, new(64, -40), new(400, 28)).Write(Loc.T("TUJUAN", "OBJECTIVE"), 19, Palette.Gold, title: true).characterSpacing = 8;
            UiKit.Rule(root, topLeft, new(66, -72), 300);
            objective = UiKit.Box(root, "Objective", topLeft, new(64, -84), new(540, 66)).Write("", 25, Palette.Cream, TextAlignmentOptions.TopLeft);
            left = UiKit.Box(root, "Left", topLeft, new(64, -152), new(520, 28)).Write("", 20, Palette.Cream.Alpha(0.85f));
            Compass.Build(root);
            FishingPanel.Build(root);

            var comboBox = UiKit.Box(root, "Combo", new(1, 0.5f), new(-90, 60), new(260, 120));
            comboGroup = comboBox.gameObject.AddComponent<CanvasGroup>();
            combo = UiKit.Box(comboBox, "Count", topRight, Vector2.zero, new(260, 84)).Write("", 76, Palette.Gold, TextAlignmentOptions.Right, true);
            comboLabel = UiKit.Box(comboBox, "Label", bottomRight, Vector2.zero, new(260, 30)).Write("", 22, Palette.Cream, TextAlignmentOptions.Right);

            promptBox = UiKit.Box(root, "Prompt", bottom, new(0, 230), new(420, 56));
            promptBox.Paint(Palette.Ink.Alpha(0.9f), UiKit.Plate);
            UiKit.Fill(promptBox, "Edge").Paint(Palette.Gold, UiKit.PlateEdge);
            UiKit.Key(promptBox, "F", new(0, 0.5f), new(28, 0), 34);
            prompt = UiKit.Fill(promptBox, "Text").Write("", 24, Palette.Cream, TextAlignmentOptions.Left);
            prompt.margin = new(76, 0, 36, 0);

            // Boss bar.
            bossRoot = UiKit.Box(root, "Boss", top, new(0, -118), new(900, 60));
            bossName = UiKit.Box(bossRoot, "Name", top, Vector2.zero, new(900, 38)).Write("", 32, Palette.Cream, TextAlignmentOptions.Center, true).Gild();
            bossFill = UiKit.Bar(bossRoot, "Bar", bottom, Vector2.zero, new(900, 20), Palette.Kabut, true);

            // Banner and one-line notices live outside the playing group so they show in dialogue too.
            var bannerBox = UiKit.Box(canvas.transform, "Banner", centre, new(0, 260), new(1500, 186));
            bannerGroup = bannerBox.gameObject.AddComponent<CanvasGroup>();
            UiKit.Fill(bannerBox, "Ribbon").Paint(Palette.Ink.Alpha(0.85f), UiKit.Band);
            foreach (var rim in new[] { top, bottom }) UiKit.Box(bannerBox, "Rim", rim, Vector2.zero, new(1300, 2)).Paint(Palette.Gold, UiKit.Band);
            banner = UiKit.Box(bannerBox, "Title", top, new(0, -10), new(1500, 104)).Write("", 84, Palette.Gold, TextAlignmentOptions.Center, true);
            banner.characterSpacing = 6;
            bannerSub = UiKit.Box(bannerBox, "Sub", bottom, new(0, 14), new(1500, 50)).Write("", 32, Palette.Cream, TextAlignmentOptions.Center);
            var toastBox = UiKit.Box(canvas.transform, "Toast", top, new(0, -384), new(1000, 50));
            toastGroup = toastBox.gameObject.AddComponent<CanvasGroup>();
            toastBox.Paint(Palette.Ink.Alpha(0.7f), UiKit.Band);
            toast = UiKit.Fill(toastBox, "Text").Write("", 30, Palette.Cream, TextAlignmentOptions.Center);
            bannerGroup.alpha = toastGroup.alpha = comboGroup.alpha = 0;

            curtain = UiKit.Fill(UiKit.Canvas("Curtain", 50, transform).transform, "Black").Paint(Color.black);
        }

        static RectTransform Inset(RectTransform parent, string name, float by)
        {
            var r = UiKit.Fill(parent, name);
            r.offsetMin = Vector2.one * by;
            r.offsetMax = -Vector2.one * by;
            return r;
        }

        static RawImage Picture(RectTransform box, Texture texture)
        {
            var image = Inset(box, "Picture", 9).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        void Update()
        {
            var state = GameManager.I.State;
            root.gameObject.SetActive(state == GameState.Playing);
            gear.gameObject.SetActive(!Siege.On);
            hurtShown = Mathf.MoveTowards(hurtShown, 0, 2.2f * Time.unscaledDeltaTime);
            var stats = PlayerStats.I;
            float low = state == GameState.Playing && stats.Health < stats.MaxHealth * 0.3f ? 0.09f + 0.04f * Mathf.Sin(Time.unscaledTime * 5) : 0;
            hurt.color = Palette.Red.Alpha(Mathf.Max(low * 1.6f, hurtShown * 0.45f));
            if (state != GameState.Playing) return;

            var save = SaveSystem.Data;
            float share = stats.Health / stats.MaxHealth;
            // The pale part shows what the last blows took.
            ghost = share > ghost ? share : Mathf.MoveTowards(ghost, share, (hurtShown > 0.4f ? 0 : 0.6f) * Time.deltaTime);
            UiKit.SetBar(health, share);
            UiKit.SetBar(healthGhost, ghost);
            healthText.text = $"{Mathf.CeilToInt(stats.Health)} / {stats.MaxHealth:0}";
            UiKit.SetBar(energy, stats.Energy / PlayerStats.MaxEnergy);
            var weapon = combat.Weapon;
            energy.GetComponent<Image>().color = weapon.color;
            powerBox.gameObject.SetActive(stats.Energy >= Weapons.PowerCost);
            power.text = Siege.On ? Loc.T("Hantam Bumi", "Earthbreaker") : weapon.powerName;
            level.text = save.level.ToString();
            xpRing.fillAmount = save.level >= PlayerStats.MaxLevel ? 1 : save.xp / (float)PlayerStats.XpFor(save.level);
            flasks.text = $"{Loc.T("Cai jahe", "Ginger brew")}  <b>{save.flasks}</b>";
            if (PlayerStats.Food > 0) flasks.text += $"     {Loc.T("Bekal", "Provisions")}  <b>{PlayerStats.Food}</b>";
            flasks.alpha = save.flasks + PlayerStats.Food > 0 ? 1 : 0.45f;
            shards.text = save.shards.ToString();
            weaponName.text = weapon.name;
            stoneName.text = weapon.stone;
            stoneName.color = weapon.Ink;
            stoneLine.color = weapon.color;
            for (int i = 0; i < slots.Length; i++)
            {
                bool owned = save.unlocked[i], held = i == combat.Slot;
                var slot = slots[i];
                slot.back.color = held ? Color.Lerp(Palette.Ink, Weapons.All[i].color, 0.35f) : Palette.Ink.Alpha(0.7f);
                slot.sun.enabled = held;
                slot.sun.color = Weapons.All[i].color;
                slot.sun.rectTransform.localRotation = Quaternion.Euler(0, 0, 8 * Time.unscaledTime);
                slot.ring.color = held ? Weapons.All[i].color : Palette.Cream.Alpha(owned ? 0.35f : 0.15f);
                // An unknown weapon is a silhouette.
                slot.icon.color = owned ? Color.white : Color.black.Alpha(0.6f);
                slot.root.localScale = Vector3.one * Mathf.Lerp(slot.root.localScale.x, held ? 1.12f : 0.88f, 14 * Time.unscaledDeltaTime);
            }
            bowBox.gameObject.SetActive(PlayerBow.Learned);
            arrows.text = save.arrows.ToString();
            reticle.gameObject.SetActive(bow.Aiming);
            reticle.color = bow.OnTarget ? Palette.Red : Palette.Cream.Alpha(0.5f + 0.5f * bow.Draw);
            reticle.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.5f, 0.6f, bow.Draw);
            var player = PlayerController.I;
            coverBox.gameObject.SetActive(player.Hidden || player.Crouching);
            cover.text = player.Hidden ? Loc.T("Tersembunyi   <b>G</b> bersiul", "Hidden   <b>G</b> whistle") : Loc.T("Mengendap", "Sneaking");
            cover.color = player.Hidden ? Palette.Pancawarna : Palette.Cream;
            objective.text = QuestLine.I.Objective;
            var zone = QuestLine.I.ActiveZone;
            left.text = Siege.On ? Siege.I.Progress : zone && zone.Running && zone.Left > 0 ? $"{zone.Left} {Loc.T("musuh tersisa", "enemies left")}" : "";

            comboGroup.alpha = Mathf.MoveTowards(comboGroup.alpha, combat.Combo > 1 ? 1 : 0, 5 * Time.unscaledDeltaTime);
            if (combat.Combo > 1)
            {
                combo.text = combat.Combo.ToString();
                comboLabel.text = combat.Combo switch
                {
                    >= 40 => "MAUNG!",
                    >= 25 => "JUARA",
                    >= 12 => "HEBAT",
                    _ => Loc.T("jurus beruntun", "hit chain"),
                };
                if (combat.Combo > comboShown) combo.rectTransform.localScale = Vector3.one * 1.35f;
            }
            comboShown = combat.Combo;
            combo.rectTransform.localScale = Vector3.Lerp(combo.rectTransform.localScale, Vector3.one, 12 * Time.unscaledDeltaTime);

            promptBox.gameObject.SetActive(interactor.Prompt != null);
            if (interactor.Prompt != null)
            {
                prompt.text = interactor.Prompt;
                promptBox.sizeDelta = new(prompt.preferredWidth, 56);
            }

            var boss = zone ? zone.Boss : null;
            if (Siege.On && Siege.I.Boss) ShowBoss(Siege.I.Boss.Title, Siege.I.Boss.Share);
            else if (boss && boss.Aware) ShowBoss(Story.NameOf(boss.GetComponent<BossMoves>().who).ToUpperInvariant(), boss.Share);
            else bossRoot.gameObject.SetActive(false);
        }

        void ShowBoss(string title, float share)
        {
            bossRoot.gameObject.SetActive(true);
            bossName.text = title;
            UiKit.SetBar(bossFill, share);
        }

        void LateUpdate()
        {
            if (Time.frameCount < portraitDue || !GameManager.Playing) return;
            portraitDue = int.MaxValue;
            Destroy(face.texture);
            face.texture = Snapshot.Portrait(PlayerController.I.transform);
        }

        public void Number(Vector3 at, float amount, bool critical) => Markers.I.Number(at, amount, critical);

        public void Banner(string title, string sub, Color color)
        {
            banner.text = title;
            banner.color = color;
            bannerSub.text = sub;
            if (bannerRun != null) StopCoroutine(bannerRun);
            bannerRun = StartCoroutine(Flash(bannerGroup, 2.6f, true));
        }

        public void Float(string text, Color color)
        {
            toast.text = text;
            toast.color = Color.Lerp(color, Palette.Cream, 0.35f);
            if (toastRun != null) StopCoroutine(toastRun);
            toastRun = StartCoroutine(Flash(toastGroup, 1.3f, false));
        }

        static IEnumerator Flash(CanvasGroup g, float hold, bool pop)
        {
            yield return Ease.Tween(0.25f, t =>
            {
                g.alpha = t;
                if (pop) g.transform.localScale = Vector3.one * Mathf.LerpUnclamped(0.8f, 1, t);
            }, pop ? Ease.OutBack : Ease.OutCubic);
            yield return new WaitForSecondsRealtime(hold);
            yield return Ease.Tween(0.4f, t => g.alpha = 1 - t, Ease.InOut);
        }

        public IEnumerator Fade(float to)
        {
            float from = curtain.color.a;
            return Ease.Tween(0.35f, t => curtain.color = Color.black.Alpha(Mathf.Lerp(from, to, t)), Ease.InOut);
        }
    }
}
