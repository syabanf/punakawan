# Prompt visual gim Unity URP

Kamu mengerjakan visual sebuah gim Unity: cahaya, bayangan, material, langit, awan, lingkungan, air, cuaca, warna, karakter, dan efek. Kerjakan semua bagian di bawah secara berurutan sampai selesai.

## 0. Isian proyek

| Isian | Nilai |
|---|---|
| Folder proyek | `[path]` |
| Versi Unity dan URP | `[misalnya Unity 6, URP 17]` |
| Target | `[WebGL / PC / HP]` |
| Perangkat ukur dan fps minimal | `[perangkat]`, `[60]` fps |
| Batas ukuran unduhan | `[90]` MB |
| Tempat dan zaman | `[misalnya desa di kaki gunung, abad ke-14]` |
| Suasana utama | `[misalnya hangat, lembap, berkabut tipis]` |
| Referensi gambar | `[lampirkan 2 sampai 5 gambar]` |

Isi yang kosong boleh kamu tebak dari proyek. Tulis tebakanmu sebelum mulai.

## 1. Aturan

- Jangan ubah gameplay, kontrol, cerita, atau antarmuka.
- 1 unit = 1 meter. Pintu 2 m, orang 1.7 m, pohon besar 15 sampai 30 m.
- Pakai aset CC0 atau CC BY. Catat nama, pembuat, lisensi, dan tautannya di `CREDITS.md`.
- Baca dulu shader, material, dan pengaturan yang sudah ada. Ganti hanya yang kurang.
- Semua shader buatan sendiri memakai fungsi langit dan udara yang sama dari satu file HLSL.
- Tanya saya hanya sebelum membeli sesuatu, menghapus file milik saya, atau menerbitkan build.

## 2. Persiapan

1. Pasang kamera uji di posisi tetap: pemandangan jauh, tengah permukiman, tepi air, dalam gua atau ruangan, dan close-up karakter.
2. Ambil screenshot "sebelum" dari semua kamera itu.
3. Catat fps, ukuran build, dan galat konsol di build target.

**Selesai jika:** ada satu set gambar dan angka awal sebagai pembanding.

## 3. Pengaturan render

Buat dua tingkat kualitas dengan tampilan yang sama. Angka ini titik awal, sesuaikan dengan hasil ukur.

| Pengaturan | Web / HP | PC |
|---|---|---|
| Color space | Linear | Linear |
| HDR | aktif | aktif |
| Render scale | 0.9 | 1 |
| MSAA | mati | 4x |
| Shadow map matahari | 2048 | 4096 |
| Cascade | 3 | 4 |
| Jarak bayangan | 105 m | 130 m |
| Soft shadow | Low | Medium |
| SSAO | setengah resolusi | resolusi penuh |

## 4. Cahaya

- Satu directional light sebagai matahari.
- Siang: tinggi 26 derajat, intensitas sekitar 3.2, putih hangat.
- Senja: tinggi 9 derajat, jingga kemerahan.
- Ambient tiga warna (langit, cakrawala, tanah). Sisi teduh kebiruan dan detailnya masih terbaca.
- Pantulan berasal dari cubemap langit gim, diperbarui saat langit berubah. Ukuran 64 px dengan mipmap cukup untuk pantulan kasar.
- Di gua atau ruangan: matikan matahari, turunkan pantulan sampai 10 persen, pakai obor atau lampu sebagai sumber cahaya.

**Selesai jika:** wajah karakter terbaca saat membelakangi matahari, dan tidak ada area luar yang hitam pekat.

## 5. Shadow

- Bayangan menempel di kaki dan pangkal benda. Atur depth bias dan normal bias sampai tidak ada celah atau garis-garis.
- Tidak ada kedip atau garis batas cascade saat kamera berjalan dan berputar.
- Kekuatan bayangan 0.97 saat cerah dan turun ke 0.62 saat mendung.
- SSAO: radius 0.55 m, intensitas 1.5. Gelapnya terlihat di bawah atap, sudut dinding, dan pangkal pohon.
- Bayangan awan bergerak di tanah memakai light cookie yang digeser oleh angin.
- Matikan bayangan untuk rumput, partikel, dan pohon versi kartu di kejauhan.

