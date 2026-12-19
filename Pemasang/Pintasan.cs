using System;
using System.IO;
using System.Text;

namespace QwackyPemasang;

/// <summary>
/// Menulis berkas pintasan Windows (.lnk) langsung dalam format
/// binernya (MS-SHLLINK), TANPA COM.
///
/// Dulu pintasan dibuat lewat COM (IShellLinkW). Pemasang dibangun
/// dengan pemangkasan (trimming), dan pemangkasan menonaktifkan
/// COM bawaan .NET, sehingga di PC pengguna pemasang mati dengan
/// pesan "Built-in COM has been disabled via a feature switch".
/// Menulis .lnk sendiri menghilangkan ketergantungan itu sama
/// sekali: tidak ada COM di pemasang maupun pen-copot.
///
/// Isi pintasan: jalur program tujuan (ANSI + Unicode), folder
/// kerja, keterangan, dan lokasi ikon. Tanpa IDList; Windows
/// menyelesaikan tujuan dari bagian LinkInfo.
/// </summary>
internal static class Pintasan
{
    // LinkFlags: HasLinkInfo | HasName | HasWorkingDir |
    //            HasIconLocation | IsUnicode
    private const uint Bendera = 0x00000002 | 0x00000004 | 0x00000010
                               | 0x00000040 | 0x00000080;

    public static byte[] Buat(string jalurProgram, string folderKerja,
        string keterangan, string jalurIkon)
    {
        using var aliran = new MemoryStream();
        using var tulis = new BinaryWriter(aliran);

        // ---- Kepala ShellLink (76 bita) ----
        tulis.Write(0x4Cu);                       // HeaderSize
        tulis.Write(new byte[]                    // LinkCLSID
        {
            0x01, 0x14, 0x02, 0x00, 0x00, 0x00, 0x00, 0x00,
            0xC0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46,
        });
        tulis.Write(Bendera);                     // LinkFlags
        tulis.Write(0x20u);                       // FileAttributes (arsip)
        var kini = DateTime.UtcNow.ToFileTimeUtc();
        tulis.Write(kini);                        // CreationTime
        tulis.Write(kini);                        // AccessTime
        tulis.Write(kini);                        // WriteTime
        tulis.Write(0u);                          // FileSize
        tulis.Write(0);                           // IconIndex
        tulis.Write(1u);                          // ShowCommand (normal)
        tulis.Write((ushort)0);                   // HotKey
        tulis.Write((ushort)0);                   // Reserved1
        tulis.Write(0u);                          // Reserved2
        tulis.Write(0u);                          // Reserved3

        // ---- LinkInfo ----
        // Jalur ANSI hanya cadangan untuk Windows lama; jalur
        // Unicode di bawahnya yang dipakai Windows sekarang,
        // jadi huruf non-ASCII pada nama pengguna tetap utuh.
        var jalurAnsi = Encoding.ASCII.GetBytes(jalurProgram);
        const int ukuranKepalaInfo = 36;          // termasuk offset Unicode
        const int ukuranVolume = 17;              // 16 + label kosong
        var offsetVolume = ukuranKepalaInfo;
        var offsetJalurAnsi = offsetVolume + ukuranVolume;
        var offsetAkhiranAnsi = offsetJalurAnsi + jalurAnsi.Length + 1;
        var offsetJalurUnicode = offsetAkhiranAnsi + 1;
        var offsetAkhiranUnicode =
            offsetJalurUnicode + (jalurProgram.Length + 1) * 2;
        var ukuranInfo = offsetAkhiranUnicode + 2;

        tulis.Write((uint)ukuranInfo);            // LinkInfoSize
        tulis.Write((uint)ukuranKepalaInfo);      // LinkInfoHeaderSize
        tulis.Write(1u);                          // VolumeIDAndLocalBasePath
        tulis.Write((uint)offsetVolume);          // VolumeIDOffset
        tulis.Write((uint)offsetJalurAnsi);       // LocalBasePathOffset
        tulis.Write(0u);                          // CommonNetworkRelativeLinkOffset
        tulis.Write((uint)offsetAkhiranAnsi);     // CommonPathSuffixOffset
        tulis.Write((uint)offsetJalurUnicode);    // LocalBasePathOffsetUnicode
        tulis.Write((uint)offsetAkhiranUnicode);  // CommonPathSuffixOffsetUnicode

        // VolumeID
        tulis.Write((uint)ukuranVolume);          // VolumeIDSize
        tulis.Write(3u);                          // DriveType (tetap)
        tulis.Write(0u);                          // DriveSerialNumber
        tulis.Write(16u);                         // VolumeLabelOffset
        tulis.Write((byte)0);                     // label kosong

        tulis.Write(jalurAnsi);
        tulis.Write((byte)0);                     // LocalBasePath (ANSI)
        tulis.Write((byte)0);                     // CommonPathSuffix (ANSI)
        tulis.Write(Encoding.Unicode.GetBytes(jalurProgram));
        tulis.Write((ushort)0);                   // LocalBasePath (Unicode)
        tulis.Write((ushort)0);                   // CommonPathSuffix (Unicode)

        // ---- StringData (Unicode), urutan menurut spesifikasi ----
        TulisTeks(tulis, keterangan);             // NAME_STRING
        TulisTeks(tulis, folderKerja);            // WORKING_DIR
        TulisTeks(tulis, jalurIkon);              // ICON_LOCATION

        tulis.Write(0u);                          // penutup ExtraData
        tulis.Flush();
        return aliran.ToArray();
    }

    private static void TulisTeks(BinaryWriter tulis, string teks)
    {
        tulis.Write((ushort)teks.Length);
        tulis.Write(Encoding.Unicode.GetBytes(teks));
    }
}
