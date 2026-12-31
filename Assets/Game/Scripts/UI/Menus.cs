using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Akik
{
    /// <summary>Title, pause, settings, phone, hands, upgrade and ending screens. A screen is rebuilt whenever it opens or its content changes.</summary>
    public class Menus : MonoBehaviour
    {
        static readonly Vector2 Mid = new(0.5f, 0.5f), Left = new(0, 0.5f);

        Canvas canvas;
        RectTransform page;
        CanvasGroup veil;
        /// <summary>A page opened from the title or pause screen, which it covers.</summary>
        Action sheet;
        int chosen;

        void Awake() => canvas = UiKit.Canvas("Menus", 30, transform);

        void Start()
        {
            Audio.MusicVolume = PlayerPrefs.GetFloat("akik.music", Audio.MusicVolume);
            Audio.SfxVolume = PlayerPrefs.GetFloat("akik.sfx", Audio.SfxVolume);
            CameraRig.Sensitivity = PlayerPrefs.GetFloat("akik.look", CameraRig.Sensitivity);
            GameManager.I.StateChanged += _ =>
            {
                sheet = null;
                chosen = 0;
                Open();
            };
            Remot.I.Changed += PhoneChanged;
            Tangan.I.Changed += HandsChanged;
            Rebuild();
        }

        void Update()
        {
            if (page) veil.alpha = Mathf.MoveTowards(veil.alpha, 1, 5 * Time.unscaledDeltaTime);
            if (sheet != null && GameManager.I.State == GameState.Title && GameInput.Down(Act.Pause)) Turn(null);
            if (page && sheet == null && GameManager.I.State is GameState.Title or GameState.Paused && GameInput.Down(Act.Language)) SwitchLanguage();
        }

        void SwitchLanguage()
        {
            Loc.English = !Loc.English;
            Rebuild();
        }

        /// <summary>Shows another screen, which fades in.</summary>
        void Open()
        {
            Rebuild();
            if (page) veil.alpha = 0;
        }

        void Rebuild()
        {
            if (page) Destroy(page.gameObject);
            page = null;
            Action build = sheet ?? GameManager.I.State switch
            {
                GameState.Title => Title,
                GameState.Paused => Pause,
                GameState.Upgrade => Upgrade,
                GameState.Wardrobe => Dress,
                GameState.Ended => Ended,
                _ => null,
            };
            if (build == null) return;
            page = UiKit.Fill(canvas.transform, "Page");
            veil = page.gameObject.AddComponent<CanvasGroup>();
            build();
            // A rebuilt page keeps the button that was just pressed.
            var items = System.Array.FindAll(page.GetComponentsInChildren<Selectable>(), item => item.interactable);
            EventSystem.current.SetSelectedGameObject(items[Mathf.Min(chosen, items.Length - 1)].gameObject);
        }

        /// <summary>Darkens the world and hangs a large faint sun behind the page.</summary>
        void Shade(float alpha, Vector2 sun = default)
        {
            page.Paint(Palette.Ink.Alpha(alpha)).raycastTarget = true;
            Sun(Mid, sun, 1150, 0.09f);
        }

        void Sun(Vector2 anchor, Vector2 at, float size, float strength)
        {
            var sun = UiKit.Box(page, "Sun", anchor, at, Vector2.one * size);
            sun.pivot = Mid;
            sun.Paint(Palette.Gold.Alpha(strength), UiKit.Surya);
        }

        void Heading(string text, float y, float font = 72, float width = 1200)
        {
            Text(text, Mid, new(0, y), new(width, font * 1.4f), font, Color.white, title: true).Gild().characterSpacing = 6;
            UiKit.Box(page, "Rim", Mid, new(0, y - font * 0.75f), new(width * 0.6f, 2)).Paint(Palette.Gold, UiKit.Band);
            UiKit.Box(page, "Stone", Mid, new(0, y - font * 0.75f), new(16, 16)).Paint(Palette.Gold, UiKit.Diamond);
        }

        /// <summary>What the keys do, along the bottom of a menu.</summary>
        void Footer(Vector2 anchor, float x)
        {
            var row = UiKit.Box(page, "Footer", anchor, new(x, 44), new(620, 30));
            UiKit.Key(row, "Enter", new(0, 0.5f), Vector2.zero, 28);
            UiKit.Box(row, "Pick", new(0, 0.5f), new(82, 0), new(150, 30)).Write(Loc.T("Pilih", "Select"), 20, Palette.Cream.Alpha(0.8f));
            UiKit.Key(row, "L", new(0, 0.5f), new(200, 0), 28);
            UiKit.Box(row, "Language", new(0, 0.5f), new(240, 0), new(300, 30)).Write("English / Indonesia", 20, Palette.Cream.Alpha(0.8f));
        }

        TextMeshProUGUI Text(string text, Vector2 anchor, Vector2 at, Vector2 size, float font, Color color, TextAlignmentOptions align = TextAlignmentOptions.Center, bool title = false) =>
            UiKit.Box(page, "Text", anchor, at, size).Write(text, font, color, align, title);

        void Title()
        {
            Curtain(1150);
            Sun(Left, new(250, 190), 820, 0.16f);
            const float x = 130;
            Text("PUNAKAWAN", Left, new(x, 235), new(1100, 170), 132, Color.white, TextAlignmentOptions.Left, true).Gild().characterSpacing = 4;
            Text("THE GAME", Left, new(x + 6, 130), new(900, 60), 44, Palette.Gold, TextAlignmentOptions.Left, true).characterSpacing = 8;
            UiKit.Rule(page, Left, new(x + 6, 98), 560);
            Text(Loc.T("Kawali, 1371. Kabut memakan ingatan Galuh. Asah batumu, rentangkan busurmu, kembalikan ceritanya.",
                "Kawali, 1371. Fog is eating the memory of Galuh. Polish your stone, draw your bow, bring its stories back."),
                Left, new(x + 6, 36), new(640, 84), 25, Palette.Cream.Alpha(0.85f), TextAlignmentOptions.TopLeft);
            float y = -56;
            void Item(string label, UnityEngine.Events.UnityAction act, bool primary = false)
            {
                UiKit.Button(page, label, Left, new Vector2(x, y), new Vector2(420, 54), act, primary);
                y -= 62;
            }
            if (SaveSystem.Exists) Item(Loc.T("Lanjutkan", "Continue"), () => GameManager.I.Begin(true), true);
            Item(Loc.T("Mulai baru", "New game"), () => GameManager.I.Begin(false), !SaveSystem.Exists);
            Item(Loc.T("Mode Arcade", "Arcade Mode"), GameManager.I.BeginSiege);
            Item(Loc.T("Kontroler HP", "Phone controller"), OpenPhone);
            Item(Loc.T("Kontrol tangan", "Hand control"), () => Turn(Hands));
            Item(Loc.T("Pengaturan", "Settings"), () => Turn(Settings));
            Item(Loc.T("English", "Bahasa Indonesia"), SwitchLanguage);
            if (Application.platform != RuntimePlatform.WebGLPlayer) Item(Loc.T("Keluar", "Quit"), Application.Quit);
            Footer(Vector2.zero, x + 6);
        }

        /// <summary>Darkness that hangs from the left edge, under a list of choices.</summary>
        void Curtain(float width)
        {
            var side = UiKit.Box(page, "Curtain", Vector2.zero, Vector2.zero, new(width, 0));
            side.anchorMax = new(0, 1);
            side.Paint(Palette.Ink.Alpha(0.96f), UiKit.Sweep);
        }

        void Turn(Action to)
        {
            sheet = to;
            Open();
        }

        void PhoneChanged()
        {
            if (sheet == Phone) Rebuild();
        }

        void HandsChanged()
        {
            if (sheet == Hands) Rebuild();
        }

        void OnDestroy()
        {
            Remot.I.Changed -= PhoneChanged;
            Tangan.I.Changed -= HandsChanged;
        }

        void Settings()
        {
            Shade(0.86f);
            UiKit.Box(page, "Board", Mid, new(0, 20), new(900, 640)).Paint(Color.white, UiKit.Panel);
            Heading(Loc.T("PENGATURAN", "SETTINGS"), 240, 60, 900);
            UiKit.Slider(page, Loc.T("Musik", "Music"), new(0, 110), Audio.MusicVolume, 1, v => PlayerPrefs.SetFloat("akik.music", Audio.MusicVolume = v));
            UiKit.Slider(page, Loc.T("Efek suara", "Sound effects"), new(0, 40), Audio.SfxVolume, 1, v => PlayerPrefs.SetFloat("akik.sfx", Audio.SfxVolume = v));
            UiKit.Slider(page, Loc.T("Kepekaan kamera", "Camera speed"), new(0, -30), CameraRig.Sensitivity, 2.5f, v => PlayerPrefs.SetFloat("akik.look", CameraRig.Sensitivity = v));
            UiKit.Button(page, Loc.T("Kembali", "Back"), Mid, new(0, -160), new(360, 66), () => Turn(null), true);
        }

        /// <summary>The code that turns a phone into the controller.</summary>
        void Phone()
        {
            var phone = Remot.I;
            Shade(0.86f);
            UiKit.Box(page, "Board", Mid, new(0, 20), new(1000, 640)).Paint(Color.white, UiKit.Panel);
            Heading(Loc.T("KONTROLER HP", "PHONE CONTROLLER"), 240, 60, 900);
            void Line(string text, float y, Color color) => Text(text, Mid, new(0, y), new(860, 80), 26, color);
            switch (phone.State)
            {
                case Remot.Link.Waiting:
                    var scan = UiKit.Box(page, "Scan", Mid, new(-290, 0), new(300, 300)).gameObject.AddComponent<RawImage>();
                    scan.texture = Qr.Draw($"{phone.Address}/kontroler.html?code={phone.Code}");
                    scan.raycastTarget = false;
                    void Side(string text, float y) => Text(text, Mid, new(165, y), new(560, 70), 24, Palette.Cream.Alpha(0.85f));
                    Side(Loc.T("Pindai dengan kamera HP. HP dan komputer harus di jaringan yang sama.", "Scan with your phone's camera. It has to be on the same network as this computer."), 110);
                    Side(Loc.T("Atau buka alamat ini dan masukkan kodenya", "Or open this address and enter the code"), 40);
                    Text(phone.Address, Mid, new(165, -8), new(600, 44), 30, Palette.Gold);
                    Text(phone.Code, Mid, new(165, -90), new(560, 120), 100, Color.white, title: true).Gild().characterSpacing = 24;
                    break;
                case Remot.Link.Paired:
                    Line(Loc.T("HP tersambung. Pakai tombol di layar HP untuk bermain.", "Phone connected. Play with the buttons on its screen."), 40, Palette.Hijau);
                    break;
                case Remot.Link.Failed:
                    Line(Loc.T("Server pasangan tidak menjawab. Periksa internet, lalu coba lagi.", "The pairing server does not answer. Check your internet and try again."), 60, Palette.Dusk);
                    UiKit.Button(page, Loc.T("Coba lagi", "Try again"), Mid, new(0, -40), new(360, 66), phone.Open);
                    break;
                default:
                    Line(Loc.T("Meminta kode", "Asking for a code"), 40, Palette.Cream.Alpha(0.85f));
                    break;
            }
            UiKit.Button(page, Loc.T("Kembali", "Back"), Mid, new(0, -215), new(360, 66), () => Turn(null), true);
        }

        void OpenPhone()
        {
            Remot.I.Open();
            Turn(Phone);
        }

        /// <summary>Camera, calibration and the gestures of the hand control for Mode Arcade.</summary>
        void Hands()
        {
            var hands = Tangan.I;
            Shade(0.86f);
            UiKit.Box(page, "Board", Mid, new(0, 10), new(1560, 860)).Paint(Color.white, UiKit.Panel);
            Heading(Loc.T("KONTROL TANGAN", "HAND CONTROL"), 350, 60, 1100);
            void Line(string text, float y, Color color) => Text(text, Mid, new(0, y), new(1000, 110), 27, color);
            float x = 0;
            void Choice(string label, UnityEngine.Events.UnityAction act, float width = 330)
            {
                UiKit.Button(page, label, Mid, new(x, -345), new(width, 62), act, true);
                x += 360;
            }
            void Back() => Choice(Loc.T("Kembali", "Back"), () => Turn(null));
            switch (hands.State)
            {
                case Tangan.Link.Ready:
                    Stage();
                    for (int i = 0; i < HandControls.Length; i++)
                    {
                        float y = 200 - i * 50;
                        Text(HandControls[i].key, Mid, new(205, y), new(330, 44), 23, Palette.Gold, TextAlignmentOptions.Left);
                        Text(HandControls[i].use, Mid, new(555, y), new(350, 44), 23, Palette.Cream, TextAlignmentOptions.Left);
                    }
                    // Playing on takes the place of the button that turned the camera on, where the mouse still rests.
                    x = -180;
                    if (Siege.On) Choice(Loc.T("Lanjut main", "Resume"), () => GameManager.I.Set(GameState.Playing));
                    else Choice(Loc.T("Main Mode Arcade", "Play Arcade Mode"), GameManager.I.BeginSiege);
                    x = -540;
                    Choice(Loc.T("Kalibrasi ulang", "Calibrate again"), hands.Calibrate);
                    x = 180;
                    Choice(Loc.T("Matikan kamera", "Turn camera off"), hands.Close);
                    Back();
                    break;
                case Tangan.Link.Steady:
                    Stage();
                    Text(Loc.T("Duduk sekitar satu lengan dari kamera. Angkat kedua telapak terbuka setinggi dada, beri jarak selebar bahu, lalu diam sampai garis emas penuh.",
                        "Sit about an arm's length from the camera. Hold both palms open at chest height, shoulder width apart, and keep still until the gold line is full."),
                        Mid, new(390, 60), new(620, 260), 28, Palette.Cream);
                    Back();
                    break;
                case Tangan.Link.Asking:
                    Line(Loc.T("Izinkan kamera di browser. Pendeteksi tangan sedang dimuat.", "Allow the camera in your browser. The hand detector is loading."), 40, Palette.Cream);
                    Back();
                    break;
                default:
                    if (hands.State == Tangan.Link.Failed)
                        Line(hands.Problem switch
                        {
                            "denied" => Loc.T("Browser menolak kamera. Izinkan kamera untuk situs ini, lalu coba lagi.", "The browser refused the camera. Allow it for this site and try again."),
                            "camera" => Loc.T("Kamera tidak ditemukan atau sedang dipakai aplikasi lain.", "No camera was found, or another app is using it."),
                            _ => Loc.T("Pendeteksi tangan gagal dimuat. Periksa internet, lalu coba lagi.", "The hand detector did not load. Check your internet and try again."),
                        }, 190, Palette.Dusk);
                    Line(Loc.T("Terbangkan Petruk di Mode Arcade dengan kedua tangan di depan kamera.", "Fly Petruk in Arcade Mode with both hands in front of the camera."), 80, Palette.Cream);
                    Line(Loc.T("Gambar kamera hanya diolah di komputer ini dan tidak dikirim ke mana pun. Pendeteksi tangan perlu unduhan sekitar 12 MB.",
                        "The camera picture is only processed on this computer and sent nowhere. The hand detector is a download of about 12 MB."), -30, Palette.Cream.Alpha(0.8f));
                    x = -180;
                    Choice(Loc.T("Nyalakan kamera", "Turn camera on"), hands.Open);
                    Back();
                    break;
            }

            // The web page draws the camera picture over this place.
            void Stage() => hands.Page = UiKit.Box(page, "Camera", Mid, new(-370, 0), new(700, 525));
        }

        static (string key, string use)[] HandControls => new[]
        {
            (Loc.T("Geser tangan kiri", "Move left hand"), Loc.T("Terbang ke arah itu", "Fly that way")),
            (Loc.T("Kiri mengepal", "Left fist"), Loc.T("Terbang cepat", "Fly fast")),
            (Loc.T("Dua tangan naik / turun", "Both hands up / down"), Loc.T("Naik / turun", "Climb / sink")),
            (Loc.T("Geser tangan kanan", "Move right hand"), Loc.T("Pindah sasaran", "Change target")),
            (Loc.T("Kanan mengepal", "Right fist"), Loc.T("Sinar, pukul bila dekat", "Beam, blows up close")),
            (Loc.T("Kanan mencubit", "Right pinch"), Loc.T("Percik, tendang bila dekat", "Sparks, a kick up close")),
            (Loc.T("Kanan dua jari", "Right two fingers"), Loc.T("Melesat", "Dash")),
            (Loc.T("Kanan tiga jari", "Right three fingers"), Loc.T("Minum cai jahe", "Drink ginger brew")),
            (Loc.T("Dua telapak didekatkan", "Palms brought together"), Loc.T("Perisai", "Shield")),
            (Loc.T("Dua kepalan didekatkan", "Fists brought together"), Loc.T("Hantam Bumi", "Earthbreaker")),
        };

        void Pause()
        {
            Shade(0.8f, new(-560, 60));
            Text(Loc.T("JEDA", "PAUSED"), Mid, new(-560, 370), new(600, 110), 84, Color.white, title: true).Gild().characterSpacing = 6;
            Text(QuestLine.I.Objective, Mid, new(-560, 282), new(520, 70), 23, Palette.Cream.Alpha(0.85f));
            float y = 190;
            void Item(string label, UnityEngine.Events.UnityAction act, bool primary = false)
            {
                UiKit.Button(page, label, Mid, new Vector2(-560, y), new Vector2(440, 66), act, primary);
                y -= 82;
            }
            Item(Loc.T("Lanjut main", "Resume"), () => GameManager.I.Set(GameState.Playing), true);
            if (!Siege.On)
            {
                Item(Loc.T("Asah batu", "Polish stones"), () => GameManager.I.Set(GameState.Upgrade));
                Item(Loc.T("Ganti busana", "Change clothes"), GameManager.I.OpenWardrobe);
            }
            Item(Loc.T("Kontroler HP", "Phone controller"), OpenPhone);
            if (Siege.On) Item(Loc.T("Kontrol tangan", "Hand control"), () => Turn(Hands));
            Item(Loc.T("Pengaturan", "Settings"), () => Turn(Settings));
            Item(Loc.T("English", "Bahasa Indonesia"), SwitchLanguage);
            Item(Loc.T("Ke layar judul", "Quit to title"), GameManager.I.Restart);

            var controls = Tangan.Flying ? HandControls : Siege.On ? SkyControls : GroundControls;
            float step = Siege.On ? 48 : 41;
            var card = UiKit.Box(page, "Controls", Mid, new(290, 0), new(980, controls.Length * step + 150));
            card.Paint(Color.white, UiKit.Panel);
            var top = new Vector2(0, 1);
            UiKit.Box(card, "Heading", top, new(56, -34), new(500, 44)).Write(Loc.T("KENDALI", "CONTROLS"), 34, Color.white, title: true).Gild();
            UiKit.Rule(card, top, new(58, -86), 560);
            for (int i = 0; i < controls.Length; i++)
            {
                var row = UiKit.Box(card, "Control", top, new(44, -106 - i * step), new(892, step));
                if (i % 2 == 0) row.Paint(Palette.Cream.Alpha(0.06f), UiKit.Sweep);
                UiKit.Key(row, controls[i].key, Left, new(12, 0), 30);
                UiKit.Box(row, "Use", Left, new(200, 0), new(690, step)).Write(controls[i].use, 23, Palette.Cream);
            }
            Footer(new(0.5f, 0), -560);
        }

        static (string key, string use)[] GroundControls => new[]
        {
            ("WASD", Loc.T("Bergerak", "Move")),
            ("Shift", Loc.T("Lari bebas: panjat dan lompati otomatis", "Freerun: climbs and vaults on its own")),
            (Loc.T("Spasi", "Space"), Loc.T("Lompat, panjat tembok", "Jump, climb walls")),
            (Loc.T("Klik kiri", "Left click"), Loc.T("Serang: rangkaian, terjang saat lari, terkam dari udara", "Attack: chain, rush from a sprint, plunge from the air")),
            (Loc.T("Tahan kiri", "Hold left"), Loc.T("Himpun tenaga, lepas saat berkilau", "Charge, let go when it glints")),
            (Loc.T("Klik kanan", "Right click"), Loc.T("Tendangan beruntun, jebol pertahanan", "Chain of kicks, breaks guards")),
            (Loc.T("Tahan kanan", "Hold right"), Loc.T("Bidik panah, klik kiri melepas", "Aim the bow, left click looses")),
            ("Q", Loc.T("Tangkis saat tanda emas muncul", "Counter when the gold ring shows")),
            ("E", Loc.T("Menghindar, wajib saat tanda merah", "Dodge, a must when the red ring shows")),
            ("T", Loc.T("Kunci musuh, geser mouse untuk pindah", "Lock on, flick the mouse to switch")),
            ("C", Loc.T("Mengendap, sembunyi di alang-alang", "Sneak, hide in tall grass")),
            ("G", Loc.T("Bersiul saat mengendap", "Whistle while sneaking")),
            ("F", Loc.T("Sirep, bicara, sinkronkan, kuliti, memancing", "Assassinate, talk, synchronise, skin, fish")),
            ("R", Loc.T("Jurus batu akik", "Akik power")),
            ("1-4", Loc.T("Ganti senjata", "Switch weapon")),
            ("V", Loc.T("Mata Batin: lihat jurig dan hewan", "Inner Eye: see spirits and animals")),
            ("H", Loc.T("Minum cai jahe, lalu makan bekal", "Drink ginger brew, then eat provisions")),
            ("Tab", Loc.T("Asah batu", "Polish stones")),
            ("B", Loc.T("Ganti busana", "Change clothes")),
        };

        static (string key, string use)[] SkyControls => new[]
        {
            ("WASD", Loc.T("Terbang ke arah pandang", "Fly where you look")),
            ("Mouse", Loc.T("Membidik", "Aim")),
            (Loc.T("Spasi", "Space"), Loc.T("Naik", "Climb")),
            ("C", Loc.T("Turun", "Sink")),
            ("Shift", Loc.T("Terbang cepat", "Fly fast")),
            (Loc.T("Tahan kiri", "Hold left"), Loc.T("Sinar akik, menguras tenaga batu", "Akik beam, drains stone energy")),
            (Loc.T("Klik kanan", "Right click"), Loc.T("Percik pemburu, tendang bila dekat", "Seeking sparks, a kick up close")),
            ("Q", Loc.T("Perisai, memantulkan peluru kabut", "Shield, turns fog bolts around")),
            ("E", Loc.T("Melesat, kebal sekejap", "Dash, untouchable for a moment")),
            ("R", Loc.T("Hantam Bumi ke tempat yang dibidik", "Earthbreaker on the place you aim at")),
            ("T", Loc.T("Kunci musuh", "Lock on to an enemy")),
            ("H", Loc.T("Minum cai jahe", "Drink ginger brew")),
        };

        void Upgrade()
        {
            Shade(0.86f);
            var save = SaveSystem.Data;
            Heading(Loc.T("ASAH BATU", "POLISH STONES"), 420);
            Text($"{save.shards} {Loc.T("serpihan akik", "akik shards")}", Mid, new(0, 318), new(800, 44), 30, Palette.Pancawarna);
            for (int i = 0; i < 4; i++) WeaponCard(i, save);
            bool full = save.vitality >= PlayerStats.MaxVitality;
            int cost = PlayerStats.VitalityCost(save.vitality);
            string label = full ? Loc.T("Napas penuh", "Vitality full") : Loc.T($"Napas +25   ({cost} serpihan)", $"Vitality +25   ({cost} shards)");
            UiKit.Button(page, label, Mid, new(-240, -370), new(450, 66), () => Buy(PlayerStats.I.BuyVitality())).interactable = !full && save.shards >= cost;
            UiKit.Button(page, Loc.T("Kembali", "Back"), Mid, new(240, -370), new(450, 66), () => GameManager.I.Set(GameState.Playing), true);
        }

        void WeaponCard(int slot, SaveData save)
        {
            var w = Weapons.All[slot];
            bool owned = save.unlocked[slot];
            var card = UiKit.Box(page, w.prefab, Mid, new((slot - 1.5f) * 420, -10), new(396, 580));
            card.Paint(Color.white.Alpha(owned ? 1 : 0.55f), UiKit.Panel);
            var top = new Vector2(0.5f, 1);
            var glow = UiKit.Box(card, "Stone", top, new(0, -36), new(126, 126));
            glow.Paint(w.color.Alpha(owned ? 0.75f : 0.15f), UiKit.Soft);
            var sun = UiKit.Box(glow, "Sun", Mid, Vector2.zero, new(190, 190)).Paint(w.color.Alpha(owned ? 0.8f : 0.15f), UiKit.Surya);
            sun.transform.SetAsFirstSibling();
            var picture = UiKit.Fill(glow, "Picture").gameObject.AddComponent<RawImage>();
            picture.texture = Snapshot.Icon(w.prefab);
            picture.color = owned ? Color.white : Color.black.Alpha(0.6f);
            picture.raycastTarget = false;
            UiKit.Box(card, "Name", top, new(0, -186), new(360, 50)).Write(owned ? w.name : "???", 38, Palette.Cream, TextAlignmentOptions.Center, true);
            UiKit.Box(card, "Stone name", top, new(0, -232), new(360, 34)).Write(owned ? w.stone : Loc.T("Belum ditemukan", "Not found yet"), 23, w.Ink, TextAlignmentOptions.Center);
            if (!owned) return;
            UiKit.Box(card, "Power", top, new(0, -280), new(340, 34)).Write(w.powerName, 25, Palette.Gold, TextAlignmentOptions.Center);
            UiKit.Box(card, "Info", top, new(0, -316), new(330, 96)).Write(w.powerInfo, 21, Palette.Cream.Alpha(0.85f), TextAlignmentOptions.Top);
            int rank = save.weaponRank[slot];
            for (int i = 0; i < Weapons.MaxRank; i++)
                UiKit.Box(card, "Rank", top, new((i - 1) * 48, -432), new(38, 38)).Paint(i < rank ? w.color : Palette.Cream.Alpha(0.15f), UiKit.Diamond);
            bool full = rank >= Weapons.MaxRank;
            int cost = PlayerStats.WeaponCost(rank);
            var label = full ? Loc.T("Sempurna", "Perfect") : Loc.T($"Asah +25%  ({cost})", $"Polish +25%  ({cost})");
            UiKit.Button(card, label, new(0.5f, 0), new(0, 34), new(320, 60), () => Buy(PlayerStats.BuyWeaponRank(slot))).interactable = !full && save.shards >= cost;
        }

        /// <summary>One row per slot on the left; the camera shows the result on the right.</summary>
        void Dress()
        {
            Curtain(1200);
            Sun(Left, new(380, 40), 1100, 0.08f);
            const float x = 110;
            Text(Loc.T("BUSANA", "WARDROBE"), Left, new(x, 440), new(700, 90), 68, Color.white, TextAlignmentOptions.Left, true).Gild();
            Text($"{SaveSystem.Data.shards} {Loc.T("serpihan akik", "akik shards")}", Left, new(x, 380), new(700, 36), 25, Palette.Pancawarna, TextAlignmentOptions.Left);
            int count = 0;
            Button Pick(string label, float at, float y, float width, UnityEngine.Events.UnityAction act, bool primary = false)
            {
                int index = count++;
                return UiKit.Button(page, label, Left, new(at, y), new(width, 58), () =>
                {
                    chosen = index;
                    act();
                    Rebuild();
                }, primary);
            }
            float row = 300;
            for (int i = 0; i < Wardrobe.Slots; i++)
            {
                int slot = i;
                var worn = Wardrobe.I.Trying(slot);
                UiKit.Box(page, "Shelf", Left, new(x, row - 8), new(600, 62)).Paint(Palette.Cream.Alpha(0.07f), UiKit.Band);
                Text(Wardrobe.SlotNames[slot], Left, new(x, row + 38), new(300, 28), 20, Palette.Gold, TextAlignmentOptions.Left);
                Pick("<", x, row - 8, 58, () => Wardrobe.I.Turn(slot, -1));
                Pick(">", x + 542, row - 8, 58, () => Wardrobe.I.Turn(slot, 1));
                bool owned = worn.Owned;
                Text(worn.name, Left, new(x + 74, row + 4), new(452, 34), 27, owned ? Palette.Cream : Palette.Cream.Alpha(0.55f), title: true);
                Text(owned ? worn.perk : worn.Terms, Left, new(x + 74, row - 25), new(452, 26), 18, owned ? Palette.Pancawarna : Palette.Dusk);
                if (!owned && worn.price > 0 && SaveSystem.Data.shards >= worn.price)
                    Pick(Loc.T($"Beli ({worn.price})", $"Buy ({worn.price})"), x + 614, row - 8, 150, () => Wardrobe.I.Buy(slot), true);
                row -= 104;
            }
            Text(Loc.T("SETELAN", "FULL SETS"), Left, new(x, row + 38), new(300, 28), 20, Palette.Gold, TextAlignmentOptions.Left);
            for (int i = 0; i < Wardrobe.Sets.Length; i++)
            {
                var set = Wardrobe.Sets[i];
                var button = Pick(set.name, x + i * 152, row - 8, 144, () => Wardrobe.I.Wear(set));
                button.interactable = Wardrobe.Complete(set);
                var label = button.GetComponentInChildren<TMP_Text>();
                label.fontSize = 19;
                label.margin = Vector4.zero;
            }
            UiKit.Button(page, Loc.T("Pakai", "Wear"), Left, new(x, row - 98), new(292, 64), () => GameManager.I.Set(GameState.Playing), true);
        }

        void Buy(bool bought)
        {
            if (bought) Audio.Play(Sfx.Level, 0.6f);
            Rebuild();
        }

        void SiegeEnded()
        {
            Shade(0.8f);
            var siege = Siege.I;
            Text(siege.Won ? Loc.T("KAWALI SELAMAT", "KAWALI IS SAFE") : Loc.T("KABUT MENANG", "THE FOG WINS"), Mid, new(0, 240), new(1700, 140), 104, siege.Won ? Palette.Gold : Palette.Fog, title: true).characterSpacing = 6;
            UiKit.Box(page, "Rim", Mid, new(0, 172), new(1000, 2)).Paint(Palette.Gold, UiKit.Band);
            Text($"{siege.Score:N0}", Mid, new(0, 110), new(1000, 110), 92, Color.white, title: true).Gild();
            Text(siege.Record ? Loc.T("Skor terbaik baru", "New best score") : $"{Loc.T("Skor terbaik", "Best score")}  {siege.Best:N0}", Mid, new(0, 30), new(1000, 44), 28, siege.Record ? Palette.Hijau : Palette.Cream.Alpha(0.75f));
            UiKit.Button(page, Loc.T("Main lagi", "Play again"), Mid, new(0, -80), new(420, 70), () =>
            {
                Siege.Again = true;
                GameManager.I.Restart();
            }, true);
            UiKit.Button(page, Loc.T("Ke layar judul", "Quit to title"), Mid, new(0, -166), new(420, 70), GameManager.I.Restart);
        }

        void Ended()
        {
            if (Siege.On)
            {
                SiegeEnded();
                return;
            }
            Shade(0.8f);
            Heading(Loc.T("GALUH INGAT", "GALUH REMEMBERS"), 260, 110, 1700);
            var save = SaveSystem.Data;
            Text(Loc.T($"Tingkat {save.level}   |   {save.collected.Count} serpihan tersembunyi ditemukan", $"Level {save.level}   |   {save.collected.Count} hidden shards found"),
                Mid, new(0, 130), new(1200, 44), 30, Palette.Cream);
            Text(Loc.T("Terima kasih kepada para pembuat model 3D di Sketchfab, Poly Haven, dan MakeHuman. Daftar lengkap ada di CREDITS.md.",
                "Thanks to the 3D artists on Sketchfab, Poly Haven and MakeHuman. The full list is in CREDITS.md."),
                Mid, new(0, 50), new(1100, 80), 24, Palette.Cream.Alpha(0.75f));
            UiKit.Button(page, Loc.T("Jelajahi Kawali", "Keep exploring"), Mid, new(0, -80), new(420, 70), () => GameManager.I.Set(GameState.Playing), true);
            UiKit.Button(page, Loc.T("Ke layar judul", "Quit to title"), Mid, new(0, -166), new(420, 70), GameManager.I.Restart);
        }
    }
}
