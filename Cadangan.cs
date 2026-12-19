using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Qwacky;

/// <summary>Hasil pemulihan cadangan: angka-angka jujur untuk ringkasan.</summary>
public class HasilImpor
{
    public bool FormatEkstensi;
    public List<string> AkunBaru = new();
    public int AlamatBaru;
    public int AlamatDilewati;
    public int AlamatTerhapus; // dilewati karena sudah dihapus selamanya
    public int SampahBaru;
    public int AliasBaru;      // alamat kirim
    public int AliasDilewati;
    public List<string> Catatan = new();
    public string AkunUtamaBerkas = "";
    /// <summary>Akun yang sebaiknya diaktifkan sesudah impor, bila
    /// sebelumnya belum ada akun aktif dan akun itu punya kunci.</summary>
    public string? AkunUntukDiaktifkan;
    public string? NamaMenungguMasuk;

    public bool AdaPerubahan =>
        AkunBaru.Count > 0 || AlamatBaru > 0 || SampahBaru > 0 || AliasBaru > 0;

    /// <summary>Ringkasan jujur dwibahasa untuk ditampilkan ke pengguna.</summary>
    public string Ringkasan()
    {
        var baris = new List<string>();
        if (AkunBaru.Count > 0)
            baris.Add(Teks.T("Akun ditambahkan: ", "Accounts added: ") +
                      AkunBaru.Count + " (" + string.Join(", ", AkunBaru) + ")");
        else if (FormatEkstensi)
            baris.Add(Teks.T(
                "Tidak ada akun baru - akun di berkas sudah ada di PC ini.",
                "No new accounts - the accounts in the file are already on this PC."));
        baris.Add(Teks.T("Alias ditambahkan: ", "Aliases added: ") + AlamatBaru);
        if (AlamatDilewati > 0)
        {
            string s = Teks.T("Alias dilewati: ", "Aliases skipped: ") + AlamatDilewati +
                Teks.T(" (sudah ada, kembar di dalam berkas, atau tidak sah",
                       " (already present, duplicated in the file, or invalid");
            if (AlamatTerhapus > 0)
                s += "; " + AlamatTerhapus + Teks.T(
                    " di antaranya sudah pernah kamu hapus selamanya",
                    " of them were deleted forever by you before");
            baris.Add(s + ")");
        }
        if (SampahBaru > 0)
            baris.Add(Teks.T("Alias di tempat sampah ditambahkan: ",
                             "Trashed aliases added: ") + SampahBaru);
        if (AliasBaru > 0 || AliasDilewati > 0)
        {
            string s = Teks.T("Alamat kirim ditambahkan: ",
                              "Send addresses added: ") + AliasBaru;
            if (AliasDilewati > 0)
                s += " (" + AliasDilewati + Teks.T(" dilewati)", " skipped)");
            baris.Add(s);
        }
        foreach (string c in Catatan) baris.Add(c);
        if (FormatEkstensi && AkunBaru.Count > 0)
            baris.Add(Teks.T(
                "Akun tambahan bisa dibuka dari Pengaturan > Akun. Berkas dari ekstensi tidak membawa kunci masuk utama, jadi bila nanti aplikasi meminta masuk lagi untuk akun itu, itu wajar - data lokal akun itu tetap utuh.",
                "Added accounts can be opened from Settings > Account. A file from the extension does not carry the main sign-in key, so if the app later asks you to sign in again for that account, that is normal - its local data stays intact."));
        return string.Join("\n", baris);
    }
}

/// <summary>
/// Cadangkan &amp; pulihkan format Qwacky 2.0, cocok dua arah dengan
/// Qwacky Android dan ekstensi asli. Ada DUA bentuk berkas yang
/// sama-sama menyebut dirinya "qwacky_backup" versi 2.0:
/// - Buatan aplikasi (daftar "accounts" di tingkat atas, alamat
///   memakai kunci "address", sesi bentuk {userData, apiToken}).
///   Yang ditulis Windows bentuk ini, persis seperti Android.
/// - Buatan EKSTENSI asli (kunci "account", alamat memakai kunci
///   "value", sesi bentuk {currentAccount, accounts[], perAccountData}).
/// Pemulihan menggabung tanpa duplikat, tidak menimpa data yang sudah
/// ada, tidak mengganti akun yang sedang aktif, dan menghormati
/// daftar ingatan alamat yang sudah dihapus selamanya (tombstone).
/// </summary>
public static class Cadangan
{
    // ---------- membuat cadangan (bentuk aplikasi, seperti Android) ----------

