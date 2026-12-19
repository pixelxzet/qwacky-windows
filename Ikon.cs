using Avalonia.Controls;
using Avalonia.Media;
using FluentAvalonia.UI.Controls;

namespace Qwacky;

/// <summary>
/// Ikon vektor gaya Material/Fluent (jalur yang sama seperti ikon
/// Qwacky Android), digambar sendiri supaya tajam di semua ukuran
/// dan tidak bergantung huruf ikon Windows.
/// </summary>
public static class Ikon
{
    public const string Rumah = "M10,20v-6h4v6h5v-8h3L12,3 2,12h3v8z";
    public const string Amplop = "M20,4L4,4c-1.1,0 -1.99,0.9 -1.99,2L2,18c0,1.1 0.9,2 2,2h16c1.1,0 2,-0.9 2,-2L22,6c0,-1.1 -0.9,-2 -2,-2zM20,8l-8,5 -8,-5L4,6l8,5 8,-5v2z";
    public const string Kirim = "M2.01,21L23,12 2.01,3 2,10l15,2 -15,2z";
    public const string RodaGigi = "M19.14,12.94c0.04,-0.3 0.06,-0.61 0.06,-0.94 0,-0.32 -0.02,-0.64 -0.07,-0.94l2.03,-1.58c0.18,-0.14 0.23,-0.41 0.12,-0.61l-1.92,-3.32c-0.12,-0.22 -0.37,-0.29 -0.59,-0.22l-2.39,0.96c-0.5,-0.38 -1.03,-0.7 -1.62,-0.94L14.4,2.81c-0.04,-0.24 -0.24,-0.41 -0.48,-0.41h-3.84c-0.24,0 -0.43,0.17 -0.47,0.41L9.25,5.35C8.66,5.59 8.12,5.92 7.63,6.29L5.24,5.33c-0.22,-0.08 -0.47,0 -0.59,0.22L2.74,8.87C2.62,9.08 2.66,9.34 2.86,9.48l2.03,1.58C4.84,11.36 4.8,11.69 4.8,12s0.02,0.64 0.07,0.94l-2.03,1.58c-0.18,0.14 -0.23,0.41 -0.12,0.61l1.92,3.32c0.12,0.22 0.37,0.29 0.59,0.22l2.39,-0.96c0.5,0.38 1.03,0.7 1.62,0.94l0.36,2.54c0.05,0.24 0.24,0.41 0.48,0.41h3.84c0.24,0 0.44,-0.17 0.47,-0.41l0.36,-2.54c0.59,-0.24 1.13,-0.56 1.62,-0.94l2.39,0.96c0.22,0.08 0.47,0 0.59,-0.22l1.92,-3.32c0.12,-0.22 0.07,-0.47 -0.12,-0.61L19.14,12.94zM12,15.6c-1.98,0 -3.6,-1.62 -3.6,-3.6s1.62,-3.6 3.6,-3.6 3.6,1.62 3.6,3.6 -1.62,3.6 -3.6,3.6z";
    public const string Pin = "M16,9V4h1c0.55,0 1,-0.45 1,-1s-0.45,-1 -1,-1H7C6.45,2 6,2.45 6,3s0.45,1 1,1h1v5c0,1.66 -1.34,3 -3,3H4v2h7v7h2v-7h7v-2h-1c-1.66,0 -3,-1.34 -3,-3z";
    public const string Salin = "M16,1H4C2.9,1 2,1.9 2,3v14h2V3h12V1zm3,4H8C6.9,5 6,5.9 6,7v14c0,1.1 0.9,2 2,2h11c1.1,0 2,-0.9 2,-2V7c0,-1.1 -0.9,-2 -2,-2zm0,16H8V7h11v14z";
    public const string Tambah = "M19,13h-6v6h-2v-6H5v-2h6V5h2v6h6v2z";
    public const string TitikTiga = "M12,8c1.1,0 2,-0.9 2,-2s-0.9,-2 -2,-2 -2,0.9 -2,2 0.9,2 2,2zm0,2c-1.1,0 -2,0.9 -2,2s0.9,2 2,2 2,-0.9 2,-2 -0.9,-2 -2,-2zm0,6c-1.1,0 -2,0.9 -2,2s0.9,2 2,2 2,-0.9 2,-2 -0.9,-2 -2,-2z";
    public const string Orang = "M12,12c2.21,0 4,-1.79 4,-4s-1.79,-4 -4,-4 -4,1.79 -4,4 1.79,4 4,4zM12,14c-2.67,0 -8,1.34 -8,4v2h16v-2c0,-2.66 -5.33,-4 -8,-4z";
    public const string Cari = "M15.5,14h-0.79l-0.28,-0.27C15.41,12.59 16,11.11 16,9.5 16,5.91 13.09,3 9.5,3S3,5.91 3,9.5 5.91,16 9.5,16c1.61,0 3.09,-0.59 4.23,-1.57l0.27,0.28v0.79l5,4.99L20.49,19l-4.99,-5zm-6,0C7.01,14 5,11.99 5,9.5S7.01,5 9.5,5 14,7.01 14,9.5 11.99,14 9.5,14z";
    public const string Sampah = "M6,19c0,1.1 0.9,2 2,2h8c1.1,0 2,-0.9 2,-2V7H6v12zM19,4h-3.5l-1,-1h-5l-1,1H5v2h14V4z";
    public const string Jam = "M11.99,2C6.47,2 2,6.48 2,12s4.47,10 9.99,10C17.52,22 22,17.52 22,12S17.52,2 11.99,2zM12,20c-4.42,0 -8,-3.58 -8,-8s3.58,-8 8,-8 8,3.58 8,8 -3.58,8 -8,8zM12.5,7H11v6l5.25,3.15 0.75,-1.23 -4.5,-2.67L12.5,7z";
    public const string Keluar = "M17,7l-1.41,1.41L18.17,11H8v2h10.17l-2.58,2.58L17,17l5,-5zM4,5h8V3H4c-1.1,0 -2,0.9 -2,2v14c0,1.1 0.9,2 2,2h8v-2H4V5z";
    public const string Kembali = "M20,11H7.83l5.59,-5.59L12,4l-8,8 8,8 1.41,-1.41L7.83,13H20v-2z";
    public const string Label = "M17.63,5.84C17.27,5.33 16.67,5 16,5L5,5.01C3.9,5.01 3,5.9 3,7v10c0,1.1 0.9,2 2,2h11c0.67,0 1.27,-0.33 1.63,-0.84L22,12l-4.37,-6.16zM6.5,8C5.67,8 5,8.67 5,9.5S5.67,11 6.5,11 8,10.33 8,9.5 7.33,8 6.5,8z";