**Selesai jika:** tiga screenshot (kaki karakter, bawah rumah, hutan) bersih dari celah, garis, dan kotak-kotak.

## 6. Material PBR

- Setiap permukaan punya albedo, normal, smoothness, dan ambient occlusion.
- Tanah, batu, dan tembok: hasil scan Poly Haven 2K beserta peta ARM (AO, roughness, metallic).
- Benda lain yang hanya punya foto: turunkan normal map 512 px dan gloss map 256 px dari fotonya.
- Jangan simpan smoothness di alpha tekstur daun. Alpha itu dipakai untuk memotong bentuk daun.
- Setel normal map sebagai data Linear, bukan sRGB. Aktifkan mipmap, dan anisotropic 12 untuk tanah.
- Tebing memakai triplanar supaya tekstur tidak melar.
- Samarkan pengulangan tekstur dengan variasi warna skala besar dan campuran dua lapis tanah.

| Permukaan | Smoothness awal |
|---|---|
| Tanah kering, jerami | 0.05 sampai 0.15 |
| Kayu tua, bambu | 0.15 sampai 0.35 |
| Batu | 0.1 sampai 0.3 |
| Kulit manusia | 0.35 sampai 0.5 |
| Logam terawat | 0.6 sampai 0.85 |
| Tanah basah | 0.6 sampai 0.8 |

**Selesai jika:** kayu, batu, kain, dan logam bisa dibedakan dari pantulannya saat warna albedo dibuat abu-abu.

## 7. Hamburan atmosfer

- Ganti skybox foto dengan langit hasil hitungan: hamburan Rayleigh dan Mie, serta serapan ozon.
- Simpan hasilnya di tekstur 256x128 half-float. Hitung ulang hanya saat matahari bergerak.
- Perspektif udara: benda jauh menerima warna langit di arahnya. Gunung jauh membiru, dan sisi yang searah matahari lebih terang.
- Kabut tanah menipis menurut ketinggian dan bergeser perlahan.
- Berkas cahaya: 9 langkah sampai 42 m, dipotong oleh shadow map, terlihat saat kamera menghadap matahari.
- Kerjakan udara dalam satu fullscreen pass sebelum objek transparan. Air, partikel, dan efek transparan menghitung udaranya sendiri dengan fungsi yang sama.
- Matikan `RenderSettings.fog`.

**Selesai jika:** langit, gunung, dan laut menyatu di cakrawala tanpa garis, saat siang, senja, dan hujan.

## 8. Awan volumetrik

- Ray marching pada lapisan setinggi 1.4 sampai 3.7 km, 56 langkah, ditambah 4 langkah ke arah matahari untuk bayangan di dalam awan.
- Noise 3D 64x64x64: Perlin-Worley untuk bentuk, Worley untuk menggerogoti tepi.
- Dasar awan rata dan puncaknya bergumpal. Bagian bawah gelap, tepi dekat matahari terang.
- Gambar ke peta kubah langit 1024x1024, 1/16 bagian per frame. Pakai tiga render texture bergantian dan crossfade supaya gerakannya halus.
- Acak titik awal tiap sinar dengan noise, lalu haluskan butirannya saat peta dibaca.
- Parameter: tutupan (0.55 cerah, 0.97 mendung), kegelapan, dan arah angin.
- Awan ikut terlihat di pantulan air.

**Selesai jika:** awan tidak berbintik, tidak meloncat antarpembaruan, dan biaya fps-nya kamu laporkan.

## 9. Lingkungan

