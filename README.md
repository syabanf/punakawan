# Punakawan the Game

RPG laga di peramban tentang Kawali, ibu kota Kerajaan Sunda Galuh, sekitar tahun 1371. Kabut mencuri ingatan warga. Petruk mengumpulkan batu akik, mengasahnya menjadi senjata, dan mengembalikan ingatan itu tempat demi tempat.

## Main di komputer sendiri

```bash
python3 serve_web.py
```

Buka http://localhost:8377 lalu klik layar sekali supaya mouse terkunci. Berkas `Build/Web` tidak bisa dibuka dengan klik dua kali karena peramban menolak memuatnya dari disk.

Untuk memasangnya di internet, unggah isi `Build/Web` ke hosting statis yang memakai HTTPS. Atur `Content-Encoding: br` untuk berkas `.unityweb` jika hosting mengizinkan. Tanpa itu permainan tetap jalan, hanya mulai lebih lambat.

### HP sebagai kontroler

1. Buka permainannya di komputer, dari https://syabanf.github.io/punakawan/ atau lewat `python3 serve_web.py`. HP dan komputer harus di jaringan yang sama.
2. Pilih "Kontroler HP" di layar judul atau menu jeda. Permainan menampilkan kode QR, alamat, dan kode 4 angka.
3. Pindai QR dengan kamera HP, atau buka alamatnya dan ketik kodenya. HP yang membuka alamat permainan otomatis masuk ke halaman kontroler.

Geser jempol kiri untuk jalan, dorong melewati lingkaran untuk lari. Geser jempol kanan di mana saja untuk memutar kamera. "Panah" tetap membidik sampai diketuk lagi. Tombol di HP berganti sendiri untuk menu, dialog, dan Mode Arcade. Kalau HP terputus, permainan masuk ke jeda dan HP mencoba menyambung lagi.

Lewat `serve_web.py`, server itu sendiri yang meneruskan tombol. macOS bisa bertanya apakah Python boleh menerima sambungan masuk. HP tidak bisa tersambung sebelum itu diizinkan.

Di hosting statis seperti GitHub Pages, HP dan komputer tersambung langsung lewat WebRTC. Server publik PeerJS (`0.peerjs.com`) mempertemukan keduanya dan melihat kode serta alamat IP mereka. Kalau server itu mati, permainannya tetap jalan tanpa kontroler HP. Kodenya ada di `Assets/WebGLTemplates/Akik/pasang.js`.

### Kontrol tangan di depan kamera

Mode Arcade bisa dimainkan dengan kedua tangan, tanpa alat tambahan. Pilih "Kontrol tangan" di layar judul, nyalakan kamera, lalu angkat kedua telapak terbuka setinggi dada sampai garis emas penuh. Posisi itu menjadi titik tengah.

| Gestur | Aksi |
| --- | --- |
| Geser tangan kiri | Terbang ke arah itu |
| Kiri mengepal | Terbang cepat |
| Dua tangan naik / turun | Naik / turun |
| Geser tangan kanan | Pindah sasaran |
| Kanan mengepal | Sinar, pukul bila dekat |
| Kanan mencubit | Percik, tendang bila dekat |
| Kanan dua jari | Melesat |
| Kanan tiga jari | Minum cai jahe |
| Dua telapak didekatkan | Perisai |
| Dua kepalan didekatkan | Hantam Bumi |

Permainan mengunci musuh sendiri, dan kerusakan yang diterima Petruk turun menjadi 60 persen. Di menu, tangan kiri memilih dan kepalan kanan menekan. Kamera hanya bekerja lewat HTTPS atau `localhost`.

MediaPipe Hand Landmarker mengolah gambar kamera di dalam browser, dan gambarnya tidak dikirim ke mana pun. Pustaka itu aslinya melaporkan data pemakaian ke Google. `tangan/pekerja.js` menolak semua permintaan ke luar situs, jadi laporan itu tidak terkirim. Pembaca gesturnya ada di `Assets/WebGLTemplates/Akik/tangan.js`.

## Alur cerita

