using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using FluentAvalonia.Styling;
using FluentAvalonia.UI.Controls;

namespace Qwacky;

/// <summary>
/// Jendela utama Qwacky Windows.
/// - Bilah judul DIGAMBAR SENDIRI menyatu dengan kepala jendela
///   (0.3, usul pengguna): logo + Qwacky di kiri, Pin/minimize/maximize/
///   close berderet di kanan atas. Bilah judul Windows dimatikan
///   (BorderOnly) karena di Windows 10 tulisannya tidak bisa
///   disembunyikan (Qwacky dobel) dan pojoknya tidak mau membulat.
///   Seluruh bilah atas milik aplikasi, jadi tidak ada wilayah
///   tombol Windows yang menelan klik Pin (bug tahap 0).
/// - Jendela transparan + bingkai padat membulat: pojok membulat
///   juga di Windows 10, isi tetap latar PADAT seperti gambar
///   contoh (bukan kaca/Mica; masukan pengguna: tulisan pudar di
///   latar putih).
/// - Dua bentuk: lebar (menu samping kiri gaya Windows) dan pin
///   ramping 330x540 (menu bawah, selalu di atas aplikasi lain).
/// </summary>
public class MainWindow : Window
{
    private static readonly IBrush Oranye = new SolidColorBrush(Color.Parse("#FF9F19"));
    private static readonly IBrush Hijau = new SolidColorBrush(Color.Parse("#2E9E4F"));
    private static readonly IBrush Abu = new SolidColorBrush(Color.Parse("#8A8A8A"));
    // Warna kartu mengikuti tema; diisi TerapkanTema().
    private static IBrush KartuLatar = new SolidColorBrush(Color.Parse("#FFFFFF"));
    private static IBrush KartuGaris = new SolidColorBrush(Color.Parse("#E5E5E5"));
    private static IBrush KotakModalLatar = new SolidColorBrush(Color.Parse("#FFFFFF"));

    private readonly Store _store = new();
    private AccountData? _akun;
    private string _tokenMasuk = "";
    private string _kunciAlamat = "";
    private string _pendingUsername = "";
    private bool _pinned;
    private string _halaman = "beranda";
    private string _cari = "";
    private int _kirimUlangSisa;
    private DispatcherTimer? _timerKirimUlang;
    private DispatcherTimer? _timerToast;

    // Pil alias yang sedang tampil, per alamat (0.9, glitch
    // on/off): status yang berubah memperbarui barisnya saja di
    // tempat, tanpa menggambar ulang seluruh halaman yang
    // terlihat seperti loading/berkedip dan menggeser guliran.
    private readonly Dictionary<string, List<Action<bool?>>> _pilTerlihat = new();
    // Tulisan hitungan Aktif/Mati di kartu ringkasan Beranda
    // lebar, supaya ikut diperbarui di tempat saat pil ditekan.
    private TextBlock? _teksHitungAktif;
    private TextBlock? _teksHitungMati;

    private readonly Grid _root = new();
    private readonly Border _bingkai = new();
    private readonly ContentControl _isi = new();
    private Button _pinButton = new();
    private Button _tombolMin = new();
    private Button _tombolMax = new();
    private Button _tombolTutup = new();
    private Control? _kepala;
    private readonly Border _toast = new();
    private readonly TextBlock _toastText = new();
    private readonly Grid _modal = new();
    private TaskCompletionSource<bool>? _modalTcs;

