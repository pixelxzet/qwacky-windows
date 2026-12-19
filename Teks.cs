namespace Qwacky;

/// <summary>
/// Semua tulisan yang dilihat pengguna, dwibahasa Indonesia/English
/// seperti Qwacky Android. Bahasa diganti langsung di tempat dari
/// Pengaturan; mengganti bahasa hanya menggambar ulang tulisan dan
/// tidak pernah menyentuh sesi (lihat Sesi.PunyaKunci).
/// Istilah: "alias" untuk item @duck.com, "alamat email" untuk email asli.
/// </summary>
public static class Teks
{
    public static bool Inggris { get; set; }

    /// <summary>Pilih tulisan menurut bahasa aktif.</summary>
    public static string T(string id, string en) => Inggris ? en : id;

    public const string NamaApp = "Qwacky";
    public const string VersiApp = "1.0";
    public static string Beranda => T("Beranda", "Home");
    public static string Alias => "Alias";
    public static string Kirim => T("Kirim", "Send");
    public static string Pengaturan => T("Pengaturan", "Settings");
    public const string Pin = "Pin";
    public static string PinTooltip => T(
        "Paku jendela: menyempit seperti HP dan selalu di atas aplikasi lain. Tekan lagi untuk kembali lebar.",
        "Pin the window: shrinks to phone size and stays on top of other apps. Press again to go wide.");

    // Layar Masuk
    public static string MasukJudul => T(
        "Masuk untuk mengelola alias @duck.com kamu",
        "Sign in to manage your @duck.com aliases");
    public static string MasukPlaceholder => T("Masukkan nama pengguna", "Enter duck username");
    public static string KirimKodeMasuk => T("Kirim kode masuk", "Send sign-in code");
    public static string BelumPunyaAkun => T("Belum punya akun? ", "Don't have an account? ");
    public static string BuatSekarang => T("Buat sekarang", "Create now");
    public static string NamaBelumDiisi => T("Nama pengguna belum diisi.", "Username is empty.");
    public static string MengirimKode => T("Mengirim kode masuk...", "Sending sign-in code...");
    public static string KodeDiminta => T(
        "Kode masuk sudah diminta. Periksa email kamu (termasuk folder spam).",
        "Sign-in code requested. Check your email (including the spam folder).");
    public static string PulihkanDariCadangan => T(
        "Pulihkan data dari cadangan", "Restore data from a backup");
    public static string BrowserGagal => T(
        "Browser tidak bisa dibuka. Kunjungi duckduckgo.com/email dari browser kamu.",
        "Could not open the browser. Visit duckduckgo.com/email in your browser.");

    // Layar kode
    public static string KodePenjelasan => T(
        "Kode masuk 4 kata sudah dikirim ke alamat email aslimu. Masukkan kodenya di bawah ini.",
        "A 4-word sign-in code was sent to your real email address. Enter it below.");
    public static string KodePlaceholder => T("empat kata kode masuk", "four-word sign-in code");
    public static string Masuk => T("Masuk", "Sign in");
    public static string KirimUlangKode => T("Kirim ulang kode", "Resend code");
    public static string Kembali => T("Kembali", "Back");
    public static string KodeHarus4Kata => T(
        "Kode masuk terdiri dari tepat 4 kata. Periksa lagi kode dari email kamu.",
        "The sign-in code is exactly 4 words. Check the code from your email again.");
    public static string MemeriksaKode => T("Memeriksa kode...", "Checking code...");
    public static string KodeBaruDiminta => T(
        "Kode baru sudah diminta. Periksa email kamu.",
        "A new code was requested. Check your email.");