- Tiga lapis di setiap pemandangan: dekat (rumput, kerikil, daun jatuh), tengah (pohon, bangunan, pagar), jauh (garis hutan, gunung).
- Tanaman tumbuh berkelompok. Acak ukuran 0.8 sampai 1.25, rotasi, dan warnanya.
- Beri tanda kehidupan: jalan yang terinjak, asap dapur, jemuran, tumpukan kayu, perahu tertambat.
- Tanah berubah menurut tempat: lumpur dekat air, pasir di pantai, akar dan daun di hutan, batu di lereng.
- Pohon jauh berganti menjadi kartu gambar lewat `LODGroup`. Aktifkan GPU instancing.
- Tanaman bergoyang mengikuti arah dan kekuatan angin yang sama dengan awan dan hujan.

Periksa dengan raycast atau skrip:

- tidak ada benda melayang atau tenggelam di tanah
- tidak ada dinding atau atap yang bolong dari sisi mana pun
- tidak ada benda yang menembus atap atau menutup jalan

**Selesai jika:** pemeriksaan melaporkan nol temuan, dan pohon tidak tampak berganti mendadak saat didekati.

## 10. Air

- Warna mengikuti kedalaman: dangkal bening, dalam gelap.
- Buih di tepi, di sekitar batu, dan di puncak ombak.
- Pantulan langit dan awan lebih kuat pada sudut pandang rendah (Fresnel).
- Sungai mengalir mengikuti alurnya. Laut punya ombak yang pecah di karang dan pantai.
- Air terjun punya uap di dasarnya.
- Hujan membuat riak. Senja dan mendung mengubah warna air.

**Selesai jika:** tepi air tidak berupa garis tajam, dan warna air cocok dengan langit di semua cuaca.

## 11. Cuaca

Satu komponen menyimpan nilai hujan, kabut, badai, angin, dan kilat (0 sampai 1). Semua sistem lain membaca dari sana.

| Cuaca | Hujan | Kabut | Badai |
|---|---|---|---|
| Cerah | 0 | 0 | 0 |
| Kabut | 0 | 1 | 0 |
| Hujan | 0.75 | 0.2 | 0 |
| Badai | 1 | 0 | 1 |

- Nilai berpindah halus selama sekitar 9 detik. Benda mengering jauh lebih lambat daripada saat menjadi basah.
- Awan menutup lebih dulu, baru cahaya meredup.
- Matahari turun sampai 22 persen saat gelap penuh.
- Permukaan basah lebih gelap dan lebih mengilap.
- Hujan berhenti di bawah atap dan di dalam gua. Posisi hujan mengikuti kamera dan miring oleh angin.
- Kabut dan hujan juga menutup langit, supaya tidak ada langit biru di belakang gunung yang berkabut.
- Kilat menerangi pemandangan kurang dari setengah detik. Suara gunturnya menyusul menurut jarak.

**Selesai jika:** peralihan dari cerah ke badai dan kembali ke cerah tidak punya loncatan warna.

## 12. Color grading

Tonemapping ACES, bloom threshold 1.1, vignette 0.23. Campur profil ini lewat URP Volume, dengan peralihan 4 detik untuk perubahan cerita dan mengikuti nilai cuaca untuk mendung.

| Profil | Exposure | Kontras | Saturasi | Suhu | Bloom | Bayangan / highlight |
|---|---|---|---|---|---|---|
| Pucat | 0.45 | 8 | -22 | -8 | 0.3 | ungu / netral |
| Cerah | 0.6 | 15 | 8 | 5 | 0.35 | teal / emas |
| Senja | 0.5 | 20 | 12 | 10 | 0.55 | biru / jingga |
| Mendung | 0.35 | 10 | -24 | -14 | 0.3 | baja / netral |
| Gua | 0.35 | 24 | 10 | -4 | 0.7 | hijau biru / hangat |

**Selesai jika:** warna kulit wajar di profil cerah, dan detail masih ada di area paling terang serta paling gelap.

## 13. Karakter

