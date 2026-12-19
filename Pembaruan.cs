using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace Qwacky;

public enum HasilPembaruan
{
    Terbaru,       // sudah versi terbaru
    Tersedia,      // ada versi lebih baru
    BelumAdaRilis, // repositori/rilis publik belum ada (404)
    Gagal,         // jaringan atau jawaban tidak dikenal
}

public class InfoPembaruan
{
    public HasilPembaruan Hasil { get; set; }
    public string VersiRilis { get; set; } = "";
    public string UrlRilis { get; set; } = "";
}

/// <summary>
/// Periksa pembaruan ke GitHub, seperti Qwacky Android. Hanya berjalan
/// saat tombolnya diklik; tidak ada data pengguna yang dikirim.
/// Repositori qwacky-windows belum dibuat, jadi jawaban "belum ada
/// rilis" ditangani dengan pesan ramah, bukan galat menakutkan.
/// </summary>
public static class Pembaruan
{
    public const string UrlRilisTerbaru =
        "https://api.github.com/repos/pixelxzet/qwacky-windows/releases/latest";

    public static async Task<InfoPembaruan> PeriksaAsync()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            using var req = new HttpRequestMessage(HttpMethod.Get, UrlRilisTerbaru);
            req.Headers.Accept.ParseAdd("application/vnd.github+json");
            req.Headers.UserAgent.ParseAdd("Qwacky-Windows/" + Teks.VersiApp);
            using var resp = await http.SendAsync(req).ConfigureAwait(false);
            int kode = (int)resp.StatusCode;
            if (kode == 404)
                return new InfoPembaruan { Hasil = HasilPembaruan.BelumAdaRilis };
            if (kode < 200 || kode >= 300)
                return new InfoPembaruan { Hasil = HasilPembaruan.Gagal };
            string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
            return BacaJawaban(body, Teks.VersiApp);
        }
        catch
        {
            return new InfoPembaruan { Hasil = HasilPembaruan.Gagal };
        }
    }

    /// <summary>Baca jawaban GitHub (dipisah supaya bisa diuji tanpa jaringan).</summary>
    public static InfoPembaruan BacaJawaban(string json, string versiSekarang)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            string tag = doc.RootElement.TryGetProperty("tag_name", out var t)
                ? (t.GetString() ?? "").Trim() : "";
            if (tag.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                tag = tag[1..].Trim();
            string url = doc.RootElement.TryGetProperty("html_url", out var u)
                ? (u.GetString() ?? "").Trim() : "";
            if (tag.Length == 0)
                return new InfoPembaruan { Hasil = HasilPembaruan.Gagal };
            return new InfoPembaruan
            {
                Hasil = BandingkanVersi(tag, versiSekarang) > 0
                    ? HasilPembaruan.Tersedia : HasilPembaruan.Terbaru,
                VersiRilis = tag,
                UrlRilis = url,
            };
        }
        catch
        {
            return new InfoPembaruan { Hasil = HasilPembaruan.Gagal };
        }
    }

    /// <summary>Bandingkan dua nomor versi bertitik secara numerik.</summary>
    public static int BandingkanVersi(string a, string b)
    {
        string[] pa = a.Split('.');
        string[] pb = b.Split('.');
        int n = Math.Max(pa.Length, pb.Length);
        for (int i = 0; i < n; i++)
        {
            int na = i < pa.Length ? AngkaAwal(pa[i]) : 0;
            int nb = i < pb.Length ? AngkaAwal(pb[i]) : 0;
            if (na != nb) return na < nb ? -1 : 1;
        }
        return 0;
    }

    private static int AngkaAwal(string potong)
    {
        int nilai = 0;
        foreach (char c in potong)
        {
            if (c < '0' || c > '9') break;
            nilai = nilai * 10 + (c - '0');
        }
        return nilai;
    }
}
