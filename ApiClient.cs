using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Qwacky;

/// <summary>Galat API dengan pesan yang layak dibaca pengguna (tanpa kode angka).</summary>
public class ApiException : Exception
{
    public int StatusCode { get; }
    public ApiException(int statusCode, string message) : base(message)
        => StatusCode = statusCode;
}

/// <summary>
/// Sesi BENAR-BENAR berakhir: peladen menolak dengan jelas (401)
/// sesudah percobaan segar/coba lagi. Hanya galat jenis ini yang
/// boleh mengeluarkan pengguna ke layar Masuk. 401 sesaat, jaringan
/// gagal, timeout, 429, dan 5xx tidak pernah memakai jenis ini.
/// </summary>
public class SesiBerakhirException : ApiException
{
    public SesiBerakhirException() : base(401, Teks.T(
        "Sesi masuk sudah habis. Silakan masuk lagi.",
        "Your sign-in session has ended. Please sign in again."))
    { }
}

/// <summary>Keadaan sesi sesudah pemeriksaan saat aplikasi dibuka.</summary>
public enum KeadaanSesi
{
    /// <summary>Dashboard berhasil diambil; sesi penuh.</summary>
    MasukPenuh,
    /// <summary>Token masuk ditolak, tetapi kunci alamat masih
    /// diterima peladen: tetap masuk, alias tetap bisa dibuat dan
    /// dihidup/matikan (prinsip Android).</summary>
    KunciAlamatSaja,
    /// <summary>Jawaban belum jelas (jaringan gagal/429/5xx):
    /// tetap masuk dengan data tersimpan, jangan keluarkan.</summary>
    BelumJelasTetapMasuk,
    /// <summary>Kedua kunci terbukti ditolak jelas sesudah
    /// percobaan ulang yang sabar: sesi benar-benar berakhir.</summary>
    Berakhir,
}

/// <summary>
/// Kesabaran sesi seperti Qwacky Android (pelajaran v0.3 dan v0.7:
/// pengguna terlempar keluar saat membuka versi baru karena pemeriksaan
/// dashboard latar menyatakan sesi habis lalu menghapus KEDUA kunci,
/// padahal kunci alamatnya belum tentu ikut mati).
/// Aturannya sejak 0.8:
/// - token masuk yang ditolak TIDAK mengeluarkan pengguna bila
///   kunci alamat masih diterima peladen;
/// - layar Masuk hanya bila kedua kunci ditolak jelas (401/403)
///   sesudah percobaan ulang;
/// - jaringan gagal/timeout/429/5xx tidak pernah mengeluarkan;
/// - akun yang hanya punya kunci alamat tidak dikeluarkan
///   pemeriksaan latar.
/// Setiap langkah boleh dicatat lewat <c>catat</c> (hanya langkah +
/// kode jawaban, tanpa token/data pribadi).
/// </summary>
public static class PenjagaSesi
{
    private static bool DitolakJelas(ApiException e)
        => e.StatusCode is 401 or 403;

    /// <summary>
    /// Pemeriksaan sesi saat aplikasi dibuka. Ambil dashboard dengan
    /// token masuk (401/403 pertama: jeda, coba sekali lagi). Bila
    /// token masuk terbukti ditolak, uji kunci alamat ke endpoint
    /// alamat sebelum menyimpulkan apa pun.
    /// </summary>
    public static async Task<(KeadaanSesi Keadaan, Dashboard? Dash)>
        PeriksaSesiSaatBuka(
            Func<Task<Dashboard>> ambilDashboard,
            Func<Task> ujiKunciAlamat,
            bool punyaKunciAlamat,
            Func<Task> jeda,
            Action<string>? catat = null)
    {
        for (int percobaan = 1; ; percobaan++)
        {
            try
            {
                var dash = await ambilDashboard();
                catat?.Invoke($"dashboard percobaan {percobaan}: diterima");
                return (KeadaanSesi.MasukPenuh, dash);
            }
            catch (ApiException e) when (DitolakJelas(e))
            {
                catat?.Invoke($"dashboard percobaan {percobaan}: ditolak kode {e.StatusCode}");
                if (percobaan == 1) { await jeda(); continue; }
                break; // token masuk terbukti ditolak dua kali
            }
            catch (ApiException e)
            {
                catat?.Invoke($"dashboard percobaan {percobaan}: belum jelas kode {e.StatusCode}, tetap masuk");
                return (KeadaanSesi.BelumJelasTetapMasuk, null);
            }
        }

        if (!punyaKunciAlamat)
        {
            catat?.Invoke("token masuk ditolak dan tidak ada kunci alamat: sesi berakhir");
            return (KeadaanSesi.Berakhir, null);
        }

        for (int percobaan = 1; ; percobaan++)
        {
            try
            {
                await ujiKunciAlamat();
                catat?.Invoke($"uji kunci alamat percobaan {percobaan}: diterima, tetap masuk kunci-alamat-saja");
                return (KeadaanSesi.KunciAlamatSaja, null);
            }
            catch (ApiException e) when (DitolakJelas(e))
            {
                catat?.Invoke($"uji kunci alamat percobaan {percobaan}: ditolak kode {e.StatusCode}");
                if (percobaan == 1) { await jeda(); continue; }
                catat?.Invoke("kedua kunci ditolak jelas: sesi berakhir");
                return (KeadaanSesi.Berakhir, null);
            }
            catch (ApiException e)
            {
                catat?.Invoke($"uji kunci alamat percobaan {percobaan}: belum jelas kode {e.StatusCode}, tetap masuk");
                return (KeadaanSesi.BelumJelasTetapMasuk, null);
            }
        }
    }