    // Beranda
    public static string AlamatUtama => T("Alamat utama", "Main address");
    public static string AlamatUtamaKeterangan => T(
        "Digunakan untuk menerima email dari semua alias kamu.",
        "Used to receive email from all of your aliases.");
    public static string RingkasanPenggunaan => T("Ringkasan Penggunaan", "Usage Summary");
    public static string JumlahAliasDibuat => T("Jumlah alias dibuat", "Aliases created");
    public static string Aktif => T("Aktif", "Active");
    public static string Mati => T("Mati", "Inactive");
    public static string HariIni => T("Hari ini", "Today");
    public static string TujuhHari => T("7 hari", "7 days");
    public static string Semua => T("Semua", "All");
    public static string SatuanHariIni => T("hari ini", "today");
    public static string SatuanMingguIni => T("minggu ini", "this week");
    public static string SatuanSemuaWaktu => T("dari semua waktu", "of all time");
    public static string SamaSepertiKemarin => T("Sama seperti kemarin", "Same as yesterday");
    public static string DibandingKemarin => T(" dibanding kemarin", " compared to yesterday");
    public static string DibandingMingguSebelumnya => T(
        " dibanding minggu sebelumnya", " compared to the week before");
    public static string BuatAliasBaru => T("Buat Alias Baru", "Create New Alias");
    public static string AliasTerbaru => T("Alias Terbaru", "Latest Aliases");
    public static string LihatSemua => T("Lihat Semua", "See All");
    public static string AlamatDisalin => T("Alamat disalin", "Address copied");
    public static string AliasDisalin => T("Alias disalin", "Alias copied");
    public static string GagalMenyalin => T("Gagal menyalin. Salin manual: ", "Could not copy. Copy manually: ");
    public static string BelumAdaAlias => T(
        "Belum ada alias. Tekan tombol oranye di atas untuk membuat alias pertamamu.",
        "No aliases yet. Press the orange button above to create your first alias.");
    public static string TanggalTidakDiketahui => T(
        "Tanggal dibuat tidak diketahui", "Creation date unknown");
    public static string Salin => T("Salin", "Copy");
    public static string Hapus => T("Hapus", "Delete");
    public static string BerhasilMasuk => T("Berhasil masuk. Halo, ", "Signed in. Hello, ");
    public static string AliasDihidupkan => T("Alias dihidupkan.", "Alias turned on.");
    public static string AliasDimatikan => T("Alias dimatikan.", "Alias turned off.");
    public static string PilHidup => T("Hidup — klik untuk mematikan", "On — click to turn off");
    public static string PilMati => T("Mati — klik untuk menghidupkan", "Off — click to turn on");
    public static string PilBelumDiketahui => T(
        "Status belum diketahui — klik untuk memeriksa",
        "Status unknown yet — click to check");

    // Halaman Alias
    public static string CariAlias => T(
        "Cari alias, catatan, atau label...", "Search aliases, notes, or labels...");
    public static string TidakAdaHasil => T("Tidak ada alias yang cocok.", "No matching aliases.");
    public static string BuangKeSampahJudul => T("Buang alias ini?", "Move this alias to trash?");
    public static string BuangKeSampahIsi => T(
        "Alias akan dimatikan lalu dipindah ke tempat sampah selama 30 hari. Selama itu masih bisa dipulihkan.",
        "The alias will be turned off and moved to the trash for 30 days. It can still be restored during that time.");
    public static string BuangKeSampah => T("Buang ke sampah", "Move to trash");
    public static string Batal => T("Batal", "Cancel");
    public static string Baik => T("Baik", "OK");
    public static string DipindahKeSampah => T(" dipindah ke tempat sampah.", " moved to the trash.");

    // Halaman Kirim
    public static string KirimPenjelasan => T(
        "Mau mengirim email tanpa menunjukkan alamat aslimu? Masukkan alamat email tujuan, lalu buat alamat kirimnya. Email yang kamu kirim ke alamat itu akan diteruskan DuckDuckGo ke tujuan, dan penerima melihatnya datang dari alias @duck.com kamu.",
        "Want to send email without showing your real address? Enter the recipient's email address, then create a send address. Email you send to that address is forwarded by DuckDuckGo to the recipient, who sees it coming from your @duck.com alias.");
    public static string EmailTujuan => T("Alamat email tujuan", "Recipient email address");
    public static string BuatAlamatKirim => T("Buat Alamat Kirim", "Create Send Address");
    public static string AlamatKirimTidakValid => T(
        "Alamat email tujuan belum benar. Periksa lagi ejaannya.",
        "That recipient email address doesn't look right. Check the spelling.");
    public static string RiwayatKirim => T("Riwayat Kirim", "Send History");
    public static string BelumAdaRiwayatKirim => T(
        "Belum ada alamat kirim yang dibuat.", "No send addresses created yet.");
    public static string Ke => T("ke ", "to ");

    // Pengaturan — Tampilan
    public static string Tampilan => T("Tampilan", "Appearance");
    public static string Tema => T("Tema", "Theme");
    public static string Terang => T("Terang", "Light");
    public static string Gelap => T("Gelap", "Dark");
    public static string IkutWindows => T("Ikut Windows", "Follow Windows");
    public static string Bahasa => T("Bahasa", "Language");
    public static string Jam24 => T("Jam 24 jam", "24-hour time");
    public static string Jam24Keterangan => T(
        "Jam ditulis seperti 14:30, bukan 02:30 PM.",
        "Times are written like 14:30 instead of 02:30 PM.");

    // Pengaturan — Izin & Fitur / Riwayat
    public static string IzinFitur => T("Izin & Fitur", "Permissions & Features");
    public static string Riwayat => T("Riwayat", "History");
    public static string RiwayatKeterangan => T(
        "Bila mati, alias yang dibuat hanya disalin dan tidak disimpan ke riwayat.",
        "When off, created aliases are only copied and not saved to history.");
    public static string RiwayatDinyalakan => T("Riwayat dinyalakan.", "History turned on.");
    public static string RiwayatDimatikan => T("Riwayat dimatikan.", "History turned off.");

