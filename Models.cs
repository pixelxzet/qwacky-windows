using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Qwacky;

/// <summary>Satu alias @duck.com beserta data lokalnya.</summary>
public class AliasItem
{
    public string Address { get; set; } = "";          // alamat lengkap, mis. nama-acak@duck.com
    public DateTimeOffset? CreatedAt { get; set; }     // null = tidak diketahui (dari server/impor)
    public bool? Active { get; set; }                  // null = status belum diketahui
    public string Notes { get; set; } = "";
    public List<string> Labels { get; set; } = new();
    public DateTimeOffset? DeletedAt { get; set; }     // terisi = di tempat sampah sejak tanggal ini
    public string Source { get; set; } = "local";      // local | server | import

    [JsonIgnore]
    public string LocalPart
    {
        get
        {
            int at = Address.IndexOf('@');
            return at > 0 ? Address[..at] : Address;
        }
    }
}

/// <summary>Satu alamat kirim yang pernah dibuat di halaman Kirim.</summary>
public class SendItem
{
    public string Recipient { get; set; } = "";
    public string SendAddress { get; set; } = "";
    public string SenderAddress { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Semua data lokal satu akun. Token disimpan terenkripsi (DPAPI).</summary>
public class AccountData
{
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";
    /// <summary>Token masuk terenkripsi. Kosong bila akun hanya punya kunci alamat (impor cadangan).</summary>
    public string LoginTokenEnc { get; set; } = "";
    /// <summary>Kunci alamat (access_token) terenkripsi.</summary>
    public string AccessTokenEnc { get; set; } = "";
    public List<AliasItem> Aliases { get; set; } = new();
    /// <summary>Alamat yang dikenal server menurut dashboard terakhir.</summary>
    public List<string> ServerAddresses { get; set; } = new();
    /// <summary>Alamat yang sudah dihapus selamanya; tidak boleh muncul lagi dari server.</summary>
    public List<string> DeletedForever { get; set; } = new();
    public List<SendItem> SendHistory { get; set; } = new();
    /// <summary>Alamat yang sengaja tidak disimpan ke riwayat (saklar
    /// Riwayat mati); tidak tampil dan tidak dimunculkan lagi server.</summary>
    public List<string> HiddenAddresses { get; set; } = new();
}

/// <summary>
/// Aturan sesi yang sama di semua tempat (buka aplikasi, ganti bahasa,
/// ganti tema): akun dianggap masuk bila punya SALAH SATU kunci.
/// Akun hasil pulihkan cadangan ekstensi bisa hanya punya kunci
/// alamat — ia tidak boleh dianggap keluar (bug Android dulu).
/// </summary>
public static class Sesi
{
    public static bool PunyaKunci(string? tokenMasuk, string? kunciAlamat) =>
        !string.IsNullOrEmpty(tokenMasuk) || !string.IsNullOrEmpty(kunciAlamat);
}

/// <summary>Isi berkas data lokal Qwacky Windows.</summary>
public class AppData
{
    public string? CurrentUser { get; set; }
    public Dictionary<string, AccountData> Accounts { get; set; } = new();
    // Ingatan bentuk jendela terakhir
    public double WideWidth { get; set; } = 980;
    public double WideHeight { get; set; } = 700;
    // Bentuk pin lebih ramping dari HP (masukan pengguna v0.2: masih
    // terlalu besar di atas aplikasi lain).
    public double PinWidth { get; set; } = UkuranPin.LebarAwal;
    public double PinHeight { get; set; } = UkuranPin.TinggiAwal;
    /// <summary>Sudah memakai ukuran pin baru (0.3). Bila belum,
    /// ukuran pin lama yang tersimpan dipangkas sekali ke ukuran
    /// baru; sesudah itu ukuran pilihan pengguna diingat apa adanya.</summary>
    public bool PinUkuranBaru { get; set; }
    /// <summary>Sudah memakai ukuran pin ringkas 0.6 (330x540).
    /// Bila belum, ukuran pin tersimpan yang lebih besar dipangkas
    /// sekali ke ukuran ringkas; yang sudah lebih kecil dibiarkan.</summary>
    public bool PinUkuran06 { get; set; }
    public double? PinX { get; set; }
    public double? PinY { get; set; }
    // Pengaturan tampilan lokal (tidak ikut berkas cadangan sesi)
    public string TemaMode { get; set; } = "sistem";   // sistem | terang | gelap
    public string Bahasa { get; set; } = "id";         // id | en
    public bool Jam24 { get; set; } = true;
    public bool SertakanSesi { get; set; } = true;
    public bool RiwayatAktif { get; set; } = true;
    public int RentangHari { get; set; } = 7;          // 1 hari ini, 7, 0 semua
}

/// <summary>Ukuran bentuk pin: awal 330x540 (0.6, masukan pengguna:
/// 340x580 masih terasa besar di atas aplikasi lain). Ukuran lama
/// yang lebih besar dipangkas sekali ke ukuran ringkas ini;
/// sesudah itu tarikan tepi pengguna diingat dalam batas wajar.</summary>
public static class UkuranPin
{
    public const double LebarAwal = 330;
    public const double TinggiAwal = 540;

    public static (double Lebar, double Tinggi) Sesuaikan(
        double lebar, double tinggi, bool sudahBaru)
    {
        if (!sudahBaru)
            return (Math.Clamp(Math.Min(lebar, LebarAwal), 300, LebarAwal),
                    Math.Clamp(Math.Min(tinggi, TinggiAwal), 460, TinggiAwal));
        return (Math.Clamp(lebar, 300, 480),
                Math.Clamp(tinggi, 460, 800));
    }
}

/// <summary>Penjagaan posisi jendela di dalam area kerja layar
/// (0.5, masukan pengguna: pin biasa ditaruh di tepi kanan layar;
/// saat pin dilepas jendela lebar kembali di posisi pin sehingga
/// sebagian badannya menjulur keluar layar). Semua nilai dalam
/// piksel layar. Bila jendela lebih besar dari area kerja,
/// tepinya disejajarkan dengan awal area kerja.</summary>
public static class PosisiJendela
{
    public static (int X, int Y) JagaDiLayar(
        int x, int y, int lebar, int tinggi,
        int areaX, int areaY, int areaLebar, int areaTinggi)
    {
        int maksX = areaX + Math.Max(0, areaLebar - lebar);
        int maksY = areaY + Math.Max(0, areaTinggi - tinggi);
        return (Math.Clamp(x, areaX, maksX),
                Math.Clamp(y, areaY, maksY));
    }
}

/// <summary>Pembuat JSON bawaan (aman untuk pemangkasan ukuran .exe).</summary>
[JsonSerializable(typeof(AppData))]
[JsonSerializable(typeof(AccountData))]
[JsonSerializable(typeof(AliasItem))]
[JsonSerializable(typeof(SendItem))]
public partial class QwackyJsonContext : JsonSerializerContext
{
}
