using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Principal;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Themes.Fluent2;
using Avalonia.Threading;
using Microsoft.Win32;

namespace QwackyPemasang;

/// <summary>
/// Pemasang Qwacky untuk Windows (buatan sendiri, dibangun dari
/// Linux bersama aplikasinya). Berkas rilisnya bernama
/// Qwacky-x64.exe. Tampilannya jendela wizard seperti pemasangan
/// program pada umumnya: Selamat datang, Pilihan pemasangan,
/// Pintasan, Memasang (bilah kemajuan), Selesai.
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
/// Berkas yang sama disalin sebagai Uninstall.exe di folder
/// program; dijalankan dengan /uninstall (atau bernama Uninstall)
/// ia membuka wizard pencopot serupa, dengan pilihan menyimpan
/// data akun. Data akun tiap pengguna tetap di %AppData%\Qwacky
/// masing-masing dan tidak disentuh kecuali pengguna memilih
/// menghapus datanya sendiri dengan jelas.
///
/// Pintasan .lnk dibuat lewat IShellLinkW, cara resmi pemasangan
/// program, supaya muncul di menu Start; dukungan COM bawaan
/// diaktifkan di Pemasang.csproj karena pemangkasan dulu
/// mematikannya dan membuat pemasang mati di PC pengguna.
/// Tulisan tangan format .lnk hanya jaring pengaman (Pintasan.cs).
///
/// Bahasa mengikuti bahasa Windows (Indonesia/English), bisa
/// dipaksa dengan /id atau /en. Pilihan lingkup bisa dipaksa
/// dengan /saya (atau /me) dan /semua (atau /all). /senyap atau
/// /silent memasang/mencopot tanpa jendela; bawaannya
/// hanya-untuk-saya, dan /senyap /semua tetap memunculkan jendela
/// izin administrator Windows bila belum berhak administrator.
/// </summary>
internal static class Program
{
    internal const string Versi = "1.0";
    internal const string Pengembang = "pixelxzet";

    internal enum Lingkup { Saya, Semua }

    internal static bool Id = true;       // bahasa Indonesia?
    internal static bool Senyap;
    internal static bool CopotMode;
    internal static Lingkup? Pilihan;     // dari argumen, bila ada
    internal static bool DesktopPilihan;  // dari argumen /desktop
    internal static bool HapusDataPilihan;
    internal static bool Langsung;        // sesudah elevasi: langsung proses

    internal static string T(string id, string en) => Id ? id : en;

    [STAThread]
    private static int Main(string[] args)
    {
        Id = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName
            .Equals("id", StringComparison.OrdinalIgnoreCase);
        foreach (var a in args)
        {
            var s = a.Trim().ToLowerInvariant();
            if (s is "/id" or "-id") Id = true;
            else if (s is "/en" or "-en") Id = false;
            else if (s is "/senyap" or "/silent" or "-senyap" or "-silent")
                Senyap = true;
            else if (s is "/uninstall" or "-uninstall" or "/copot" or "-copot")
                CopotMode = true;
            else if (s is "/saya" or "-saya" or "/me" or "-me"
                     or "/hanya-saya" or "-hanya-saya")
                Pilihan = Lingkup.Saya;
            else if (s is "/semua" or "-semua" or "/all" or "-all"
                     or "/machine" or "-machine")
                Pilihan = Lingkup.Semua;
            else if (s is "/desktop" or "-desktop") DesktopPilihan = true;
            else if (s is "/tanpa-desktop" or "-tanpa-desktop")
                DesktopPilihan = false;
            else if (s is "/hapus-data" or "-hapus-data")
                HapusDataPilihan = true;
            else if (s is "/langsung" or "-langsung") Langsung = true;
        }
        var namaSendiri = Path.GetFileNameWithoutExtension(
            Environment.ProcessPath ?? "");
        if (namaSendiri.Contains("uninstall", StringComparison.OrdinalIgnoreCase)
            || namaSendiri.Contains("copot", StringComparison.OrdinalIgnoreCase))
            CopotMode = true;

        if (Senyap) return JalankanSenyap();

        AppBuilder.Configure<AppPemasang>()
            .UsePlatformDetect()
            .StartWithClassicDesktopLifetime(args);
        return 0;
    }

    // ---------------- jalur & keadaan ----------------

