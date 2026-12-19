using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace QwackyPemasang;

/// <summary>
/// Pemasang Qwacky untuk Windows (buatan sendiri, dibangun dari
/// Linux bersama aplikasinya). Berkas rilisnya bernama
/// Qwacky-x64.exe. Di awal pengguna memilih lingkup pemasangan:
///
///   Hanya untuk saya (bawaan, disarankan) — tanpa administrator:
///     program  : %LocalAppData%\Programs\Qwacky\Qwacky.exe
///     pintasan : menu Start pengguna (+ desktop pilihan)
///     panel    : HKCU ...\CurrentVersion\Uninstall\Qwacky
///
///   Untuk semua pengguna — meminta izin administrator (UAC):
///     program  : %ProgramFiles%\Qwacky\Qwacky.exe
///     pintasan : menu Start bersama (+ desktop bersama pilihan)
///     panel    : HKLM ...\CurrentVersion\Uninstall\Qwacky
///
/// Berkas yang sama disalin sebagai Uninstall.exe di folder program;
/// dijalankan dengan /uninstall (atau bernama Uninstall) ia mencopot
/// program dan pintasan lingkupnya (yang semua pengguna meminta
/// izin administrator lagi). Data akun tiap pengguna tetap di
/// %AppData%\Qwacky masing-masing dan tidak disentuh kecuali
/// pengguna memilih menghapus datanya sendiri dengan jelas.
///
/// Memasang untuk semua pengguna membersihkan pemasangan
/// hanya-untuk-saya yang lama (bila ada) supaya tidak ada entri
/// ganda; memasang hanya-untuk-saya saat versi semua pengguna
/// sudah ada diperingatkan dulu.
///
/// Bahasa mengikuti bahasa Windows (Indonesia/English), bisa
/// dipaksa dengan /id atau /en. Pilihan lingkup bisa dipaksa
/// dengan /saya (atau /me) dan /semua (atau /all). /senyap atau
/// /silent memasang/mencopot tanpa pertanyaan; bawaannya
/// hanya-untuk-saya, dan /senyap /semua tetap memunculkan jendela
/// izin administrator Windows bila belum berhak administrator.
/// </summary>
internal static class Program
{
    private const string Versi = "1.0";
    private const string Pengembang = "pixelxzet";

    private enum Lingkup { Saya, Semua }

    private static bool _id = true;      // bahasa Indonesia?
    private static bool _senyap;
    private static Lingkup? _pilihan;    // dari argumen, bila ada

    private static string T(string id, string en) => _id ? id : en;

    // ---------------- jalur menurut lingkup ----------------