    /// <summary>
    /// Ambil dashboard dengan sabar untuk penyegaran kunci alamat.
    /// Penolakan jelas (401/403) pertama: jeda lalu coba sekali
    /// lagi. Hanya penolakan kedua berturut-turut yang melempar
    /// <see cref="SesiBerakhirException"/> — dan pemanggil alias
    /// masih menguji kunci alamatnya sekali lagi sebelum
    /// mengeluarkan pengguna (lihat DenganKunciSabar). Galat lain
    /// menghasilkan null = tetap masuk, diam saja.
    /// </summary>
    public static async Task<Dashboard?> DashboardSabar(
        Func<Task<Dashboard>> ambil, Func<Task> jeda,
        Action<string>? catat = null)
    {
        try { return await ambil(); }
        catch (ApiException e) when (DitolakJelas(e))
        {
            catat?.Invoke($"segarkan dashboard: ditolak kode {e.StatusCode}, coba lagi");
            await jeda();
            try { return await ambil(); }
            catch (ApiException e2) when (DitolakJelas(e2))
            {
                catat?.Invoke($"segarkan dashboard: ditolak lagi kode {e2.StatusCode}");
                throw new SesiBerakhirException();
            }
            catch (ApiException) { return null; }
        }
        catch (ApiException) { return null; }
    }

    /// <summary>
    /// Jalankan panggilan alias dengan kunci alamat. Bila ditolak
    /// jelas (401/403) dan ada token masuk: segarkan kunci
    /// (dashboard) lalu coba lagi sekali. Bila penyegaran gagal
    /// karena token masuk ikut ditolak, panggilan alias tetap
    /// dicoba sekali lagi — sesi hanya berakhir bila kunci alamat
    /// itu sendiri ditolak dua kali berturut-turut. Tanpa token
    /// masuk (akun impor berkunci alamat saja) penolakan diteruskan
    /// apa adanya dan TIDAK mengeluarkan pengguna. Galat
    /// jaringan/429/5xx diteruskan dan tidak pernah mengeluarkan.
    /// </summary>
    public static async Task<T> DenganKunciSabar<T>(
        Func<Task<T>> panggilan, Func<Task> segarkanKunci,
        bool punyaTokenMasuk, Action<string>? catat = null)
    {
        try { return await panggilan(); }
        catch (ApiException e) when (DitolakJelas(e))
        {
            catat?.Invoke($"panggilan alias: ditolak kode {e.StatusCode}");
            if (!punyaTokenMasuk) throw;
            try { await segarkanKunci(); }
            catch (SesiBerakhirException)
            {
                // Token masuk mati belum berarti kunci alamat mati:
                // uji panggilan aliasnya sekali lagi di bawah.
                catat?.Invoke("segarkan kunci gagal: token masuk ditolak, uji kunci alamat sekali lagi");
            }
            try
            {
                var hasil = await panggilan();
                catat?.Invoke("panggilan alias percobaan kedua: diterima, tetap masuk");
                return hasil;
            }
            catch (ApiException e2) when (DitolakJelas(e2))
            {
                catat?.Invoke($"panggilan alias percobaan kedua: ditolak kode {e2.StatusCode}, sesi berakhir");
                throw new SesiBerakhirException();
            }
        }
    }
}

/// <summary>Isi dashboard DuckDuckGo yang kita perlukan.</summary>
public class Dashboard
{
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";
    public string AccessToken { get; set; } = "";
    public List<string> Addresses { get; set; } = new();
}

