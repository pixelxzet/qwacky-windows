<p align="center">
  <img src="Assets/qwacky.png" width="120" alt="Ikon Qwacky">
</p>

<h1 align="center">Qwacky untuk Windows</h1>

<p align="center">
  Rumah untuk semua alias <b>@duck.com</b> kamu — buat, kelola, dan kirim
  email langsung dari PC, sambil tetap di atas aplikasi lain.
</p>

<p align="center">
  🇮🇩 <a href="#qwacky-untuk-windows">Indonesia</a> • 🇬🇧 <a href="#english">English</a>
</p>

<p align="center">
  <a href="https://github.com/pixelxzet/qwacky-windows/releases/tag/v1.0"><img src="https://img.shields.io/badge/version-1.0-orange" alt="Versi 1.0"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue" alt="Lisensi MIT"></a>
  <img src="https://img.shields.io/badge/platform-Windows%2010%2F11-green" alt="Windows 10/11">
  <img src="https://img.shields.io/badge/status-unofficial%20client-yellow" alt="Klien tidak resmi">
</p>

> [!IMPORTANT]
> Ini aplikasi **tidak resmi** buatan komunitas — bukan aplikasi resmi DuckDuckGo.

## Tentang

Qwacky adalah aplikasi pendamping untuk
[DuckDuckGo Email Protection](https://duckduckgo.com/email). Dengan alias
`@duck.com`, kamu bisa mendaftar di mana saja tanpa menunjukkan alamat email
aslimu — email yang masuk ke alias diteruskan ke email aslimu, dan aliasnya
bisa kamu matikan kapan pun.

Versi Windows ini dibuat khusus untuk PC. Keunggulannya tombol **Pin**:
jendelanya menyempit seperti HP dan selalu di atas aplikasi lain, jadi saat
mendaftar di browser atau aplikasi apa pun, alias baru tinggal sekali klik
dan langsung tersalin, siap ditempel. Tekan Pin lagi untuk kembali ke
jendela lebar.

Ada juga [Qwacky untuk Android](https://github.com/pixelxzet/qwacky-android) —
berkas cadangannya cocok dua arah, jadi aliasmu bisa pindah antara HP dan PC.

## Fitur

- **Buat alias sekali klik** — alias baru langsung tersalin, siap ditempel
- **Tombol Pin** — jendela ramping selalu di atas aplikasi lain, enak disandingkan di tepi layar
- **Hidupkan / matikan alias** — hentikan email ke satu alias tanpa menghapusnya
- **Cari alias** — menurut alamat, catatan, atau label
- **Kirim email dari alias** — kirim tanpa menunjukkan alamat email aslimu, lengkap dengan riwayatnya
- **Banyak akun** — simpan beberapa akun DuckDuckGo dan pakai bergantian
- **Cadangan & pulihkan** — berkas cadangan cocok dengan Qwacky Android dan ekstensi Qwacky asli
- **Ringkasan penggunaan** — jumlah alias dan grafiknya, dihitung di PC kamu
- **Bahasa Indonesia / English**, tema terang, gelap, atau ikut Windows
- **Periksa pembaruan** — tombol di Pengaturan mengecek versi terbaru ke GitHub

## Buat akun DuckDuckGo

Belum punya akun `@duck.com`? Akun hanya bisa dibuat lewat aplikasi atau
situs resmi DuckDuckGo — Qwacky tidak bisa mendaftarkannya untukmu. Caranya
lewat browser:

1. Buka [duckduckgo.com/email](https://duckduckgo.com/email/)
2. Pilih nama `@duck.com` yang kamu mau, misalnya `namakamu@duck.com`
3. Masukkan alamat email aslimu, lalu verifikasi lewat kode atau tautan yang dikirim ke email itu

Setelah akun jadi, buka Qwacky dan masuk dengan nama penggunamu (cukup
`namakamu`, tanpa `@duck.com`) dan kode 4 kata yang dikirim ke alamat email
aslimu.

## Pasang

Unduh dari
[halaman Release](https://github.com/pixelxzet/qwacky-windows/releases/tag/v1.0),
pilih salah satu — isinya sama persis:

- **`Qwacky-x64.exe`** — pemasang biasa. Qwacky muncul di menu Start dan
  bisa dicopot dari panel program Windows, seperti aplikasi lain. Di awal
  pemasang menanyakan pilihan: **hanya untuk saya** (disarankan, tanpa
  izin administrator, Qwacky hanya muncul di akun Windows kamu) atau
  **untuk semua pengguna di PC ini** (Windows meminta izin administrator,
  semua akun bisa memakainya dari menu Start mereka). Mencopotnya tidak
  menghapus data akunmu kecuali kamu memilih menghapusnya, dan data tiap
  pengguna tetap terpisah di akun masing-masing.
- **`Qwacky-Portabel-x64.exe`** — satu berkas, tinggal klik, tanpa
  dipasang. Enak disimpan di folder mana pun atau dibawa di flashdisk.

Memasang versi baru menimpa versi lama — akun dan aliasmu tetap utuh.
Butuh Windows 10 atau 11 (64-bit). Tidak perlu memasang apa pun lagi.

> [!TIP]
> **Kalau layar biru SmartScreen muncul** ("Windows protected your PC"): itu
> wajar untuk aplikasi dari luar Microsoft Store yang belum ditandatangani
> berbayar. Klik **More info**, lalu **Run anyway**. Unduhlah hanya dari
> halaman Release di atas supaya kamu yakin berkasnya asli. Keputusan akhir
> tetap di tanganmu.

## Privasi

- Aplikasi hanya berbicara ke DuckDuckGo (`quack.duckduckgo.com`) untuk aliasmu, dan ke GitHub hanya saat kamu menekan **Periksa pembaruan**
- Semua data tersimpan di PC kamu — tanpa peladen, tanpa analitik, tanpa pelacakan
- Kunci masuk tersimpan terenkripsi di brankas Windows (DPAPI, terikat akun Windows kamu)
- Keluar akun hanya melepas kunci sesi — riwayat, catatan, dan label tetap tersimpan dan kembali saat kamu masuk lagi

## Pengembangan

Dibangun dengan .NET + Avalonia, bisa dibangun dari Linux maupun Windows.
Butuh **.NET SDK**, lalu:

```bash
git clone https://github.com/pixelxzet/qwacky-windows.git
cd qwacky-windows
./bangun-rilis.sh
```

Hasilnya dua berkas di folder `rilis/`: `Qwacky-Portabel-x64.exe` dan
`Qwacky-x64.exe`. Uji logikanya (tanpa jaringan, tanpa akun siapa pun):

```bash
dotnet run --project UjiLogika -c Release
```

## Kredit & lisensi

Versi Windows ini dikembangkan oleh **pixelxzet**, berdasarkan proyek
sumber terbuka **Qwacky** karya **Lanshuns**
(<https://github.com/Lanshuns/Qwacky>), berlisensi MIT (lihat `LICENSE`).

Bantu proyek ini: beri ⭐ pada repositori, atau laporkan masalah dan usulan
lewat [Issues](https://github.com/pixelxzet/qwacky-windows/issues).

---
---

<a id="english"></a>

<h1 align="center">Qwacky for Windows</h1>

<p align="center">
  A home for all your <b>@duck.com</b> aliases — create, manage, and send
  email right from your PC, staying on top of other apps.
</p>

<p align="center">
  🇮🇩 <a href="#qwacky-untuk-windows">Indonesia</a> • 🇬🇧 <a href="#english">English</a>
</p>

> [!IMPORTANT]
> This is an **unofficial** community app — not an official DuckDuckGo app.

## About

Qwacky is a companion app for
[DuckDuckGo Email Protection](https://duckduckgo.com/email). With
`@duck.com` aliases you can sign up anywhere without showing your real
email address — mail sent to an alias is forwarded to your real inbox, and
you can switch an alias off at any time.

This Windows version is made for the PC. Its highlight is the **Pin**
button: the window shrinks to phone size and stays on top of other apps,
so while signing up in a browser or any other app, a new alias is one
click away and copied automatically, ready to paste. Press Pin again to
return to the wide window.

There is also [Qwacky for Android](https://github.com/pixelxzet/qwacky-android) —
backup files work both ways, so your aliases can move between phone and PC.

## Features

- **Create an alias in one click** — the new alias is copied automatically, ready to paste
- **Pin button** — a narrow window that stays on top of other apps, handy parked at the edge of the screen
- **Switch aliases on/off** — stop mail to an alias without deleting it
- **Search aliases** — by address, note, or label
- **Send email from an alias** — send without showing your real address, with history
- **Multiple accounts** — keep several DuckDuckGo accounts and switch between them
- **Backup & restore** — backup files compatible with Qwacky Android and the original Qwacky extension
- **Usage summary** — alias counts and a chart, computed on your PC
- **Indonesian / English**, light, dark, or follow-Windows theme
- **Check for updates** — a button in Settings checks GitHub for the newest version

## Create a DuckDuckGo account

No `@duck.com` account yet? Accounts can only be created through the
official DuckDuckGo app or website — Qwacky cannot register one for you.
In a browser:

1. Open [duckduckgo.com/email](https://duckduckgo.com/email/)
2. Choose the `@duck.com` name you want, for example `yourname@duck.com`
3. Enter your real email address and verify it with the code or link sent there

Once your account exists, open Qwacky and sign in with your username (just
`yourname`, without `@duck.com`) and the 4-word code sent to your real
email address.

## Install

Download from the
[Release page](https://github.com/pixelxzet/qwacky-windows/releases/tag/v1.0)
and pick either one — the app inside is exactly the same:

- **`Qwacky-x64.exe`** — a regular installer. Qwacky appears in the
  Start menu and can be removed from the Windows programs panel, like any
  other app. The installer first asks: **just for me** (recommended, no
  administrator permission, Qwacky only appears in your Windows account)
  or **for all users on this PC** (Windows asks for administrator
  permission, every account can use it from their Start menu). Removing
  it does not delete your account data unless you choose to, and each
  user's data stays separate in their own account.
- **`Qwacky-Portabel-x64.exe`** — one file, just click, nothing
  installed. Handy in any folder or on a flash drive.

Installing a new version overwrites the old one — your account and aliases
stay intact. Requires 64-bit Windows 10 or 11. Nothing else to install.

> [!TIP]
> **If the blue SmartScreen appears** ("Windows protected your PC"): that
> is normal for apps from outside the Microsoft Store that are not yet
> signed with a paid certificate. Click **More info**, then **Run
> anyway**. Download only from the Release page above so you know the file
> is genuine. The final decision is yours.

## Privacy

- The app only talks to DuckDuckGo (`quack.duckduckgo.com`) for your aliases, and to GitHub only when you press **Check for updates**
- All data stays on your PC — no server, no analytics, no tracking
- Sign-in keys are stored encrypted in the Windows vault (DPAPI, tied to your Windows account)
- Signing out only removes the session keys — history, notes, and labels stay and return when you sign in again

## Development

Built with .NET + Avalonia, buildable from Linux or Windows. You need the
**.NET SDK**, then:

```bash
git clone https://github.com/pixelxzet/qwacky-windows.git
cd qwacky-windows
./bangun-rilis.sh
```

This produces both files in the `rilis/` folder:
`Qwacky-Portabel-x64.exe` and `Qwacky-x64.exe`. Logic tests (no network,
no one's account):

```bash
dotnet run --project UjiLogika -c Release
```

## Credits & license

This Windows version is developed by **pixelxzet**, based on the
open-source **Qwacky** project by **Lanshuns**
(<https://github.com/Lanshuns/Qwacky>), MIT licensed (see `LICENSE`).

Help this project: star ⭐ the repository, or report problems and ideas
via [Issues](https://github.com/pixelxzet/qwacky-windows/issues).
