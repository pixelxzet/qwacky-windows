using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace QwackyPemasang;

/// <summary>
/// Membuat berkas pintasan Windows (.lnk).
///
/// Cara utama: lewat IShellLinkW, cara resmi yang dipakai
/// pemasangan program pada umumnya. Hasilnya pintasan lengkap
/// (termasuk IDList tujuan) yang dikenali menu Start Windows.
/// Pintasan tulisan tangan tanpa IDList terbukti muncul di
/// desktop tetapi TIDAK muncul di menu Start pada uji di
/// Windows 10, jadi cara resmi ini yang dipakai.
///
/// Dulu cara ini mati di PC pengguna dengan pesan "Built-in COM
/// has been disabled via a feature switch" karena pemangkasan
/// (trimming) menonaktifkan COM bawaan .NET. Karena itu
/// IShellLinkW sekarang dipanggil langsung lewat tabel
/// fungsinya (lihat BuatLewatShellLink), tanpa COM bawaan sama
/// sekali, sehingga aman dipangkas. Sebagai jaring pengaman,
/// bila panggilan itu tetap gagal karena sebab apa pun,
/// pintasan ditulis langsung dalam format binernya
/// (MS-SHLLINK) seperti sebelumnya — pemasangan tidak pernah
/// mati hanya karena pintasan.
/// </summary>
internal static class Pintasan
{
    /// <summary>
    /// Jalur pintasan menu Start dari folder Start Menu dasar:
    /// pengguna  : %AppData%\Microsoft\Windows\Start Menu\Programs
    /// bersama   : %ProgramData%\Microsoft\Windows\Start Menu\Programs
    /// Folder Programs itulah yang dipindai menu Start; pintasan
    /// langsung di Start Menu tanpa Programs tidak ditampilkan
    /// di daftar aplikasi.
    /// </summary>
    public static string JalurMenuStart(string folderStartMenu)
        => Path.Combine(folderStartMenu, "Programs", "Qwacky.lnk");

    /// <summary>Jalur pintasan desktop dari folder desktop dasar.</summary>
    public static string JalurDesktop(string folderDesktop)
        => Path.Combine(folderDesktop, "Qwacky.lnk");

    /// <summary>
    /// Buat berkas pintasan di jalurLnk menunjuk jalurProgram.
    /// Folder tujuan dibuat bila belum ada. Sesudahnya Windows
    /// diberi tahu (SHChangeNotify) supaya menu Start dan desktop
    /// menyegarkan tampilannya saat itu juga.
    /// </summary>
    public static void BuatBerkas(string jalurLnk, string jalurProgram,
        string folderKerja, string keterangan, string jalurIkon)
    {
        var folder = Path.GetDirectoryName(jalurLnk);
        if (folder is not null) Directory.CreateDirectory(folder);

        var berhasil = false;
        if (OperatingSystem.IsWindows())
        {
            try
            {
                BuatLewatShellLink(jalurLnk, jalurProgram, folderKerja,
                    keterangan, jalurIkon);
                berhasil = File.Exists(jalurLnk)
                           && new FileInfo(jalurLnk).Length > 0;
            }
            catch
            {
                // COM gagal: jatuh ke tulisan tangan di bawah.
                berhasil = false;
            }
        }
        if (!berhasil)
            File.WriteAllBytes(jalurLnk,
                Buat(jalurProgram, folderKerja, keterangan, jalurIkon));

        BeriTahuWindows(jalurLnk);
    }