    public const string Cadangkan = "M9,16h6v-6h4l-7,-7 -7,7h4v6zM5,18v2h14v-2H5z";
    public const string Pulihkan = "M19,9h-4V3H9v6H5l7,7 7,-7zM5,18v2h14v-2H5z";
    public const string Periksa = "M17.65,6.35C16.2,4.9 14.21,4 12,4c-4.42,0 -8,3.58 -8,8s3.58,8 8,8c3.73,0 6.84,-2.55 7.73,-6h-2.08c-0.82,2.33 -3.04,4 -5.65,4c-3.31,0 -6,-2.69 -6,-6s2.69,-6 6,-6c1.66,0 3.14,0.69 4.22,1.78L13,11h7V4l-2.35,2.35z";
    public const string Centang = "M9,16.17L4.83,12l-1.42,1.41L9,19 21,7l-1.41,-1.41z";
    public const string Info = "M12,2C6.48,2 2,6.48 2,12s4.48,10 10,10 10,-4.48 10,-10S17.52,2 12,2zm1,15h-2v-6h2v6zm0,-8h-2V7h2v2z";
    public const string Ganti = "M6.99,11L3,15l3.99,4v-3H14v-2H6.99v-3zM21,9l-3.99,-4v3H10v2h7.01v3L21,9z";
    public const string BukaLuar = "M19,19H5V5h7V3H5c-1.11,0 -2,0.9 -2,2v14c0,1.1 0.89,2 2,2h14c1.1,0 2,-0.9 2,-2v-7h-2v7zM14,3v2h3.59l-9.83,9.83 1.41,1.41L19,6.41V10h2V3h-7z";

    // Ikon tombol jendela di bilah judul gambar sendiri (0.3)
    public const string Kurangi = "M4,11h16v2H4z";
    public const string Penuh = "F1 M5,5h14v14H5z M7,7v10h10V7z";
    public const string PulihkanJendela = "F1 M4,8h12v12H4z M6,10v8h8v-8z M8,4h12v12h-4v-2h2V6H10v2H8z";
    public const string Tutup = "M6.4,5 12,10.6 17.6,5 19,6.4 13.4,12l5.6,5.6-1.4,1.4L12,13.4 6.4,19 5,17.6 10.6,12 5,6.4z";

    /// <summary>Ikon untuk menu samping FluentAvalonia.</summary>
    public static FAPathIconSource Sumber(string jalur) =>
        new() { Data = Geometry.Parse(jalur) };

    /// <summary>Ikon lepas untuk tombol/baris.</summary>
    public static PathIcon Buat(string jalur, double ukuran = 18, IBrush? warna = null)
    {
        var ikon = new PathIcon
        {
            Data = Geometry.Parse(jalur),
            Width = ukuran,
            Height = ukuran,
        };
        if (warna != null) ikon.Foreground = warna;
        return ikon;
    }
}
