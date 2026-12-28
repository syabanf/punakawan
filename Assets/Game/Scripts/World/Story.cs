using System;

namespace Akik
{
    /// <summary>One spoken line.</summary>
    public readonly struct Line
    {
        public readonly string who;
        public readonly Text2 text;

        public Line(string who, string id, string en)
        {
            this.who = who;
            text = new Text2(id, en);
        }
    }

    /// <summary>All written story. Historical facts here are listed with their sources in README.md.</summary>
    public static class Story
    {
        public static string NameOf(string id) => id switch
        {
            "KiWira" => "Ki Wira",
            "Entin" => "Nyai Entin",
            "Empu" => "Empu Sarga",
            "Darma" => "Darma",
            "Prabu" => "Prabu Niskala Wastu Kancana",
            "Raka" => "Petruk",
            "Dalem" or "DalemKabut" => Loc.T("Sang Kabut Lupa", "The Forgetting Fog"),
            "Rukmi" => "Ambu Rukmi",
            "Balangan" => "Aki Balangan",
            "Senapati" => Loc.T("Senapati Tanpa Nama", "The Nameless Captain"),
            "Pitar" => "Pitar",
            _ => Loc.T("Ingatan Galuh", "The Memory of Galuh"),
        };

        /// <summary>Title card of a boss.</summary>
        public static (Text2 title, Text2 sub) Epithet(string who) => who == "Senapati"
            ? (new("SENAPATI TANPA NAMA", "THE NAMELESS CAPTAIN"), new("Yang pulang sendirian dari Bubat", "Who came home from Bubat alone"))
            : (new("SANG KABUT LUPA", "THE FORGETTING FOG"), new("Pemakan ingatan", "Eater of memories"));

        /// <summary>The notice when a boss calls for help.</summary>
        public static string Summons(string who) => who == "Senapati"
            ? Loc.T("Bayangan Bubat bangkit di sekelilingnya", "The shades of Bubat rise around him")
            : Loc.T("Sang Kabut Lupa memanggil bayangan", "The Forgetting Fog calls its shadows");

        public static readonly Line[] Opening =
        {
            new("KiWira", "Petruk, geura hudang. Jauh kau berjalan dari kaki Tangkuban Parahu, dan kabut itu sampai lebih dulu.",
                "Petruk, wake up. You walked all the way from the foot of Tangkuban Parahu, and the fog got here first."),
            new("Raka", "Di huma tadi ada yang memanggil nama ayahnya, Ki. Lalu dia lupa siapa yang dipanggilnya.",
                "A man in the fields was calling his father's name, Ki. Then he forgot who he was calling."),
            new("KiWira", "Sudah empat belas tahun sejak Bubat. Banyak yang ingin lupa, dan dari keinginan itu Kabut Lupa tumbuh.",
                "Fourteen years have passed since Bubat. Many people wish to forget, and the Forgetting Fog grew out of that wish."),
            new("KiWira", "Ambil kujang ini. Ini pakarang orang tani, bukan senjata raja. Matanya batu hejo, kugosok empat puluh malam.",
                "Take this kujang. It is a farmer's weapon, not a king's. The blade is green stone. I polished it for forty nights."),
            new("KiWira", "Jangan lawan mereka berhadapan. Menunduk di alang-alang, tunggu sampai mereka lewat, baru bergerak.",
                "Do not meet them head on. Crouch in the tall grass, wait for them to pass, then move."),
        };

        public static readonly Line[] AfterFields =
        {
            new("KiWira", "Huma sudah bersih. Bawa busurku. Tahan, bidik, lepaskan. Kepala lebih baik daripada badan.",
                "The fields are clear. Take my bow. Hold, aim, loose. A head is better than a body."),
            new("KiWira", "Anak panah yang meleset masih bisa dipungut. Bunyinya memancing orang, dan itu juga berguna.",
                "You can pick up an arrow that missed. Its sound draws people, and that is useful too."),
            new("Raka", "Ke mana aku harus pergi, Ki?", "Where should I go, Ki?"),
            new("KiWira", "Ke dayeuh Kawali. Penjaga gerbangnya sudah kerasukan. Naik dulu ke ranggon di huma, lihat jalannya, dan ingat tanah ini.",
                "To Kawali, the capital. The fog has taken the guards at its gate. First climb the watch platform in the fields, study the way and remember this land."),
            new("Raka", "Turunnya bagaimana?", "And how do I get down?"),
            new("KiWira", "Ada jerami di bawah. Percaya saja.", "There is hay below. Have some faith."),
        };