Bab pertama berlangsung di kampung, dayeuh Kawali, keraton Surawisesa, rimba barat, Gua Akik, Candi Cangkuang, dan Astana Gede. Setelah Sang Kabut Lupa kalah, gerbang timur terbuka dan bab kedua dimulai:

- Lembur Pasir, kampung berteras di lereng. Ambu Rukmi menenun nama anaknya yang ikut ke Bubat.
- Ci Tanduy, dengan sasak bambu dan curug yang dijaga maung kerasukan.
- Karang Kamulyan, tempat Aki Balangan merawat batu-batu tua dan kisah Ciung Wanara.
- Kawah di ujung timur, tempat Senapati Tanpa Nama menunggu.

Simpanan lama yang sudah tamat berlanjut ke bab kedua.

## Tombol

| Tombol | Guna |
|---|---|
| WASD, Shift | Jalan, lari bebas (memanjat dan melompati rintangan otomatis) |
| Spasi | Lompat, panjat tembok |
| Klik kiri | Rangkaian senjata (jotosan cepat dengan cincin) |
| Klik kanan | Rangkaian tendangan, pukulan berat |
| Tahan klik kiri | Himpun tenaga, lepas untuk mengguncang tanah |
| Klik kiri di udara | Terkam dari atas |
| Klik kiri saat lari, atau sesaat setelah menghindar | Terjang, sabetan balasan |
| Tahan klik kanan, lalu klik kiri | Bidik, lepas panah |
| Q, E | Tangkis saat tanda emas muncul, menghindar. Tanda merah berhuruf E tidak bisa ditangkis |
| T atau klik tengah | Kunci musuh. Gerakkan mouse ke samping untuk pindah sasaran |
| C, G | Mengendap, bersiul saat mengendap |
| F | Sirep dari belakang, bicara, sinkronkan, lompat dari ketinggian, kuliti buruan, memancing |
| R, V | Jurus batu akik, Mata Batin |
| 1 sampai 4 | Ganti senjata |
| H, Tab, B | Minum cai jahe (lalu makan bekal kalau habis), asah batu, ganti busana |
| L, Esc | Ganti bahasa, jeda |

## Berburu dan memancing

Rusa dan mencek merumput di huma seberang sungai dan di rimba. Keduanya kabur kalau melihat Petruk, mendengar langkah lari, siulan, atau panah yang meleset. Mengendap dan alang-alang membantu. Panah ke dada bagian depan berdaya dua kali lipat. Bagong menyeruduk kalau didekati atau terluka, jadi siapkan tombol E. Meri berenang di sungai, talaga, dan situ. Busur baru didapat setelah tugas ketiga; sebelum itu buruan harus didekati dengan senjata tangan.

Titik memancing ada lima: dermaga kampung dan leuwi di Ci Muntur, dermaga talaga di rimba, dermaga Situ Cangkuang, dan tepi Ci Tanduy dekat sasak. Tekan F untuk melempar kail. Klik kiri saat kukumbul tenggelam, lalu tahan untuk menarik dan lepas saat ikan melawan. Tali putus kalau tegangannya penuh, dan kail lepas kalau terlalu lama kendur. Permainan mencatat ikan terpanjang dari tiap jenis.

Nyai Entin di pasar menukar semua daging, kulit, dan ikan dengan serpihan akik.

## Mode Arcade: mode terbang

Pilih "Mode Arcade" di layar judul. Batu mengangkat Petruk ke udara dalam zirah wayang, dan perangnya berpindah tiga kali:

1. **Kawali**, cerah menjelang petang: kawanan kalong kabut, pasukan jurig dan dukun di darat, lalu tiga pasak kabut berupa obelisk batu di tanah lapang yang harus diputus.
2. **Gunung Sawal**, berkabut: kesatria kabut berwujud Hanoman di atas rimba, lalu Raja Kalong.
3. **Segara Kidul**, badai petir: kesatria merah berwujud Gatotkaca di antara tihang karang, lalu Naga Segara Kidul.

Gelang cahaya menunjukkan jalan dari satu tempat ke tempat berikutnya. Setiap gelang yang ditembus memberi skor, tenaga, dan dorongan. Laut dan lereng Gunung Sawal hanya terjangkau di mode ini.