    public MainWindow()
    {
        Title = Teks.NamaApp;
        Teks.Inggris = _store.Data.Bahasa == "en";
        Width = Math.Max(680, _store.Data.WideWidth);
        Height = Math.Max(520, _store.Data.WideHeight);
        MinWidth = 680;
        MinHeight = 520;
        // Bilah judul digambar sendiri (0.3): dekorasi Windows hanya
        // menyisakan tepi tarik untuk mengubah ukuran. Judul jendela
        // tetap "Qwacky" untuk bilah tugas/Alt+Tab, tapi tidak ada
        // lagi tulisan dobel di bilah atas.
        WindowDecorations = WindowDecorations.BorderOnly;
        ExtendClientAreaToDecorationsHint = true;
        ExtendClientAreaTitleBarHeightHint = -1;
        // Jendela transparan HANYA supaya pojok bingkai membulat
        // terlihat di Windows 10; isinya latar padat (bukan kaca).
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Background = Brushes.Transparent;
        try
        {
            using var s = AssetLoader.Open(new Uri("avares://Qwacky/Assets/qwacky.png"));
            Icon = new WindowIcon(s);
        }
        catch { }

        _root.RowDefinitions = new RowDefinitions("Auto,*");
        _kepala = BuatKepala();
        _root.Children.Add(_kepala);
        Grid.SetRow(_isi, 1);
        _root.Children.Add(_isi);

        // Toast pemberitahuan singkat di bawah tengah
        _toastText.Foreground = Brushes.White;
        _toastText.FontWeight = FontWeight.SemiBold;
        _toast.Child = _toastText;
        _toast.Background = new SolidColorBrush(Color.FromArgb(225, 32, 32, 32));
        _toast.CornerRadius = new CornerRadius(10);
        _toast.Padding = new Thickness(16, 10);
        _toast.HorizontalAlignment = HorizontalAlignment.Center;
        _toast.VerticalAlignment = VerticalAlignment.Bottom;
        _toast.Margin = new Thickness(0, 0, 0, 28);
        _toast.IsVisible = false;
        Grid.SetRowSpan(_toast, 2);
        _root.Children.Add(_toast);

        // Lapisan modal untuk konfirmasi (mis. buang ke sampah)
        _modal.Background = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0));
        _modal.IsVisible = false;
        Grid.SetRowSpan(_modal, 2);
        _root.Children.Add(_modal);

        // Bingkai padat membulat membungkus seluruh isi; warna diisi
        // TerapkanTema(), pojok diluruskan saat jendela penuh.
        _bingkai.Child = _root;
        _bingkai.CornerRadius = new CornerRadius(12);
        _bingkai.BorderThickness = new Thickness(1);
        _bingkai.ClipToBounds = true;
        Content = _bingkai;
        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty) SegarkanTombolJendela();
        };
        Closing += (_, _) => SimpanUkuranJendela();
        // Tema mengikuti Windows: latar padat + bilah judul menyatu.
        // Opened: gagang jendela Windows baru siap untuk warna caption.
        Opened += (_, _) =>
        {
            TerapkanTema();
            // Posisi tersimpan bisa saja di luar layar (mis. monitor
            // dicabut); jaga jendela utuh terlihat saat dibuka.
            JagaDiDalamLayar();
        };
        ActualThemeVariantChanged += (_, _) =>
        {
            TerapkanTema();
            // Kartu-kartu digambar ulang supaya warnanya ikut tema baru.
            // Layar Masuk tidak digambar ulang (isian tidak hilang);
            // di sana hanya latar jendela yang berubah.
            if (_akun != null) TampilKerangka();
        };
        TerapkanModeTema();
        TerapkanTema();

        MulaiSesi();
    }

    // ---------- tema padat + bilah judul menyatu ----------

    private bool TemaGelap => _store.Data.TemaMode switch
    {
        "gelap" => true,
        "terang" => false,
        _ => ActualThemeVariant == ThemeVariant.Dark,
    };

    /// <summary>Terapkan pilihan tema Pengaturan (Terang/Gelap/Ikut Windows).</summary>
    private void TerapkanModeTema()
    {
        var app = Application.Current;
        if (app == null) return;
        string mode = _store.Data.TemaMode;
        app.RequestedThemeVariant = mode switch
        {
            "gelap" => ThemeVariant.Dark,
            "terang" => ThemeVariant.Light,
            _ => ThemeVariant.Default,
        };
        foreach (var gaya in app.Styles)
            if (gaya is FluentAvaloniaTheme fa)
                fa.PreferSystemTheme = mode == "sistem";
    }

    private void TerapkanTema()
    {
        bool gelap = TemaGelap;
        var latar = Color.Parse(gelap ? "#202020" : "#F3F3F3");
        // Jendela sendiri transparan (pojok membulat); yang padat
        // adalah bingkainya.
        Background = Brushes.Transparent;
        _bingkai.Background = new SolidColorBrush(latar);
        KartuLatar = new SolidColorBrush(Color.Parse(gelap ? "#2C2C2C" : "#FFFFFF"));
        KartuGaris = new SolidColorBrush(Color.Parse(gelap ? "#3A3A3A" : "#E5E5E5"));
        KotakModalLatar = KartuLatar;
        _bingkai.BorderBrush = KartuGaris;
        SegarkanTombolJendela();
    }

    /// <summary>Warna tulisan utama yang tegas di kedua tema.
    /// Dipakai di tempat yang dulu membiarkan warna bawaan (null)
    /// sehingga tulisan hilang di tema gelap: keping pilihan,
    /// menu bawah, ikon tombol jendela.</summary>
    private IBrush WarnaTeksUtama => new SolidColorBrush(
        Color.Parse(TemaGelap ? "#F2F2F2" : "#1A1A1A"));

    // Bilah judul Windows tidak lagi dipakai (0.3), jadi tidak ada
    // lagi penyamaan warna caption lewat DWM.

    // ---------- bilah judul gambar sendiri (0.3) ----------

    /// <summary>
    /// Bilah judul menyatu dengan kepala jendela: logo + Qwacky di
    /// kiri, Pin/minimize/maximize/close di kanan atas (usul pengguna:
    /// Pin bergabung dengan navigasi jendela). Seluruh bilah milik
    /// aplikasi; area kosongnya bisa diseret untuk memindah jendela,
    /// klik dua kali = penuh/pulihkan (bentuk lebar saja).
    /// </summary>
    private Control BuatKepala()
    {
        var logo = new Image
        {
            Source = new Bitmap(AssetLoader.Open(new Uri("avares://Qwacky/Assets/qwacky.png"))),
            Width = 24,
            Height = 24,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        };
        var nama = new TextBlock
        {
            Text = Teks.NamaApp,
            FontSize = 16,
            FontWeight = FontWeight.Bold,
            Foreground = Oranye,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        };
        var kiri = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 9,
            Margin = new Thickness(14, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Children = { logo, nama },
        };

        // Peran elemen didaftarkan ke Windows supaya area seret dan
        // tombol-tombol ini dikenali benar (klik tidak tertelan).
        _pinButton = BuatTombolJendela(Ikon.Pin, 13, Teks.PinTooltip,
            () => AturPin(!_pinned), WindowDecorationsElementRole.User);
        _tombolMin = BuatTombolJendela(Ikon.Kurangi, 11,
            Teks.T("Kecilkan", "Minimize"),
            () => WindowState = WindowState.Minimized,
            WindowDecorationsElementRole.MinimizeButton);
        _tombolMax = BuatTombolJendela(Ikon.Penuh, 11,
            Teks.T("Penuhkan", "Maximize"), GantiPenuh,
            WindowDecorationsElementRole.MaximizeButton);
        _tombolTutup = BuatTombolJendela(Ikon.Tutup, 11,
            Teks.T("Tutup", "Close"), Close,
            WindowDecorationsElementRole.CloseButton, merah: true);

        var kanan = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Stretch,
            Children = { _pinButton, _tombolMin, _tombolMax, _tombolTutup },
        };
        Grid.SetColumn(kanan, 1);

        var bilah = new Border
        {
            Height = 36,
            Background = Brushes.Transparent,
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Children = { kiri, kanan },
            },
        };
        Avalonia.Controls.Chrome.WindowDecorationProperties
            .SetElementRole(bilah, WindowDecorationsElementRole.TitleBar);
        bilah.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(bilah).Properties.IsLeftButtonPressed) return;
            if (e.Source is Button) return; // tombol jendela bukan area seret
            if (e.ClickCount == 2)
            {
                if (!_pinned) GantiPenuh();
                return;
            }
            if (WindowState != WindowState.Maximized) BeginMoveDrag(e);
        };
        SegarkanTombolJendela();
        return bilah;
    }

    private Button BuatTombolJendela(
        string ikon, double ukuran, string tooltip, Action aksi,
        WindowDecorationsElementRole peran, bool merah = false)
    {
        var gambar = Ikon.Buat(ikon, ukuran);
        gambar.HorizontalAlignment = HorizontalAlignment.Center;
        gambar.VerticalAlignment = VerticalAlignment.Center;
        var tombol = new Button
        {
            Content = gambar,
            Width = 46,
            Height = 36,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(tombol, tooltip);
        Avalonia.Controls.Chrome.WindowDecorationProperties
            .SetElementRole(tombol, peran);
        tombol.Click += (_, _) => aksi();
        tombol.PointerEntered += (_, _) =>
        {
            if (tombol == _pinButton && _pinned) return;
            tombol.Background = merah
                ? new SolidColorBrush(Color.Parse("#E81123"))
                : new SolidColorBrush(Color.FromArgb(
                    TemaGelap ? (byte)36 : (byte)22, 255, 255, 255));
            if (!merah && TemaGelap == false)
                tombol.Background = new SolidColorBrush(
                    Color.FromArgb(22, 0, 0, 0));
            if (merah) gambar.Foreground = Brushes.White;
        };
        tombol.PointerExited += (_, _) => SegarkanTombolJendela();
        return tombol;
    }

    private void GantiPenuh()
    {
        if (_pinned) return;
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    /// <summary>Segarkan warna/keadaan tombol bilah judul dan pojok
    /// bingkai mengikuti tema, bentuk pin, dan keadaan penuh.</summary>
    private void SegarkanTombolJendela()
    {
        bool penuh = WindowState == WindowState.Maximized;
        _bingkai.CornerRadius = new CornerRadius(penuh ? 0 : 12);
        _bingkai.BorderThickness = new Thickness(penuh ? 0 : 1);
        _tombolMax.IsVisible = !_pinned;
        if (_tombolMax.Content is PathIcon ikonMax)
            ikonMax.Data = Geometry.Parse(penuh ? Ikon.PulihkanJendela : Ikon.Penuh);
        ToolTip.SetTip(_tombolMax, penuh
            ? Teks.T("Pulihkan ukuran", "Restore")
            : Teks.T("Penuhkan", "Maximize"));
        foreach (var tombol in new[] { _tombolMin, _tombolMax, _tombolTutup })
        {
            tombol.Background = Brushes.Transparent;
            if (tombol.Content is PathIcon ikon) ikon.Foreground = WarnaTeksUtama;
        }
        SegarkanTombolPin();
    }

    /// <summary>Gambar ulang kepala aplikasi (mis. sesudah ganti bahasa).</summary>
    private void GambarUlangKepala()
    {
        var baru = BuatKepala();
        Grid.SetRow(baru, 0);
        if (_kepala != null) _root.Children.Remove(_kepala);
        _kepala = baru;
        _root.Children.Insert(0, baru);
    }

    private void SegarkanTombolPin()
    {
        // Pin selalu tampil di kedua bentuk; menyala oranye saat
        // terpaku, warna tegas (bukan bawaan) saat tidak.
        _pinButton.Background = _pinned
            ? new SolidColorBrush(Color.FromArgb(TemaGelap ? (byte)70 : (byte)45, 255, 159, 25))
            : Brushes.Transparent;
        if (_pinButton.Content is PathIcon ikon)
            ikon.Foreground = _pinned ? Oranye : WarnaTeksUtama;
    }

    private void AturPin(bool pin)
    {
        if (pin == _pinned) return;
        if (pin)
        {
            if (WindowState == WindowState.Normal)
            {
                _store.Data.WideWidth = Width;
                _store.Data.WideHeight = Height;
            }
            WindowState = WindowState.Normal;
            _pinned = true;
            Topmost = true;
            MinWidth = 300;
            MinHeight = 460;
            // Ringkas 330x540 (0.6). Ukuran pin lama yang lebih
            // besar dipangkas sekali; sesudah itu ukuran pilihan
            // pengguna (tarikan tepi) diingat apa adanya.
            var (lebar, tinggi) = UkuranPin.Sesuaikan(
                _store.Data.PinWidth, _store.Data.PinHeight,
                _store.Data.PinUkuran06);
            _store.Data.PinUkuranBaru = true;
            _store.Data.PinUkuran06 = true;
            var areaKerja = Screens.Primary?.WorkingArea;
            if (areaKerja.HasValue && RenderScaling > 0)
                tinggi = Math.Min(tinggi,
                    areaKerja.Value.Height / RenderScaling - 24);
            Width = lebar;
            Height = Math.Max(460, tinggi);
            if (_store.Data.PinX.HasValue && _store.Data.PinY.HasValue)
                Position = new PixelPoint((int)_store.Data.PinX.Value, (int)_store.Data.PinY.Value);
        }
        else
        {
            _store.Data.PinWidth = Width;
            _store.Data.PinHeight = Height;
            _store.Data.PinX = Position.X;
            _store.Data.PinY = Position.Y;
            _pinned = false;
            Topmost = false;
            MinWidth = 680;
            MinHeight = 520;
            Width = Math.Max(680, _store.Data.WideWidth);
            Height = Math.Max(520, _store.Data.WideHeight);
        }
        // Jaga jendela utuh di dalam layar sesudah berganti bentuk
        // (0.5): pin di tepi kanan yang dilepas membuat jendela
        // lebar menjulur keluar layar bila posisinya tidak digeser.
        JagaDiDalamLayar();
        if (_pinned)
        {
            _store.Data.PinX = Position.X;
            _store.Data.PinY = Position.Y;
        }
        SegarkanTombolJendela();
        _store.Save();
        if (_akun != null) TampilKerangka();
    }

    /// <summary>Geser jendela masuk secukupnya supaya seluruhnya
    /// terlihat di area kerja layar tempat jendela berada
    /// (menghormati taskbar). Posisi yang sudah di dalam layar
    /// tidak digeser. Dipanggil saat aplikasi dibuka dan setiap
    /// berganti bentuk pin/lebar.</summary>
    private void JagaDiDalamLayar()
    {
        if (WindowState == WindowState.Maximized) return;
        try
        {
            var layar = Screens.ScreenFromWindow(this) ?? Screens.Primary;
            if (layar == null) return;
            var area = layar.WorkingArea;
            double skala = RenderScaling > 0 ? RenderScaling : 1;
            int lebarPx = (int)Math.Round(Width * skala);
            int tinggiPx = (int)Math.Round(Height * skala);
            var (x, y) = PosisiJendela.JagaDiLayar(
                Position.X, Position.Y, lebarPx, tinggiPx,
                area.X, area.Y, area.Width, area.Height);
            if (x != Position.X || y != Position.Y)
                Position = new PixelPoint(x, y);
        }
        catch { /* penjagaan posisi tidak boleh menggagalkan apa pun */ }
    }

    private void SimpanUkuranJendela()
    {
        if (_pinned)
        {
            _store.Data.PinWidth = Width;
            _store.Data.PinHeight = Height;
            _store.Data.PinX = Position.X;
            _store.Data.PinY = Position.Y;
        }
        else if (WindowState == WindowState.Normal)
        {
            _store.Data.WideWidth = Width;
            _store.Data.WideHeight = Height;
        }
        _store.Save();
    }

    // ---------- sesi ----------

    private void MulaiSesi()
    {
        _akun = _store.CurrentAccount;
        if (_akun != null)
        {
            _tokenMasuk = Dpapi.Unprotect(_akun.LoginTokenEnc);
            _kunciAlamat = Dpapi.Unprotect(_akun.AccessTokenEnc);
        }
        Catatan.Tulis("aplikasi dibuka: akun tersimpan=" + (_akun != null)
            + ", token masuk=" + (_tokenMasuk.Length > 0)
            + ", kunci alamat=" + (_kunciAlamat.Length > 0));
        // Masuk bila punya salah satu kunci (pelajaran bug ganti bahasa
        // Android: akun impor cadangan bisa hanya punya kunci alamat).
        if (_akun != null && Sesi.PunyaKunci(_tokenMasuk, _kunciAlamat))
        {
            TampilKerangka();
            _ = SegarkanDashboardAsync();
            _ = PeriksaStatusBelumDiketahuiAsync();
        }
        else
        {
            _akun = null;
            TampilMasuk();
        }
    }

    private async Task SegarkanDashboardAsync()
    {
        if (_akun == null) return;
        if (_tokenMasuk.Length == 0)
        {
            // Akun berkunci alamat saja (impor cadangan): pemeriksaan
            // latar tidak boleh mengeluarkannya.
            Catatan.Tulis("pemeriksaan latar dilewati: akun kunci-alamat-saja");
            return;
        }
        string user = _akun.Username;
        string kunciAlamat = _kunciAlamat;
        try
        {
            // Sabar (0.8, pelajaran terlempar keluar saat membuka
            // versi baru): token masuk yang ditolak TIDAK
            // mengeluarkan pengguna bila kunci alamat masih
            // diterima peladen. Layar Masuk hanya bila kedua kunci
            // ditolak jelas sesudah percobaan ulang; jaringan
            // gagal/429/5xx diam saja dan pengguna tetap masuk.
            // Token tersimpan tidak dihapus oleh pemeriksaan ini.
            var (keadaan, dash) = await PenjagaSesi.PeriksaSesiSaatBuka(
                () => ApiClient.AmbilDashboard(_tokenMasuk),
                () => ApiClient.StatusAlias(kunciAlamat, user),
                punyaKunciAlamat: kunciAlamat.Length > 0,
                () => Task.Delay(1500),
                Catatan.Tulis);
            if (_akun == null || _akun.Username != user) return;
            switch (keadaan)
            {
                case KeadaanSesi.MasukPenuh when dash != null:
                    ProsesDashboard(dash);
                    TampilHalaman(_halaman, segarkanSaja: true);
                    break;
                case KeadaanSesi.Berakhir:
                    SesiBerakhir();
                    break;
                // KunciAlamatSaja / BelumJelasTetapMasuk: tetap di
                // dalam dengan data tersimpan; tidak ada yang dihapus.
            }
        }
        catch (Exception e)
        {
            Catatan.Tulis("pemeriksaan latar gagal tak terduga: "
                + e.GetType().Name + ", tetap masuk");
        }
    }

    /// <summary>Segarkan kunci alamat dari dashboard, dengan
    /// kesabaran yang sama. Gagal jaringan dilempar sebagai galat
    /// biasa (bukan sesi berakhir) supaya pengguna tidak keluar.</summary>
    private async Task SegarkanKunciAlamatAsync()
    {
        var dash = await PenjagaSesi.DashboardSabar(
            () => ApiClient.AmbilDashboard(_tokenMasuk),
            () => Task.Delay(1500), Catatan.Tulis);
        if (dash == null)
            throw new ApiException(0, Teks.JaringanGagal);
        ProsesDashboard(dash);
    }

    private void ProsesDashboard(Dashboard dash)
    {
        if (_akun == null) return;
        if (dash.AccessToken.Length > 0)
        {
            _kunciAlamat = dash.AccessToken;
            _akun.AccessTokenEnc = Dpapi.Protect(dash.AccessToken);
        }
        if (dash.Email.Length > 0) _akun.Email = dash.Email;
        _akun.ServerAddresses = dash.Addresses
            .Where(a => !_akun.DeletedForever.Contains(a))
            .ToList();
        // Alias yang sengaja tidak disimpan ke riwayat (saklar Riwayat
        // mati) tidak boleh dimunculkan lagi oleh daftar server.
        var tersembunyi = _akun.HiddenAddresses.ToHashSet();
        // Gabungkan alamat server ke daftar lokal tanpa menimpa data lokal.
        foreach (string alamat in _akun.ServerAddresses)
        {
            if (alamat == _akun.Username + "@duck.com") continue;
            if (tersembunyi.Contains(alamat)) continue;
            if (_akun.Aliases.All(a => a.Address != alamat))
                _akun.Aliases.Add(new AliasItem { Address = alamat, Source = "server" });
        }
        _store.Save();
    }

    /// <summary>
    /// Jalankan panggilan alias dengan kunci alamat, sabar seperti
    /// Android v2.0: 401 menyegarkan dashboard dengan token masuk
    /// lalu mencoba lagi sekali; hanya 401 sesudah kunci segar
    /// (SesiBerakhirException) yang boleh mengeluarkan pengguna.
    /// Akun berkunci alamat saja dan kegagalan jaringan/429/5xx
    /// tidak pernah dikeluarkan — pesannya saja yang ditampilkan.
    /// </summary>
    private async Task<T> DenganKunciAlamat<T>(Func<string, Task<T>> panggilan)
    {
        if (_kunciAlamat.Length == 0)
        {
            if (_tokenMasuk.Length == 0)
                throw new SesiBerakhirException();
            await SegarkanKunciAlamatAsync();
        }
        return await PenjagaSesi.DenganKunciSabar(
            () => panggilan(_kunciAlamat),
            SegarkanKunciAlamatAsync,
            punyaTokenMasuk: _tokenMasuk.Length > 0,
            Catatan.Tulis);
    }

    private void SesiBerakhir()
    {
        Catatan.Tulis("sesi dinyatakan berakhir: kunci dilepas, data lokal tetap");
        // Hanya kunci sesi yang dilepas; data lokal tetap utuh.
        // Sejak 0.8 jalur ini hanya dicapai bila kedua kunci
        // terbukti ditolak jelas sesudah percobaan ulang.
        if (_akun != null)
        {
            _akun.LoginTokenEnc = "";
            _akun.AccessTokenEnc = "";
            _store.Save();
        }
        _tokenMasuk = "";
        _kunciAlamat = "";
        _akun = null;
        TampilMasuk(Teks.SesiBerakhirPesan);
    }

    // ---------- pembantu tampilan ----------

    private static TextBlock Judul(string teks, double ukuran = 21) => new()
    {
        Text = teks,
        FontSize = ukuran,
        FontWeight = FontWeight.Bold,
        TextWrapping = TextWrapping.Wrap,
    };

    private static TextBlock TeksBiasa(string teks, double ukuran = 13.5, bool redup = false) => new()
    {
        Text = teks,
        FontSize = ukuran,
        TextWrapping = TextWrapping.Wrap,
        Opacity = redup ? 0.65 : 1.0,
    };

    private static Border Kartu(Control isi, bool ringkas = false) => new()
    {
        Child = isi,
        Background = KartuLatar,
        BorderBrush = KartuGaris,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12),
        // Bentuk pin (0.6): bantalan kartu lebih tipis supaya
        // alamat alias utuh terbaca di jendela sempit.
        Padding = new Thickness(ringkas ? 12 : 18),
    };

    private static Button TombolOranye(string teks, string? ikon = null)
    {
        var isi = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        if (ikon != null) isi.Children.Add(Ikon.Buat(ikon, 18, Brushes.White));
        isi.Children.Add(new TextBlock
        {
            Text = teks,
            FontWeight = FontWeight.Bold,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return new Button
        {
            Content = isi,
            Background = Oranye,
            Foreground = Brushes.White,
            Padding = new Thickness(18, 12),
            CornerRadius = new CornerRadius(12),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
        };
    }

    private void Toast(string pesan)
    {
        _toastText.Text = pesan;
        _toast.IsVisible = true;
        _timerToast?.Stop();
        _timerToast = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.2) };
        _timerToast.Tick += (_, _) => { _toast.IsVisible = false; _timerToast?.Stop(); };
        _timerToast.Start();
    }

    private async Task Salin(string teks, string pesanToast)
    {
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard != null) await clipboard.SetTextAsync(teks);
            Toast(pesanToast);
        }
        catch
        {
            Toast(Teks.GagalMenyalin + teks);
        }
    }

    private Task<bool> Konfirmasi(string judul, string isi, string tombolYa, bool merah = false)
    {
        _modalTcs = new TaskCompletionSource<bool>();
        var ya = new Button { Content = tombolYa, Padding = new Thickness(16, 8), CornerRadius = new CornerRadius(10) };
        if (merah)
        {
            ya.Background = new SolidColorBrush(Color.Parse("#D13438"));
            ya.Foreground = Brushes.White;
        }
        else ya.Classes.Add("accent");
        var batal = new Button { Content = Teks.Batal, Padding = new Thickness(16, 8), CornerRadius = new CornerRadius(10) };
        ya.Click += (_, _) => { _modal.IsVisible = false; _modalTcs.TrySetResult(true); };
        batal.Click += (_, _) => { _modal.IsVisible = false; _modalTcs.TrySetResult(false); };
        var kotak = Kartu(new StackPanel
        {
            Spacing = 12,
            Children =
            {
                Judul(judul, 16),
                TeksBiasa(isi),
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { batal, ya },
                },
            },
        });
        kotak.MaxWidth = 420;
        kotak.HorizontalAlignment = HorizontalAlignment.Center;
        kotak.VerticalAlignment = VerticalAlignment.Center;
        kotak.Margin = new Thickness(24);
        // Latar kotak modal pekat mengikuti tema, terbaca di atas apa pun
        kotak.Background = KotakModalLatar;
        _modal.Children.Clear();
        _modal.Children.Add(kotak);
        _modal.IsVisible = true;
        return _modalTcs.Task;
    }

    /// <summary>Kotak pemberitahuan satu tombol (ringkasan pulihkan dll).</summary>
    private async Task Info(string judul, string isi)
    {
        await Konfirmasi(judul, isi, Teks.Baik);
    }

    private string FormatTanggal(DateTimeOffset? t)
    {
        if (t == null) return Teks.TanggalTidakDiketahui;
        var waktu = t.Value.ToLocalTime();
        var budaya = CultureInfo.GetCultureInfo(Teks.Inggris ? "en-US" : "id-ID");
        string tanggal = waktu.ToString(Teks.Inggris ? "MMM d, yyyy" : "d MMM yyyy", budaya);
        string jam = _store.Data.Jam24
            ? waktu.ToString(Teks.Inggris ? "HH:mm" : "HH.mm", budaya)
            : waktu.ToString("h:mm tt", CultureInfo.GetCultureInfo("en-US"));
        return tanggal + " • " + jam;
    }

    // ---------- layar Masuk & kode ----------

    private Control LogoBesar(double ukuran = 76)
    {
        try
        {
            using var s = AssetLoader.Open(new Uri("avares://Qwacky/Assets/qwacky.png"));
            return new Image
            {
                Source = new Bitmap(s),
                Width = ukuran,
                Height = ukuran,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
        }
        catch { return new Border { Width = ukuran, Height = ukuran }; }
    }

    private void TampilMasuk(string? pesan = null)
    {
        _timerKirimUlang?.Stop();
        var status = TeksBiasa(pesan ?? "", 12.5);
        status.Foreground = new SolidColorBrush(Color.Parse("#E81123"));
        status.HorizontalAlignment = HorizontalAlignment.Center;
        status.TextAlignment = TextAlignment.Center;

        var input = new TextBox
        {
            PlaceholderText = Teks.MasukPlaceholder,
            Text = _pendingUsername,
            FontSize = 16,
            Padding = new Thickness(12, 10, 96, 10),
            CornerRadius = new CornerRadius(10),
        };
        var akhiran = new TextBlock
        {
            Text = "@duck.com",
            Foreground = Oranye,
            FontWeight = FontWeight.SemiBold,
            FontSize = 16,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0),
            IsHitTestVisible = false,
        };
        var kotakNama = new Grid { Children = { input, akhiran } };

        var tombol = TombolOranye(Teks.KirimKodeMasuk);
        async void KirimKode()
        {
            string user = ApiClient.BersihkanNamaPengguna(input.Text);
            if (user.Length == 0) { status.Text = Teks.NamaBelumDiisi; return; }
            input.Text = user;
            tombol.IsEnabled = false;
            status.Foreground = Abu;
            status.Text = Teks.MengirimKode;
            try
            {
                await ApiClient.MintaKodeMasuk(user);
                _pendingUsername = user;
                TampilKode();
                Toast(Teks.KodeDiminta);
            }
            catch (Exception e)
            {
                tombol.IsEnabled = true;
                status.Foreground = new SolidColorBrush(Color.Parse("#E81123"));
                status.Text = e is ApiException ? e.Message : Teks.JaringanGagal;
            }
        }
        tombol.Click += (_, _) => KirimKode();
        input.KeyDown += (_, e) => { if (e.Key == Key.Enter) KirimKode(); };

        var buatAkun = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                TeksBiasa(Teks.BelumPunyaAkun),
                new Button
                {
                    Content = new TextBlock
                    {
                        Text = Teks.BuatSekarang,
                        Foreground = Oranye,
                        FontWeight = FontWeight.Bold,
                    },
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(0),
                },
            },
        };
        ((Button)buatAkun.Children[1]).Click += (_, _) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo("https://duckduckgo.com/email/")
                    { UseShellExecute = true });
            }
            catch { Toast(Teks.BrowserGagal); }
        };

        var tombolPulihkan = new Button
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    Ikon.Buat(Ikon.Pulihkan, 17),
                    new TextBlock { Text = Teks.PulihkanDariCadangan, VerticalAlignment = VerticalAlignment.Center },
                },
            },
            Padding = new Thickness(16, 10),
            CornerRadius = new CornerRadius(10),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        tombolPulihkan.Click += async (_, _) => await PulihkanDariBerkasAsync();

        var isi = new StackPanel
        {
            Spacing = 14,
            MaxWidth = 420,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(24),
            Children =
            {
                LogoBesar(),
                new TextBlock
                {
                    Text = Teks.NamaApp, FontSize = 26, FontWeight = FontWeight.Bold,
                    Foreground = Oranye, HorizontalAlignment = HorizontalAlignment.Center,
                },
                new TextBlock
                {
                    Text = Teks.MasukJudul, FontSize = 14, FontWeight = FontWeight.SemiBold,
                    TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
                },
                kotakNama,
                tombol,
                new Border { Height = 1, Background = KartuGaris, Margin = new Thickness(0, 4) },
                buatAkun,
                tombolPulihkan,
                status,
            },
        };
        _isi.Content = new ScrollViewer { Content = isi };
        input.Focus();
    }

    private void TampilKode()
    {
        var status = TeksBiasa("", 12.5);
        status.Foreground = new SolidColorBrush(Color.Parse("#E81123"));
        status.HorizontalAlignment = HorizontalAlignment.Center;
        status.TextAlignment = TextAlignment.Center;

        var input = new TextBox
        {
            PlaceholderText = Teks.KodePlaceholder,
            FontSize = 16,
            Padding = new Thickness(12, 10),
        };
        var tombol = TombolOranye(Teks.Masuk);
        var tombolUlang = new Button
        {
            Content = Teks.KirimUlangKode,
            HorizontalAlignment = HorizontalAlignment.Center,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
        };
        var tombolKembali = new Button
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 6,
                Children = { Ikon.Buat(Ikon.Kembali, 16), TeksBiasa(Teks.Kembali) },
            },
            HorizontalAlignment = HorizontalAlignment.Center,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
        };
        tombolKembali.Click += (_, _) => TampilMasuk();

        async void Verifikasi()
        {
            string kode = string.Join(" ",
                (input.Text ?? "").Trim().ToLowerInvariant()
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries));
            if (kode.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length != 4)
            {
                status.Text = Teks.KodeHarus4Kata;
                return;
            }
            tombol.IsEnabled = false;
            status.Foreground = Abu;
            status.Text = Teks.MemeriksaKode;
            try
            {
                string token = await ApiClient.Masuk(_pendingUsername, kode);
                var dash = await ApiClient.AmbilDashboard(token);
                string uname = dash.Username.Length > 0 ? dash.Username : _pendingUsername;
                // Jadikan akun aktif; data lokal lama akun ini tidak ditimpa.
                _akun = _store.GetOrCreateAccount(uname);
                _tokenMasuk = token;
                _akun.LoginTokenEnc = Dpapi.Protect(token);
                _store.Data.CurrentUser = uname;
                ProsesDashboard(dash);
                _store.Save();
                _halaman = "beranda";
                TampilKerangka();
                Toast(Teks.BerhasilMasuk + uname + "!");
                _ = PeriksaStatusBelumDiketahuiAsync();
            }
            catch (Exception e)
            {
                tombol.IsEnabled = true;
                status.Foreground = new SolidColorBrush(Color.Parse("#E81123"));
                status.Text = e is ApiException ? e.Message : Teks.JaringanGagal;
            }
        }
        tombol.Click += (_, _) => Verifikasi();
        input.KeyDown += (_, e) => { if (e.Key == Key.Enter) Verifikasi(); };

        // Kirim ulang dengan jeda 60 detik seperti Android
        void MulaiJeda()
        {
            _kirimUlangSisa = 60;
            tombolUlang.IsEnabled = false;
            tombolUlang.Content = $"{Teks.KirimUlangKode} ({_kirimUlangSisa})";
            _timerKirimUlang?.Stop();
            _timerKirimUlang = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timerKirimUlang.Tick += (_, _) =>
            {
                _kirimUlangSisa--;
                if (_kirimUlangSisa <= 0)
                {
                    _timerKirimUlang?.Stop();
                    tombolUlang.IsEnabled = true;
                    tombolUlang.Content = Teks.KirimUlangKode;
                }
                else tombolUlang.Content = $"{Teks.KirimUlangKode} ({_kirimUlangSisa})";
            };
            _timerKirimUlang.Start();
        }
        tombolUlang.Click += async (_, _) =>
        {
            MulaiJeda();
            try
            {
                await ApiClient.MintaKodeMasuk(_pendingUsername);
                status.Foreground = Abu;
                status.Text = Teks.KodeBaruDiminta;
            }
            catch (Exception e)
            {
                status.Foreground = new SolidColorBrush(Color.Parse("#E81123"));
                status.Text = e is ApiException ? e.Message : Teks.JaringanGagal;
            }
        };
        MulaiJeda();

        var isi = new StackPanel
        {
            Spacing = 14,
            MaxWidth = 420,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(24),
            Children =
            {
                LogoBesar(),
                new TextBlock
                {
                    Text = Teks.NamaApp, FontSize = 26, FontWeight = FontWeight.Bold,
                    Foreground = Oranye, HorizontalAlignment = HorizontalAlignment.Center,
                },
                new TextBlock
                {
                    Text = Teks.KodePenjelasan, FontSize = 14,
                    TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
                },
                input,
                tombol,
                tombolUlang,
                tombolKembali,
                status,
            },
        };
        _isi.Content = new ScrollViewer { Content = isi };
        input.Focus();
    }

    // ---------- kerangka: menu samping (lebar) / menu bawah (pin) ----------

    private void TampilKerangka() => TampilHalaman(_halaman);

    private void TampilHalaman(string halaman, bool segarkanSaja = false)
    {
        if (_akun == null) { TampilMasuk(); return; }
        _halaman = halaman;
        // Halaman lama dibuang; acuan hitungan ringkasannya tidak
        // boleh dipakai lagi (Beranda baru mengisinya kembali).
        _teksHitungAktif = null;
        _teksHitungMati = null;

        Control isiHalaman = halaman switch
        {
            "alias" => HalamanAlias(),
            "kirim" => HalamanKirim(),
            "pengaturan" => HalamanPengaturan(),
            _ => HalamanBeranda(),
        };

        if (_pinned)
        {
            // Bentuk ramping: isi + menu bawah Beranda/Alias/Kirim berikon
            var grid = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
            grid.Children.Add(isiHalaman);
            var bawah = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,*,*"),
                Margin = new Thickness(8, 4, 8, 10),
            };
            bawah.Children.Add(TombolMenuBawah("beranda", Teks.Beranda, Ikon.Rumah, 0));
            bawah.Children.Add(TombolMenuBawah("alias", Teks.Alias, Ikon.Amplop, 1));
            bawah.Children.Add(TombolMenuBawah("kirim", Teks.Kirim, Ikon.Kirim, 2));
            Grid.SetRow(bawah, 1);
            grid.Children.Add(bawah);
            _isi.Content = grid;
        }
        else
        {
            // Bentuk lebar: menu samping kiri gaya Windows 11.
            // IsSettingsVisible=false membuang menu "Settings" ganda
            // bawaan kerangka yang terlihat di tangkapan layar tahap 0.
            var nav = new FANavigationView
            {
                IsBackButtonVisible = false,
                IsSettingsVisible = false,
                IsPaneToggleButtonVisible = true,
                OpenPaneLength = 220,
                CompactPaneLength = 56,
                PaneDisplayMode = FANavigationViewPaneDisplayMode.Left,
                // Latar padat jendela yang tampil, bukan kaca bawaan.
                Background = Brushes.Transparent,
                Content = isiHalaman,
            };
            nav.MenuItems.Add(ItemMenu("beranda", Teks.Beranda, Ikon.Rumah));
            nav.MenuItems.Add(ItemMenu("alias", Teks.Alias, Ikon.Amplop));
            nav.MenuItems.Add(ItemMenu("kirim", Teks.Kirim, Ikon.Kirim));
            nav.FooterMenuItems.Add(ItemMenu("pengaturan", Teks.Pengaturan, Ikon.RodaGigi));
            foreach (var item in nav.MenuItems.Concat(nav.FooterMenuItems))
                if (item is FANavigationViewItem i && (string?)i.Tag == halaman)
                    nav.SelectedItem = i;
            nav.SelectionChanged += (_, e) =>
            {
                if (e.SelectedItem is FANavigationViewItem i && i.Tag is string tag &&
                    tag != _halaman)
                    TampilHalaman(tag);
            };
            _isi.Content = nav;
        }
    }

    private static FANavigationViewItem ItemMenu(string tag, string teks, string ikon) => new()
    {
        Content = teks,
        Tag = tag,
        IconSource = Ikon.Sumber(ikon),
    };

    private Control TombolMenuBawah(string tag, string teks, string ikon, int kolom)
    {
        bool aktif = _halaman == tag;
        var tombol = new Button
        {
            Content = new StackPanel
            {
                Spacing = 2,
                HorizontalAlignment = HorizontalAlignment.Center,
                Children =
                {
                    Ikon.Buat(ikon, 20, aktif ? Oranye : WarnaTeksUtama),
                    new TextBlock
                    {
                        Text = teks,
                        FontSize = 12,
                        Foreground = aktif ? Oranye : WarnaTeksUtama,
                        FontWeight = aktif ? FontWeight.Bold : FontWeight.Normal,
                        HorizontalAlignment = HorizontalAlignment.Center,
                    },
                },
            },
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            MinHeight = 58,
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(0, 8),
        };
        tombol.Click += (_, _) => TampilHalaman(tag);
        Grid.SetColumn(tombol, kolom);
        return tombol;
    }

    // ---------- baris alias ----------

    private List<AliasItem> AliasHidup() => _akun == null
        ? new List<AliasItem>()
        : _akun.Aliases.Where(a => a.DeletedAt == null)
            .OrderByDescending(a => a.CreatedAt ?? DateTimeOffset.MinValue)
            .ToList();

    private Control BarisAlias(AliasItem alias, int? nomor = null)
    {
        // Bentuk pin (0.6, masukan pengguna): baris dirapatkan khusus
        // pin — ikon, pil, dan bantalan lebih kecil, tulisan alias
        // menyesuaikan panjangnya — supaya alamat utuh terbaca
        // tanpa terpotong titik-titik di jendela 330.
        bool ringkas = _pinned;
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto,Auto"),
            ColumnSpacing = ringkas ? 7 : 10,
        };

        if (nomor.HasValue)
        {
            var no = TeksBiasa(nomor.Value.ToString(), ringkas ? 12 : 13, redup: true);
            no.VerticalAlignment = VerticalAlignment.Center;
            no.MinWidth = ringkas ? 16 : 26;
            no.TextAlignment = TextAlignment.Right;
            grid.Children.Add(no);
        }

        var ikonAmplop = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(38, 255, 159, 25)),
            CornerRadius = new CornerRadius(ringkas ? 9 : 12),
            Width = ringkas ? 32 : 40,
            Height = ringkas ? 32 : 40,
            Child = Ikon.Buat(Ikon.Amplop, ringkas ? 16 : 20, Oranye),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(ikonAmplop, 1);
        grid.Children.Add(ikonAmplop);

        double ukuranAlamat = !ringkas ? 13.5
            : alias.Address.Length <= 23 ? 13
            : alias.Address.Length <= 27 ? 12
            : alias.Address.Length <= 31 ? 11 : 10.5;
        var teks = new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = alias.Address, FontWeight = FontWeight.SemiBold,
                    FontSize = ukuranAlamat,
                    TextWrapping = ringkas
                        ? TextWrapping.Wrap : TextWrapping.NoWrap,
                    TextTrimming = ringkas
                        ? TextTrimming.None : TextTrimming.CharacterEllipsis,
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 4,
                    Children =
                    {
                        Ikon.Buat(Ikon.Jam, ringkas ? 11 : 13, Abu),
                        TeksBiasa(FormatTanggal(alias.CreatedAt),
                            ringkas ? 11 : 12, redup: true),
                    },
                },
            },
        };
        if (alias.Notes.Length > 0)
            teks.Children.Add(TeksBiasa(alias.Notes, 11.5, redup: true));
        if (alias.Labels.Count > 0)
            teks.Children.Add(TeksBiasa(string.Join("  •  ", alias.Labels), 12, redup: true));
        Grid.SetColumn(teks, 2);
        grid.Children.Add(teks);

        // Pil status seperti Android: hidup = hijau kenop di kanan,
        // mati = abu kenop di kiri, belum diketahui = garis luar
        // kenop di tengah. Kenop digeser dengan Margin yang
        // dianimasikan (0.6: sebelumnya kenop diam di tengah karena
        // perataan isi tombol tidak menggesernya).
        double pilLebar = ringkas ? 40 : 46;
        double pilTinggi = ringkas ? 23 : 26;
        double kenopUkuran = ringkas ? 15 : 18;
        var kenop = new Border
        {
            Width = kenopUkuran, Height = kenopUkuran,
            CornerRadius = new CornerRadius(kenopUkuran / 2),
            Background = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Transitions = new Transitions
            {
                new ThicknessTransition
                {
                    Property = MarginProperty,
                    Duration = TimeSpan.FromMilliseconds(220),
                },
            },
        };
        var pil = new Button
        {
            Width = pilLebar,
            Height = pilTinggi,
            CornerRadius = new CornerRadius(pilTinggi / 2),
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            Content = new Grid { Children = { kenop } },
            Transitions = new Transitions
            {
                new BrushTransition
                {
                    Property = BackgroundProperty,
                    Duration = TimeSpan.FromMilliseconds(220),
                },
            },
        };
        void TerapkanPil(bool? aktif)
        {
            pil.Background = aktif == true ? Hijau
                : aktif == false ? Abu : Brushes.Transparent;
            pil.BorderBrush = aktif == null ? Abu : Brushes.Transparent;
            pil.BorderThickness = new Thickness(aktif == null ? 2 : 0);
            double geser = aktif == true
                ? pilLebar - kenopUkuran - 4
                : aktif == false ? 3 : (pilLebar - kenopUkuran) / 2;
            kenop.Margin = new Thickness(geser, 0, 0, 0);
            ToolTip.SetTip(pil, aktif == true ? Teks.PilHidup
                : aktif == false ? Teks.PilMati : Teks.PilBelumDiketahui);
        }
        TerapkanPil(alias.Active);
        // Daftarkan pil ini supaya perubahan status memperbarui
        // baris ini saja (0.9); lepas daftar saat baris dibuang
        // dari tampilan (ganti halaman / hasil cari berubah).
        if (!_pilTerlihat.TryGetValue(alias.Address, out var daftarPil))
            _pilTerlihat[alias.Address] = daftarPil = new List<Action<bool?>>();
        daftarPil.Add(TerapkanPil);
        pil.DetachedFromVisualTree += (_, _) =>
        {
            daftarPil.Remove(TerapkanPil);
            if (daftarPil.Count == 0) _pilTerlihat.Remove(alias.Address);
        };
        pil.Click += async (_, _) =>
            await UbahStatusAsync(alias, pil, TerapkanPil);
        Grid.SetColumn(pil, 3);
        grid.Children.Add(pil);

        var menu = new Button
        {
            Content = Ikon.Buat(Ikon.TitikTiga, ringkas ? 16 : 18),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(ringkas ? 3 : 6),
        };
        var flyout = new MenuFlyout();
        var itemSalin = new MenuItem
        {
            Header = Teks.Salin,
            Icon = Ikon.Buat(Ikon.Salin, 16),
        };
        itemSalin.Click += async (_, _) => await Salin(alias.Address, Teks.AliasDisalin);
        var itemHapus = new MenuItem
        {
            Header = Teks.Hapus,
            Icon = Ikon.Buat(Ikon.Sampah, 16),
        };
        itemHapus.Click += async (_, _) => await BuangKeSampahAsync(alias);
        flyout.Items.Add(itemSalin);
        flyout.Items.Add(itemHapus);
        menu.Flyout = flyout;
        Grid.SetColumn(menu, 4);
        grid.Children.Add(menu);

        var baris = new Border
        {
            Child = grid,
            Padding = ringkas ? new Thickness(6, 8) : new Thickness(12, 10),
            CornerRadius = new CornerRadius(12),
            Background = Brushes.Transparent,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        // Klik badan baris = salin alias saja (nomor urut tidak ikut)
        baris.PointerPressed += async (_, e) =>
        {
            if (e.GetCurrentPoint(baris).Properties.IsLeftButtonPressed &&
                e.Source is not Button)
                await Salin(alias.Address, Teks.AliasDisalin);
        };
        return baris;
    }

    /// <summary>Perbarui tampilan status satu alias di tempat
    /// (0.9): semua pil baris alias itu yang sedang tampil
    /// (Beranda/Alias) digeser, dan hitungan Aktif/Mati di kartu
    /// ringkasan disegarkan — tanpa menggambar ulang halaman,
    /// tanpa kedipan, posisi guliran tidak berubah.</summary>
    private void PerbaruiStatusTampil(AliasItem alias)
    {
        if (_pilTerlihat.TryGetValue(alias.Address, out var daftarPil))
            foreach (var terapkan in daftarPil.ToList())
                terapkan(alias.Active);
        if (_teksHitungAktif != null && _teksHitungMati != null)
        {
            var semua = AliasHidup();
            _teksHitungAktif.Text =
                $"{Teks.Aktif} {semua.Count(a => a.Active == true)}";
            _teksHitungMati.Text =
                $"{Teks.Mati} {semua.Count(a => a.Active == false)}";
        }
    }

    private async Task UbahStatusAsync(
        AliasItem alias, Button pil, Action<bool?> terapkanPil)
    {
        if (_akun == null) return;
        bool? semula = alias.Active;
        // Keadaan menunggu yang jujur: pil redup & tidak bisa
        // diklik lagi sampai jawaban peladen datang; kenop baru
        // bergeser setelah status benar-benar berubah.
        pil.IsEnabled = false;
        pil.Opacity = 0.55;
        try
        {
            if (alias.Active == null)
            {
                alias.Active = await DenganKunciAlamat(
                    k => ApiClient.StatusAlias(k, alias.LocalPart));
            }
            else
            {
                bool tujuan = alias.Active != true;
                alias.Active = await DenganKunciAlamat(
                    k => ApiClient.UbahStatusAlias(k, alias.LocalPart, tujuan));
                Toast(alias.Active == true ? Teks.AliasDihidupkan : Teks.AliasDimatikan);
            }
            _store.Save();
            pil.IsEnabled = true;
            pil.Opacity = 1;
            // Perbarui baris ini saja di tempat (0.9). Dulu di sini
            // seluruh halaman digambar ulang sesudah jeda, dan itu
            // yang terlihat seperti loading/berkedip di PC pengguna.
            PerbaruiStatusTampil(alias);
        }
        catch (ApiException e)
        {
            pil.IsEnabled = true;
            pil.Opacity = 1;
            terapkanPil(semula);
            if (e is SesiBerakhirException) SesiBerakhir();
            else Toast(e.Message);
        }
        catch
        {
            pil.IsEnabled = true;
            pil.Opacity = 1;
            terapkanPil(semula);
            Toast(Teks.JaringanGagal);
        }
    }

    private async Task BuangKeSampahAsync(AliasItem alias)
    {
        if (_akun == null) return;
        bool ya = await Konfirmasi(Teks.BuangKeSampahJudul,
            alias.Address + "\n\n" + Teks.BuangKeSampahIsi, Teks.BuangKeSampah);
        if (!ya) return;
        try
        {
            // Yang dikenal server dimatikan dulu, seperti Android.
            if (_akun.ServerAddresses.Contains(alias.Address) && alias.Active != false)
            {
                alias.Active = await DenganKunciAlamat(
                    k => ApiClient.UbahStatusAlias(k, alias.LocalPart, false));
            }
            alias.DeletedAt = DateTimeOffset.Now;
            _store.Save();
            Toast(alias.Address + Teks.DipindahKeSampah);
            TampilHalaman(_halaman, segarkanSaja: true);
        }
        catch (ApiException e)
        {
            if (e is SesiBerakhirException) SesiBerakhir();
            else Toast(e.Message);
        }
        catch { Toast(Teks.JaringanGagal); }
    }

    /// <summary>Periksa status alias yang belum diketahui, pelan-pelan.</summary>
    private async Task PeriksaStatusBelumDiketahuiAsync()
    {
        if (_akun == null) return;
        var belum = AliasHidup().Where(a => a.Active == null).Take(30).ToList();
        bool berubah = false;
        foreach (var alias in belum)
        {
            if (_akun == null) return;
            try
            {
                alias.Active = await DenganKunciAlamat(
                    k => ApiClient.StatusAlias(k, alias.LocalPart));
                berubah = true;
                // Status yang baru diketahui memperbarui barisnya
                // saja (0.9), bukan menggambar ulang halaman.
                PerbaruiStatusTampil(alias);
            }
            catch
            {
                // Gagal jaringan tidak boleh menimpa status terakhir
                // sebagai "mati"; berhenti saja, coba lagi nanti.
                break;
            }
        }
        if (berubah && _akun != null) _store.Save();
    }

    // ---------- Beranda ----------

    private Control HalamanBeranda()
    {
        var akun = _akun!;
        var semua = AliasHidup();
        int aktif = semua.Count(a => a.Active == true);
        int mati = semua.Count(a => a.Active == false);
        string alamatUtama = akun.Username + "@duck.com";

        // --- kartu profil (seperti gambar contoh) ---
        var kotakAlamatUtama = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(
                TemaGelap ? (byte)40 : (byte)28, 255, 159, 25)),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 9),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Children =
                {
                    new TextBlock
                    {
                        Text = alamatUtama, FontWeight = FontWeight.SemiBold,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                    },
                },
            },
        };
        var salinUtama = new Button
        {
            Content = Ikon.Buat(Ikon.Salin, 17),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(salinUtama, Teks.Salin);
        salinUtama.Click += async (_, _) => await Salin(alamatUtama, Teks.AlamatDisalin);
        Grid.SetColumn(salinUtama, 1);
        ((Grid)kotakAlamatUtama.Child!).Children.Add(salinUtama);

        var profilIsi = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                    ColumnSpacing = 14,
                    Children =
                    {
                        new Border
                        {
                            Width = 56, Height = 56, CornerRadius = new CornerRadius(28),
                            Background = Oranye,
                            Child = Ikon.Buat(Ikon.Orang, 32, Brushes.White),
                            VerticalAlignment = VerticalAlignment.Center,
                        },
                        new StackPanel
                        {
                            Spacing = 2,
                            VerticalAlignment = VerticalAlignment.Center,
                            Margin = new Thickness(14, 0, 0, 0),
                            Children =
                            {
                                new TextBlock
                                {
                                    Text = akun.Username, FontSize = 16,
                                    FontWeight = FontWeight.Bold,
                                },
                                TeksBiasa(akun.Email, 12.5, redup: true),
                            },
                        },
                    },
                },
                new Border { Height = 1, Background = KartuGaris },
                TeksBiasa(Teks.AlamatUtama, 12.5, redup: true),
                kotakAlamatUtama,
                TeksBiasa(Teks.AlamatUtamaKeterangan, 11.5, redup: true),
            },
        };
        Grid.SetColumn(((Grid)profilIsi.Children[0]).Children[1], 1);
        if (_pinned)
        {
            // Profil ringkas bentuk pin: cukup orang, nama, email,
            // dan alamat utama — hemat tinggi di jendela kecil.
            profilIsi.Children.RemoveAt(4); // keterangan alamat utama
            profilIsi.Children.RemoveAt(2); // label "Alamat utama"
            profilIsi.Children.RemoveAt(1); // garis pemisah
            profilIsi.Spacing = 8;
        }
        var profil = Kartu(profilIsi, ringkas: _pinned);

        // --- kartu ringkasan + grafik batang (jangka seperti Android) ---
        int rentang = _store.Data.RentangHari;
        var stat = Statistik.Hitung(semua, rentang, DateTimeOffset.Now);
        string satuan = rentang == 1 ? Teks.SatuanHariIni
            : rentang == 7 ? Teks.SatuanMingguIni : Teks.SatuanSemuaWaktu;
        string pembanding = "";
        if (stat.Sebelumnya >= 0)
        {
            int selisih = stat.Jumlah - stat.Sebelumnya;
            pembanding = selisih == 0
                ? (rentang == 1 ? Teks.SamaSepertiKemarin
                   : "0" + Teks.DibandingMingguSebelumnya)
                : (selisih > 0 ? "+" : "") + selisih +
                  (rentang == 1 ? Teks.DibandingKemarin
                                 : Teks.DibandingMingguSebelumnya);
        }

        var keping = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6,
        };
        foreach (var (nilai, label) in new[]
                 { (1, Teks.HariIni), (7, Teks.TujuhHari), (0, Teks.Semua) })
        {
            bool dipilih = rentang == nilai;
            var k = new Button
            {
                Content = new TextBlock
                {
                    Text = label, FontSize = 12,
                    FontWeight = dipilih ? FontWeight.Bold : FontWeight.Normal,
                    Foreground = dipilih ? Brushes.White : WarnaTeksUtama,
                },
                Background = dipilih ? Oranye : Brushes.Transparent,
                Foreground = dipilih ? Brushes.White : WarnaTeksUtama,
                BorderBrush = dipilih ? Oranye : KartuGaris,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(12, 5),
            };
            int v = nilai;
            k.Click += (_, _) =>
            {
                _store.Data.RentangHari = v;
                _store.Save();
                TampilHalaman("beranda", segarkanSaja: true);
            };
            keping.Children.Add(k);
        }

        var kepalaRingkasan = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 10,
        };
        kepalaRingkasan.Children.Add(Judul(Teks.RingkasanPenggunaan, 15));
        keping.HorizontalAlignment = HorizontalAlignment.Right;
        keping.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(keping, 1);
        kepalaRingkasan.Children.Add(keping);

        var titikAktif = TitikStatus(Hijau, $"{Teks.Aktif} {aktif}");
        var titikMati = TitikStatus(Abu, $"{Teks.Mati} {mati}");
        // Acuan untuk pembaruan di tempat saat pil ditekan (0.9).
        _teksHitungAktif = (TextBlock)((StackPanel)titikAktif).Children[1];
        _teksHitungMati = (TextBlock)((StackPanel)titikMati).Children[1];

        var ringkasanIsi = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                kepalaRingkasan,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 12,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = semua.Count.ToString(), FontSize = 34,
                            FontWeight = FontWeight.Bold, Foreground = Oranye,
                            VerticalAlignment = VerticalAlignment.Center,
                        },
                        new StackPanel
                        {
                            Spacing = 2,
                            VerticalAlignment = VerticalAlignment.Center,
                            Children =
                            {
                                new TextBlock
                                {
                                    Text = stat.Jumlah + " " + satuan,
                                    FontSize = 14, FontWeight = FontWeight.SemiBold,
                                },
                                TeksBiasa(Teks.JumlahAliasDibuat, 12.5, redup: true),
                            },
                        },
                    },
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 14,
                    Children = { titikAktif, titikMati },
                },
            },
        };
        if (pembanding.Length > 0)
            ringkasanIsi.Children.Add(TeksBiasa(pembanding, 12, redup: true));
        ringkasanIsi.Children.Add(GrafikBatang(stat));
        var ringkasan = Kartu(ringkasanIsi);

        // --- tombol buat + alamat terbaru ---
        var tombolBuat = TombolOranye(Teks.BuatAliasBaru, Ikon.Tambah);
        tombolBuat.Click += async (_, _) =>
        {
            tombolBuat.IsEnabled = false;
            try
            {
                string alamat = await DenganKunciAlamat(k => ApiClient.BuatAlias(k));
                if (!_akun!.ServerAddresses.Contains(alamat))
                    _akun.ServerAddresses.Add(alamat);
                if (_store.Data.RiwayatAktif)
                {
                    var item = _akun.Aliases.FirstOrDefault(a => a.Address == alamat);
                    if (item == null)
                    {
                        item = new AliasItem { Address = alamat, Source = "local" };
                        _akun.Aliases.Add(item);
                    }
                    item.CreatedAt ??= DateTimeOffset.Now;
                    item.Active = true;
                    item.DeletedAt = null;
                    _akun.HiddenAddresses.Remove(alamat);
                }
                else if (!_akun.HiddenAddresses.Contains(alamat))
                {
                    // Riwayat mati: alias disalin, tidak disimpan, dan
                    // tidak dimunculkan lagi oleh daftar server.
                    _akun.HiddenAddresses.Add(alamat);
                }
                _store.Save();
                await Salin(alamat, Teks.AliasDisalin + ": " + alamat);
                TampilHalaman("beranda", segarkanSaja: true);
            }
            catch (ApiException e)
            {
                tombolBuat.IsEnabled = true;
                if (e is SesiBerakhirException) SesiBerakhir();
                else Toast(e.Message);
            }
            catch
            {
                tombolBuat.IsEnabled = true;
                Toast(Teks.JaringanGagal);
            }
        };

        var terbaru = new StackPanel { Spacing = 2 };
        var kepalaTerbaru = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        kepalaTerbaru.Children.Add(Judul(Teks.AliasTerbaru, 15));
        var lihatSemua = new Button
        {
            Content = new TextBlock { Text = Teks.LihatSemua + " ›", Foreground = Oranye },
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
        };
        lihatSemua.Click += (_, _) => TampilHalaman("alias");
        Grid.SetColumn(lihatSemua, 1);
        kepalaTerbaru.Children.Add(lihatSemua);
        terbaru.Children.Add(kepalaTerbaru);
        if (semua.Count == 0)
            terbaru.Children.Add(TeksBiasa(Teks.BelumAdaAlias, 13.5, redup: true));
        // Alamat terbaru 5 di kedua bentuk: bentuk pin sekarang
        // tanpa kartu ringkasan, jadi ada ruang lebih lega.
        foreach (var alias in semua.Take(5))
            terbaru.Children.Add(BarisAlias(alias));

        // Bentuk lebar: profil & ringkasan berdampingan seperti gambar
        // contoh. Bentuk pin (0.5, masukan pengguna): TANPA Ringkasan
        // Penggunaan — pin untuk efektivitas kerja di atas aplikasi
        // lain, cukup profil ringkas, tombol besar, alamat terbaru.
        Control atas;
        if (_pinned)
        {
            atas = profil;
        }
        else
        {
            var grid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,*"),
                ColumnSpacing = 14,
            };
            grid.Children.Add(profil);
            Grid.SetColumn(ringkasan, 1);
            grid.Children.Add(ringkasan);
            atas = grid;
        }

        return new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = _pinned ? 12 : 16,
                Margin = _pinned
                    ? new Thickness(10, 2, 10, 12)
                    : new Thickness(20, 8, 20, 20),
                MaxWidth = 980,
                Children =
                {
                    Judul(Teks.Beranda, _pinned ? 18 : 21),
                    atas,
                    tombolBuat,
                    Kartu(terbaru, ringkas: _pinned),
                },
            },
        };
    }

    /// <summary>Grafik batang oranye sederhana dengan label di bawah.</summary>
    private static Control GrafikBatang(StatJangka stat)
    {
        var panel = new StackPanel { Spacing = 4, Margin = new Thickness(0, 4, 0, 0) };
        if (stat.Ember.Length == 0)
        {
            panel.Children.Add(new Border { Height = 54 });
            return panel;
        }
        int maks = Math.Max(1, stat.Ember.Max());
        var kolom = new Grid();
        for (int i = 0; i < stat.Ember.Length; i++)
            kolom.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
        for (int i = 0; i < stat.Ember.Length; i++)
        {
            double tinggi = 6 + 48.0 * stat.Ember[i] / maks;
            var batang = new Border
            {
                Height = tinggi,
                MinWidth = 10,
                MaxWidth = 34,
                CornerRadius = new CornerRadius(4, 4, 0, 0),
                Background = stat.Ember[i] > 0 ? Oranye : KartuGaris,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
            };
            ToolTip.SetTip(batang, stat.LabelEmber[i] + ": " + stat.Ember[i]);
            var sel = new StackPanel
            {
                Spacing = 3,
                Children =
                {
                    new Border { Height = 54, Child = batang,
                        VerticalAlignment = VerticalAlignment.Bottom },
                    new TextBlock
                    {
                        Text = stat.LabelEmber[i], FontSize = 10.5,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Opacity = 0.65,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                    },
                },
            };
            Grid.SetColumn(sel, i);
            kolom.Children.Add(sel);
        }
        panel.Children.Add(kolom);
        return panel;
    }

    private static Control TitikStatus(IBrush warna, string teks) => new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Spacing = 6,
        Children =
        {
            new Border
            {
                Width = 10, Height = 10, CornerRadius = new CornerRadius(5),
                Background = warna, VerticalAlignment = VerticalAlignment.Center,
            },
            TeksBiasa(teks, 13.5),
        },
    };

    // ---------- Alias ----------

    private Control HalamanAlias()
    {
        var cari = new TextBox
        {
            PlaceholderText = Teks.CariAlias,
            Text = _cari,
            Padding = new Thickness(38, 10, 12, 10),
        };
        var ikonCari = Ikon.Buat(Ikon.Cari, 18, Abu);
        ikonCari.HorizontalAlignment = HorizontalAlignment.Left;
        ikonCari.VerticalAlignment = VerticalAlignment.Center;
        ikonCari.Margin = new Thickness(12, 0, 0, 0);
        ikonCari.IsHitTestVisible = false;
        var kotakCari = new Grid { Children = { cari, ikonCari } };

        var daftar = new StackPanel { Spacing = 2 };
        void IsiDaftar()
        {
            daftar.Children.Clear();
            string q = _cari.Trim().ToLowerInvariant();
            var hasil = AliasHidup().Where(a => q.Length == 0 ||
                a.Address.Contains(q) ||
                a.Notes.ToLowerInvariant().Contains(q) ||
                a.Labels.Any(l => l.ToLowerInvariant().Contains(q))).ToList();
            if (hasil.Count == 0)
            {
                daftar.Children.Add(TeksBiasa(
                    AliasHidup().Count == 0 ? Teks.BelumAdaAlias : Teks.TidakAdaHasil,
                    14, redup: true));
                return;
            }
            for (int i = 0; i < hasil.Count; i++)
                daftar.Children.Add(BarisAlias(hasil[i], nomor: i + 1));
        }
        cari.TextChanged += (_, _) => { _cari = cari.Text ?? ""; IsiDaftar(); };
        IsiDaftar();

        return new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = _pinned ? 10 : 14,
                Margin = _pinned
                    ? new Thickness(10, 2, 10, 12)
                    : new Thickness(20, 8, 20, 20),
                MaxWidth = 860,
                Children =
                {
                    Judul(Teks.Alias, _pinned ? 18 : 21),
                    kotakCari, Kartu(daftar, ringkas: _pinned),
                },
            },
        };
    }

    // ---------- Kirim ----------

    private Control HalamanKirim()
    {
        var akun = _akun!;
        var tujuan = new TextBox
        {
            PlaceholderText = "nama@email.com",
            FontSize = 15,
            Padding = new Thickness(12, 10),
        };
        var hasil = new TextBox
        {
            IsReadOnly = true,
            FontSize = 15,
            Padding = new Thickness(12, 10),
            PlaceholderText = "alamat-kirim@duck.com",
        };
        var tombolBuat = TombolOranye(Teks.BuatAlamatKirim, Ikon.Kirim);
        var tombolSalin = new Button
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 6,
                Children = { Ikon.Buat(Ikon.Salin, 16), TeksBiasa(Teks.Salin) },
            },
            Padding = new Thickness(16, 10),
            IsEnabled = false,
        };

        var riwayat = new StackPanel { Spacing = 2 };
        void IsiRiwayat()
        {
            riwayat.Children.Clear();
            riwayat.Children.Add(Judul(Teks.RiwayatKirim, 15));
            if (akun.SendHistory.Count == 0)
            {
                riwayat.Children.Add(TeksBiasa(Teks.BelumAdaRiwayatKirim, 13.5, redup: true));
                return;
            }
            foreach (var item in akun.SendHistory.OrderByDescending(s => s.CreatedAt).Take(20))
            {
                var baris = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                    ColumnSpacing = 10,
                    Margin = new Thickness(0, 4),
                };
                baris.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(38, 255, 159, 25)),
                    CornerRadius = new CornerRadius(12), Width = 40, Height = 40,
                    Child = Ikon.Buat(Ikon.Kirim, 20, Oranye),
                });
                var teks = new StackPanel
                {
                    Spacing = 2,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = item.SendAddress, FontWeight = FontWeight.SemiBold,
                            TextTrimming = TextTrimming.CharacterEllipsis,
                        },
                        TeksBiasa(Teks.Ke + item.Recipient + " • " + FormatTanggal(item.CreatedAt),
                            12, redup: true),
                    },
                };
                Grid.SetColumn(teks, 1);
                baris.Children.Add(teks);
                var salin = new Button
                {
                    Content = Ikon.Buat(Ikon.Salin, 18),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                string alamatKirim = item.SendAddress;
                salin.Click += async (_, _) => await Salin(alamatKirim, Teks.AlamatDisalin);
                Grid.SetColumn(salin, 2);
                baris.Children.Add(salin);
                riwayat.Children.Add(baris);
            }
        }
        IsiRiwayat();

        tombolBuat.Click += async (_, _) =>
        {
            string email = (tujuan.Text ?? "").Trim().ToLowerInvariant();
            int at = email.IndexOf('@');
            if (at <= 0 || at >= email.Length - 3 || !email[(at + 1)..].Contains('.'))
            {
                Toast(Teks.AlamatKirimTidakValid);
                return;
            }
            string alamatKirim = ApiClient.RumusAlamatKirim(email, akun.Username);
            hasil.Text = alamatKirim;
            tombolSalin.IsEnabled = true;
            if (_store.Data.RiwayatAktif)
            {
                akun.SendHistory.RemoveAll(s => s.SendAddress == alamatKirim);
                akun.SendHistory.Add(new SendItem
                {
                    Recipient = email,
                    SendAddress = alamatKirim,
                    SenderAddress = akun.Username + "@duck.com",
                    CreatedAt = DateTimeOffset.Now,
                });
            }
            _store.Save();
            IsiRiwayat();
            await Salin(alamatKirim, Teks.AlamatDisalin + ": " + alamatKirim);
        };
        tombolSalin.Click += async (_, _) =>
        {
            if (!string.IsNullOrEmpty(hasil.Text))
                await Salin(hasil.Text, Teks.AlamatDisalin);
        };
        Grid.SetColumn(tombolSalin, 1);

        return new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = 14,
                Margin = new Thickness(20, 8, 20, 20),
                MaxWidth = 860,
                Children =
                {
                    Judul(Teks.Kirim),
                    Kartu(new StackPanel
                    {
                        Spacing = 12,
                        Children =
                        {
                            TeksBiasa(Teks.KirimPenjelasan),
                            Judul(Teks.EmailTujuan, 14),
                            tujuan,
                            tombolBuat,
                            new Grid
                            {
                                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                                ColumnSpacing = 8,
                                Children = { hasil, tombolSalin },
                            },
                        },
                    }),
                    Kartu(riwayat),
                },
            },
        };
    }

    // ---------- Pengaturan ----------

    private Control HalamanPengaturan()
    {
        var akun = _akun!;
        var data = _store.Data;

        // ---------- Tampilan ----------
        var tampilan = new StackPanel { Spacing = 14 };
        tampilan.Children.Add(Judul(Teks.Tampilan, 15));
        tampilan.Children.Add(BarisPilihan(Teks.Tema, new[]
        {
            ("terang", Teks.Terang), ("gelap", Teks.Gelap), ("sistem", Teks.IkutWindows),
        }, data.TemaMode, nilai =>
        {
            data.TemaMode = nilai;
            _store.Save();
            TerapkanModeTema();
            TerapkanTema();
            SegarkanTombolPin();
            TampilHalaman("pengaturan", segarkanSaja: true);
        }));
        tampilan.Children.Add(BarisPilihan(Teks.Bahasa, new[]
        {
            ("id", "Indonesia"), ("en", "English"),
        }, data.Bahasa, nilai =>
        {
            // Ganti bahasa hanya menggambar ulang tulisan. Sesi dan
            // kunci TIDAK disentuh: akun yang hanya punya kunci alamat
            // tetap masuk (pelajaran bug Android v1.1).
            data.Bahasa = nilai;
            Teks.Inggris = nilai == "en";
            _store.Save();
            GambarUlangKepala();
            if (Sesi.PunyaKunci(_tokenMasuk, _kunciAlamat))
                TampilHalaman("pengaturan", segarkanSaja: true);
            else
                TampilMasuk();
        }));
        tampilan.Children.Add(BarisSaklar(Teks.Jam24, Teks.Jam24Keterangan,
            data.Jam24, nilai =>
            {
                data.Jam24 = nilai;
                _store.Save();
                TampilHalaman("pengaturan", segarkanSaja: true);
            }));

        // ---------- Izin & fitur ----------
        var izin = new StackPanel { Spacing = 12 };
        izin.Children.Add(Judul(Teks.IzinFitur, 15));
        izin.Children.Add(BarisSaklar(Teks.Riwayat, Teks.RiwayatKeterangan,
            data.RiwayatAktif, nilai =>
            {
                data.RiwayatAktif = nilai;
                _store.Save();
                Toast(nilai ? Teks.RiwayatDinyalakan : Teks.RiwayatDimatikan);
            }));

        // ---------- Cadangkan & pulihkan ----------
        var tombolCadangan = TombolIkon(Teks.BuatCadangan, Ikon.Cadangkan);
        tombolCadangan.Click += async (_, _) => await BuatCadanganAsync();
        var tombolPulihkan = TombolIkon(Teks.Pulihkan, Ikon.Pulihkan);
        tombolPulihkan.Click += async (_, _) => await PulihkanDariBerkasAsync();
        var barisCadangan = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            ColumnSpacing = 10,
            Children = { tombolCadangan },
        };
        Grid.SetColumn(tombolPulihkan, 1);
        barisCadangan.Children.Add(tombolPulihkan);

        var cadangan = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                Judul(Teks.CadangkanPulihkan, 15),
                TeksBiasa(Teks.CadanganKeterangan, 12.5, redup: true),
                barisCadangan,
            },
        };
        cadangan.Children.Add(BarisSaklar(Teks.SertakanSesi,
            Teks.SertakanSesiKeterangan, data.SertakanSesi, nilai =>
            {
                data.SertakanSesi = nilai;
                _store.Save();
            }));

        // ---------- Akun ----------
        var akunPanel = new StackPanel { Spacing = 12 };
        akunPanel.Children.Add(Judul(Teks.Akun, 15));
        akunPanel.Children.Add(BarisAkun(akun, aktif: true));
        var tersimpan = data.Accounts.Values
            .Where(a => a.Username != akun.Username)
            .OrderBy(a => a.Username).ToList();
        if (tersimpan.Count > 0)
        {
            akunPanel.Children.Add(TeksBiasa(Teks.AkunTersimpan, 12.5, redup: true));
            foreach (var lain in tersimpan)
                akunPanel.Children.Add(BarisAkun(lain, aktif: false));
        }
        var tombolTambahAkun = TombolIkon(Teks.TambahAkun, Ikon.Tambah);
        tombolTambahAkun.HorizontalAlignment = HorizontalAlignment.Left;
        tombolTambahAkun.Click += (_, _) =>
        {
            // Akun sekarang tidak dihapus; layar Masuk untuk akun lain.
            _pendingUsername = "";
            _akun = null;
            _tokenMasuk = "";
            _kunciAlamat = "";
            TampilMasuk();
        };
        akunPanel.Children.Add(tombolTambahAkun);
        akunPanel.Children.Add(new Border { Height = 1, Background = KartuGaris });

        var tombolKelola = TombolIkon(Teks.KelolaAkun, Ikon.BukaLuar);
        tombolKelola.HorizontalAlignment = HorizontalAlignment.Left;
        tombolKelola.Click += (_, _) => BukaBrowser("https://duckduckgo.com/email/");
        akunPanel.Children.Add(tombolKelola);
        akunPanel.Children.Add(TeksBiasa(Teks.KelolaAkunKeterangan, 12.5, redup: true));

        var tombolKeluar = TombolIkon(Teks.KeluarAkun, Ikon.Keluar);
        tombolKeluar.HorizontalAlignment = HorizontalAlignment.Left;
        tombolKeluar.Click += (_, _) =>
        {
            // Keluar hanya melepas kunci sesi; data lokal tetap.
            akun.LoginTokenEnc = "";
            akun.AccessTokenEnc = "";
            _store.Save();
            _tokenMasuk = "";
            _kunciAlamat = "";
            _akun = null;
            _pendingUsername = akun.Username;
            TampilMasuk();
            Toast(Teks.SudahKeluar);
        };
        akunPanel.Children.Add(tombolKeluar);
        akunPanel.Children.Add(TeksBiasa(Teks.KeluarPenjelasan, 12.5, redup: true));

        var tombolHapusData = new Button
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 8,
                Children =
                {
                    Ikon.Buat(Ikon.Sampah, 18, Brushes.White),
                    new TextBlock
                    {
                        Text = Teks.HapusDataLokalAkun, Foreground = Brushes.White,
                        FontWeight = FontWeight.Bold,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            },
            Background = new SolidColorBrush(Color.Parse("#D13438")),
            Foreground = Brushes.White,
            Padding = new Thickness(16, 10),
            CornerRadius = new CornerRadius(10),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        tombolHapusData.Click += async (_, _) => await HapusDataLokalAsync(akun);
        akunPanel.Children.Add(new Border { Height = 1, Background = KartuGaris });
        akunPanel.Children.Add(tombolHapusData);
        akunPanel.Children.Add(TeksBiasa(Teks.HapusDataLokalKeterangan, 12.5, redup: true));

        // ---------- Yang baru ----------
        var yangBaru = new StackPanel { Spacing = 10 };
        yangBaru.Children.Add(Judul(Teks.YangBaru, 15));
        yangBaru.Children.Add(TeksBiasa(Teks.YangBaruKeterangan, 12.5, redup: true));
        foreach (var (versi, isi) in CatatanYangBaru())
        {
            yangBaru.Children.Add(new TextBlock
            {
                Text = versi, FontWeight = FontWeight.Bold, Foreground = Oranye,
            });
            yangBaru.Children.Add(TeksBiasa(isi, 13));
        }

        // ---------- Tentang ----------
        var tombolPembaruan = TombolIkon(Teks.PeriksaPembaruan, Ikon.Periksa);
        tombolPembaruan.HorizontalAlignment = HorizontalAlignment.Left;
        tombolPembaruan.Click += async (_, _) =>
        {
            tombolPembaruan.IsEnabled = false;
            Toast(Teks.SedangMengecek);
            await PeriksaPembaruanAsync();
            tombolPembaruan.IsEnabled = true;
        };
        var tentang = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                Judul(Teks.Tentang, 15),
                LogoBesar(64),
                new TextBlock
                {
                    Text = Teks.NamaApp, FontSize = 19, FontWeight = FontWeight.Bold,
                    Foreground = Oranye, HorizontalAlignment = HorizontalAlignment.Center,
                },
                new TextBlock
                {
                    Text = Teks.Versi, FontSize = 13, Opacity = 0.65,
                    HorizontalAlignment = HorizontalAlignment.Center,
                },
                new TextBlock
                {
                    Text = Teks.DikembangkanOleh, FontSize = 13, Opacity = 0.65,
                    HorizontalAlignment = HorizontalAlignment.Center,
                },
                TeksBiasa(Teks.TentangIsi, 13),
                tombolPembaruan,
                TeksBiasa(Teks.PeriksaPembaruanKeterangan, 12.5, redup: true),
            },
        };

        return new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = 14,
                Margin = new Thickness(20, 8, 20, 20),
                MaxWidth = 860,
                Children =
                {
                    Judul(Teks.Pengaturan),
                    Kartu(tampilan),
                    Kartu(izin),
                    Kartu(cadangan),
                    Kartu(akunPanel),
                    Kartu(yangBaru),
                    Kartu(tentang),
                },
            },
        };
    }

    private static List<(string, string)> CatatanYangBaru() => new()
    {
        (Teks.T("Versi 1.0", "Version 1.0"), Teks.T(
            "Rilis pertama untuk umum. Qwacky untuk Windows sekarang tersedia dalam dua bentuk: portabel (satu berkas, tinggal klik) dan pemasang (muncul di menu Start dan bisa dicopot dari panel program Windows). Isinya sama dengan versi uji terakhir yang sudah nyaman dipakai: masuk kode 4 kata, buat alias salin otomatis, bentuk pin ramping selalu di atas aplikasi lain, Pengaturan lengkap, cadangan/pulihkan yang cocok dengan Qwacky Android dan ekstensi, bahasa Indonesia/English.",
            "First public release. Qwacky for Windows now comes in two forms: portable (one file, just click) and an installer (appears in the Start menu and can be removed from the Windows programs panel). Inside it is the same app as the last test version: 4-word sign-in code, create aliases with auto-copy, narrow pinned form that stays on top of other apps, complete Settings, backup/restore compatible with Qwacky Android and the extension, Indonesian/English.")),
        (Teks.T("Versi 0.9", "Version 0.9"), Teks.T(
            "Tombol pil hidup/mati tidak lagi membuat aplikasi terlihat seperti loading: sesudah jawaban peladen, yang diperbarui hanya baris alias itu dan hitungan Aktif/Mati, halamannya tidak digambar ulang dan posisi guliranmu tidak berubah. Status alias yang baru diketahui di latar belakang juga diperbarui sehalus itu.",
            "The on/off pill no longer makes the app look like it is loading: after the server answers, only that alias row and the Active/Inactive counts update — the page is not redrawn and your scroll position stays put. Alias statuses learned in the background now update just as smoothly.")),
        (Teks.T("Versi 0.8", "Version 0.8"), Teks.T(
            "Sesi tidak terlempar keluar lagi saat membuka versi baru: bila kunci masuk utama kedaluwarsa tetapi kunci alamatmu masih diterima DuckDuckGo, kamu tetap masuk dan alias tetap bisa dibuat. Layar Masuk hanya muncul bila kedua kunci benar-benar ditolak. Aplikasi juga menulis catatan pemeriksaan sederhana (tanpa token dan data pribadi) supaya kejadian seperti itu bisa ditelusuri dari bukti.",
            "You are no longer signed out when opening a new version: if the main sign-in key has expired but your address key is still accepted by DuckDuckGo, you stay signed in and can keep creating aliases. The sign-in screen only appears when both keys are truly refused. The app also keeps a simple check log (no tokens or personal data) so such events can be traced from evidence.")),
        (Teks.T("Versi 0.7", "Version 0.7"), Teks.T(
            "Logo kembali ke logo asli Qwacky — bebek berwarna penuh — dengan latar yang tadinya kotak sekarang bulat. Dipakai di kepala jendela, layar Masuk, Tentang, dan ikon aplikasi.",
            "The logo is back to the original Qwacky logo — the full-color duck — with its formerly square background now round. Used in the window header, sign-in screen, About, and the app icon.")),
        (Teks.T("Versi 0.6", "Version 0.6"), Teks.T(
            "Istilah disamakan: tombolnya sekarang Buat Alias Baru dan daftarnya Alias Terbaru. Kenop pil hidup/mati sekarang benar-benar bergeser — kanan hijau saat hidup, kiri abu saat mati. Bentuk pin lebih ringkas dan alamat alias tidak lagi terpotong. Logo kembali ke bebek Qwacky lama, digambar ulang sebagai garis oranye bersih.",
            "Terms unified: the button is now Create New Alias and the list is Latest Aliases. The on/off pill knob now really slides — right and green when on, left and gray when off. The pinned form is more compact and alias addresses are no longer cut off. The logo returns to the old Qwacky duck, redrawn as a clean orange line.")),
        (Teks.T("Versi 0.5", "Version 0.5"), Teks.T(
            "Bentuk pin lebih fokus untuk kerja: kartu Ringkasan Penggunaan tidak lagi tampil saat terpaku, jadi Beranda pin cukup profil ringkas, tombol Buat Alamat Baru, dan alamat terbaru yang lebih lega. Jendela sekarang dijaga tetap utuh di dalam layar saat berganti bentuk — pin di tepi kanan yang dilepas tidak lagi membuat sebagian jendela lebar keluar layar. Logo bebek digambar ulang mengikuti gambar contoh: garis oranye bersih tanpa riak air.",
            "The pinned form is more focused for work: the Usage Summary card no longer shows while pinned, so pinned Home is just the compact profile, the Create New Address button, and a roomier recent list. The window is now kept fully on screen when switching forms — releasing a pin at the right edge no longer pushes part of the wide window off screen. The duck logo is redrawn to match the mockup: a clean orange line without water ripples.")),
        (Teks.T("Versi 0.4", "Version 0.4"), Teks.T(
            "Tombol Pin/minimize/maximize/close di bilah atas dikecilkan mengikuti gaya tombol jendela Windows, dan bilahnya ikut lebih ramping. Tanda + dobel pada tombol Buat Alamat Baru dan Tambah Akun dibuang. Tulisan di seluruh aplikasi dikecilkan mengikuti skala Windows 11 supaya layar tidak terasa penuh. Pemeriksaan sesi dibuat lebih sabar: gangguan sesaat atau satu penolakan dari peladen tidak lagi mengeluarkan kamu dari akun — aplikasi mencoba lagi dulu, dan data lokalmu tetap aman.",
            "The Pin/minimize/maximize/close buttons in the top bar are now smaller, matching Windows window buttons, and the bar is slimmer. The doubled + on the Create New Address and Add Account buttons is gone. Text throughout the app is scaled down to Windows 11 sizes so screens no longer feel crowded. Session checks are more patient: a momentary glitch or a single refusal from the server no longer signs you out — the app retries first, and your local data stays safe.")),
        (Teks.T("Versi 0.3", "Version 0.3"), Teks.T(
            "Bilah judul sekarang digambar aplikasi sendiri: logo dan nama Qwacky di kiri, tombol Pin bergabung dengan tombol jendela di kanan atas — tidak ada lagi tulisan Qwacky dobel, dan pojok jendela membulat juga di Windows 10. Tulisan tombol pilihan (tema, bahasa, jangka grafik) yang tidak terpilih sekarang terbaca jelas di tema gelap maupun terang. Bentuk pin lebih kecil dan ramping (340x580) supaya nyaman di atas aplikasi lain; ukurannya tetap bisa ditarik dan diingat.",
            "The title bar is now drawn by the app itself: logo and Qwacky name on the left, the Pin button joined with the window buttons at the top right — no more doubled Qwacky text, and the window corners are rounded on Windows 10 too. Unselected choice buttons (theme, language, chart range) are now clearly readable in dark and light themes. The pinned form is smaller and slimmer (340x580) so it sits comfortably over other apps; its size can still be dragged and is remembered.")),
        (Teks.T("Versi 0.2", "Version 0.2"), Teks.T(
            "Tampilan disamakan dengan gambar contoh: logo baru, tombol Pin di samping nama Qwacky, kartu profil dan ringkasan berdampingan dengan grafik batang (Hari ini/7 hari/Semua), pojok-pojok membulat. Pengaturan dilengkapi: tema Terang/Gelap/Ikut Windows, bahasa Indonesia/English, jam 24 jam, saklar Riwayat, Cadangkan & Pulihkan format Qwacky 2.0 (cocok dengan Android dan ekstensi), ganti/tambah akun, Kelola akun DuckDuckGo, Hapus Data Lokal Akun, Yang baru, dan Periksa pembaruan.",
            "The look now matches the mockup: new logo, Pin button beside the Qwacky name, profile and summary cards side by side with a bar chart (Today/7 days/All), rounded corners. Settings completed: Light/Dark/Follow Windows theme, Indonesian/English language, 24-hour clock, History switch, Backup & Restore in Qwacky 2.0 format (compatible with Android and the extension), switch/add account, Manage DuckDuckGo account, Delete Local Account Data, What's new, and Check for updates.")),
        (Teks.T("Versi 0.1", "Version 0.1"), Teks.T(
            "Versi uji pertama: masuk dengan kode 4 kata, Beranda, buat alias dengan salin otomatis, halaman Alias dan Kirim, bentuk pin ramping selalu di atas, token disimpan di brankas Windows.",
            "First test version: sign in with a 4-word code, Home, create aliases with auto-copy, Alias and Send pages, narrow pinned always-on-top form, tokens kept in the Windows vault.")),
    };

    // ---------- pembantu Pengaturan ----------

    private Button TombolIkon(string teks, string ikon) => new()
    {
        Content = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children =
            {
                Ikon.Buat(ikon, 17),
                new TextBlock { Text = teks, VerticalAlignment = VerticalAlignment.Center },
            },
        },
        Padding = new Thickness(16, 10),
        CornerRadius = new CornerRadius(10),
        HorizontalContentAlignment = HorizontalAlignment.Center,
    };

    /// <summary>Baris pilihan keping (tema/bahasa), seperti Android.</summary>
    private Control BarisPilihan(
        string label, (string Nilai, string Label)[] pilihan,
        string terpilih, Action<string> dipilih)
    {
        var keping = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6,
        };
        foreach (var (nilai, teks) in pilihan)
        {
            bool aktif = nilai == terpilih;
            var k = new Button
            {
                Content = new TextBlock
                {
                    Text = teks, FontSize = 12.5,
                    FontWeight = aktif ? FontWeight.Bold : FontWeight.Normal,
                    Foreground = aktif ? Brushes.White : WarnaTeksUtama,
                },
                Background = aktif ? Oranye : Brushes.Transparent,
                Foreground = aktif ? Brushes.White : WarnaTeksUtama,
                BorderBrush = aktif ? Oranye : KartuGaris,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14, 6),
            };
            string v = nilai;
            k.Click += (_, _) => dipilih(v);
            keping.Children.Add(k);
        }
        return new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Children =
            {
                new TextBlock
                {
                    Text = label, FontSize = 13.5,
                    VerticalAlignment = VerticalAlignment.Center,
                },
                keping,
            },
        }.WithColumn(keping, 1);
    }

    private Control BarisSaklar(
        string label, string keterangan, bool nilai, Action<bool> diubah)
    {
        var saklar = new ToggleSwitch
        {
            IsChecked = nilai,
            OnContent = "",
            OffContent = "",
            VerticalAlignment = VerticalAlignment.Center,
        };
        saklar.IsCheckedChanged += (_, _) => diubah(saklar.IsChecked == true);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(new StackPanel
        {
            Spacing = 2,
            Margin = new Thickness(0, 0, 16, 0),
            Children =
            {
                new TextBlock { Text = label, FontSize = 13.5 },
                TeksBiasa(keterangan, 12, redup: true),
            },
        });
        Grid.SetColumn(saklar, 1);
        grid.Children.Add(saklar);
        return grid;
    }

    private Control BarisAkun(AccountData akun, bool aktif)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            ColumnSpacing = 12,
        };
        grid.Children.Add(new Border
        {
            Width = 44, Height = 44, CornerRadius = new CornerRadius(22),
            Background = aktif ? Oranye : Abu,
            Child = Ikon.Buat(Ikon.Orang, 24, Brushes.White),
            VerticalAlignment = VerticalAlignment.Center,
        });
        var teks = new StackPanel
        {
            Spacing = 1,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = akun.Username, FontWeight = FontWeight.Bold, FontSize = 14,
                },
                TeksBiasa(akun.Email.Length > 0 ? akun.Email
                    : akun.Username + "@duck.com", 12, redup: true),
            },
        };
        Grid.SetColumn(teks, 1);
        grid.Children.Add(teks);
        if (aktif)
        {
            var lencana = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(45, 46, 158, 79)),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 4),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = Teks.AkunAktif, FontSize = 11.5,
                    FontWeight = FontWeight.Bold, Foreground = Hijau,
                },
            };
            Grid.SetColumn(lencana, 2);
            grid.Children.Add(lencana);
        }
        else
        {
            var pakai = TombolIkon(Teks.SekarangMemakaiAkun, Ikon.Ganti);
            pakai.VerticalAlignment = VerticalAlignment.Center;
            pakai.Click += async (_, _) => await PakaiAkunAsync(akun);
            Grid.SetColumn(pakai, 2);
            grid.Children.Add(pakai);
        }
        return grid;
    }

    private async Task PakaiAkunAsync(AccountData tujuan)
    {
        string token = Dpapi.Unprotect(tujuan.LoginTokenEnc);
        string kunci = Dpapi.Unprotect(tujuan.AccessTokenEnc);
        if (Sesi.PunyaKunci(token, kunci))
        {
            _akun = tujuan;
            _tokenMasuk = token;
            _kunciAlamat = kunci;
            _store.Data.CurrentUser = tujuan.Username;
            _store.Save();
            _halaman = "beranda";
            TampilKerangka();
            _ = SegarkanDashboardAsync();
            _ = PeriksaStatusBelumDiketahuiAsync();
        }
        else
        {
            bool ya = await Konfirmasi(Teks.MasukSebagaiJudul,
                Teks.MasukLagiSebagai + tujuan.Username + "@duck.com" +
                Teks.UntukMelanjutkan, Teks.Masuk);
            if (!ya) return;
            _pendingUsername = tujuan.Username;
            _akun = null;
            _tokenMasuk = "";
            _kunciAlamat = "";
            TampilMasuk();
        }
    }

    private async Task HapusDataLokalAsync(AccountData akun)
    {
        bool ya = await Konfirmasi(Teks.HapusDataLokalJudul,
            Teks.HapusDataLokalIsi, Teks.HapusDataLokal, merah: true);
        if (!ya) return;
        bool yangAktif = _akun?.Username == akun.Username;
        _store.Data.Accounts.Remove(akun.Username);
        if (_store.Data.CurrentUser == akun.Username)
            _store.Data.CurrentUser = null;
        _store.Save();
        Toast(akun.Username + Teks.DihapusDariPc);
        if (!yangAktif)
        {
            TampilHalaman("pengaturan", segarkanSaja: true);
            return;
        }
        _akun = null;
        _tokenMasuk = "";
        _kunciAlamat = "";
        // Bila masih ada akun tersimpan yang punya kunci, pakai itu.
        var pengganti = _store.Data.Accounts.Values.FirstOrDefault(a =>
            Sesi.PunyaKunci(Dpapi.Unprotect(a.LoginTokenEnc),
                            Dpapi.Unprotect(a.AccessTokenEnc)));
        if (pengganti != null)
        {
            await PakaiAkunAsync(pengganti);
        }
        else
        {
            _pendingUsername = "";
            TampilMasuk(Teks.DataLokalDihapus);
        }
    }

    private void BukaBrowser(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch { Toast(Teks.BrowserGagal); }
    }

    // ---------- cadangan & pulihkan ----------

    private async Task BuatCadanganAsync()
    {
        bool sertakan = _store.Data.SertakanSesi;
        bool ya = await Konfirmasi(Teks.BuatBerkasCadanganJudul,
            sertakan ? Teks.PeringatanCadanganSesi
                     : Teks.PeringatanCadanganTanpaSesi,
            Teks.BuatBerkas);
        if (!ya) return;
        try
        {
            var penyedia = StorageProvider;
            var berkas = await penyedia.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = Teks.BuatCadangan,
                SuggestedFileName = "qwacky_backup_" +
                    DateTime.Now.ToString("yyyy-MM-dd") + ".json",
                DefaultExtension = "json",
                ShowOverwritePrompt = true,
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("JSON")
                    {
                        Patterns = new[] { "*.json" },
                        MimeTypes = new[] { "application/json" },
                    },
                },
            });
            if (berkas == null) return;
            string json = Cadangan.BuatJson(_store.Data, sertakan);
            await using var aliran = await berkas.OpenWriteAsync();
            await using var penulis = new StreamWriter(aliran);
            await penulis.WriteAsync(json);
            Toast(Teks.CadanganBerhasil);
        }
        catch
        {
            Toast(Teks.CadanganGagal);
        }
    }

    private async Task PulihkanDariBerkasAsync()
    {
        try
        {
            var pilihan = await StorageProvider.OpenFilePickerAsync(
                new FilePickerOpenOptions
                {
                    Title = Teks.PulihkanDariCadangan,
                    AllowMultiple = false,
                    FileTypeFilter = new[]
                    {
                        new FilePickerFileType("JSON")
                        {
                            Patterns = new[] { "*.json" },
                            MimeTypes = new[] { "application/json" },
                        },
                        FilePickerFileTypes.All,
                    },
                });
            if (pilihan.Count == 0) return;
            string isi;
            await using (var aliran = await pilihan[0].OpenReadAsync())
            using (var pembaca = new StreamReader(aliran))
                isi = await pembaca.ReadToEndAsync();

            var hasil = Cadangan.ImporJson(isi, _store.Data);
            _store.Save();
            string judul = hasil.AdaPerubahan
                ? Teks.CadanganDipulihkan : Teks.TidakAdaYangBerubah;
            await Info(judul, hasil.Ringkasan());

            if (hasil.AkunUntukDiaktifkan != null &&
                _store.Data.Accounts.TryGetValue(hasil.AkunUntukDiaktifkan, out var baru))
            {
                _akun = baru;
                _tokenMasuk = Dpapi.Unprotect(baru.LoginTokenEnc);
                _kunciAlamat = Dpapi.Unprotect(baru.AccessTokenEnc);
                _halaman = "beranda";
                TampilKerangka();
                _ = SegarkanDashboardAsync();
                _ = PeriksaStatusBelumDiketahuiAsync();
            }
            else if (_akun != null)
            {
                // Akun aktif tidak diganti oleh impor.
                TampilHalaman(_halaman, segarkanSaja: true);
                _ = PeriksaStatusBelumDiketahuiAsync();
            }
            else if (hasil.NamaMenungguMasuk != null)
            {
                _pendingUsername = hasil.NamaMenungguMasuk;
                TampilMasuk();
            }
        }
        catch (FormatException e)
        {
            await Info(Teks.Pulihkan, e.Message);
        }
        catch
        {
            Toast(Teks.CadanganGagal);
        }
    }

    // ---------- periksa pembaruan ----------

    private async Task PeriksaPembaruanAsync()
    {
        var info = await Pembaruan.PeriksaAsync();
        switch (info.Hasil)
        {
            case HasilPembaruan.BelumAdaRilis:
                await Info(Teks.PeriksaPembaruan, Teks.BelumAdaRilis);
                break;
            case HasilPembaruan.Terbaru:
                await Info(Teks.SudahVersiTerbaru, Teks.SudahVersiTerbaruIsi);
                break;
            case HasilPembaruan.Tersedia:
            {
                bool unduh = await Konfirmasi(Teks.PembaruanTersedia,
                    Teks.T("Versi ", "Version ") + info.VersiRilis +
                    Teks.T(" sudah tersedia. Kamu memakai versi ",
                           " is available. You are using version ") +
                    Teks.VersiApp + ".",
                    Teks.Unduh);
                if (unduh && info.UrlRilis.StartsWith("https://github.com/"))
                    BukaBrowser(info.UrlRilis);
                break;
            }
            default:
                await Info(Teks.TidakBisaMengecek, Teks.PembaruanGagalDiperiksa);
                break;
        }
    }
}

/// <summary>Pembantu kecil: letakkan kontrol di kolom grid.</summary>
internal static class GridBantu
{
    public static Grid WithColumn(this Grid grid, Control kontrol, int kolom)
    {
        Grid.SetColumn(kontrol, kolom);
        return grid;
    }
}