- Tekstur badan 2K untuk karakter utama, 1K untuk tokoh lain.
- Normal map memperlihatkan pori, kerut, jahitan, dan lipatan kain.
- Kulit, kain, rambut, dan logam punya smoothness berbeda. Mata punya kilau kecil.
- Rim light tipis memisahkan karakter dari latar tanpa garis putih.
- Napas, kedipan, dan gerak kecil saat diam. Kain dan rambut mengikuti gerakan.
- Kaki menapak mengikuti kemiringan tanah dan tidak meluncur saat berjalan.
- Badan miring saat berbelok, dengan percepatan dan perlambatan.

**Selesai jika:** close-up wajah, badan, tangan, dan kaki dari empat arah bersih dari lubang, tembusan kain, dan wajah miring.

## 14. Efek

- Suasana: debu di cahaya, daun jatuh, asap, burung jauh, kunang-kunang saat gelap.
- Hantaman: kilatan pendek, percikan, debu tanah, dan guncangan kamera di bawah 0.3 detik.
- Bentuk efek dibangun dari beberapa lapis: inti terang, tepi berwarna, lalu asap. Hindari tabung cahaya polos.
- Partikel memudar saat menyentuh tanah (soft particles) dan ikut terkena kabut.
- Hujan maksimal 1600 partikel. Efek lain memakai ulang objek dari pool.

**Selesai jika:** tidak ada tepi kotak pada partikel, dan fps saat pertarungan ramai tetap memenuhi target.

## 15. Optimasi

1. Ukur di build target. Angka dari Editor tidak dihitung.
2. Daftarkan 20 aset terbesar, lalu kecilkan yang perbedaannya tidak terlihat dari jarak main.
3. Kompres tekstur web dengan DXT5 Crunched atau yang setara. HP memakai ASTC.
4. Kurangi varian shader dan benda yang menjatuhkan bayangan sebelum menurunkan resolusi.
5. Kalau fps kurang, turunkan berurutan: SSAO, render scale, jarak bayangan, langkah awan.

## 16. Pemeriksaan akhir

Ambil screenshot dari kamera uji yang sama untuk siang, sisi matahari, senja, kabut, hujan, badai, gua, dan close-up karakter. Beri nilai 1 sampai 5:

| Aspek | Nilai 4 berarti |
|---|---|
| Cahaya | arah dan waktu hari langsung terbaca |
| Bayangan | menempel, lembut, tanpa cacat |
| Material | jenis bahan bisa dikenali dari jauh |
| Kedalaman | tiga lapis jarak terpisah jelas |
| Warna | satu suasana, kulit tetap wajar |
| Kepadatan | tidak ada area kosong yang tidak disengaja |

Perbaiki semua yang di bawah 4, lalu nilai ulang. Setelah itu:

- mainkan gim dari awal sampai titik yang bisa dicapai, dan pastikan tidak ada galat baru
- tes di browser atau perangkat target

## 17. Laporan

Tulis laporan singkat berisi:

- perubahan per bagian, dengan gambar sebelum dan sesudah
- tabel fps dan ukuran build sebelum dan sesudah
- aset baru beserta lisensinya
- masalah yang tersisa dan hal yang belum dites

## Prompt lanjutan

Memperbaiki satu masalah:

```text
Di [lokasi], [benda] terlihat [masalah]. Seharusnya [hasil yang diinginkan].
Screenshot terlampir. Cari penyebabnya, perbaiki, lalu tunjukkan gambar dari sudut yang sama.
```

Mengulang satu bagian:

```text
Ulangi bagian [nomor] di PROMPT-VISUAL.md. Yang kurang: [masalah].
Bagian lain jangan berubah. Laporkan fps sebelum dan sesudah.
```

Menambah suasana baru:

```text
Tambahkan suasana [pagi / malam / kemarau] ke cahaya, langit, awan, air, dan color grading.
Pakai sistem yang sudah ada. Tunjukkan peralihannya dari suasana cerah dalam 5 gambar.
```