    // Pengaturan — Cadangkan & Pulihkan
    public static string CadangkanPulihkan => T("Cadangkan & Pulihkan", "Backup & Restore");
    public static string CadanganKeterangan => T(
        "Satu berkas berisi semua akun, alias, catatan, label, dan riwayat kirim — juga bisa dipakai di Qwacky Android dan ekstensi Qwacky.",
        "One file holds all accounts, aliases, notes, labels, and send history — it also works in Qwacky Android and the Qwacky extension.");
    public static string BuatCadangan => T("Buat Cadangan", "Create Backup");
    public static string Pulihkan => T("Pulihkan", "Restore");
    public static string SertakanSesi => T("Sertakan sesi", "Include session");
    public static string SertakanSesiKeterangan => T(
        "Bila menyala, cadangan membawa kunci masuk akun (berkas sangat rahasia); bila mati, kamu masuk lagi setelah memulihkan.",
        "When on, backups carry your account sign-in keys (a highly secret file); when off, you sign in again after restoring.");
    public static string BuatBerkasCadanganJudul => T(
        "Buat berkas cadangan?", "Create a backup file?");
    public static string PeringatanCadanganSesi => T(
        "Berkas cadangan ini berisi kunci masuk akun DuckDuckGo kamu (bagian sesi sedang disertakan). Siapa pun yang memegang berkas ini bisa masuk ke akunmu. Simpan di tempat aman dan jangan dibagikan.",
        "This backup file contains your DuckDuckGo account sign-in keys (the session part is included). Anyone holding this file can sign in as you. Keep it somewhere safe and do not share it.");
    public static string PeringatanCadanganTanpaSesi => T(
        "Berkas cadangan ini dibuat TANPA kunci masuk akun (pilihan \"Sertakan sesi\" sedang mati), jadi lebih aman dibagikan. Setelah memulihkan cadangan ini kamu perlu masuk lagi dengan kode dari email.",
        "This backup file is made WITHOUT account sign-in keys (the \"Include session\" option is off), so it is safer to share. After restoring this backup you will need to sign in again with a code from your email.");
    public static string BuatBerkas => T("Buat berkas", "Create file");
    public static string CadanganBerhasil => T(
        "Berkas cadangan berhasil dibuat.", "Backup file created.");
    public static string CadanganGagal => T(
        "Gagal membuat berkas cadangan.", "Failed to create the backup file.");
    public static string BerkasBukanCadangan => T(
        "Berkas itu bukan cadangan Qwacky yang benar, atau isinya rusak. Tidak ada data yang diubah.",
        "That file is not a valid Qwacky backup, or its contents are damaged. No data was changed.");
    public static string CadanganDipulihkan => T("Cadangan dipulihkan", "Backup restored");
    public static string TidakAdaYangBerubah => T("Tidak ada yang berubah", "Nothing changed");