/// <summary>
/// Panggilan ke API DuckDuckGo Email Protection, mengikuti persis
/// perilaku Qwacky Android (ApiClient.java):
/// - token masuk hanya untuk mengambil dashboard;
/// - buat/cek/hidup-matikan alias memakai access_token dari dashboard;
/// - buat alias dijawab 201, semua 200-299 dianggap berhasil.
/// </summary>
public static class ApiClient
{
    public const string Base = "https://quack.duckduckgo.com";
    // User-Agent persis seperti kode Android/asli.
    public const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/132.0.0.0 Safari/537.36";

    private static readonly HttpClient Http = CreateHttp();

    private static HttpClient CreateHttp()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return http;
    }

    /// <summary>
    /// Bersihkan isian nama pengguna seperti Android: tempel alamat
    /// lengkap dipotong jadi nama, huruf kecil, buang karakter aneh.
    /// </summary>
    public static string BersihkanNamaPengguna(string? mentah)
    {
        if (string.IsNullOrWhiteSpace(mentah)) return "";
        string u = mentah.Trim().ToLowerInvariant();
        if (u.EndsWith("@duck.com", StringComparison.Ordinal))
            u = u[..^"@duck.com".Length];
        return Regex.Replace(u.Trim(), "[^a-z0-9-_]", "");
    }

    /// <summary>Rumus alamat kirim (reverse alias), sama seperti kode asli.</summary>
    public static string RumusAlamatKirim(string emailTujuan, string namaPengguna)
        => emailTujuan.Trim().ToLowerInvariant().Replace("@", "_at_")
           + "_" + namaPengguna + "@duck.com";

    private static string PesanKode(int code, string konteksId, string konteksEn) => code switch
    {
        401 => Teks.T("Sesi masuk sudah habis. Silakan masuk lagi.",
                      "Your sign-in session has ended. Please sign in again."),
        403 => Teks.T("Permintaan ditolak oleh DuckDuckGo.",
                      "The request was refused by DuckDuckGo."),
        404 => Teks.T("Alias ini tidak ditemukan di akun kamu.",
                      "This alias was not found in your account."),
        429 => Teks.T("Terlalu banyak permintaan. Tunggu sebentar, lalu coba lagi.",
                      "Too many requests. Wait a moment, then try again."),
        _ => Teks.T(konteksId + ". Coba lagi nanti.", konteksEn + ". Try again later."),
    };

    private static async Task<(int Code, string Body)> Kirim(
        HttpMethod method, string url, string? token)
    {
        using var req = new HttpRequestMessage(method, url);
        if (!string.IsNullOrEmpty(token))
            req.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        if (method == HttpMethod.Post)
            req.Content = new StringContent("", Encoding.UTF8, "application/json");
        try
        {
            using var resp = await Http.SendAsync(req).ConfigureAwait(false);
            string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            return ((int)resp.StatusCode, body);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new ApiException(0, Teks.JaringanGagal);
        }
    }

    private static bool Ok(int code) => code >= 200 && code < 300;
    private static string Enc(string s) => Uri.EscapeDataString(s);

    /// <summary>Minta kode masuk (4 kata) dikirim ke email pengguna.</summary>
    public static async Task MintaKodeMasuk(string username)
    {
        var (code, _) = await Kirim(HttpMethod.Get,
            $"{Base}/api/auth/loginlink?user={Enc(username)}", null);
        if (Ok(code)) return;
        if (code == 429)
            throw new ApiException(code, Teks.T("Terlalu banyak permintaan. Tunggu sebentar, lalu coba lagi.", "Too many requests. Wait a moment, then try again."));
        if (code is 401 or 404)
            throw new ApiException(code, Teks.T("Nama pengguna tidak ditemukan. Periksa lagi ejaannya.", "Username not found. Check the spelling and try again."));
        throw new ApiException(code, Teks.T("Kode masuk gagal diminta. Coba lagi nanti.", "The sign-in code could not be requested. Try again later."));
    }

    /// <summary>Tukar kode masuk 4 kata dengan token masuk.</summary>
    public static async Task<string> Masuk(string username, string kode)
    {
        var (code, body) = await Kirim(HttpMethod.Get,
            $"{Base}/api/auth/login?otp={Enc(kode)}&user={Enc(username)}", null);
        if (code == 429)
            throw new ApiException(code, Teks.T("Terlalu banyak percobaan. Tunggu sebentar, lalu coba lagi.", "Too many attempts. Wait a moment, then try again."));
        if (!Ok(code))
            throw new ApiException(code, Teks.T("Kode masuk salah atau sudah kedaluwarsa. Periksa lagi kode dari email kamu.", "That sign-in code is wrong or has expired. Check the code from your email again."));
        using var doc = JsonDocument.Parse(body);
        string token = doc.RootElement.TryGetProperty("token", out var t)
            ? t.GetString() ?? "" : "";
        if (string.IsNullOrEmpty(token))
            throw new ApiException(0, Teks.T("Kode masuk salah. Periksa lagi kode dari email kamu.", "That sign-in code is wrong. Check the code from your email again."));
        return token;
    }

    /// <summary>Ambil dashboard dengan token masuk.</summary>
    public static async Task<Dashboard> AmbilDashboard(string tokenMasuk)
    {
        var (code, body) = await Kirim(HttpMethod.Get,
            $"{Base}/api/email/dashboard", tokenMasuk);
        if (!Ok(code))
            throw new ApiException(code, PesanKode(code, "Data akun gagal dimuat", "Account data could not be loaded"));
        return BacaDashboard(body);
    }

    /// <summary>Baca JSON dashboard (dipisah supaya bisa diuji tanpa jaringan).</summary>
    public static Dashboard BacaDashboard(string json)
    {
        var dash = new Dashboard();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.TryGetProperty("user", out var user))
        {
            if (user.TryGetProperty("username", out var un)) dash.Username = un.GetString() ?? "";
            if (user.TryGetProperty("email", out var em)) dash.Email = em.GetString() ?? "";
            if (user.TryGetProperty("access_token", out var at)) dash.AccessToken = at.GetString() ?? "";
        }
        if (root.TryGetProperty("addresses", out var arr) &&
            arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in arr.EnumerateArray())
            {
                string? s = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
                if (!string.IsNullOrWhiteSpace(s)) dash.Addresses.Add(NormalisasiAlamat(s));
            }
        }
        return dash;
    }

    /// <summary>Alamat dari server bisa berupa nama saja atau alamat lengkap.</summary>
    public static string NormalisasiAlamat(string alamat)
    {
        string a = alamat.Trim().ToLowerInvariant();
        return a.Contains('@') ? a : a + "@duck.com";
    }

    /// <summary>Buat alias baru. Memakai kunci alamat, bukan token masuk.</summary>
    public static async Task<string> BuatAlias(string kunciAlamat)
    {
        var (code, body) = await Kirim(HttpMethod.Post,
            $"{Base}/api/email/addresses", kunciAlamat);
        if (!Ok(code))
            throw new ApiException(code, PesanKode(code, "Alias baru gagal dibuat", "The new alias could not be created"));
        using var doc = JsonDocument.Parse(body);
        string address = doc.RootElement.TryGetProperty("address", out var a)
            ? a.GetString() ?? "" : "";
        if (string.IsNullOrEmpty(address))
            throw new ApiException(0, Teks.T("Jawaban dari DuckDuckGo tidak berisi alias. Coba lagi.", "DuckDuckGo's reply contained no alias. Try again."));
        return NormalisasiAlamat(address);
    }

    /// <summary>Periksa status aktif alias (bagian lokal saja).</summary>
    public static async Task<bool> StatusAlias(string kunciAlamat, string bagianLokal)
    {
        var (code, body) = await Kirim(HttpMethod.Get,
            $"{Base}/api/email/addresses?address={Enc(bagianLokal)}", kunciAlamat);
        if (!Ok(code))
            throw new ApiException(code, PesanKode(code, "Status alias gagal diperiksa", "The alias status could not be checked"));
        return BacaStatus(body);
    }

    /// <summary>Hidupkan/matikan alias (bagian lokal saja).</summary>
    public static async Task<bool> UbahStatusAlias(string kunciAlamat, string bagianLokal, bool aktif)
    {
        string url = $"{Base}/api/email/addresses?address={Enc(bagianLokal)}" +
                     $"&active={(aktif ? "true" : "false")}";
        var (code, body) = await Kirim(HttpMethod.Put, url, kunciAlamat);
        if (!Ok(code))
            throw new ApiException(code, PesanKode(code, "Status alias gagal diubah", "The alias status could not be changed"));
        return BacaStatus(body);
    }

    private static bool BacaStatus(string body)
    {
        using var doc = JsonDocument.Parse(body);
        if (!doc.RootElement.TryGetProperty("active", out var aktif))
            throw new ApiException(0, Teks.T("Jawaban dari DuckDuckGo tidak berisi status alias.", "DuckDuckGo's reply contained no alias status."));
        return aktif.GetBoolean();
    }
}