Kabut meniru tokoh wayang. Jurig Kabut berwujud Hanoman, Jurig Buta berwujud Batara Kala, Jurig Dukun berwujud Rahwana, dan Dalem Kabut berwujud Rahwana dengan praba. Keempatnya juga muncul di cerita.

Dari dekat, tahan klik kiri untuk merangkai jotos kanan, jotos kiri, dan godam, atau tekan klik kanan untuk tendangan tumit. Dari jauh, klik kiri menembakkan sinar dan klik kanan menebar percik. Perisai mementalkan serudukan musuh sampai mereka oleng, dan menyerap petir menjadi tenaga. Petruk punya tiga nyawa, dan satu nyawa kembali di tiap perpindahan. Musuh yang jatuh beruntun dalam lima detik menaikkan pengali skor sampai lima kali. Permainan menyimpan skor terbaik terpisah dari simpanan cerita, jadi mode ini tidak mengubah cerita yang sedang berjalan.

| Tombol | Guna |
|---|---|
| WASD, mouse | Terbang ke arah pandang, membidik |
| Spasi, C | Naik, turun |
| Shift | Terbang cepat |
| Tahan klik kiri | Sinar akik, atau rangkaian pukulan bila musuh dekat |
| Klik kanan | Lima percik yang mengejar musuh, atau tendangan tumit bila dekat |
| T atau klik tengah | Kunci musuh sampai 130 meter |
| Q | Perisai, memantulkan peluru kabut |
| E | Melesat, kebal sekejap |
| R | Hantam Bumi ke tempat yang dibidik |
| H, Esc | Minum cai jahe, jeda |

Di gamepad, A naik dan LT turun.

## Cuaca

Di mode cerita cuaca berganti sendiri. Di Mode Arcade setiap babak punya cuacanya.

| Cuaca | Pengaruh |
|---|---|
| Kabut | Pandangan musuh memendek sampai 45% |
| Hujan | Langkah dan siulan sulit terdengar, ikan lebih cepat menyambar |
| Badai petir | Angin membelokkan panah dan mendorong Petruk saat terbang. Petir menyambar lingkaran yang ditandai dan melukai siapa pun di dalamnya, termasuk musuh |

## Mana sejarah, mana rekaan

Yang bersandar pada sumber:

- Keraton Surawisesa, parit, dan nama Prabu Raja Wastu tertulis di [prasasti Kawali](https://en.wikipedia.org/wiki/Astana_Gede_inscriptions).
- Peristiwa Bubat tahun 1357, perwalian Bunisora, dan naik takhta tahun 1371 mengikuti riwayat [Niskala Wastu Kancana](https://en.wikipedia.org/wiki/Niskala_Wastu_Kancana).
- [Candi Cangkuang](https://en.wikipedia.org/wiki/Cangkuang) berukuran 4,5 x 4,5 x 8,5 meter, dan model di permainan mengikuti tinggi itu.
- [Siksa Kandang Karesian](https://www.detik.com/jabar/budaya/d-7966530/apa-itu-kujang-ini-sejarah-fungsi-dan-maknanya) (1518) mencatat kujang sebagai senjata petani, sedangkan pedang, golok, dan keris milik raja.
- [Kampung Naga](https://en.wikipedia.org/wiki/Kampung_Naga) punya hutan keramat, dan [Gunung Sawal](https://id.wikipedia.org/wiki/Suaka_Margasatwa_Gunung_Sawal) berada di Ciamis, dekat Kawali.
- [Situs Karangkamulyan](https://www.detik.com/jabar/budaya/d-5988774/menelisik-situs-karangkamulyan-di-ciamis-yang-punya-air-ajaib) di Ciamis berada di pertemuan Ci Tanduy dan Ci Muntur. Pangcalikan, Sanghyang Bedil, Panyabungan Hayam, Lambang Peribadatan, dan Cikahuripan adalah nama tempat di sana. Warga mengganti pagar Pangcalikan dalam [upacara Ngikis](https://www.detik.com/jabar/budaya/d-6622402/tradisi-ngikis-di-situs-pangcalikan-karangkamulyan-jelang-ramadan).
- [Ciung Wanara](https://en.wikipedia.org/wiki/Ciung_Wanara) hidup dalam carita pantun. Kami menceritakannya sebagai legenda.
- Pitar, perwira yang berpura-pura mati di Bubat lalu pulang membawa kabar, dan Patih Anepaken adalah tokoh [Kidung Sunda](https://en.wikipedia.org/wiki/Kidung_Sunda). Naskah itu ditulis jauh setelah 1357 dan berasal dari Bali, jadi belum tentu mereka pernah ada.

Yang kami karang:

- Kehadiran Petruk di Kawali. Petruk punakawan dari dunia wayang, dan tidak ada sumber yang mengaitkannya dengan Galuh.
- Ki Wira, Empu Sarga, para jurig, kekuatan batu akik, Gua Akik, dan Leuweung Larangan di peta.
- Seluruh Mode Arcade: penerbangan Petruk, kalong kabut, Raja Kalong, pasak kabut, kesatria kabut, dan Naga Segara Kidul. Zirah Petruk di mode ini mengikuti busana wayang, bukan busana prajurit Galuh.
- Seluruh nasib Pitar sesudah pulang, Ambu Rukmi, Wirada, Aki Balangan, dan kabut di kawah.
- Lembur Pasir, curug, dan kawah di peta. Jarak antartempat di Karang Kamulyan kami rapatkan, dan ukuran serta susunan batunya perkiraan.
- Denah kota dan tiga halaman istana. Peta dipadatkan, dan Candi Cangkuang dipindah dari Garut ke dekat Kawali.
- Detail busana dan pemakaian busur. Kami tidak menemukan sumber yang merincinya untuk Kawali.
- Ukuran prasasti 1,5 meter adalah perkiraan.
- Alur Ci Muntur di peta, talaga di rimba, serta tempat hidup hewan dan ikannya.

Beberapa model memakai bentuk pengganti: rumah panggung dari Filipina, joglo Jawa untuk Surawisesa, Baruga Sulawesi Tengah untuk balai prajurit, gerbang, balai, dan arca bergaya Majapahit untuk istana, menara kayu Eropa untuk menara jaga, candi apit untuk Cangkuang, lapak pasar bergaya Eropa, ikan mas untuk kancra, bebek mallard untuk meri, pendekar Melayu Hang Tuah untuk Pitar, harimau model umum untuk maung, serta rusa gaya kartun untuk rusa dan mencek. Pembuat setiap model ada di [CREDITS.md](CREDITS.md).

## Membangun ulang

Proyek memakai Unity 6000.7.0f1 dengan modul Web dan Blender 5.3. Di Unity, jalankan menu `Akik` berurutan: `1 Rebuild assets`, `2 Rebuild world`, `3 Build for the web`. Skrip di `BlenderSource` mengolah model unduhan menjadi FBX di `Assets/Game/Models`. Berkas unduhan aslinya tidak disimpan di proyek ini.

Langit tidak memakai foto. `Atmosfer.cs` menghitung hamburan cahaya di udara dan awan volumetrik saat gim berjalan, lalu air, kabut, dan pantulan membaca hasilnya. `Rona.cs` menyimpan color grading tiap suasana: tanah yang lupa, tanah yang ingat, senja Mode Arcade, mendung, dan gua. Foto permukaan yang tidak punya peta relief atau kehalusan mendapatkannya dari `Relief.cs` saat menu `1 Rebuild assets` dijalankan.

Repositori ini tidak memuat `Build/Web`, hasil build sekitar 86 MB. Buat dengan menu `Akik/3 Build for the web` sebelum menjalankan `serve_web.py`.

Bot penguji memainkan cerita dari langkah mana pun lewat `Akik.EditorTools.PlayThrough.Begin(langkah)` saat Play mode, dan mencatat hasilnya di `Logs/playthrough.txt`. `PlayThrough.BeginWild()` menguji kelima titik memancing dan keempat jenis buruan. `PlayThrough.BeginSiege()` memainkan Mode Arcade sampai menang atau kalah.