    internal static string FolderProgram(Lingkup l) => l == Lingkup.Semua
        ? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "Qwacky")
        : Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "Programs", "Qwacky");

    internal static string BerkasProgram(Lingkup l)
        => Path.Combine(FolderProgram(l), "Qwacky.exe");

    internal static string BerkasCopot(Lingkup l)
        => Path.Combine(FolderProgram(l), "Uninstall.exe");

    // Menu Start memindai folder Programs di dalam Start Menu:
    //   saya  : %AppData%\Microsoft\Windows\Start Menu\Programs
    //   semua : %ProgramData%\Microsoft\Windows\Start Menu\Programs
    private static string PintasanStart(Lingkup l)
        => Pintasan.JalurMenuStart(Environment.GetFolderPath(
            l == Lingkup.Semua
                ? Environment.SpecialFolder.CommonStartMenu
                : Environment.SpecialFolder.StartMenu));

    private static string PintasanDesktop(Lingkup l)
        => Pintasan.JalurDesktop(Environment.GetFolderPath(
            l == Lingkup.Semua
                ? Environment.SpecialFolder.CommonDesktopDirectory
                : Environment.SpecialFolder.DesktopDirectory));

    private static RegistryKey AkarPanel(Lingkup l)
        => l == Lingkup.Semua ? Registry.LocalMachine : Registry.CurrentUser;

    private const string KunciPanel =
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Qwacky";

    internal static string FolderData => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Qwacky");

    internal static bool BerhakAdministrator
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

    internal static bool Terpasang(Lingkup l)
    {
        if (File.Exists(BerkasProgram(l))) return true;
        try
        {
            using var kunci = AkarPanel(l).OpenSubKey(KunciPanel);
            return kunci is not null;
        }
        catch { return false; }
    }

    internal static Lingkup LingkupCopot()
    {
        if (Pilihan is not null) return Pilihan.Value;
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

    internal static bool QwackySedangTerbuka(Lingkup l)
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

    /// <summary>
    /// Jalankan ulang diri sendiri dengan izin administrator lewat
    /// jendela izin resmi Windows (UAC), membawa pilihan yang sudah
    /// dibuat pengguna. Mengembalikan false bila izin dibatalkan.
    /// </summary>
    internal static bool JalankanSebagaiAdministrator(bool copot,
        bool desktop, bool hapusData, bool tungguSelesai)
    {
        var diriSendiri = Environment.ProcessPath;
        if (diriSendiri is null) return false;
        var argumen = (Id ? "/id" : "/en") + " /semua"
            + (copot ? " /uninstall" : "")
            + (desktop ? " /desktop" : " /tanpa-desktop")
            + (hapusData ? " /hapus-data" : "")
            + (Senyap ? " /senyap" : " /langsung");
        try
        {
            var proses = Process.Start(new ProcessStartInfo(diriSendiri, argumen)
            {
                UseShellExecute = true,
                Verb = "runas",
            });
            if (proses is null) return false;
            if (tungguSelesai) proses.WaitForExit();
            return true;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return false;   // pengguna membatalkan jendela izin
        }
    }

    // ---------------- inti pasang / copot ----------------

    internal static void PasangInti(Lingkup lingkup, bool desktop,
        Action<double, string>? kemajuan = null)
    {
        void Lapor(double persen, string id, string en)
            => kemajuan?.Invoke(persen, T(id, en));

        Lapor(3, "Menyiapkan folder pemasangan…",
            "Preparing the installation folder…");
        Directory.CreateDirectory(FolderProgram(lingkup));

        // Keluarkan aplikasi dari dalam pemasang.
        using (var sumber = Assembly.GetExecutingAssembly()
                   .GetManifestResourceStream("QwackyPemasang.payload.gz")
               ?? throw new InvalidOperationException("payload"))
        using (var gz = new GZipStream(sumber, CompressionMode.Decompress))
        using (var tujuan = new FileStream(BerkasProgram(lingkup),
                   FileMode.Create, FileAccess.Write, FileShare.None))
        {
            var penyangga = new byte[81920];
            int terbaca;
            while ((terbaca = gz.Read(penyangga, 0, penyangga.Length)) > 0)
            {
                tujuan.Write(penyangga, 0, terbaca);
                // Kemajuan dari posisi aliran terkompresi.
                var bagian = sumber.CanSeek && sumber.Length > 0
                    ? (double)sumber.Position / sumber.Length
                    : 0.5;
                Lapor(5 + bagian * 78, "Memasang berkas Qwacky…",
                    "Installing Qwacky files…");
            }
        }

        Lapor(86, "Menyiapkan pencopot…", "Preparing the uninstaller…");
        var diriSendiri = Environment.ProcessPath;
        if (diriSendiri is not null
            && !string.Equals(Path.GetFullPath(diriSendiri),
                Path.GetFullPath(BerkasCopot(lingkup)),
                StringComparison.OrdinalIgnoreCase))
        {
            try { File.Copy(diriSendiri, BerkasCopot(lingkup), true); }
            catch (IOException) { /* pen-copot lama masih dipakai; abaikan */ }
        }

        Lapor(91, "Membuat pintasan…", "Creating shortcuts…");
        BuatPintasan(PintasanStart(lingkup), lingkup);
        if (desktop) BuatPintasan(PintasanDesktop(lingkup), lingkup);

        Lapor(95, "Mendaftarkan ke panel program…",
            "Registering with the programs panel…");
        DaftarPanel(lingkup);

        // Keadaan campuran: baru memasang untuk semua pengguna,
        // bersihkan pemasangan hanya-untuk-saya yang lama supaya
        // tidak ada dua Qwacky dan dua entri panel.
        if (lingkup == Lingkup.Semua) BersihkanPasanganSaya();

        Lapor(100, "Selesai.", "Done.");
    }

    internal static void CopotInti(Lingkup lingkup, bool hapusData,
        Action<double, string>? kemajuan = null)
    {
        void Lapor(double persen, string id, string en)
            => kemajuan?.Invoke(persen, T(id, en));

        Lapor(15, "Menghapus pintasan…", "Removing shortcuts…");
        HapusBerkas(PintasanStart(lingkup));
        HapusBerkas(PintasanDesktop(lingkup));

        Lapor(35, "Menghapus dari panel program…",
            "Removing from the programs panel…");
        try
        {
            AkarPanel(lingkup).DeleteSubKeyTree(KunciPanel,
                throwOnMissingSubKey: false);
        }
        catch { /* entri panel sudah tidak ada */ }

        Lapor(60, "Menghapus berkas program…", "Removing program files…");
        HapusBerkas(BerkasProgram(lingkup));

        if (hapusData)
        {
            Lapor(82, "Menghapus data akun…", "Deleting account data…");
            try { Directory.Delete(FolderData, recursive: true); }
            catch { /* data mungkin sedang dipakai */ }
        }
        Lapor(100, "Selesai.", "Done.");
    }

    /// <summary>
    /// Hapus pen-copot ini sendiri + folder programnya sesaat
    /// sesudah proses berakhir (berkas yang sedang berjalan tidak
    /// bisa menghapus dirinya sendiri).
    /// </summary>
    internal static void JadwalkanHapusDiri(Lingkup lingkup)
    {
        var diriSendiri = Environment.ProcessPath;
        if (diriSendiri is null
            || !string.Equals(Path.GetFullPath(diriSendiri),
                Path.GetFullPath(BerkasCopot(lingkup)),
                StringComparison.OrdinalIgnoreCase))
            return;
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

    private static int JalankanSenyap()
    {
        try
        {
            if (CopotMode)
            {
                var lingkup = LingkupCopot();
                if (lingkup == Lingkup.Semua && !BerhakAdministrator)
                    return JalankanSebagaiAdministrator(
                        copot: true, DesktopPilihan, HapusDataPilihan,
                        tungguSelesai: true) ? 0 : 1;
                if (QwackySedangTerbuka(lingkup)) return 1;
                CopotInti(lingkup, HapusDataPilihan);
                JadwalkanHapusDiri(lingkup);
                return 0;
            }
            var l = Pilihan ?? Lingkup.Saya;
            if (l == Lingkup.Semua && !BerhakAdministrator)
                return JalankanSebagaiAdministrator(
                    copot: false, DesktopPilihan, false,
                    tungguSelesai: true) ? 0 : 1;
            if (QwackySedangTerbuka(l)) return 1;
            PasangInti(l, DesktopPilihan);
            return 0;
        }
        catch
        {
            return 1;
        }
    }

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

    private static void HapusBerkas(string jalur)
    {
        try { if (File.Exists(jalur)) File.Delete(jalur); }
        catch { /* berkas sedang dipakai; biarkan */ }
        // Pintasan yang hilang diberi tahukan ke Windows supaya
        // menu Start/desktop menyegar (pencopotan dari tempat
        // yang sama persis dengan pemasangannya).
        if (jalur.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            Pintasan.BeriTahuHapus(jalur);
    }

    private static void BuatPintasan(string jalurLnk, Lingkup l)
    {
        // Pintasan dibuat lewat IShellLinkW, cara resmi pemasangan
        // program, supaya dikenali menu Start; tulisan tangan
        // hanya jaring pengaman bila COM gagal (lihat Pintasan.cs).
        Pintasan.BuatBerkas(jalurLnk,
            BerkasProgram(l), FolderProgram(l),
            T("Qwacky — kelola alias @duck.com kamu",
              "Qwacky — manage your @duck.com aliases"),
            BerkasProgram(l));
    }
}

/// <summary>Aplikasi Avalonia pemasang (tema mengikuti Windows).</summary>
internal sealed class AppPemasang : Application
{
    public override void Initialize()
    {
        Styles.Add(new Fluent2Theme());
        RequestedThemeVariant =
            Avalonia.Styling.ThemeVariant.Default;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new JendelaWizard();
        base.OnFrameworkInitializationCompleted();
    }
}

/// <summary>
/// Jendela wizard pemasang/pencopot: kepala logo + nama + versi,
/// isi langkah, kaki tombol Kembali/Lanjut/Batal.
/// </summary>
internal sealed class JendelaWizard : Window
{
    private enum Halaman
    {
        Sambutan, Pilihan, Pintasan, Proses, Selesai, Pesan
    }

    private static readonly IBrush Oranye =
        new SolidColorBrush(Color.Parse("#FF9F19"));

    private readonly ContentControl _isi = new();
    private readonly TextBlock _judulLangkah = new()
    {
        FontSize = 15,
        FontWeight = FontWeight.SemiBold,
        VerticalAlignment = VerticalAlignment.Center,
    };
    private readonly Button _tombolKembali = new();
    private readonly Button _tombolLanjut = new();
    private readonly Button _tombolBatal = new();

    private Halaman _halaman;
    private bool _sedangProses;
    private bool _sudahSelesai;
    private string _pesanJudul = "";
    private string _pesanIsi = "";
    private Halaman _pesanKembaliKe = Halaman.Pilihan;

    // Pilihan pengguna
    private Program.Lingkup _lingkup =
        Program.Pilihan ?? Program.Lingkup.Saya;
    private bool _desktop = Program.DesktopPilihan;
    private bool _hapusData = Program.HapusDataPilihan;
    private bool _bukaSekarang = true;

    private static string T(string id, string en) => Program.T(id, en);

    public JendelaWizard()
    {
        Title = Program.CopotMode
            ? T("Copot Qwacky", "Uninstall Qwacky")
            : T("Pemasang Qwacky", "Qwacky Installer");
        Width = 620;
        Height = 470;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        try
        {
            using var s = AssetLoader.Open(
                new Uri("avares://Qwacky-x64/Assets/qwacky.png"));
            Icon = new WindowIcon(s);
        }
        catch { /* ikon jendela hanya hiasan */ }

        var akar = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
        };
        akar.Children.Add(BuatKepala());
        Grid.SetRow(_isi, 1);
        akar.Children.Add(_isi);
        var kaki = BuatKaki();
        Grid.SetRow(kaki, 2);
        akar.Children.Add(kaki);
        Content = akar;

        Closing += (_, e) =>
        {
            if (_sedangProses) e.Cancel = true;
        };

        if (Program.Langsung)
        {
            // Baru saja mendapat izin administrator: langsung ke
            // langkah memasang/mencopot dengan pilihan sebelumnya.
            _lingkup = Program.Pilihan ?? Program.Lingkup.Semua;
            Tampil(Halaman.Proses);
            Loaded += async (_, _) => await JalankanProses();
        }
        else
        {
            Tampil(Halaman.Sambutan);
        }
    }

    private Control BuatKepala()
    {
        var baris = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Margin = new Thickness(24, 18, 24, 14),
        };
        try
        {
            baris.Children.Add(new Image
            {
                Width = 44,
                Height = 44,
                Source = new Bitmap(AssetLoader.Open(
                    new Uri("avares://Qwacky-x64/Assets/qwacky.png"))),
            });
        }
        catch { /* logo hanya hiasan */ }
        var teks = new StackPanel { Spacing = 1 };
        teks.Children.Add(new TextBlock
        {
            Text = "Qwacky " + Program.Versi,
            FontSize = 19,
            FontWeight = FontWeight.Bold,
            Foreground = Oranye,
        });
        teks.Children.Add(_judulLangkah);
        baris.Children.Add(teks);

        var bungkus = new StackPanel();
        bungkus.Children.Add(baris);
        bungkus.Children.Add(new Border
        {
            Height = 1,
            Background = new SolidColorBrush(Color.Parse("#33808080")),
        });
        return bungkus;
    }

    private Control BuatKaki()
    {
        _tombolBatal.Content = T("Batal", "Cancel");
        _tombolKembali.Content = T("‹ Kembali", "‹ Back");
        foreach (var tombol in new[]
                 { _tombolBatal, _tombolKembali, _tombolLanjut })
        {
            tombol.FontSize = 13.5;
            tombol.Padding = new Thickness(18, 7);
            tombol.CornerRadius = new CornerRadius(6);
            tombol.MinWidth = 96;
        }
        _tombolLanjut.Background = Oranye;
        _tombolLanjut.Foreground = Brushes.White;
        _tombolLanjut.FontWeight = FontWeight.SemiBold;

        _tombolBatal.Click += (_, _) => Close();
        _tombolKembali.Click += (_, _) => Kembali();
        _tombolLanjut.Click += async (_, _) => await Lanjut();

        var kanan = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        kanan.Children.Add(_tombolBatal);
        kanan.Children.Add(_tombolKembali);
        kanan.Children.Add(_tombolLanjut);

        var baris = new Grid
        {
            Margin = new Thickness(24, 14, 24, 18),
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
        };
        baris.Children.Add(new TextBlock
        {
            Text = "Qwacky " + Program.Versi + " • " + Program.Pengembang,
            FontSize = 12,
            Opacity = 0.65,
            VerticalAlignment = VerticalAlignment.Center,
        });
        Grid.SetColumn(kanan, 1);
        baris.Children.Add(kanan);

        var bungkus = new StackPanel();
        bungkus.Children.Add(new Border
        {
            Height = 1,
            Background = new SolidColorBrush(Color.Parse("#33808080")),
        });
        bungkus.Children.Add(baris);
        return bungkus;
    }

    // ---------------- navigasi ----------------

    private void Tampil(Halaman halaman)
    {
        _halaman = halaman;
        _isi.Content = halaman switch
        {
            Halaman.Sambutan => HalamanSambutan(),
            Halaman.Pilihan => HalamanPilihan(),
            Halaman.Pintasan => HalamanPintasan(),
            Halaman.Proses => HalamanProses(),
            Halaman.Selesai => HalamanSelesai(),
            _ => HalamanPesan(),
        };
        _judulLangkah.Text = halaman switch
        {
            Halaman.Sambutan => Program.CopotMode
                ? T("Mencopot Qwacky", "Removing Qwacky")
                : T("Selamat datang", "Welcome"),
            Halaman.Pilihan => T("Pilihan pemasangan", "Installation options"),
            Halaman.Pintasan => T("Pintasan", "Shortcuts"),
            Halaman.Proses => Program.CopotMode
                ? T("Mencopot…", "Removing…")
                : T("Memasang…", "Installing…"),
            Halaman.Selesai => T("Selesai", "Finished"),
            _ => _pesanJudul,
        };
        _tombolKembali.IsVisible = halaman is Halaman.Pilihan
            or Halaman.Pintasan or Halaman.Pesan;
        _tombolBatal.IsVisible = halaman is not Halaman.Proses
            and not Halaman.Selesai;
        _tombolLanjut.IsVisible = halaman is not Halaman.Proses;
        _tombolLanjut.Content = halaman switch
        {
            Halaman.Sambutan => Program.CopotMode
                ? T("Copot ›", "Remove ›")
                : T("Lanjut ›", "Next ›"),
            Halaman.Pintasan => T("Pasang", "Install"),
            Halaman.Selesai => T("Selesai", "Finish"),
            Halaman.Pesan => T("Kembali", "Back"),
            _ => T("Lanjut ›", "Next ›"),
        };
        if (halaman == Halaman.Pesan) _tombolKembali.IsVisible = false;
    }

    private void Kembali()
    {
        Tampil(_halaman switch
        {
            Halaman.Pilihan => Halaman.Sambutan,
            Halaman.Pintasan => Halaman.Pilihan,
            _ => Halaman.Sambutan,
        });
    }

    private async Task Lanjut()
    {
        switch (_halaman)
        {
            case Halaman.Sambutan:
                if (Program.CopotMode) await MulaiCopot();
                else Tampil(Halaman.Pilihan);
                break;
            case Halaman.Pilihan:
                Tampil(Halaman.Pintasan);
                break;
            case Halaman.Pintasan:
                await MulaiPasang();
                break;
            case Halaman.Pesan:
                Tampil(_pesanKembaliKe);
                break;
            case Halaman.Selesai:
                SelesaiDanTutup();
                break;
        }
    }

    private void TampilPesan(string judul, string isi, Halaman kembaliKe)
    {
        _pesanJudul = judul;
        _pesanIsi = isi;
        _pesanKembaliKe = kembaliKe;
        Tampil(Halaman.Pesan);
    }

    private async Task MulaiPasang()
    {
        if (Program.QwackySedangTerbuka(_lingkup))
        {
            TampilPesan(T("Qwacky sedang terbuka", "Qwacky is running"),
                T("Qwacky sepertinya sedang terbuka. Tutup Qwacky " +
                  "dulu, lalu tekan Pasang lagi.",
                  "Qwacky seems to be running. Close Qwacky first, " +
                  "then press Install again."),
                Halaman.Pintasan);
            return;
        }
        if (_lingkup == Program.Lingkup.Semua
            && !Program.BerhakAdministrator)
        {
            var diizinkan = Program.JalankanSebagaiAdministrator(
                copot: false, _desktop, false, tungguSelesai: false);
            if (diizinkan)
            {
                Close();   // wizard berizin administrator meneruskan
                return;
            }
            TampilPesan(
                T("Izin administrator dibatalkan",
                  "Administrator permission cancelled"),
                T("Tanpa izin administrator, Qwacky tidak bisa " +
                  "dipasang untuk semua pengguna.\n\nKamu tetap bisa " +
                  "memilih \"Hanya untuk saya\" — tanpa izin " +
                  "administrator sama sekali.",
                  "Without administrator permission, Qwacky cannot " +
                  "be installed for all users.\n\nYou can still " +
                  "choose \"Just for me\" — no administrator " +
                  "permission needed at all."),
                Halaman.Pilihan);
            return;
        }
        Tampil(Halaman.Proses);
        await JalankanProses();
    }

    private async Task MulaiCopot()
    {
        var lingkup = Program.LingkupCopot();
        _lingkup = lingkup;
        if (Program.QwackySedangTerbuka(lingkup))
        {
            TampilPesan(T("Qwacky sedang terbuka", "Qwacky is running"),
                T("Qwacky sepertinya sedang terbuka. Tutup Qwacky " +
                  "dulu, lalu coba mencopot lagi.",
                  "Qwacky seems to be running. Close Qwacky first, " +
                  "then try removing it again."),
                Halaman.Sambutan);
            return;
        }
        if (lingkup == Program.Lingkup.Semua
            && !Program.BerhakAdministrator)
        {
            var diizinkan = Program.JalankanSebagaiAdministrator(
                copot: true, false, _hapusData, tungguSelesai: false);
            if (diizinkan)
            {
                Close();
                return;
            }
            TampilPesan(
                T("Izin administrator dibatalkan",
                  "Administrator permission cancelled"),
                T("Qwacky terpasang untuk semua pengguna, jadi " +
                  "mencopotnya juga membutuhkan izin administrator. " +
                  "Tidak ada yang diubah.",
                  "Qwacky is installed for all users, so removing " +
                  "it also needs administrator permission. " +
                  "Nothing was changed."),
                Halaman.Sambutan);
            return;
        }
        Tampil(Halaman.Proses);
        await JalankanProses();
    }

    private ProgressBar? _bilah;
    private TextBlock? _statusProses;

    private async Task JalankanProses()
    {
        _sedangProses = true;
        try
        {
            var lingkup = _lingkup;
            var desktop = _desktop;
            var hapusData = _hapusData;
            await Task.Run(() =>
            {
                void Kemajuan(double persen, string status)
                    => Dispatcher.UIThread.Post(() =>
                    {
                        if (_bilah is not null) _bilah.Value = persen;
                        if (_statusProses is not null)
                            _statusProses.Text = status;
                    });
                if (Program.CopotMode)
                    Program.CopotInti(lingkup, hapusData, Kemajuan);
                else
                    Program.PasangInti(lingkup, desktop, Kemajuan);
            });
            _sudahSelesai = true;
            Tampil(Halaman.Selesai);
        }
        catch
        {
            // Pesan manusiawi; rincian teknis tidak ditampilkan.
            TampilPesan(
                Program.CopotMode
                    ? T("Pencopotan tidak selesai", "Removal did not finish")
                    : T("Pemasangan tidak selesai", "Installation did not finish"),
                Program.CopotMode
                    ? T("Maaf, Qwacky belum berhasil dicopot.\n\n" +
                        "Tutup Qwacky bila sedang terbuka, lalu coba " +
                        "lagi dari panel program Windows.",
                        "Sorry, Qwacky could not be removed.\n\n" +
                        "Close Qwacky if it is running, then try " +
                        "again from the Windows programs panel.")
                    : T("Maaf, pemasangan Qwacky tidak selesai.\n\n" +
                        "Tutup Qwacky bila sedang terbuka, lalu coba " +
                        "lagi. Bila masih gagal, kamu tetap bisa " +
                        "memakai Qwacky-Portabel-x64.exe yang tinggal " +
                        "diklik tanpa dipasang.\n\n" +
                        "Data akun dan aliasmu tidak terpengaruh.",
                        "Sorry, Qwacky could not be installed.\n\n" +
                        "Close Qwacky if it is running, then try " +
                        "again. If it still fails, you can use " +
                        "Qwacky-Portabel-x64.exe instead, which runs " +
                        "without installing.\n\n" +
                        "Your account and alias data is not affected."),
                Program.CopotMode ? Halaman.Sambutan : Halaman.Pintasan);
        }
        finally
        {
            _sedangProses = false;
        }
    }

    private void SelesaiDanTutup()
    {
        if (Program.CopotMode)
        {
            Program.JadwalkanHapusDiri(_lingkup);
        }
        else if (_bukaSekarang && _lingkup == Program.Lingkup.Saya)
        {
            try
            {
                Process.Start(new ProcessStartInfo(
                    Program.BerkasProgram(_lingkup))
                { UseShellExecute = true });
            }
            catch { /* pengguna bisa membuka dari menu Start */ }
        }
        Close();
    }

    // ---------------- halaman ----------------

    private static TextBlock Judul(string teks) => new()
    {
        Text = teks,
        FontSize = 17,
        FontWeight = FontWeight.SemiBold,
        TextWrapping = TextWrapping.Wrap,
    };

    private static TextBlock Isi(string teks, double opacity = 1) => new()
    {
        Text = teks,
        FontSize = 13.5,
        TextWrapping = TextWrapping.Wrap,
        Opacity = opacity,
        LineHeight = 20,
    };

    private static StackPanel Kolom(params Control[] anak)
    {
        var kolom = new StackPanel
        {
            Spacing = 14,
            Margin = new Thickness(28, 22, 28, 10),
        };
        foreach (var a in anak) kolom.Children.Add(a);
        return kolom;
    }

    private Control HalamanSambutan()
    {
        if (Program.CopotMode)
        {
            var simpan = new RadioButton
            {
                GroupName = "data",
                FontSize = 13.5,
                IsChecked = !_hapusData,
                Content = T(
                    "Simpan data akun dan alias saya (disarankan)",
                    "Keep my account and alias data (recommended)"),
            };
            var hapus = new RadioButton
            {
                GroupName = "data",
                FontSize = 13.5,
                IsChecked = _hapusData,
                Content = T(
                    "Hapus juga data akun dan alias saya di PC ini",
                    "Also delete my account and alias data on this PC"),
            };
            simpan.IsCheckedChanged += (_, _) =>
            { if (simpan.IsChecked == true) _hapusData = false; };
            hapus.IsCheckedChanged += (_, _) =>
            { if (hapus.IsChecked == true) _hapusData = true; };

            return Kolom(
                Judul(T("Copot Qwacky dari PC ini?",
                    "Remove Qwacky from this PC?")),
                Isi(T("Berkas program dan pintasannya akan dihapus" +
                      (Program.LingkupCopot() == Program.Lingkup.Semua
                          ? " untuk semua pengguna" : "") + ".",
                      "The program files and shortcuts will be deleted" +
                      (Program.LingkupCopot() == Program.Lingkup.Semua
                          ? " for all users" : "") + ".")),
                simpan,
                Isi(T("Data yang disimpan tetap aman dan kembali " +
                      "dengan sendirinya bila Qwacky dipasang lagi. " +
                      "Data pengguna lain di PC ini tidak disentuh.",
                      "Kept data stays safe and returns by itself if " +
                      "Qwacky is installed again. Other users' data " +
                      "on this PC is not touched."), 0.75),
                hapus);
        }

        return Kolom(
            Judul(T("Selamat datang di Pemasang Qwacky",
                "Welcome to the Qwacky Installer")),
            Isi(T("Qwacky adalah rumah untuk semua alias @duck.com " +
                  "kamu — buat, kelola, dan kirim email dari alias " +
                  "langsung di PC Windows ini. Pemasang ini akan " +
                  "menyiapkan Qwacky " + Program.Versi + " di PC kamu.",
                  "Qwacky is a home for all your @duck.com aliases — " +
                  "create, manage, and send email from aliases right " +
                  "on this Windows PC. This installer will set up " +
                  "Qwacky " + Program.Versi + " on your PC.")),
            Isi(T("Data akun dan aliasmu (bila sudah pernah memakai " +
                  "Qwacky) tetap utuh selama pemasangan.",
                  "Your account and alias data (if you have used " +
                  "Qwacky before) stays intact during installation.")),
            Isi(T("Qwacky adalah aplikasi tidak resmi untuk DuckDuckGo " +
                  "Email Protection, dikembangkan oleh " +
                  Program.Pengembang + ".",
                  "Qwacky is an unofficial app for DuckDuckGo Email " +
                  "Protection, developed by " + Program.Pengembang + "."),
                0.7));
    }

    private Control HalamanPilihan()
    {
        var saya = new RadioButton
        {
            GroupName = "lingkup",
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            IsChecked = _lingkup == Program.Lingkup.Saya,
            Content = T("Hanya untuk saya (disarankan)",
                "Just for me (recommended)"),
        };
        var semua = new RadioButton
        {
            GroupName = "lingkup",
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            IsChecked = _lingkup == Program.Lingkup.Semua,
            Content = T("Untuk semua pengguna di PC ini",
                "For all users on this PC"),
        };
        var peringatan = Isi(T(
            "Catatan: Qwacky sudah terpasang untuk semua pengguna " +
            "di PC ini, jadi akunmu sudah bisa memakainya dari menu " +
            "Start. Memasang lagi hanya untuk akunmu akan membuat " +
            "dua Qwacky di PC ini.",
            "Note: Qwacky is already installed for all users on " +
            "this PC, so your account can already use it from the " +
            "Start menu. Installing again just for your account " +
            "would put two Qwackys on this PC."), 0.85);
        peringatan.IsVisible =
            _lingkup == Program.Lingkup.Saya
            && Program.Terpasang(Program.Lingkup.Semua);

        saya.IsCheckedChanged += (_, _) =>
        {
            if (saya.IsChecked != true) return;
            _lingkup = Program.Lingkup.Saya;
            peringatan.IsVisible =
                Program.Terpasang(Program.Lingkup.Semua);
        };
        semua.IsCheckedChanged += (_, _) =>
        {
            if (semua.IsChecked != true) return;
            _lingkup = Program.Lingkup.Semua;
            peringatan.IsVisible = false;
        };

        var keteranganSaya = Isi(T(
            "Tanpa izin administrator. Qwacky hanya muncul di akun " +
            "Windows kamu, di menu Start dan panel program kamu.",
            "No administrator permission. Qwacky only appears in " +
            "your Windows account, in your Start menu and programs " +
            "panel."), 0.8);
        keteranganSaya.Margin = new Thickness(28, -8, 0, 0);
        var keteranganSemua = Isi(T(
            "Windows akan meminta izin administrator. Semua akun di " +
            "PC ini bisa memakai Qwacky dari menu Start mereka. " +
            "Data akun tiap pengguna tetap terpisah dan aman di " +
            "akun masing-masing.",
            "Windows will ask for administrator permission. Every " +
            "account on this PC can use Qwacky from their Start " +
            "menu. Each user's account data stays separate and " +
            "safe in their own account."), 0.8);
        keteranganSemua.Margin = new Thickness(28, -8, 0, 0);

        return Kolom(
            Judul(T("Qwacky dipasang untuk siapa?",
                "Who should Qwacky be installed for?")),
            saya, keteranganSaya,
            semua, keteranganSemua,
            peringatan);
    }

    private Control HalamanPintasan()
    {
        var centang = new CheckBox
        {
            FontSize = 13.5,
            IsChecked = _desktop,
            Content = _lingkup == Program.Lingkup.Semua
                ? T("Buat pintasan Qwacky di desktop semua pengguna",
                    "Create a Qwacky shortcut on every user's desktop")
                : T("Buat pintasan Qwacky di desktop",
                    "Create a Qwacky shortcut on the desktop"),
        };
        centang.IsCheckedChanged += (_, _) =>
            _desktop = centang.IsChecked == true;

        return Kolom(
            Judul(T("Pintasan dan folder pemasangan",
                "Shortcuts and installation folder")),
            Isi(T("Pintasan menu Start selalu dibuat" +
                  (_lingkup == Program.Lingkup.Semua
                      ? " untuk semua pengguna." : " untuk akun kamu."),
                  "A Start menu shortcut is always created" +
                  (_lingkup == Program.Lingkup.Semua
                      ? " for all users." : " for your account."))),
            centang,
            Isi(T("Qwacky akan dipasang di:\n", "Qwacky will be installed in:\n")
                + Program.FolderProgram(_lingkup), 0.85),
            Isi(T("Tekan Pasang untuk mulai. Data akun dan aliasmu " +
                  "tidak disentuh selama pemasangan.",
                  "Press Install to begin. Your account and alias " +
                  "data is not touched during installation."), 0.8));
    }

    private Control HalamanProses()
    {
        _bilah = new ProgressBar
        {
            Minimum = 0,
            Maximum = 100,
            Value = 0,
            Height = 14,
            Foreground = Oranye,
        };
        _statusProses = Isi(T("Menyiapkan…", "Preparing…"), 0.85);
        return Kolom(
            Judul(Program.CopotMode
                ? T("Mencopot Qwacky…", "Removing Qwacky…")
                : T("Memasang Qwacky " + Program.Versi + "…",
                    "Installing Qwacky " + Program.Versi + "…")),
            _bilah,
            _statusProses,
            Isi(T("Sebentar saja. Jangan tutup jendela ini.",
                "Just a moment. Please do not close this window."), 0.7));
    }

    private Control HalamanSelesai()
    {
        if (Program.CopotMode)
        {
            var lainMasihAda = Program.Terpasang(
                _lingkup == Program.Lingkup.Semua
                    ? Program.Lingkup.Saya
                    : Program.Lingkup.Semua);
            return Kolom(
                Judul(T("Qwacky sudah dicopot", "Qwacky has been removed")),
                Isi(_hapusData
                    ? T("Berkas program, pintasan, dan data akun di PC " +
                        "ini sudah dihapus.",
                        "The program files, shortcuts, and account " +
                        "data on this PC have been deleted.")
                    : T("Berkas program dan pintasannya sudah dihapus. " +
                        "Data akun dan aliasmu tetap tersimpan di PC " +
                        "ini dan kembali bila Qwacky dipasang lagi.",
                        "The program files and shortcuts have been " +
                        "deleted. Your account and alias data stays " +
                        "on this PC and returns if Qwacky is " +
                        "installed again.")),
                lainMasihAda
                    ? Isi(T("Catatan: Qwacky masih terpasang " +
                            (_lingkup == Program.Lingkup.Semua
                                ? "hanya untuk akun ini."
                                : "untuk semua pengguna di PC ini."),
                            "Note: Qwacky is still installed " +
                            (_lingkup == Program.Lingkup.Semua
                                ? "just for this account."
                                : "for all users on this PC.")), 0.85)
                    : Isi(T("Terima kasih sudah memakai Qwacky.",
                        "Thank you for using Qwacky."), 0.85));
        }

        var kolom = Kolom(
            Judul(T("Pemasangan selesai", "Installation complete")),
            Isi(_lingkup == Program.Lingkup.Semua
                ? T("Qwacky " + Program.Versi + " sudah terpasang " +
                    "untuk semua pengguna di PC ini.\n\nBuka Qwacky " +
                    "dari menu Start.",
                    "Qwacky " + Program.Versi + " is installed for " +
                    "all users on this PC.\n\nOpen Qwacky from the " +
                    "Start menu.")
                : T("Qwacky " + Program.Versi + " sudah terpasang " +
                    "untuk akun Windows kamu. Kamu bisa membukanya " +
                    "kapan pun dari menu Start.",
                    "Qwacky " + Program.Versi + " is installed for " +
                    "your Windows account. You can open it any time " +
                    "from the Start menu.")));
        if (_lingkup == Program.Lingkup.Saya)
        {
            var centang = new CheckBox
            {
                FontSize = 13.5,
                IsChecked = _bukaSekarang,
                Content = T("Buka Qwacky sekarang", "Open Qwacky now"),
            };
            centang.IsCheckedChanged += (_, _) =>
                _bukaSekarang = centang.IsChecked == true;
            kolom.Children.Add(centang);
        }
        return kolom;
    }

    private Control HalamanPesan()
        => Kolom(Judul(_pesanJudul), Isi(_pesanIsi));
}