    /// <summary>
    /// Bangun JSON cadangan 2.0. Pilihan "Sertakan sesi" berpengaruh
    /// nyata: bila mati, bagian "session" TIDAK ditulis sama sekali.
    /// Token sesi hanya untuk akun aktif, seperti Android.
    /// </summary>
    public static string BuatJson(AppData data, bool sertakanSesi)
    {
        var root = new JsonObject
        {
            ["version"] = "2.0",
            ["exportDate"] = DateTime.UtcNow.ToString(
                "yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
            ["type"] = "qwacky_backup",
        };

        var akun = data.Accounts.Keys.OrderBy(u => u).ToList();
        var arrAkun = new JsonArray();
        foreach (string u in akun) arrAkun.Add(JsonValue.Create(u));
        root["accounts"] = arrAkun;
        root["currentAccount"] = data.CurrentUser != null
            ? JsonValue.Create(data.CurrentUser) : null;

        var addresses = new JsonArray();
        var trash = new JsonArray();
        var reverse = new JsonArray();
        foreach (string u in akun)
        {
            var acc = data.Accounts[u];
            foreach (var a in acc.Aliases)
            {
                if (a.DeletedAt.HasValue)
                {
                    trash.Add(new JsonObject
                    {
                        ["address"] = a.Address,
                        ["username"] = u,
                        ["trashedAt"] = a.DeletedAt.Value.ToUnixTimeMilliseconds(),
                    });
                    continue;
                }
                addresses.Add(new JsonObject
                {
                    ["address"] = a.Address,
                    ["username"] = u,
                    ["isActive"] = a.Active ?? true,
                    ["note"] = a.Notes.Length > 0 ? JsonValue.Create(a.Notes) : null,
                    ["tags"] = DaftarJson(a.Labels),
                    ["createdAt"] = a.CreatedAt.HasValue
                        ? JsonValue.Create(a.CreatedAt.Value.ToUnixTimeMilliseconds())
                        : null,
                    ["source"] = a.Source switch
                    {
                        "server" => "dashboard",
                        "import" => "import",
                        _ => "generated",
                    },
                });
            }
            foreach (var s in acc.SendHistory)
            {
                reverse.Add(new JsonObject
                {
                    ["reverse_alias"] = s.SendAddress,
                    ["original_recipient"] = s.Recipient,
                    ["sender_address"] = s.SenderAddress.Length > 0
                        ? s.SenderAddress : u + "@duck.com",
                    ["created_at"] = s.CreatedAt.ToUnixTimeMilliseconds(),
                    ["username"] = u,
                });
            }
        }
        root["addresses"] = addresses;
        root["trash"] = trash;
        root["reverseAliases"] = reverse;

        if (sertakanSesi && data.CurrentUser != null &&
            data.Accounts.TryGetValue(data.CurrentUser, out var aktif))
        {
            var srv = new JsonArray();
            foreach (string s in aktif.ServerAddresses) srv.Add(JsonValue.Create(s));
            root["session"] = new JsonObject
            {
                ["userData"] = new JsonObject
                {
                    ["username"] = aktif.Username,
                    ["email"] = aktif.Email,
                    // Di bentuk aplikasi, access_token di userData adalah
                    // token masuk utama (persis cara Android menulisnya).
                    ["access_token"] = Dpapi.Unprotect(aktif.LoginTokenEnc),
                    ["addresses"] = srv,
                },
                ["apiToken"] = Dpapi.Unprotect(aktif.AccessTokenEnc) is { Length: > 0 } api
                    ? JsonValue.Create(api) : null,
            };
        }

        root["settings"] = new JsonObject
        {
            ["theme"] = data.TemaMode switch
            {
                "gelap" => "dark",
                "terang" => "light",
                _ => "system",
            },
        };
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    private static JsonArray DaftarJson(IEnumerable<string> nilai)
    {
        var arr = new JsonArray();
        foreach (string v in nilai) arr.Add(JsonValue.Create(v));
        return arr;
    }

    // ---------- memulihkan cadangan (kedua bentuk) ----------

    public static HasilImpor ImporJson(string text, AppData data)
    {
        JsonObject root;
        try
        {
            root = JsonNode.Parse(text) as JsonObject
                   ?? throw new FormatException("bukan objek");
        }
        catch (Exception e) when (e is JsonException or FormatException)
        {
            throw new FormatException(Teks.BerkasBukanCadangan);
        }
        if (Str(root, "type") != "qwacky_backup")
            throw new FormatException(Teks.BerkasBukanCadangan);

        var h = FormatEkstensi(root)
            ? ImporFormatEkstensi(root, data)
            : ImporFormatAplikasi(root, data);

        // Akun aktif yang sudah ada TIDAK pernah diganti oleh impor.
        // Bila belum ada akun aktif, pakai akun utama berkas yang
        // punya kunci (salah satu kunci cukup).
        if (data.CurrentUser == null)
        {
            string? target = null;
            if (h.AkunUtamaBerkas.Length > 0 &&
                data.Accounts.TryGetValue(h.AkunUtamaBerkas, out var utama) &&
                Sesi.PunyaKunci(Dpapi.Unprotect(utama.LoginTokenEnc),
                                Dpapi.Unprotect(utama.AccessTokenEnc)))
                target = h.AkunUtamaBerkas;
            if (target == null)
                foreach (string u in h.AkunBaru)
                    if (data.Accounts.TryGetValue(u, out var acc) &&
                        Sesi.PunyaKunci(Dpapi.Unprotect(acc.LoginTokenEnc),
                                        Dpapi.Unprotect(acc.AccessTokenEnc)))
                    { target = u; break; }
            if (target != null)
            {
                data.CurrentUser = target;
                h.AkunUntukDiaktifkan = target;
            }
            else
            {
                h.NamaMenungguMasuk = h.AkunBaru.Count > 0
                    ? h.AkunBaru[0]
                    : h.AkunUtamaBerkas.Length > 0 ? h.AkunUtamaBerkas : null;
            }
        }
        return h;
    }

    private static bool FormatEkstensi(JsonObject root)
    {
        if (root["session"] is JsonObject session && session["accounts"] is JsonArray)
            return true;
        if (root.ContainsKey("account")) return true;
        if (root["addresses"] is JsonArray addr && addr.Count > 0 &&
            addr[0] is JsonObject o && o.ContainsKey("value"))
            return true;
        return false;
    }

    // ---------- bentuk aplikasi ----------

    private static HasilImpor ImporFormatAplikasi(JsonObject root, AppData data)
    {
        var h = new HasilImpor();
        string cur = Str(root, "currentAccount");
        var akunBerkas = new List<string>();
        if (root["accounts"] is JsonArray arr)
            foreach (var n in arr)
            {
                string u = NodeStr(n);
                if (u.Length > 0 && !akunBerkas.Contains(u)) akunBerkas.Add(u);
            }
        if (cur.Length == 0 && akunBerkas.Count > 0) cur = akunBerkas[0];
        h.AkunUtamaBerkas = cur;
        foreach (string u in akunBerkas) DaftarkanAkun(data, u, h);

        // Sampah dulu, supaya alamat sampah tidak ikut tampil hidup.
        var sampah = new Dictionary<string, Dictionary<string, long>>();
        if (root["trash"] is JsonArray trashArr)
            foreach (var n in trashArr)
            {
                if (n is not JsonObject o) continue;
                string u = Str(o, "username", cur);
                string local = BagianLokal(Str(o, "address"));
                if (u.Length == 0 || local.Length == 0) continue;
                if (!sampah.TryGetValue(u, out var m))
                    sampah[u] = m = new Dictionary<string, long>();
                m[local] = Long(o, "trashedAt", DateTimeOffset.Now.ToUnixTimeMilliseconds());
                DaftarkanAkun(data, u, h);
            }

        var terlihat = new HashSet<string>();
        if (root["addresses"] is JsonArray addrArr)
            foreach (var n in addrArr)
            {
                if (n is not JsonObject o) { h.AlamatDilewati++; continue; }
                string u = Str(o, "username", cur);
                string nilai = Str(o, "address").Trim().ToLowerInvariant();
                if (u.Length == 0 || !AlamatSah(nilai)) { h.AlamatDilewati++; continue; }
                DaftarkanAkun(data, u, h);
                var acc = data.Accounts[u];
                string local = BagianLokal(nilai);
                string alamat = local + "@duck.com";
                if (!terlihat.Add(u + "|" + local)) { h.AlamatDilewati++; continue; }
                if (acc.DeletedForever.Contains(alamat)) { h.AlamatTerhapus++; h.AlamatDilewati++; continue; }

                bool diSampah = sampah.TryGetValue(u, out var sm) && sm.ContainsKey(local);
                var ada = acc.Aliases.FirstOrDefault(a => a.Address == alamat);
                if (ada != null)
                {
                    // Sudah ada: lengkapi yang kosong saja, jangan timpa.
                    if (ada.Notes.Length == 0) ada.Notes = Str(o, "note");
                    if (ada.Labels.Count == 0) ada.Labels = DaftarString(o["tags"]);
                    ada.CreatedAt ??= WaktuDariMs(LongNol(o, "createdAt"));
                    ada.Active ??= Bool(o, "isActive");
                    h.AlamatDilewati++;
                    continue;
                }
                acc.Aliases.Add(new AliasItem
                {
                    Address = alamat,
                    Notes = Str(o, "note"),
                    Labels = DaftarString(o["tags"]),
                    CreatedAt = WaktuDariMs(LongNol(o, "createdAt")),
                    Active = Bool(o, "isActive"),
                    Source = Str(o, "source", "generated") == "dashboard" ? "server" : "import",
                    DeletedAt = diSampah
                        ? DateTimeOffset.FromUnixTimeMilliseconds(sm![local]) : null,
                });
                if (diSampah) h.SampahBaru++; else h.AlamatBaru++;
            }

        // Entri sampah tanpa entri alamat: tetap dicatat sebagai sampah.
        foreach (var (u, m) in sampah)
        {
            var acc = data.Accounts[u];
            foreach (var (local, trashedAt) in m)
            {
                string alamat = local + "@duck.com";
                if (acc.DeletedForever.Contains(alamat)) continue;
                var ada = acc.Aliases.FirstOrDefault(a => a.Address == alamat);
                if (ada == null)
                {
                    acc.Aliases.Add(new AliasItem
                    {
                        Address = alamat,
                        Source = "import",
                        DeletedAt = DateTimeOffset.FromUnixTimeMilliseconds(trashedAt),
                    });
                    h.SampahBaru++;
                }
                else ada.DeletedAt ??= DateTimeOffset.FromUnixTimeMilliseconds(trashedAt);
            }
        }

        GabungAlamatKirim(data, root["reverseAliases"] as JsonArray, cur, h,
            penerimaKunci: "original_recipient", aliasKunci: "reverse_alias");

        // Sesi: isi kunci yang kosong saja; sesi berjalan tidak ditimpa.
        if (root["session"] is JsonObject session)
        {
            if (session["userData"] is JsonObject userData)
            {
                string su = Str(userData, "username");
                string tok = Str(userData, "access_token");
                if (su.Length > 0)
                {
                    DaftarkanAkun(data, su, h);
                    var acc = data.Accounts[su];
                    if (acc.Email.Length == 0) acc.Email = Str(userData, "email");
                    if (tok.Length > 0 && Dpapi.Unprotect(acc.LoginTokenEnc).Length == 0)
                        acc.LoginTokenEnc = Dpapi.Protect(tok);
                    if (userData["addresses"] is JsonArray srv)
                        foreach (var n in srv)
                        {
                            string alamat = Normalisasi(NodeStr(n));
                            if (alamat.Length > 0 && !acc.ServerAddresses.Contains(alamat) &&
                                !acc.DeletedForever.Contains(alamat))
                                acc.ServerAddresses.Add(alamat);
                        }
                    if (h.AkunUtamaBerkas.Length == 0) h.AkunUtamaBerkas = su;
                }
            }
            string api = Str(session, "apiToken");
            string targetApi = h.AkunUtamaBerkas;
            if (api.Length > 0 && targetApi.Length > 0 &&
                data.Accounts.TryGetValue(targetApi, out var accApi) &&
                Dpapi.Unprotect(accApi.AccessTokenEnc).Length == 0)
                accApi.AccessTokenEnc = Dpapi.Protect(api);
        }

        if (root["settings"] is JsonObject settings && data.CurrentUser == null)
        {
            string th = Str(settings, "theme");
            if (th == "dark") data.TemaMode = "gelap";
            else if (th == "light") data.TemaMode = "terang";
            else if (th == "system") data.TemaMode = "sistem";
        }
        return h;
    }

    // ---------- bentuk ekstensi ----------

    private static HasilImpor ImporFormatEkstensi(JsonObject root, AppData data)
    {
        var h = new HasilImpor { FormatEkstensi = true };
        var session = root["session"] as JsonObject;

        if (session != null)
        {
            h.AkunUtamaBerkas = Str(session, "currentAccount");
            if (session["accounts"] is JsonArray accs)
                foreach (var n in accs)
                {
                    if (n is not JsonObject entri) continue;
                    var userData = entri["userData"] as JsonObject;
                    var uo = userData?["user"] as JsonObject;
                    string u = Str(entri, "username");
                    if (u.Length == 0 && uo != null) u = Str(uo, "username");
                    if (u.Length == 0)
                    {
                        h.Catatan.Add(Teks.T(
                            "Satu akun di dalam berkas tidak punya nama pengguna, jadi dilewati.",
                            "One account in the file has no username, so it was skipped."));
                        continue;
                    }
                    if (h.AkunUtamaBerkas.Length == 0) h.AkunUtamaBerkas = u;
                    bool baru = !data.Accounts.ContainsKey(u);
                    DaftarkanAkun(data, u, h);
                    if (uo == null) continue;
                    var acc = data.Accounts[u];
                    // Sesi akun lama yang masih berjalan tidak ditimpa:
                    // data awal hanya untuk akun baru / belum punya kunci.
                    bool belumPunyaKunci =
                        Dpapi.Unprotect(acc.AccessTokenEnc).Length == 0;
                    if (!baru && !belumPunyaKunci) continue;
                    if (acc.Email.Length == 0) acc.Email = Str(uo, "email");
                    string at = Str(uo, "access_token");
                    if (at.Length > 0 && belumPunyaKunci)
                        acc.AccessTokenEnc = Dpapi.Protect(at);
                }
        }

        bool adaPerAkun = false;
        if (session?["perAccountData"] is JsonObject pad)
            foreach (var (u, node) in pad)
            {
                if (node is not JsonObject dataAkun) continue;
                adaPerAkun = true;
                DaftarkanAkun(data, u, h);
                GabungAlamatEkstensi(data, u, dataAkun["addresses"] as JsonArray, h);
                GabungAlamatKirim(data, dataAkun["reverseAliases"] as JsonArray, u, h,
                    penerimaKunci: "recipientEmail", aliasKunci: "alias",
                    kunciCadanganPenerima: "original_recipient",
                    kunciCadanganAlias: "reverse_alias");
            }

        var atas = root["addresses"] as JsonArray;
        var aliasAtas = root["reverseAliases"] as JsonArray;
        if (session == null)
        {
            string? target = data.CurrentUser;
            if (target == null)
            {
                string calon = BagianLokal(
                    Str(root, "account").Split(',')[0].Trim().ToLowerInvariant());
                if (calon.Length > 0 && Regex.IsMatch(calon, "^[a-z0-9._-]+$"))
                {
                    target = calon;
                    DaftarkanAkun(data, target, h);
                    h.Catatan.Add(Teks.T(
                        "Berkas ini tidak berisi sesi masuk, jadi isinya disimpan untuk akun ",
                        "This file contains no sign-in session, so its contents were saved for account ")
                        + target + Teks.T(
                        ". Akun itu perlu masuk lagi dengan kode dari email sebelum bisa dipakai.",
                        ". That account needs to sign in again with a code from email before it can be used."));
                }
            }
            if (target != null)
            {
                GabungAlamatEkstensi(data, target, atas, h);
                GabungAlamatKirim(data, aliasAtas, target, h,
                    penerimaKunci: "recipientEmail", aliasKunci: "alias",
                    kunciCadanganPenerima: "original_recipient",
                    kunciCadanganAlias: "reverse_alias");
            }
            else
            {
                h.Catatan.Add(Teks.T(
                    "Berkas tidak berisi sesi dan tidak ada akun yang sedang dipakai, jadi isinya belum bisa ditempatkan. Masuk dulu ke satu akun, lalu pulihkan berkas ini lagi.",
                    "The file contains no session and no account is currently in use, so its contents cannot be placed yet. Sign in to an account first, then restore this file again."));
            }
        }
        else if (!adaPerAkun && h.AkunUtamaBerkas.Length > 0)
        {
            DaftarkanAkun(data, h.AkunUtamaBerkas, h);
            GabungAlamatEkstensi(data, h.AkunUtamaBerkas, atas, h);
            GabungAlamatKirim(data, aliasAtas, h.AkunUtamaBerkas, h,
                penerimaKunci: "recipientEmail", aliasKunci: "alias",
                kunciCadanganPenerima: "original_recipient",
                kunciCadanganAlias: "reverse_alias");
        }
        // Sesi + perAccountData ada: daftar teratas tidak diproses dua
        // kali (isinya sama), sama seperti ekstensi asli.

        var settings = (session?["settings"] ?? root["settings"]) as JsonObject;
        if (settings != null && data.CurrentUser == null)
        {
            string tm = Str(settings, "themeMode");
            if (tm == "dark") data.TemaMode = "gelap";
            else if (tm == "light") data.TemaMode = "terang";
            else if (tm == "system") data.TemaMode = "sistem";
            string tf = Str(settings, "timeFormat");
            if (tf == "24h") data.Jam24 = true;
            else if (tf == "12h") data.Jam24 = false;
        }
        return h;
    }

    private static void GabungAlamatEkstensi(
        AppData data, string u, JsonArray? arr, HasilImpor h)
    {
        if (arr == null) return;
        var acc = data.Accounts[u];
        // Angka dihitung dari daftar yang benar-benar tampil sebelum
        // dan sesudah penggabungan, supaya ringkasan sama dengan layar.
        var tampilSebelum = acc.Aliases.Where(a => a.DeletedAt == null)
            .Select(a => a.LocalPart).ToHashSet();
        var dikenal = acc.Aliases.Select(a => a.LocalPart).ToHashSet();
        foreach (string s in acc.ServerAddresses) dikenal.Add(BagianLokal(s));
        foreach (string s in acc.HiddenAddresses) dikenal.Add(BagianLokal(s));
        var diBerkas = new HashSet<string>();
        int diproses = 0;

        foreach (var n in arr)
        {
            diproses++;
            if (n is not JsonObject o) continue;
            string nilai = (Str(o, "value").Length > 0 ? Str(o, "value") : Str(o, "address"))
                .Trim().ToLowerInvariant();
            if (!AlamatSah(nilai)) continue;
            string local = BagianLokal(nilai);
            string alamat = local + "@duck.com";
            if (!diBerkas.Add(local)) continue;
            if (acc.DeletedForever.Contains(alamat)) { h.AlamatTerhapus++; continue; }
            if (dikenal.Contains(local)) continue;
            dikenal.Add(local);
            acc.Aliases.Add(new AliasItem
            {
                Address = alamat,
                Notes = Str(o, "notes").Length > 0 ? Str(o, "notes") : Str(o, "note"),
                Labels = DaftarString(o["tags"]),
                CreatedAt = WaktuDariMs(LongNol(o, "timestamp") ?? LongNol(o, "createdAt")),
                Active = o.ContainsKey("active") ? Bool(o, "active") : null,
                Source = Str(o, "source", "import"),
            });
        }
        var tampilSesudah = acc.Aliases.Where(a => a.DeletedAt == null)
            .Select(a => a.LocalPart).ToHashSet();
        int baruNyata = tampilSesudah.Count(l => !tampilSebelum.Contains(l));
        h.AlamatBaru += baruNyata;
        h.AlamatDilewati += diproses - baruNyata;
    }

    private static void GabungAlamatKirim(
        AppData data, JsonArray? arr, string akunBawaan, HasilImpor h,
        string penerimaKunci, string aliasKunci,
        string? kunciCadanganPenerima = null, string? kunciCadanganAlias = null)
    {
        if (arr == null) return;
        foreach (var n in arr)
        {
            if (n is not JsonObject o) { h.AliasDilewati++; continue; }
            string u = Str(o, "username", akunBawaan);
            string penerima = Str(o, penerimaKunci);
            if (penerima.Length == 0 && kunciCadanganPenerima != null)
                penerima = Str(o, kunciCadanganPenerima);
            string alias = Str(o, aliasKunci);
            if (alias.Length == 0 && kunciCadanganAlias != null)
                alias = Str(o, kunciCadanganAlias);
            penerima = penerima.Trim();
            alias = alias.Trim();
            if (u.Length == 0 || penerima.Length == 0 || alias.Length == 0)
            { h.AliasDilewati++; continue; }
            DaftarkanAkun(data, u, h);
            var acc = data.Accounts[u];
            if (acc.SendHistory.Any(s =>
                    string.Equals(s.Recipient, penerima, StringComparison.OrdinalIgnoreCase)))
            { h.AliasDilewati++; continue; }
            acc.SendHistory.Add(new SendItem
            {
                Recipient = penerima,
                SendAddress = alias,
                SenderAddress = Str(o, "sender_address", u + "@duck.com"),
                CreatedAt = WaktuDariMs(LongNol(o, "timestamp") ?? LongNol(o, "created_at"))
                            ?? DateTimeOffset.Now,
            });
            h.AliasBaru++;
        }
    }

    // ---------- pembantu ----------

    private static void DaftarkanAkun(AppData data, string u, HasilImpor h)
    {
        if (u.Length == 0) return;
        if (!data.Accounts.ContainsKey(u))
        {
            data.Accounts[u] = new AccountData { Username = u };
            h.AkunBaru.Add(u);
        }
    }

    public static string BagianLokal(string alamat)
    {
        string a = alamat.Trim().ToLowerInvariant();
        int at = a.IndexOf('@');
        return at > 0 ? a[..at] : a;
    }

    private static string Normalisasi(string alamat)
    {
        string a = alamat.Trim().ToLowerInvariant();
        if (a.Length == 0) return "";
        return a.Contains('@') ? a : a + "@duck.com";
    }

    private static bool AlamatSah(string nilai)
    {
        if (nilai.Length == 0) return false;
        string local = BagianLokal(nilai);
        return Regex.IsMatch(local, "^[a-z0-9._-]+$") &&
               (!nilai.Contains('@') || nilai.EndsWith("@duck.com"));
    }

    private static DateTimeOffset? WaktuDariMs(long? ms) =>
        ms is > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(ms.Value) : null;

    private static string Str(JsonObject o, string kunci, string bawaan = "") =>
        o.TryGetPropertyValue(kunci, out var n) && n is JsonValue v &&
        v.TryGetValue<string>(out var s) ? s : bawaan;

    private static string NodeStr(JsonNode? n) =>
        n is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";

    private static long Long(JsonObject o, string kunci, long bawaan) =>
        LongNol(o, kunci) ?? bawaan;

    private static long? LongNol(JsonObject o, string kunci)
    {
        if (!o.TryGetPropertyValue(kunci, out var n) || n is not JsonValue v)
            return null;
        if (v.TryGetValue<long>(out var l)) return l;
        if (v.TryGetValue<double>(out var d)) return (long)d;
        return null;
    }

    private static bool? Bool(JsonObject o, string kunci) =>
        o.TryGetPropertyValue(kunci, out var n) && n is JsonValue v &&
        v.TryGetValue<bool>(out var b) ? b : null;

    private static List<string> DaftarString(JsonNode? n) =>
        n is JsonArray arr
            ? arr.Select(NodeStr).Where(s => s.Length > 0).ToList()
            : new List<string>();
}