    // Pengaturan — Akun
    public static string Akun => T("Akun", "Account");
    public static string AkunAktif => T("Aktif", "Active");
    public static string AkunTersimpan => T("Akun tersimpan", "Saved accounts");
    public static string TambahAkun => T("Tambah Akun", "Add Account");
    public static string SekarangMemakaiAkun => T(
        "Sekarang memakai akun ", "Now using account ");
    public static string MasukSebagaiJudul => T("Masuk sebagai ", "Sign in as ");
    public static string MasukSebagaiIsi => T(
        "Sesi akun ini sudah tidak tersimpan, jadi perlu masuk lagi dengan kode dari email. Data lokal akun ini tetap utuh dan akan tampil lagi setelah masuk.",
        "This account's session is no longer saved, so you need to sign in again with a code from your email. Its local data stays intact and will appear again after signing in.");
    public static string MasukLagiSebagai => T(
        "Masuk lagi sebagai ", "Sign in again as ");
    public static string UntukMelanjutkan => T(" untuk melanjutkan.", " to continue.");
    public static string KelolaAkun => T(
        "Kelola akun DuckDuckGo", "Manage DuckDuckGo account");
    public static string KelolaAkunKeterangan => T(
        "Membuka halaman pengaturan email DuckDuckGo di browser (ganti alamat penerusan, hapus akun DuckDuckGo, dan lain-lain).",
        "Opens the DuckDuckGo email settings page in your browser (change forwarding address, delete your DuckDuckGo account, and more).");
    public static string KeluarAkun => T("Keluar Akun", "Sign Out");
    public static string KeluarPenjelasan => T(
        "Keluar hanya melepas sesi — riwayat dan data akun tetap tersimpan di PC ini dan kembali saat kamu masuk lagi.",
        "Signing out only ends the session — history and account data stay on this PC and return when you sign in again.");
    public static string SudahKeluar => T(
        "Sudah keluar. Data lokalmu tetap tersimpan di PC ini.",
        "Signed out. Your local data stays on this PC.");
    public static string HapusDataLokalAkun => T(
        "Hapus Data Lokal Akun", "Delete Local Account Data");
    public static string HapusDataLokalKeterangan => T(
        "Menghapus akun ini dan semua data lokalnya dari PC ini saja — akun DuckDuckGo di peladen tidak terpengaruh.",
        "Deletes this account and all of its local data from this PC only — your DuckDuckGo account on the server is not affected.");
    public static string HapusDataLokalJudul => T(
        "Hapus data lokal akun ", "Delete local data for account ");
    public static string HapusDataLokalIsi => T(
        "Ini menghapus akun ini dan SEMUA data lokalnya dari PC ini: riwayat alias, catatan, label, tempat sampah, dan riwayat kirim. Tindakan ini tidak bisa dibatalkan.\n\nAkun DuckDuckGo kamu sendiri di peladen DuckDuckGo TIDAK ikut terhapus; yang hilang hanya simpanan di PC ini.",
        "This deletes this account and ALL of its local data from this PC: alias history, notes, labels, trash, and send history. This cannot be undone.\n\nYour DuckDuckGo account itself on DuckDuckGo's server is NOT deleted; only the data stored on this PC is removed.");
    public static string HapusDataLokal => T("Hapus data lokal", "Delete local data");
    public static string DataLokalDihapus => T(
        "Data lokal akun ", "Local data for account ");
    public static string DihapusDariPc => T(
        " dihapus dari PC ini.", " deleted from this PC.");
    public static string SesiBerakhirPesan => T(
        "Sesi masuk sudah habis. Silakan masuk lagi — alias dan datamu tetap tersimpan di PC ini.",
        "Your sign-in session has ended. Please sign in again — your aliases and data stay on this PC.");

    // Yang baru & Tentang
    public static string YangBaru => T("Yang baru", "What's new");
    public static string YangBaruKeterangan => T(
        "Catatan pembaruan Qwacky, dari yang paling baru.",
        "Qwacky update notes, newest first.");
    public static string Tentang => T("Tentang", "About");
    public static string Versi => T("Versi ", "Version ") + VersiApp;
    public static string DikembangkanOleh => T(
        "Dikembangkan oleh pixelxzet", "Developed by pixelxzet");
    public static string TentangIsi => T(
        "Aplikasi sumber terbuka untuk DuckDuckGo Email Protection: buat alias @duck.com agar alamat email aslimu tersembunyi dari pelacak dan spam. Berdasarkan proyek Qwacky sumber terbuka (lisensi MIT). Aplikasi buatan komunitas, bukan aplikasi resmi DuckDuckGo.",
        "An open-source app for DuckDuckGo Email Protection: create @duck.com aliases to keep your real email address hidden from trackers and spam. Based on the open-source Qwacky project (MIT license). A community app, not an official DuckDuckGo app.");
    public static string PeriksaPembaruan => T("Periksa pembaruan", "Check for updates");
    public static string PeriksaPembaruanKeterangan => T(
        "Mengecek versi terbaru di GitHub.", "Checks GitHub for the latest version.");
    public static string SedangMengecek => T("Sedang mengecek…", "Checking…");
    public static string TidakBisaMengecek => T("Tidak bisa mengecek", "Could not check");
    public static string PembaruanGagalDiperiksa => T(
        "Pembaruan tidak bisa diperiksa sekarang. Periksa koneksi internetmu, lalu coba lagi.",
        "Updates could not be checked right now. Check your internet connection, then try again.");
    public static string BelumAdaRilis => T(
        "Belum ada rilis publik Qwacky Windows di GitHub, jadi belum ada pembaruan yang bisa diunduh. Kamu memakai versi " + VersiApp + ".",
        "There is no public Qwacky Windows release on GitHub yet, so there is no update to download. You are using version " + VersiApp + ".");
    public static string PembaruanTersedia => T("Pembaruan tersedia", "Update available");
    public static string SudahVersiTerbaru => T("Sudah versi terbaru", "Already up to date");
    public static string SudahVersiTerbaruIsi => T(
        "Kamu sudah memakai versi terbaru (" + VersiApp + ").",
        "You are already using the latest version (" + VersiApp + ").");
    public static string Unduh => T("Unduh", "Download");
    public static string Nanti => T("Nanti", "Later");

    // Galat umum
    public static string JaringanGagal => T(
        "Tidak bisa menghubungi DuckDuckGo. Periksa koneksi internet kamu, lalu coba lagi.",
        "Could not reach DuckDuckGo. Check your internet connection, then try again.");
}