        public static readonly Line[] GotRings =
        {
            new("Raka", "Dua cincin kalimaya. Cahayanya bergerak sendiri.", "Two kalimaya rings. The light inside them moves on its own."),
            new("Raka", "Cepat dan ringan, cocok untuk musuh yang banyak. (Tekan 3 untuk memakainya)",
                "Fast and light, right for a crowd. (Press 3 to wear them)"),
        };

        public static readonly Line[] GotStaff =
        {
            new("Raka", "Toya dengan lima warna di satu batu. Pancawarna.", "A staff with five colours in one stone. Pancawarna."),
            new("Raka", "Lima warna, dan tidak satu pun menghapus yang lain. (Tekan 4)", "Five colours, and none of them wipes out another. (Press 4)"),
        };

        public static readonly Line[] Smith =
        {
            new("Empu", "Toya itu keluar dari tanganku. Batunya dari Gua Akik, di balik rimba barat.",
                "That staff came from my hands. Its stones are from Gua Akik, beyond the western forest."),
            new("Raka", "Kenapa sekarang tidak ada yang mengambil batu ke sana, Empu?", "Why does no one fetch stone there now, Empu?"),
            new("Empu", "Murid-muridku masuk membawa obor dan keluar tanpa nama. Batu induknya masih di dalam, dijaga kabut.",
                "My apprentices went in with torches and came out without names. The mother stone is still inside, and the fog guards it."),
            new("Empu", "Keraton dulu. Prabu harus ingat sebelum beliau mengizinkan orang masuk leuweung larangan.",
                "The palace comes first. The king must remember before he can let anyone into the forbidden forest."),
        };

        public static readonly Line[] MotherStone =
        {
            new("Raka", "Batu induk. Semua warna akikku ada di dalamnya, dan masing-masing berdenyut sendiri.",
                "The mother stone. Every colour I carry is in it, and each one beats on its own."),
            new("Raka", "Ada suara orang-orang di sini. Mereka menyebut nama satu sama lain. Itu yang ditakuti kabut.",
                "I can hear people in here. They are calling each other by name. That is what the fog is afraid of."),
        };

        public static readonly Line[] Audience =
        {
            new("Prabu", "Penjagaku kembali mengenal namanya sendiri. Siapa kau, anak huma?",
                "My guards know their own names again. Who are you, child of the fields?"),
            new("Raka", "Petruk, Gusti. Hamba datang untuk kabutnya.", "Petruk, my lord. I came for the fog."),
            new("Prabu", "Umurku sembilan tahun waktu ayahku dan kakakku berangkat ke Bubat dan tidak pulang. Paman Bunisora memerintah sampai aku dewasa.",
                "I was nine when my father and my sister left for Bubat and did not come home. My uncle Bunisora ruled until I was grown."),
            new("Prabu", "Kabut itu menawariku lupa. Aku hampir mau.", "The fog offered to let me forget. I almost said yes."),
            new("Prabu", "Tapi raja yang lupa akan mengulang perang yang sama. Lebih baik aku menggali parit, membangun kuta, dan menulis di batu.",
                "But a king who forgets will fight the same war again. Better that I dig a moat, build a wall and write on stone."),
            new("Prabu", "Golok ini senjata raja. Pakailah sampai Kawali terang lagi.", "This golok is a king's weapon. Carry it until Kawali sees light again."),
        };

        public static readonly Line[] GotGolok =
        {
            new("Raka", "Golok bermata merah siem. Panasnya seperti bara. (Tekan 2)", "A golok with a blade of Siem red. It is warm as an ember. (Press 2)"),
        };

        public static readonly Line[] BossIntro =
        {
            new("Dalem", "Cukup, anak huma. Batu-batu ini mengingatkan orang pada lukanya. Biar kuhapus.",
                "Enough, child of the fields. These stones remind people of their wounds. Let me wipe them clean."),
            new("Raka", "Di sisi batunya tertulis: jangan dirusak.", "The side of the stone says: do not destroy."),
            new("Dalem", "Kalau begitu, jadilah kenangan terakhir yang kumakan.", "Then be the last memory I eat."),
        };