    private static string FolderProgram(Lingkup l) => l == Lingkup.Semua
        ? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "Qwacky")
        : Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "Programs", "Qwacky");

    private static string BerkasProgram(Lingkup l)
        => Path.Combine(FolderProgram(l), "Qwacky.exe");

    private static string BerkasCopot(Lingkup l)
        => Path.Combine(FolderProgram(l), "Uninstall.exe");

    private static string PintasanStart(Lingkup l) => Path.Combine(
        Environment.GetFolderPath(l == Lingkup.Semua
            ? Environment.SpecialFolder.CommonStartMenu
            : Environment.SpecialFolder.StartMenu),
        "Programs", "Qwacky.lnk");

    private static string PintasanDesktop(Lingkup l) => Path.Combine(
        Environment.GetFolderPath(l == Lingkup.Semua
            ? Environment.SpecialFolder.CommonDesktopDirectory
            : Environment.SpecialFolder.DesktopDirectory),
        "Qwacky.lnk");

    private static RegistryKey AkarPanel(Lingkup l)
        => l == Lingkup.Semua ? Registry.LocalMachine : Registry.CurrentUser;

    private const string KunciPanel =
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Qwacky";

    private static string FolderData => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Qwacky");

    private static bool BerhakAdministrator
    {
        get
        {
            try
            {
                using var identitas = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(identitas)
                    .IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }

    private static bool Terpasang(Lingkup l)
    {
        if (File.Exists(BerkasProgram(l))) return true;
        try
        {
            using var kunci = AkarPanel(l).OpenSubKey(KunciPanel);
            return kunci is not null;
        }
        catch { return false; }
    }

    [STAThread]
    private static int Main(string[] args)
    {
        _id = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName
            .Equals("id", StringComparison.OrdinalIgnoreCase);
        var copot = false;
        foreach (var a in args)
        {
            var s = a.Trim().ToLowerInvariant();
            if (s is "/id" or "-id") _id = true;
            else if (s is "/en" or "-en") _id = false;
            else if (s is "/senyap" or "/silent" or "-senyap" or "-silent")
                _senyap = true;
            else if (s is "/uninstall" or "-uninstall" or "/copot" or "-copot")
                copot = true;
            else if (s is "/saya" or "-saya" or "/me" or "-me"
                     or "/hanya-saya" or "-hanya-saya")
                _pilihan = Lingkup.Saya;
            else if (s is "/semua" or "-semua" or "/all" or "-all"
                     or "/machine" or "-machine")
                _pilihan = Lingkup.Semua;
        }
        var namaSendiri = Path.GetFileNameWithoutExtension(
            Environment.ProcessPath ?? "");
        if (namaSendiri.Contains("uninstall", StringComparison.OrdinalIgnoreCase)
            || namaSendiri.Contains("copot", StringComparison.OrdinalIgnoreCase))
            copot = true;

        try
        {
            return copot ? Copot() : Pasang();
        }
        catch (Exception ex)
        {
            Kotak(T("Terjadi kesalahan:\n\n", "Something went wrong:\n\n")
                + ex.Message, MB_ICONERROR);
            return 1;
        }
    }

    /// <summary>
    /// Jalankan ulang diri sendiri dengan izin administrator lewat
    /// jendela izin resmi Windows (UAC). Mengembalikan kode keluar
    /// proses barunya, atau null bila pengguna membatalkan izin.
    /// </summary>
    private static int? JalankanSebagaiAdministrator(bool copot)
    {
        var diriSendiri = Environment.ProcessPath;
        if (diriSendiri is null) return null;
        var argumen = (_id ? "/id" : "/en") + " /semua"
            + (copot ? " /uninstall" : "")
            + (_senyap ? " /senyap" : "");
        try
        {
            var proses = Process.Start(new ProcessStartInfo(diriSendiri, argumen)
            {
                UseShellExecute = true,
                Verb = "runas",
            });
            if (proses is null) return null;
            proses.WaitForExit();
            return proses.ExitCode;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // Pengguna menekan "No"/batal pada jendela izin Windows.
            if (!_senyap)
            {
                Kotak(T(
                    "Izin administrator dibatalkan, jadi Qwacky tidak " +
                    "dipasang untuk semua pengguna.\n\n" +
                    "Kamu tetap bisa memasangnya hanya untuk akunmu " +
                    "sendiri tanpa izin administrator.",
                    "Administrator permission was cancelled, so Qwacky " +
                    "was not installed for all users.\n\n" +
                    "You can still install it just for your own account " +
                    "without administrator permission."),
                    MB_ICONINFORMATION);
            }
            return null;
        }
    }

    private static bool QwackySedangTerbuka(Lingkup l)
    {
        try
        {
            foreach (var proses in Process.GetProcessesByName("Qwacky"))
            {
                try
                {
                    var jalur = proses.MainModule?.FileName;
                    if (jalur is not null && string.Equals(
                            Path.GetFullPath(jalur),
                            Path.GetFullPath(BerkasProgram(l)),
                            StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                catch { /* jalur proses lain tidak terbaca; abaikan */ }
            }
        }
        catch { /* pemeriksaan ini hanya bantuan */ }
        return false;
    }

    private static int MintaTutupDulu()
    {
        Kotak(T(
            "Qwacky sepertinya sedang terbuka. Tutup Qwacky dulu, " +
            "lalu jalankan pemasang ini lagi.",
            "Qwacky seems to be running. Close Qwacky first, then " +
            "run this installer again."), MB_ICONWARNING);
        return 1;
    }

    // ---------------- pasang ----------------

    private static int Pasang()
    {
        var lingkup = _pilihan ?? (_senyap ? Lingkup.Saya : TanyaLingkup());
        if (lingkup is null) return 0;   // pengguna membatalkan

        if (lingkup == Lingkup.Semua && !BerhakAdministrator)
            return JalankanSebagaiAdministrator(copot: false) ?? 0;

        // Keadaan campuran: versi semua pengguna sudah ada, lalu
        // memasang hanya-untuk-saya akan membuat entri ganda.
        if (lingkup == Lingkup.Saya && Terpasang(Lingkup.Semua) && !_senyap)
        {
            var jawab = Kotak(T(
                "Qwacky sudah terpasang untuk semua pengguna di PC " +
                "ini, jadi akunmu sudah bisa memakainya dari menu " +
                "Start.\n\n" +
                "Memasang lagi hanya untuk akunmu akan membuat dua " +
                "Qwacky di PC ini. Tetap pasang juga?",
                "Qwacky is already installed for all users on this " +
                "PC, so your account can already use it from the " +
                "Start menu.\n\n" +
                "Installing again just for your account would put " +
                "two Qwackys on this PC. Install anyway?"),
                MB_YESNO | MB_ICONQUESTION | MB_DEFBUTTON2);
            if (jawab != IDYES) return 0;
        }

        if (QwackySedangTerbuka(lingkup.Value)) return MintaTutupDulu();

        if (!_senyap)
        {
            var jawab = Kotak(lingkup == Lingkup.Semua
                ? T(
                    "Pasang Qwacky " + Versi + " untuk semua pengguna " +
                    "di PC ini?\n\n" +
                    "Qwacky akan dipasang di:\n" + FolderProgram(lingkup.Value) +
                    "\n\n" +
                    "Pintasan dibuat di menu Start semua pengguna. " +
                    "Data akun tiap pengguna tetap terpisah di akun " +
                    "masing-masing dan tidak disentuh.",
                    "Install Qwacky " + Versi + " for all users on " +
                    "this PC?\n\n" +
                    "Qwacky will be installed in:\n" +
                    FolderProgram(lingkup.Value) + "\n\n" +
                    "A shortcut is created in every user's Start " +
                    "menu. Each user's account data stays separate " +
                    "in their own account and is not touched.")
                : T(
                    "Pasang Qwacky " + Versi + " hanya untuk akun " +
                    "Windows kamu?\n\n" +
                    "Qwacky akan dipasang di:\n" + FolderProgram(lingkup.Value) +
                    "\n\n" +
                    "Pintasan dibuat di menu Start kamu. Tidak perlu " +
                    "hak administrator. Data akun dan aliasmu (bila " +
                    "sudah pernah memakai Qwacky) tetap utuh.",
                    "Install Qwacky " + Versi + " just for your " +
                    "Windows account?\n\n" +
                    "Qwacky will be installed in:\n" +
                    FolderProgram(lingkup.Value) + "\n\n" +
                    "A shortcut is created in your Start menu. No " +
                    "administrator rights needed. Your account and " +
                    "alias data (if you have used Qwacky before) " +
                    "stays intact."),
                MB_OKCANCEL | MB_ICONINFORMATION);
            if (jawab != IDOK) return 0;
        }

        var desktop = false;
        if (!_senyap)
        {
            desktop = Kotak(lingkup == Lingkup.Semua
                ? T("Buat juga pintasan Qwacky di desktop semua pengguna?",
                    "Also create a Qwacky shortcut on every user's desktop?")
                : T("Buat juga pintasan Qwacky di desktop?",
                    "Also create a Qwacky shortcut on the desktop?"),
                MB_YESNO | MB_ICONQUESTION) == IDYES;
        }

        Directory.CreateDirectory(FolderProgram(lingkup.Value));

        // Keluarkan aplikasi dari dalam pemasang.
        try
        {
            using var sumber = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("QwackyPemasang.payload.gz")
                ?? throw new InvalidOperationException(T(
                    "Isi pemasang tidak ditemukan.",
                    "Installer contents not found."));
            using var gz = new GZipStream(sumber, CompressionMode.Decompress);
            using var tujuan = new FileStream(BerkasProgram(lingkup.Value),
                FileMode.Create, FileAccess.Write, FileShare.None);
            gz.CopyTo(tujuan);
        }
        catch (IOException)
        {
            return MintaTutupDulu();
        }

        // Pen-copot: salinan pemasang ini sendiri.
        var diriSendiri = Environment.ProcessPath;
        if (diriSendiri is not null
            && !string.Equals(Path.GetFullPath(diriSendiri),
                Path.GetFullPath(BerkasCopot(lingkup.Value)),
                StringComparison.OrdinalIgnoreCase))
        {
            try { File.Copy(diriSendiri, BerkasCopot(lingkup.Value), true); }
            catch (IOException) { /* pen-copot lama masih dipakai; abaikan */ }
        }

        BuatPintasan(PintasanStart(lingkup.Value), lingkup.Value);
        if (desktop) BuatPintasan(PintasanDesktop(lingkup.Value), lingkup.Value);
        DaftarPanel(lingkup.Value);

        // Keadaan campuran: baru memasang untuk semua pengguna,
        // bersihkan pemasangan hanya-untuk-saya yang lama supaya
        // tidak ada dua Qwacky dan dua entri panel.
        if (lingkup == Lingkup.Semua) BersihkanPasanganSaya();

        if (_senyap) return 0;
        if (lingkup == Lingkup.Semua)
        {
            // Jangan membuka aplikasi dari proses berhak
            // administrator; pengguna membukanya dari menu Start
            // dengan akunnya sendiri.
            Kotak(T(
                "Qwacky " + Versi + " sudah terpasang untuk semua " +
                "pengguna di PC ini.\n\n" +
                "Buka Qwacky dari menu Start.",
                "Qwacky " + Versi + " is installed for all users " +
                "on this PC.\n\n" +
                "Open Qwacky from the Start menu."),
                MB_ICONINFORMATION);
            return 0;
        }
        var buka = Kotak(T(
            "Qwacky " + Versi + " sudah terpasang.\n\n" +
            "Buka Qwacky sekarang?",
            "Qwacky " + Versi + " is installed.\n\n" +
            "Open Qwacky now?"), MB_YESNO | MB_ICONINFORMATION);
        if (buka == IDYES)
        {
            Process.Start(new ProcessStartInfo(BerkasProgram(lingkup.Value))
            { UseShellExecute = true });
        }
        return 0;
    }

    /// <summary>Pilihan lingkup di awal pemasangan.</summary>
    private static Lingkup? TanyaLingkup()
    {
        var jawab = Kotak(T(
            "Pasang Qwacky " + Versi + " untuk siapa?\n\n" +
            "YA — Hanya untuk saya (disarankan)\n" +
            "Tanpa izin administrator. Qwacky hanya muncul di akun " +
            "Windows kamu.\n\n" +
            "TIDAK — Untuk semua pengguna di PC ini\n" +
            "Windows akan meminta izin administrator. Semua akun di " +
            "PC ini bisa memakai Qwacky dari menu Start mereka.\n\n" +
            "BATAL — Berhenti, tidak memasang apa pun.\n\n" +
            "Data akun tiap pengguna tetap terpisah dan aman di " +
            "akun masing-masing, apa pun pilihanmu.",
            "Install Qwacky " + Versi + " for whom?\n\n" +
            "YES — Just for me (recommended)\n" +
            "No administrator permission. Qwacky only appears in " +
            "your Windows account.\n\n" +
            "NO — For all users on this PC\n" +
            "Windows will ask for administrator permission. Every " +
            "account on this PC can use Qwacky from their Start " +
            "menu.\n\n" +
            "CANCEL — Stop, install nothing.\n\n" +
            "Each user's account data stays separate and safe in " +
            "their own account, whichever you choose."),
            MB_YESNOCANCEL | MB_ICONQUESTION);
        return jawab switch
        {
            IDYES => Lingkup.Saya,
            IDNO => Lingkup.Semua,
            _ => null,
        };
    }

    /// <summary>
    /// Hapus pemasangan hanya-untuk-saya (program, pintasan, entri
    /// panel) sesudah memasang untuk semua pengguna. Data akun di
    /// %AppData% tidak disentuh.
    /// </summary>
    private static void BersihkanPasanganSaya()
    {
        HapusBerkas(PintasanStart(Lingkup.Saya));
        HapusBerkas(PintasanDesktop(Lingkup.Saya));
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(KunciPanel,
                throwOnMissingSubKey: false);
        }
        catch { /* entri panel sudah tidak ada */ }
        HapusBerkas(BerkasProgram(Lingkup.Saya));
        HapusBerkas(BerkasCopot(Lingkup.Saya));
        try { Directory.Delete(FolderProgram(Lingkup.Saya)); }
        catch { /* folder belum kosong / masih dipakai; biarkan */ }
    }

    private static void DaftarPanel(Lingkup l)
    {
        using var kunci = AkarPanel(l).CreateSubKey(KunciPanel);
        if (kunci is null) return;
        var tanda = l == Lingkup.Semua ? " /semua" : " /saya";
        kunci.SetValue("DisplayName", "Qwacky");
        kunci.SetValue("DisplayVersion", Versi);
        kunci.SetValue("Publisher", Pengembang);
        kunci.SetValue("DisplayIcon", BerkasProgram(l));
        kunci.SetValue("InstallLocation", FolderProgram(l));
        kunci.SetValue("UninstallString",
            "\"" + BerkasCopot(l) + "\" /uninstall" + tanda);
        kunci.SetValue("QuietUninstallString",
            "\"" + BerkasCopot(l) + "\" /uninstall" + tanda + " /senyap");
        kunci.SetValue("NoModify", 1, RegistryValueKind.DWord);
        kunci.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        kunci.SetValue("QwackyLingkup", l == Lingkup.Semua ? "semua" : "saya");
        try
        {
            var kb = (int)(new FileInfo(BerkasProgram(l)).Length / 1024);
            kunci.SetValue("EstimatedSize", kb, RegistryValueKind.DWord);
        }
        catch { /* ukuran hanya keterangan */ }
    }

    // ---------------- copot ----------------

    private static Lingkup LingkupCopot()
    {
        if (_pilihan is not null) return _pilihan.Value;
        // Tebak dari tempat pen-copot ini berada.
        var diriSendiri = Environment.ProcessPath ?? "";
        if (diriSendiri.StartsWith(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.ProgramFiles),
                StringComparison.OrdinalIgnoreCase))
            return Lingkup.Semua;
        if (diriSendiri.StartsWith(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                StringComparison.OrdinalIgnoreCase))
            return Lingkup.Saya;
        return Terpasang(Lingkup.Semua) && !Terpasang(Lingkup.Saya)
            ? Lingkup.Semua
            : Lingkup.Saya;
    }

    private static int Copot()
    {
        var lingkup = LingkupCopot();
        if (lingkup == Lingkup.Semua && !BerhakAdministrator)
            return JalankanSebagaiAdministrator(copot: true) ?? 0;

        if (QwackySedangTerbuka(lingkup)) return MintaTutupDulu();

        var hapusData = false;
        if (!_senyap)
        {
            var jawab = Kotak(T(
                "Copot Qwacky dari PC ini?\n\n" +
                "Berkas program dan pintasannya akan dihapus" +
                (lingkup == Lingkup.Semua
                    ? " untuk semua pengguna" : "") + ".\n\n" +
                "Data akun dan aliasmu di PC ini: pilih YA untuk " +
                "menyimpannya (aman, dan kembali bila Qwacky dipasang " +
                "lagi), TIDAK untuk menghapusnya sekalian, atau BATAL " +
                "untuk berhenti." +
                (lingkup == Lingkup.Semua
                    ? "\n\nData pengguna lain di PC ini tidak disentuh."
                    : ""),
                "Remove Qwacky from this PC?\n\n" +
                "The program files and shortcuts will be deleted" +
                (lingkup == Lingkup.Semua ? " for all users" : "") +
                ".\n\n" +
                "Your account and alias data on this PC: choose YES " +
                "to keep it (safe, and it returns if Qwacky is " +
                "installed again), NO to delete it too, or CANCEL " +
                "to stop." +
                (lingkup == Lingkup.Semua
                    ? "\n\nOther users' data on this PC is not touched."
                    : "")), MB_YESNOCANCEL | MB_ICONQUESTION);
            if (jawab == IDCANCEL) return 0;
            hapusData = jawab == IDNO;
        }

        HapusBerkas(PintasanStart(lingkup));
        HapusBerkas(PintasanDesktop(lingkup));
        try
        {
            AkarPanel(lingkup).DeleteSubKeyTree(KunciPanel,
                throwOnMissingSubKey: false);
        }
        catch { /* entri panel sudah tidak ada */ }

        HapusBerkas(BerkasProgram(lingkup));
        if (hapusData)
        {
            try { Directory.Delete(FolderData, recursive: true); }
            catch { /* data mungkin sedang dipakai */ }
        }

        if (!_senyap)
        {
            var lainMasihAda = Terpasang(
                lingkup == Lingkup.Semua ? Lingkup.Saya : Lingkup.Semua);
            Kotak(T(
                (hapusData
                    ? "Qwacky sudah dicopot, termasuk data akun di PC ini."
                    : "Qwacky sudah dicopot. Data akun dan aliasmu " +
                      "tetap tersimpan di PC ini.") +
                (lainMasihAda
                    ? "\n\nCatatan: Qwacky masih terpasang " +
                      (lingkup == Lingkup.Semua
                          ? "hanya untuk akun ini."
                          : "untuk semua pengguna di PC ini.")
                    : ""),
                (hapusData
                    ? "Qwacky has been removed, including the account " +
                      "data on this PC."
                    : "Qwacky has been removed. Your account and alias " +
                      "data stays on this PC.") +
                (lainMasihAda
                    ? "\n\nNote: Qwacky is still installed " +
                      (lingkup == Lingkup.Semua
                          ? "just for this account."
                          : "for all users on this PC.")
                    : "")), MB_ICONINFORMATION);
        }

        // Hapus pen-copot ini sendiri + folder programnya sesaat
        // sesudah proses ini berakhir.
        var diriSendiri = Environment.ProcessPath;
        if (diriSendiri is not null
            && string.Equals(Path.GetFullPath(diriSendiri),
                Path.GetFullPath(BerkasCopot(lingkup)),
                StringComparison.OrdinalIgnoreCase))
        {
            var perintah = "/c ping 127.0.0.1 -n 3 > nul & del /q \""
                + BerkasCopot(lingkup) + "\" & rmdir \""
                + FolderProgram(lingkup) + "\"";
            Process.Start(new ProcessStartInfo("cmd.exe", perintah)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            });
        }
        return 0;
    }

    private static void HapusBerkas(string jalur)
    {
        try { if (File.Exists(jalur)) File.Delete(jalur); }
        catch { /* berkas sedang dipakai; biarkan */ }
    }

    // ---------------- pintasan (.lnk) ----------------

    private static void BuatPintasan(string jalurLnk, Lingkup l)
    {
        var folder = Path.GetDirectoryName(jalurLnk);
        if (folder is not null) Directory.CreateDirectory(folder);
        var tautan = (IShellLinkW)new ShellLink();
        tautan.SetPath(BerkasProgram(l));
        tautan.SetWorkingDirectory(FolderProgram(l));
        tautan.SetDescription(T(
            "Qwacky — kelola alias @duck.com kamu",
            "Qwacky — manage your @duck.com aliases"));
        tautan.SetIconLocation(BerkasProgram(l), 0);
        ((IPersistFile)tautan).Save(jalurLnk, true);
        Marshal.ReleaseComObject(tautan);
    }

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink { }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile,
            int cchMaxPath, IntPtr pfd, uint fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName,
            int cchMaxName);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir,
            int cchMaxPath);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs,
            int cchMaxPath);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath,
            int cchIconPath, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
        void Resolve(IntPtr hwnd, uint fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    // ---------------- kotak pesan Windows ----------------

    private const uint MB_OKCANCEL = 0x00000001;
    private const uint MB_YESNOCANCEL = 0x00000003;
    private const uint MB_YESNO = 0x00000004;
    private const uint MB_DEFBUTTON2 = 0x00000100;
    private const uint MB_ICONERROR = 0x00000010;
    private const uint MB_ICONQUESTION = 0x00000020;
    private const uint MB_ICONWARNING = 0x00000030;
    private const uint MB_ICONINFORMATION = 0x00000040;
    private const int IDOK = 1;
    private const int IDCANCEL = 2;
    private const int IDYES = 6;
    private const int IDNO = 7;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxW")]
    private static extern int MessageBoxW(IntPtr hWnd, string lpText,
        string lpCaption, uint uType);

    private static int Kotak(string teks, uint jenis)
        => MessageBoxW(IntPtr.Zero, teks,
            T("Pemasang Qwacky", "Qwacky Installer"), jenis);
}
