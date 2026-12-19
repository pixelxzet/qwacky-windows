using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Qwacky;

/// <summary>
/// Brankas Windows (DPAPI): token dienkripsi terikat akun Windows
/// pengguna ini, setara Keystore di Android. Berkas data yang tersalin
/// ke PC/akun lain tidak bisa dibuka di sana.
/// Di luar Windows (hanya untuk uji logika di komputer pembangunan)
/// dipakai penanda "plain:" supaya uji tetap jalan; di Windows jalur
/// ini tidak pernah dipakai.
/// </summary>
public static class Dpapi
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("QwackyWindows-v1");

    public static string Protect(string plain)
    {
        if (string.IsNullOrEmpty(plain)) return "";
        if (!OperatingSystem.IsWindows())
            return "plain:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(plain));
        byte[] data = Encoding.UTF8.GetBytes(plain);
        byte[] enc = Crypt(data, protect: true);
        return "dpapi:" + Convert.ToBase64String(enc);
    }

    public static string Unprotect(string stored)
    {
        if (string.IsNullOrEmpty(stored)) return "";
        try
        {
            if (stored.StartsWith("plain:", StringComparison.Ordinal))
                return Encoding.UTF8.GetString(Convert.FromBase64String(stored[6..]));
            if (stored.StartsWith("dpapi:", StringComparison.Ordinal))
            {
                if (!OperatingSystem.IsWindows()) return "";
                byte[] enc = Convert.FromBase64String(stored[6..]);
                return Encoding.UTF8.GetString(Crypt(enc, protect: false));
            }
        }
        catch
        {
            // Token rusak/tidak bisa dibuka = anggap tidak ada sesi.
            // Data lokal lain TIDAK ikut dihapus.
            return "";
        }
        return "";
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(ref DataBlob pDataIn, string? szDataDescr,
        ref DataBlob pOptionalEntropy, IntPtr pvReserved, IntPtr pPromptStruct,
        uint dwFlags, ref DataBlob pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptUnprotectData(ref DataBlob pDataIn, IntPtr ppszDataDescr,
        ref DataBlob pOptionalEntropy, IntPtr pvReserved, IntPtr pPromptStruct,
        uint dwFlags, ref DataBlob pDataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);

    private const uint CryptProtectUiForbidden = 0x1;

    private static byte[] Crypt(byte[] data, bool protect)
    {
        var inBlob = new DataBlob();
        var entropyBlob = new DataBlob();
        var outBlob = new DataBlob();
        IntPtr inPtr = Marshal.AllocHGlobal(data.Length);
        IntPtr entropyPtr = Marshal.AllocHGlobal(Entropy.Length);
        try
        {
            Marshal.Copy(data, 0, inPtr, data.Length);
            Marshal.Copy(Entropy, 0, entropyPtr, Entropy.Length);
            inBlob.cbData = data.Length;
            inBlob.pbData = inPtr;
            entropyBlob.cbData = Entropy.Length;
            entropyBlob.pbData = entropyPtr;

            bool ok = protect
                ? CryptProtectData(ref inBlob, "Qwacky", ref entropyBlob, IntPtr.Zero,
                    IntPtr.Zero, CryptProtectUiForbidden, ref outBlob)
                : CryptUnprotectData(ref inBlob, IntPtr.Zero, ref entropyBlob, IntPtr.Zero,
                    IntPtr.Zero, CryptProtectUiForbidden, ref outBlob);
            if (!ok) throw new InvalidOperationException("DPAPI gagal: " + Marshal.GetLastWin32Error());

            byte[] result = new byte[outBlob.cbData];
            Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
            return result;
        }
        finally
        {
            Marshal.FreeHGlobal(inPtr);
            Marshal.FreeHGlobal(entropyPtr);
            if (outBlob.pbData != IntPtr.Zero) LocalFree(outBlob.pbData);
        }
    }
}