    // IShellLinkW dipanggil langsung lewat tabel fungsinya
    // (vtable), bukan lewat COM bawaan .NET: COM bawaan tidak
    // cocok dengan pemangkasan dan dulu membuat pemasang mati di
    // PC pengguna. Panggilan langsung ini aman dipangkas dan
    // tetap menghasilkan pintasan resmi lengkap dari Windows.
    //
    // Urutan vtable IShellLinkW sesudah IUnknown (0-2):
    //   3 GetPath, 4 GetIDList, 5 SetIDList, 6 GetDescription,
    //   7 SetDescription, 8 GetWorkingDirectory,
    //   9 SetWorkingDirectory, 10 GetArguments, 11 SetArguments,
    //   12 GetHotkey, 13 SetHotkey, 14 GetShowCmd, 15 SetShowCmd,
    //   16 GetIconLocation, 17 SetIconLocation, 18 SetRelativePath,
    //   19 Resolve, 20 SetPath.
    // IPersistFile sesudah IUnknown: 3 GetClassID, 4 IsDirty,
    //   5 Load, 6 Save, 7 SaveCompleted, 8 GetCurFile.
    private static void BuatLewatShellLink(string jalurLnk,
        string jalurProgram, string folderKerja, string keterangan,
        string jalurIkon)
    {
        var clsid = new Guid("00021401-0000-0000-C000-000000000046");
        var iidTautan = new Guid("000214F9-0000-0000-C000-000000000046");
        var iidBerkas = new Guid("0000010B-0000-0000-C000-000000000046");
        // CLSCTX_INPROC_SERVER = 1
        var hr = CoCreateInstance(ref clsid, IntPtr.Zero, 1,
            ref iidTautan, out var tautan);
        if (hr < 0 || tautan == IntPtr.Zero)
            throw new InvalidOperationException("ShellLink " + hr);
        try
        {
            Periksa(Panggil<TulisTeksFn>(tautan, 20)(tautan, jalurProgram));
            Periksa(Panggil<TulisTeksFn>(tautan, 9)(tautan, folderKerja));
            Periksa(Panggil<TulisTeksFn>(tautan, 7)(tautan, keterangan));
            Periksa(Panggil<IkonFn>(tautan, 17)(tautan, jalurIkon, 0));
            Periksa(Panggil<TampilFn>(tautan, 15)(tautan, 1)); // normal

            hr = Panggil<TanyaFn>(tautan, 0)(tautan, ref iidBerkas,
                out var berkas);
            if (hr < 0 || berkas == IntPtr.Zero)
                throw new InvalidOperationException("IPersistFile " + hr);
            try
            {
                Periksa(Panggil<SimpanFn>(berkas, 6)(
                    berkas, jalurLnk, true));
            }
            finally
            {
                Panggil<LepasFn>(berkas, 2)(berkas);
            }
        }
        finally
        {
            Panggil<LepasFn>(tautan, 2)(tautan);
        }
    }

    private static void Periksa(int hr)
    {
        if (hr < 0)
            throw new InvalidOperationException("ShellLink hr=" + hr);
    }

    private static T Panggil<T>(IntPtr objek, int indeks)
        where T : Delegate
    {
        var tabel = Marshal.ReadIntPtr(objek);
        var fungsi = Marshal.ReadIntPtr(tabel, indeks * IntPtr.Size);
        return Marshal.GetDelegateForFunctionPointer<T>(fungsi);
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall,
        CharSet = CharSet.Unicode)]
    private delegate int TulisTeksFn(IntPtr diri, string teks);

    [UnmanagedFunctionPointer(CallingConvention.StdCall,
        CharSet = CharSet.Unicode)]
    private delegate int IkonFn(IntPtr diri, string jalurIkon, int indeks);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int TampilFn(IntPtr diri, int tampil);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int TanyaFn(IntPtr diri, ref Guid iid, out IntPtr hasil);

    [UnmanagedFunctionPointer(CallingConvention.StdCall,
        CharSet = CharSet.Unicode)]
    private delegate int SimpanFn(IntPtr diri, string namaBerkas,
        [MarshalAs(UnmanagedType.Bool)] bool ingat);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate uint LepasFn(IntPtr diri);

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(ref Guid clsid,
        IntPtr luar, uint konteks, ref Guid iid, out IntPtr hasil);

    private static void BeriTahuWindows(string jalurLnk)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            // SHCNE_CREATE | SHCNF_PATHW: berkas baru di jalur ini.
            SHChangeNotify(0x00000002, 0x0005, jalurLnk, null);
        }
        catch { /* pemberitahuan hanya penyegar tampilan */ }
    }

    /// <summary>
    /// Beri tahu Windows pintasan ini sudah dihapus, supaya menu
    /// Start dan desktop menyegarkan tampilannya saat pencopotan.
    /// </summary>
    public static void BeriTahuHapus(string jalurLnk)
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            // SHCNE_DELETE | SHCNF_PATHW: berkas di jalur ini hilang.
            SHChangeNotify(0x00000004, 0x0005, jalurLnk, null);
        }
        catch { /* pemberitahuan hanya penyegar tampilan */ }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern void SHChangeNotify(int peristiwa, uint bendera,
        string? jalur1, string? jalur2);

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