        public static readonly Line[] Ending =
        {
            new("KiWira", "Kabutnya naik, Petruk. Lihat, Gunung Sawal kelihatan lagi.", "The fog is lifting, Petruk. Look, you can see Mount Sawal again."),
            new("Prabu", "Tuliskan di batu: semoga ada yang kemudian berbuat kebajikan, supaya lama jaya di dunia.",
                "Write it on the stone: may those who come after do good, so that glory lasts long in this world."),
            new("Raka", "Dan yang di Bubat, Gusti?", "And those who died at Bubat, my lord?"),
            new("Prabu", "Kita ceritakan juga. Pelan-pelan, setiap malam.", "We tell of them too. Slowly, every night."),
            new("KiWira", "Batu akik bercahaya karena ada tangan yang mau menggosoknya tiap hari. Ingatan juga begitu.",
                "An akik shines because a hand is willing to polish it every day. Memory is the same."),
        };

        // ---- The second chapter: along Ci Tanduy -------------------------------------------

        public static readonly Line[] EastwardFog =
        {
            new("Prabu", "Kawali terang, Petruk, tetapi tukang perahu dari Ci Tanduy datang tanpa ingat muatannya sendiri.",
                "Kawali has light again, Petruk. Yet the boatmen of Ci Tanduy arrive without knowing their own cargo."),
            new("Raka", "Kabutnya sudah kalah di Astana Gede, Gusti.", "The fog fell at Astana Gede, my lord."),
            new("Prabu", "Yang di Astana Gede mencuri ingatan. Yang di timur ini diberi. Ada orang yang datang kepadanya dan minta dibuat lupa.",
                "The one at Astana Gede stole memories. The one in the east was given them. Someone went to it and asked to forget."),
            new("Prabu", "Di seberang Ci Tanduy ada Karang Kamulyan, tempat karuhun kita menyimpan awal cerita Galuh. Kalau tempat itu lupa, kita tidak tahu lagi asal kita.",
                "Across Ci Tanduy lies Karang Kamulyan, where our ancestors keep the beginning of Galuh's story. If that place forgets, we no longer know where we come from."),
            new("Prabu", "Gerbang timur kubuka untukmu. Singgahlah di Lembur Pasir. Penenunnya, Ambu Rukmi, melepas anaknya ikut ke Bubat.",
                "I open the east gate for you. Stop at Lembur Pasir. The weaver there, Ambu Rukmi, let her son go with us to Bubat."),
        };

        public static readonly Line[] Weaver =
        {
            new("Rukmi", "Jang, kau lihat anakku di jalan? Namanya... sebentar. Namanya ada di kain ini.",
                "Young man, did you see my son on the road? His name is... wait. His name is on this cloth."),
            new("Rukmi", "Kutenun di pinggirnya, satu baris tiap tahun. Empat belas baris. Tadi pagi aku memandanginya dan tidak bisa membacanya.",
                "I weave it into the border, one row each year. Fourteen rows. This morning I looked at it and could not read it."),
            new("Raka", "Wirada. Di sini tertulis Wirada, Ambu.", "Wirada. It says Wirada here, Ambu."),
            new("Rukmi", "Wirada. Ya. Wirada, yang takut petir.", "Wirada. Yes. Wirada, who was afraid of thunder."),
            new("Rukmi", "Semalam seorang senapati lewat dengan kabut di punggungnya. Wajahnya kukenal, tetapi dia sendiri tidak tahu siapa dirinya. Orang-orangnya sekarang menggeledah rumah kami, mencari kain ini.",
                "Last night a captain passed with the fog on his back. I knew his face, but he did not know himself. Now his men search our houses for this cloth."),
        };

        public static readonly Line[] VillageSafe =
        {
            new("Rukmi", "Mereka takut pada selembar kain. Berarti nama masih ada gunanya.", "They fear a piece of cloth. So a name still has its use."),
            new("Rukmi", "Senapati itu berjalan ke hulu Ci Tanduy. Sejak dia lewat, maung di curug tidak lagi mengenali orang lembur. Kasihanilah mereka, Jang. Dulu mereka menjaga air kami.",
                "The captain walked up Ci Tanduy. Since he passed, the tigers at the waterfall no longer know the people of the village. Have pity on them. They used to guard our water."),
        };

