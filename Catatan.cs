using System;
using System.IO;

namespace Qwacky;

/// <summary>
/// Catatan pemeriksaan sesi sederhana di folder data aplikasi
/// (%AppData%\Qwacky\catatan-sesi.log di Windows). Isinya hanya
/// waktu, langkah pemeriksaan, dan kode jawaban peladen — TIDAK
/// PERNAH token, nama pengguna, email, atau alias. Tujuannya supaya
/// kejadian "terlempar keluar" berikutnya bisa didiagnosis dari
/// bukti, bukan tebakan. Berkas dibatasi ukurannya (diganti nama
/// jadi .lama bila sudah besar) dan kegagalan menulis catatan
/// tidak pernah mengganggu aplikasi.
/// </summary>
public static class Catatan
{
    private static readonly object Kunci = new();
    private const long BatasUkuran = 256 * 1024;

    public static string FolderData =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Qwacky");

    public static string JalurLog => Path.Combine(FolderData, "catatan-sesi.log");

    public static void Tulis(string langkah)
    {
        try
        {
            lock (Kunci)
            {
                Directory.CreateDirectory(FolderData);
                string jalur = JalurLog;
                var info = new FileInfo(jalur);
                if (info.Exists && info.Length > BatasUkuran)
                    File.Move(jalur, jalur + ".lama", overwrite: true);
                string baris = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz")
                    + " [v" + Teks.VersiApp + "] " + langkah + Environment.NewLine;
                File.AppendAllText(jalur, baris);
            }
        }
        catch
        {
            // Catatan hanya alat diagnosis; gagal menulis tidak boleh
            // menjatuhkan aplikasi atau mengubah perilaku sesi.
        }
    }
}