        public static readonly Line[] TigersFreed =
        {
            new("Raka", "Sebelum hilang, maung itu menunduk kepadaku. Kurasa ia sudah ingat jalan pulangnya.", "Before it vanished, the tiger bowed its head to me. I think it remembers its way home."),
            new("Raka", "Jejak sepatu di lumpur mengarah ke seberang. Dari atas curug pasti kelihatan ke mana.", "Footprints in the mud lead across the river. From the top of the waterfall I should see where."),
        };

        public static readonly Line[] Keeper =
        {
            new("Balangan", "Pelan-pelan, Jang. Ini Karang Kamulyan. Pagar di sekeliling Pangcalikan kuganti tiap tahun, supaya orang ingat ada yang dijaga di dalamnya.",
                "Tread softly, young man. This is Karang Kamulyan. I renew the fence around the Pangcalikan every year, so that people remember something is kept inside."),
            new("Balangan", "Carita pantun menyebut Ciung Wanara. Lahir sebagai pangeran, dihanyutkan di Ci Tanduy waktu bayi, dibesarkan sepasang orang tua yang menemukannya.",
                "The pantun tales tell of Ciung Wanara. Born a prince, set adrift on Ci Tanduy as a baby, raised by the old couple who found him."),
            new("Balangan", "Dia pulang membawa seekor ayam, dan di lapangan itu dia memenangkan kembali kerajaannya. Yang dihanyutkan orang masih bisa pulang.",
                "He came home with a rooster, and on that ground he won his kingdom back. What people cast adrift can still come home."),
            new("Raka", "Senapati yang lewat di sini, Aki kenal dia?", "The captain who came through here. Do you know him, Aki?"),
            new("Balangan", "Pitar. Di Bubat dia rebah di antara mayat sampai malam, lalu berjalan pulang membawa kabar untuk Ratu. Empat belas tahun dia satu-satunya yang bisa menyebut semua nama.",
                "Pitar. At Bubat he lay among the dead until night, then walked home with the news for the queen. For fourteen years he was the only one who could say every name."),
            new("Balangan", "Berat, membawa nama sebanyak itu sendirian. Dia naik ke kawah dan meminta kabut mengambilnya. Orang-orangnya sekarang menduduki Panyabungan Hayam. Usir mereka dulu.",
                "That is a heavy load for one man. He went up to the crater and asked the fog to take it. His men hold the cockfighting ground now. Drive them off first."),
        };

        public static readonly Line[] GroundWon =
        {
            new("Balangan", "Nah. Tanah ini mengenal langkah orang lagi.", "There. This ground knows people's footsteps again."),
            new("Balangan", "Basuh batu-batumu di Cikahuripan sebelum naik. Dan jangan datang untuk membunuhnya, Petruk. Datanglah untuk memanggil namanya.",
                "Wash your stones in Cikahuripan before you climb. And do not go there to kill him, Petruk. Go there to call his name."),
        };

        public static readonly Line[] CaptainIntro =
        {
            new("Senapati", "Pulanglah. Di sini tidak ada yang perlu diingat.", "Go home. Nothing here needs to be remembered."),
            new("Raka", "Namamu Pitar.", "Your name is Pitar."),
            new("Senapati", "Nama itu sudah kuserahkan, bersama semua nama yang kubawa dari Bubat. Untuk pertama kalinya malamku sepi.",
                "I gave that name away, with every name I carried from Bubat. For the first time my nights are quiet."),
            new("Raka", "Di Lembur Pasir ada ibu yang masih menenun salah satunya. Aku akan mengambilnya kembali.",
                "A mother in Lembur Pasir still weaves one of them. I am taking it back."),
        };

        public static readonly Line[] NamesSpoken =
        {
            new("Pitar", "Wirada. Dia berdiri di kiriku. Waktu petir pertama dia memegang lenganku, lalu tertawa.",
                "Wirada. He stood on my left. At the first thunder he held my arm, and then he laughed."),
            new("Rukmi", "Itu dia. Itu anakku.", "That is him. That is my son."),
            new("Pitar", "Patih Anepaken. Tuan Putri Citraresmi. Sang Raja. Tukang perahu, juru masak, pembawa payung. Aku menyebut semuanya sendirian sampai suaraku habis.",
                "Anepaken the vizier. Princess Citraresmi. The king. The boatmen, the cooks, the bearers of umbrellas. I said them all alone until my voice gave out."),
            new("Balangan", "Satu orang tidak akan kuat. Satu lembur cukup.", "One man cannot bear it. One village can."),
            new("Rukmi", "Sebutkan di sini, Jang, tiap malam. Kami ikut mengulang.", "Say them here, every night. We will repeat them with you."),
            new("Raka", "Aku juga.", "So will I."),
        };

        public static readonly Line[] PitarHome =
        {
            new("Pitar", "Malam ini giliran nama para tukang perahu. Duduklah kalau sempat.", "Tonight we say the names of the boatmen. Sit with us if you have time."),
            new("Pitar", "Aku masih bermimpi tentang lapangan itu, Petruk. Bedanya, sekarang ada yang membangunkanku.",
                "I still dream of that field, Petruk. The difference is that now someone wakes me."),
        };

        public static readonly Line[] GingerBrew =
        {
            new("Entin", "Cai jahe haneut, Jang! Jahe, gula kawung. Anak panahmu sekalian kuikat ulang.",
                "Hot ginger brew, young man! Ginger and palm sugar. I will bind some new arrows for you too."),
        };

        public static readonly Line[] Trade =
        {
            new("Entin", "Wah, daging dan ikan segar! Kutukar dengan serpihan akik yang kutemukan di pasar.",
                "Well, fresh meat and fish! I will trade you the akik shards I find around the market."),
        };

        /// <summary>The angler at the village jetty explains his trade, and what lives beyond the river.</summary>
        public static readonly Line[] Fishing =
        {
            new("Darma", "Ci Muntur sedang murah hati, Kang. Tawes di sini, kancra di leuwi sebelah timur, gabus di talaga dalam rimba.",
                "The Ci Muntur is generous today. Barb here, mahseer in the pool to the east, snakehead in the lake in the forest."),
            new("Darma", "Lempar kail dari ujung dermaga. Begitu kukumbul tenggelam, sentak. Tarik pelan, kendurkan kalau ikannya melawan.",
                "Cast from the end of the jetty. When the float goes under, strike. Pull gently, and ease off when the fish runs."),
            new("Darma", "Kalau mau berburu, seberangi sungai. Rusa dan mencek merumput di huma. Mengendaplah, telinganya tajam. Dan jangan dekati bagong!",
                "If you want to hunt, cross the river. Deer and muntjac graze in the fields. Sneak, their ears are sharp. And stay away from the boar!"),
            new("Darma", "Hasilnya bawa ke Nyai Entin di pasar Kawali. Dia selalu mau menukar.",
                "Take what you get to Nyai Entin at the market in Kawali. She is always ready to trade."),
        };

        public static Line[] Hint(string speaker, string objective) => new[]
        {
            new Line(speaker, "Pelan-pelan, Petruk. Yang perlu kau lakukan sekarang: " + objective, "Take your time, Petruk. What you need to do now: " + objective),
        };

        public static (Text2 title, Line[] lines) Landmark(string id) => id switch
        {
            "Huma" => (new Text2("HUMA GALUH", "THE FIELDS OF GALUH"), new Line[]
            {
                new(id, "Orang Sunda berladang di huma. Dari ranggon mereka menjaga padi, lalu menyimpannya di leuit, lumbung bertiang yang sulit dipanjat tikus.",
                    "The Sundanese farmed dry fields called huma. They watched the rice from platforms like this, then kept it in the leuit, a barn on stilts that rats struggle to climb."),
                new(id, "Naskah Sanghyang Siksa Kandang Karesian dari 1518 mencatat kujang sebagai senjata petani. Senjata raja lain lagi, antara lain pedang, golok, dan keris.",
                    "The manuscript Sanghyang Siksa Kandang Karesian of 1518 lists the kujang as a farmer's weapon. Kings had others, among them the sword, the golok and the keris."),
            }),
            "Parigi" => (new Text2("PARIT KAWALI", "THE MOAT OF KAWALI"), new Line[]
            {
                new(id, "Prasasti Kawali menyebut Prabu Raja Wastu memperindah keraton Surawisesa dan membuat parit di sekeliling ibu kota.",
                    "The Kawali inscription says Prabu Raja Wastu beautified the Surawisesa palace and dug a moat around the capital."),
                new(id, "Kawali menjadi pusat kerajaan sejak abad ke-14. Pada 1482 ibu kota pindah ke Pakuan Pajajaran.",
                    "Kawali was the seat of the kingdom from the 14th century. In 1482 the capital moved to Pakuan Pajajaran."),
            }),
            "Surawisesa" => (new Text2("KERATON SURAWISESA", "THE SURAWISESA PALACE"), new Line[]
            {
                new(id, "Tahun 1357 Raja Sunda dan putrinya gugur di Bubat, di tanah Majapahit. Putra mahkota yang masih kecil tinggal di Kawali.",
                    "In 1357 the King of Sunda and his daughter died at Bubat, in the land of Majapahit. The young crown prince had stayed in Kawali."),
                new(id, "Pamannya, Bunisora, menjadi wali raja. Tahun 1371 sang pangeran naik takhta dan dikenang sebagai Niskala Wastu Kancana.",
                    "His uncle Bunisora ruled as regent. In 1371 the prince took the throne. He is remembered as Niskala Wastu Kancana."),
            }),
            "Rimba" => (new Text2("LEUWEUNG LARANGAN", "THE FORBIDDEN FOREST"), new Line[]
            {
                new(id, "Leuweung larangan adalah hutan yang tidak boleh ditebang. Kampung Naga di Tasikmalaya juga punya hutan keramat, tempat makam leluhurnya.",
                    "A leuweung larangan is a forest where no one may cut a tree. Kampung Naga in Tasikmalaya has a sacred forest too, where its ancestors are buried."),
                new(id, "Rimba dan gua di sini rekaan kami. Gunung Sawal di kejauhan memang berdiri di dekat Kawali.",
                    "This forest and its cave are our invention. Mount Sawal in the distance does stand near Kawali."),
            }),
            "Cangkuang" => (new Text2("CANDI CANGKUANG", "CANDI CANGKUANG"), new Line[]
            {
                new(id, "Candi Siwa ini diperkirakan berdiri sejak abad ke-8, di pulau kecil di tengah situ. Tapaknya 4,5 kali 4,5 meter, tingginya 8,5 meter.",
                    "This temple to Siwa is thought to date from the 8th century, on a small island in a lake. Its base is 4.5 by 4.5 metres and it stands 8.5 metres tall."),
                new(id, "Tempat aslinya di Leles, Garut. Di sini ia berdiri lebih dekat ke Kawali supaya kau bisa mengunjunginya.",
                    "The real one stands in Leles, Garut. Here it sits closer to Kawali so that you can visit."),
            }),
            "Curug" => (new Text2("CI TANDUY", "THE CI TANDUY"), new Line[]
            {
                new(id, "Ci Tanduy mengalir dari Gunung Cakrabuana melewati Ciamis ke Segara Anakan. Di Karangkamulyan sungai ini bertemu Ci Muntur.",
                    "The Ci Tanduy runs from Mount Cakrabuana past Ciamis to the Segara Anakan lagoon. At Karangkamulyan it meets the Ci Muntur."),
                new(id, "Curug dan Lembur Pasir di sini rekaan kami. Maung hidup di hutan Jawa sampai abad ke-20, dan dalam cerita Sunda ia sering menjadi penjaga.",
                    "This waterfall and Lembur Pasir are our invention. Tigers lived in the forests of Java until the 20th century, and in Sundanese stories they are often guardians."),
            }),
            "Karang" => (new Text2("KARANG KAMULYAN", "KARANG KAMULYAN"), new Line[]
            {
                new(id, "Situs Karangkamulyan di Ciamis menyimpan Pangcalikan, Sanghyang Bedil, Panyabungan Hayam, Lambang Peribadatan, dan mata air Cikahuripan. Jaraknya di sini kami rapatkan.",
                    "The site of Karangkamulyan in Ciamis holds the Pangcalikan, Sanghyang Bedil, Panyabungan Hayam, Lambang Peribadatan and the spring Cikahuripan. We moved them closer together."),
                new(id, "Tradisi menghubungkan tempat ini dengan Ciung Wanara. Kisahnya hidup dalam carita pantun. Menjelang Ramadan warga mengganti pagar Pangcalikan dalam upacara Ngikis.",
                    "Tradition links this place to Ciung Wanara, whose tale lives on in carita pantun. Before Ramadan, people renew the fence of the Pangcalikan in a ceremony called Ngikis."),
            }),
            _ => throw new ArgumentException($"No story for landmark '{id}'"),
        };
    }
}
