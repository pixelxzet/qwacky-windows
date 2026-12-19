using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Qwacky;

int gagal = 0;
void Cek(string nama, object? hasil, object? harap)
{
    bool ok = Equals(hasil, harap);
    Console.WriteLine((ok ? "LULUS " : "GAGAL ") + nama +
        (ok ? "" : $" — hasil [{hasil}] harap [{harap}]"));
    if (!ok) gagal++;
}

// Pembersihan nama pengguna (seperti Android)
Cek("nama biasa", ApiClient.BersihkanNamaPengguna("contoh"), "contoh");
Cek("alamat lengkap ditempel", ApiClient.BersihkanNamaPengguna("Contoh@duck.com"), "contoh");
Cek("spasi dan huruf besar", ApiClient.BersihkanNamaPengguna("  ConToh  "), "contoh");
Cek("karakter aneh dibuang", ApiClient.BersihkanNamaPengguna("con!toh#"), "contoh");
Cek("kosong", ApiClient.BersihkanNamaPengguna(""), "");
Cek("null", ApiClient.BersihkanNamaPengguna(null), "");

// Rumus alamat kirim
Cek("rumus kirim", ApiClient.RumusAlamatKirim("teman@email.com", "contoh"),
    "teman_at_email.com_contoh@duck.com");
Cek("rumus kirim huruf besar", ApiClient.RumusAlamatKirim("Teman@Email.COM", "contoh"),
    "teman_at_email.com_contoh@duck.com");

// Normalisasi alamat server
Cek("normalisasi nama saja", ApiClient.NormalisasiAlamat("swift-river"), "swift-river@duck.com");
Cek("normalisasi lengkap", ApiClient.NormalisasiAlamat("Swift-River@Duck.com"), "swift-river@duck.com");

// Baca dashboard contoh (data karangan, bukan akun siapa pun)
var dash = ApiClient.BacaDashboard("""
{"user":{"username":"contoh","email":"contoh@email.com","access_token":"TOKEN-CONTOH"},
 "addresses":["swift-river-otter","calm-meadow-fox@duck.com"]}
""");
Cek("dashboard username", dash.Username, "contoh");
Cek("dashboard email", dash.Email, "contoh@email.com");
Cek("dashboard token", dash.AccessToken, "TOKEN-CONTOH");
Cek("dashboard jumlah alamat", dash.Addresses.Count, 2);
Cek("dashboard alamat 1", dash.Addresses[0], "swift-river-otter@duck.com");

// Brankas token: bolak-balik (di Linux jalur uji, di Windows DPAPI)
string tersimpan = Dpapi.Protect("token-rahasia-contoh");
Cek("token tidak tersimpan polos", tersimpan.Contains("token-rahasia"), false);
Cek("token kembali utuh", Dpapi.Unprotect(tersimpan), "token-rahasia-contoh");
Cek("token kosong", Dpapi.Unprotect(""), "");
Cek("token rusak", Dpapi.Unprotect("dpapi:!!!bukan-base64!!!"), "");

// Simpan-muat data lokal per akun
string path = Path.Combine(Path.GetTempPath(), "qwacky-uji-" + Guid.NewGuid() + ".json");
try
{
    var store = new Store(path);
    var akun = store.GetOrCreateAccount("contoh");
    akun.Email = "contoh@email.com";
    akun.Aliases.Add(new AliasItem
    {
        Address = "swift-river-otter@duck.com",
        CreatedAt = DateTimeOffset.Now,
        Active = true,
        Notes = "untuk belanja",
        Labels = { "belanja" },
    });
    store.Data.CurrentUser = "contoh";
    store.Save();

    var store2 = new Store(path);
    Cek("data akun kembali", store2.CurrentAccount?.Username, "contoh");
    Cek("data alias kembali", store2.CurrentAccount?.Aliases[0].Address,
        "swift-river-otter@duck.com");
    Cek("catatan kembali", store2.CurrentAccount?.Aliases[0].Notes, "untuk belanja");
    Cek("label kembali", store2.CurrentAccount?.Aliases[0].Labels[0], "belanja");
    Cek("bagian lokal", store2.CurrentAccount?.Aliases[0].LocalPart, "swift-river-otter");
}
finally
{
    if (File.Exists(path)) File.Delete(path);
}

// ---------- ganti bahasa tidak mengeluarkan akun berkunci alamat saja ----------
// (pelajaran bug Android v1.1: akun impor cadangan bisa hanya punya
// kunci alamat; keputusan "masih masuk" harus menerima salah satu kunci)
Cek("kunci alamat saja = masih masuk", Sesi.PunyaKunci("", "kunci-alamat"), true);
Cek("token masuk saja = masih masuk", Sesi.PunyaKunci("token", ""), true);
Cek("dua kunci = masih masuk", Sesi.PunyaKunci("token", "kunci"), true);
Cek("tanpa kunci = keluar", Sesi.PunyaKunci("", ""), false);
Cek("kunci null = keluar", Sesi.PunyaKunci(null, null), false);

// ---------- cadangan bentuk aplikasi: buat lalu pulihkan ----------
AppData BuatDataContoh()
{
    var d = new AppData { CurrentUser = "contoh", TemaMode = "gelap" };
    var a = new AccountData
    {
        Username = "contoh",
        Email = "contoh@email.com",
        LoginTokenEnc = Dpapi.Protect("TOKEN-MASUK-CONTOH"),
        AccessTokenEnc = Dpapi.Protect("KUNCI-ALAMAT-CONTOH"),
        ServerAddresses = { "swift-river-otter@duck.com" },
    };
    a.Aliases.Add(new AliasItem
    {
        Address = "swift-river-otter@duck.com",
        CreatedAt = DateTimeOffset.FromUnixTimeMilliseconds(1735689600000),
        Active = true, Notes = "belanja", Labels = { "toko" }, Source = "local",
    });
    a.Aliases.Add(new AliasItem
    {
        Address = "calm-meadow-fox@duck.com",
        DeletedAt = DateTimeOffset.FromUnixTimeMilliseconds(1735776000000),
        Source = "local",
    });
    a.SendHistory.Add(new SendItem
    {
        Recipient = "teman@email.com",
        SendAddress = "teman_at_email.com_contoh@duck.com",
        SenderAddress = "contoh@duck.com",
        CreatedAt = DateTimeOffset.FromUnixTimeMilliseconds(1735689600000),
    });
    d.Accounts["contoh"] = a;
    return d;
}

var dataA = BuatDataContoh();
string jsonSesi = Cadangan.BuatJson(dataA, sertakanSesi: true);
string jsonTanpaSesi = Cadangan.BuatJson(dataA, sertakanSesi: false);
Cek("cadangan sesi berisi session", jsonSesi.Contains("\"session\""), true);
Cek("cadangan tanpa sesi: session tidak ditulis",
    jsonTanpaSesi.Contains("\"session\""), false);
Cek("cadangan tanpa sesi: token tidak ikut",
    jsonTanpaSesi.Contains("TOKEN-MASUK"), false);
Cek("cadangan format 2.0", jsonSesi.Contains("\"version\": \"2.0\""), true);

var dataB = new AppData();
var hasilB = Cadangan.ImporJson(jsonSesi, dataB);
Cek("pulihkan aplikasi: akun baru", hasilB.AkunBaru.Count, 1);
Cek("pulihkan aplikasi: alamat baru", hasilB.AlamatBaru, 1);
Cek("pulihkan aplikasi: sampah baru", hasilB.SampahBaru, 1);
Cek("pulihkan aplikasi: alamat kirim", hasilB.AliasBaru, 1);
Cek("pulihkan aplikasi: akun diaktifkan", dataB.CurrentUser, "contoh");
Cek("pulihkan aplikasi: token masuk utuh",
    Dpapi.Unprotect(dataB.Accounts["contoh"].LoginTokenEnc), "TOKEN-MASUK-CONTOH");
Cek("pulihkan aplikasi: kunci alamat utuh",
    Dpapi.Unprotect(dataB.Accounts["contoh"].AccessTokenEnc), "KUNCI-ALAMAT-CONTOH");
Cek("pulihkan aplikasi: catatan utuh",
    dataB.Accounts["contoh"].Aliases[0].Notes, "belanja");
Cek("pulihkan aplikasi: tema ikut", dataB.TemaMode, "gelap");

// Pulihkan berkas yang sama lagi: tidak ada yang berubah
var hasilB2 = Cadangan.ImporJson(jsonSesi, dataB);
Cek("pulihkan ulang: tidak berubah", hasilB2.AdaPerubahan, false);
Cek("pulihkan ulang: alamat dilewati", hasilB2.AlamatDilewati, 1);

// ---------- cadangan bentuk ekstensi ----------
string jsonEkstensi = """
{"version":"2.0","type":"qwacky_backup","account":"ekstensi@duck.com",
 "addresses":[
   {"value":"alpha-one@duck.com","timestamp":1735689600000,"notes":"satu","tags":["a"],"source":"generated"},
   {"value":"beta-two@duck.com","timestamp":1735776000000,"notes":"","tags":[],"source":"generated","active":false}],
 "reverseAliases":[
   {"recipientEmail":"kawan@email.com","alias":"kawan_at_email.com_ekstensi@duck.com","timestamp":1735689600000}],
 "session":{"currentAccount":"ekstensi",
   "accounts":[{"username":"ekstensi","lastUsed":1735689600000,
     "userData":{"user":{"username":"ekstensi","email":"ekstensi@email.com",
       "access_token":"KUNCI-EKSTENSI-CONTOH","cohort":"x"}}}],
   "perAccountData":{"ekstensi":{
     "addresses":[
       {"value":"alpha-one@duck.com","timestamp":1735689600000,"notes":"satu","tags":["a"],"source":"generated"},
       {"value":"beta-two@duck.com","timestamp":1735776000000,"notes":"","tags":[],"source":"generated","active":false}],
     "reverseAliases":[
       {"recipientEmail":"kawan@email.com","alias":"kawan_at_email.com_ekstensi@duck.com","timestamp":1735689600000}]}},
   "settings":{"themeMode":"dark","timeFormat":"12h"}}}
""";
var dataC = new AppData();
var hasilC = Cadangan.ImporJson(jsonEkstensi, dataC);
Cek("ekstensi: terdeteksi", hasilC.FormatEkstensi, true);
Cek("ekstensi: akun baru", hasilC.AkunBaru.Count, 1);
Cek("ekstensi: alamat tidak dobel dari daftar teratas", hasilC.AlamatBaru, 2);
Cek("ekstensi: alamat kirim", hasilC.AliasBaru, 1);
Cek("ekstensi: kunci alamat tersimpan",
    Dpapi.Unprotect(dataC.Accounts["ekstensi"].AccessTokenEnc), "KUNCI-EKSTENSI-CONTOH");
Cek("ekstensi: tanpa token masuk (wajar)",
    Dpapi.Unprotect(dataC.Accounts["ekstensi"].LoginTokenEnc), "");
Cek("ekstensi: akun berkunci alamat diaktifkan", dataC.CurrentUser, "ekstensi");
Cek("ekstensi: status mati terbaca",
    dataC.Accounts["ekstensi"].Aliases[1].Active, false);
Cek("ekstensi: status tak dikenal tetap null",
    dataC.Accounts["ekstensi"].Aliases[0].Active, null);
Cek("ekstensi: jam 12 ikut", dataC.Jam24, false);

// Impor tidak mengganti akun aktif & tidak menimpa sesi berjalan
var dataD = BuatDataContoh();
string tokenSebelum = dataD.Accounts["contoh"].LoginTokenEnc;
var hasilD = Cadangan.ImporJson(jsonEkstensi, dataD);
Cek("gabung: akun aktif tidak diganti", dataD.CurrentUser, "contoh");
Cek("gabung: akun ekstensi ditambahkan", hasilD.AkunBaru.Count, 1);
Cek("gabung: sesi akun aktif tidak ditimpa",
    dataD.Accounts["contoh"].LoginTokenEnc, tokenSebelum);
Cek("gabung: data akun aktif utuh",
    dataD.Accounts["contoh"].Aliases.Count, 2);

// Tombstone: alamat yang dihapus selamanya tidak bangkit lagi
var dataE = new AppData { CurrentUser = "ekstensi" };
var akunE = new AccountData { Username = "ekstensi" };
akunE.DeletedForever.Add("alpha-one@duck.com");
dataE.Accounts["ekstensi"] = akunE;
var hasilE = Cadangan.ImporJson(jsonEkstensi, dataE);
Cek("tombstone: alamat terhapus dilewati", hasilE.AlamatTerhapus, 1);
Cek("tombstone: alamat lain tetap masuk", hasilE.AlamatBaru, 1);
Cek("tombstone: tidak tampil di daftar",
    dataE.Accounts["ekstensi"].Aliases.Exists(a => a.Address == "alpha-one@duck.com"),
    false);

// Berkas bukan cadangan ditolak dengan pesan ramah
bool ditolak = false;
try { Cadangan.ImporJson("{\"halo\":1}", new AppData()); }
catch (FormatException) { ditolak = true; }
Cek("berkas asing ditolak", ditolak, true);
ditolak = false;
try { Cadangan.ImporJson("bukan json", new AppData()); }
catch (FormatException) { ditolak = true; }
Cek("berkas rusak ditolak", ditolak, true);

// ---------- statistik grafik ----------
var sekarang = new DateTimeOffset(2026, 5, 13, 15, 0, 0, TimeSpan.FromHours(7));
AliasItem Pada(DateTimeOffset t) => new()
{ Address = "x@duck.com", CreatedAt = t, Active = true };
var daftarStat = new List<AliasItem>
{
    Pada(sekarang.AddHours(-1)),          // hari ini 14.00
    Pada(sekarang.AddHours(-3)),          // hari ini 12.00
    Pada(sekarang.AddDays(-1).AddHours(-2)), // kemarin
    Pada(sekarang.AddDays(-3)),           // dalam 7 hari
    Pada(sekarang.AddDays(-10)),          // 7 hari sebelumnya
    new() { Address = "tanpa-waktu@duck.com", Active = true },
};
var statHari = Statistik.Hitung(daftarStat, 1, sekarang);
Cek("stat hari ini: jumlah", statHari.Jumlah, 2);
Cek("stat hari ini: kemarin", statHari.Sebelumnya, 1);
Cek("stat hari ini: 6 ember", statHari.Ember.Length, 6);
Cek("stat hari ini: ember 12-16", statHari.Ember[3], 2);
var stat7 = Statistik.Hitung(daftarStat, 7, sekarang);
Cek("stat 7 hari: jumlah", stat7.Jumlah, 4);
Cek("stat 7 hari: sebelumnya", stat7.Sebelumnya, 1);
Cek("stat 7 hari: 7 ember", stat7.Ember.Length, 7);
var statSemua = Statistik.Hitung(daftarStat, 0, sekarang);
Cek("stat semua: termasuk tanpa waktu", statSemua.Jumlah, 6);
Cek("stat semua: tanpa pembanding", statSemua.Sebelumnya, -1);

// ---------- periksa pembaruan ----------
Cek("versi 0.3 > 0.2", Pembaruan.BandingkanVersi("0.3", "0.2") > 0, true);
Cek("versi 0.2 = 0.2.0", Pembaruan.BandingkanVersi("0.2", "0.2.0"), 0);
Cek("versi 1.10 > 1.9", Pembaruan.BandingkanVersi("1.10", "1.9") > 0, true);
var rilisBaru = Pembaruan.BacaJawaban(
    "{\"tag_name\":\"v0.3\",\"html_url\":\"https://github.com/pixelxzet/qwacky-windows/releases/tag/v0.3\"}",
    "0.2");
Cek("rilis baru terdeteksi", rilisBaru.Hasil, HasilPembaruan.Tersedia);
Cek("rilis baru versi", rilisBaru.VersiRilis, "0.3");
var rilisSama = Pembaruan.BacaJawaban("{\"tag_name\":\"v0.2\"}", "0.2");
Cek("rilis sama = terbaru", rilisSama.Hasil, HasilPembaruan.Terbaru);
var rilisRusak = Pembaruan.BacaJawaban("bukan json", "0.2");
Cek("jawaban rusak = gagal ramah", rilisRusak.Hasil, HasilPembaruan.Gagal);


// ---------- ukuran pin ringkas 0.6 ----------
var pinLama = UkuranPin.Sesuaikan(340, 580, sudahBaru: false);
Cek("pin 0.5 dipangkas lebar", pinLama.Lebar, 330.0);
Cek("pin 0.5 dipangkas tinggi", pinLama.Tinggi, 540.0);
var pinSangatLama = UkuranPin.Sesuaikan(380, 680, sudahBaru: false);
Cek("pin lama sekali dipangkas lebar", pinSangatLama.Lebar, 330.0);
Cek("pin lama sekali dipangkas tinggi", pinSangatLama.Tinggi, 540.0);
var pinKecil = UkuranPin.Sesuaikan(310, 500, sudahBaru: false);
Cek("pin yang sudah kecil dibiarkan lebar", pinKecil.Lebar, 310.0);
Cek("pin yang sudah kecil dibiarkan tinggi", pinKecil.Tinggi, 500.0);
var pinPilihan = UkuranPin.Sesuaikan(360, 640, sudahBaru: true);
Cek("pin pilihan pengguna diingat lebar", pinPilihan.Lebar, 360.0);
Cek("pin pilihan pengguna diingat tinggi", pinPilihan.Tinggi, 640.0);
var pinEkstrem = UkuranPin.Sesuaikan(900, 200, sudahBaru: true);
Cek("pin terlalu lebar dibatasi", pinEkstrem.Lebar, 480.0);
Cek("pin terlalu pendek dibatasi", pinEkstrem.Tinggi, 460.0);
Cek("versi aplikasi 1.0", Teks.VersiApp, "1.0");
Cek("tombol buat alias baru", Teks.BuatAliasBaru, "Buat Alias Baru");
Cek("alias terbaru", Teks.AliasTerbaru, "Alias Terbaru");


// ---------- kesabaran sesi 0.4 ----------
// (pengguna terlempar keluar oleh satu 401 pemeriksaan latar di v0.3)
Task JedaNol() => Task.CompletedTask;
Dashboard DashContoh() => new() { Username = "contoh" };

// Dashboard: 401 sesaat lalu berhasil = tetap masuk
int cobaDash = 0;
var dashSabar = await PenjagaSesi.DashboardSabar(() =>
{
    cobaDash++;
    if (cobaDash == 1) throw new ApiException(401, "sesaat");
    return Task.FromResult(DashContoh());
}, JedaNol);
Cek("dashboard 401 sesaat: tetap masuk", dashSabar?.Username, "contoh");
Cek("dashboard 401 sesaat: dicoba dua kali", cobaDash, 2);

// Dashboard: 401 dua kali berturut-turut = sesi benar-benar berakhir
bool berakhir = false;
try
{
    await PenjagaSesi.DashboardSabar(
        () => throw new ApiException(401, "ditolak"), JedaNol);
}
catch (SesiBerakhirException) { berakhir = true; }
Cek("dashboard 401 dua kali: sesi berakhir", berakhir, true);

// Dashboard: jaringan gagal / 429 / 5xx = diam, tetap masuk (null)
foreach (int kode in new[] { 0, 429, 500, 503 })
{
    var hasil = await PenjagaSesi.DashboardSabar(
        () => throw new ApiException(kode, "gagal"), JedaNol);
    Cek($"dashboard kode {kode}: tetap masuk", hasil == null, true);
}
// 401 lalu jaringan gagal pada percobaan kedua = tetap masuk
int cobaDash2 = 0;
var dashKeduaGagal = await PenjagaSesi.DashboardSabar(() =>
{
    cobaDash2++;
    throw new ApiException(cobaDash2 == 1 ? 401 : 0, "gagal");
}, JedaNol);
Cek("dashboard 401 lalu jaringan gagal: tetap masuk",
    dashKeduaGagal == null, true);

// Panggilan alias: 401 -> segarkan kunci -> coba lagi berhasil
int cobaAlias = 0, segar = 0;
string hasilAlias = await PenjagaSesi.DenganKunciSabar(() =>
{
    cobaAlias++;
    if (cobaAlias == 1) throw new ApiException(401, "kunci lama");
    return Task.FromResult("alias-baru@duck.com");
}, () => { segar++; return Task.CompletedTask; }, punyaTokenMasuk: true);
Cek("alias 401: segarkan lalu berhasil", hasilAlias, "alias-baru@duck.com");
Cek("alias 401: kunci disegarkan sekali", segar, 1);

// Panggilan alias: 401 lagi sesudah kunci segar = sesi berakhir
berakhir = false;
try
{
    await PenjagaSesi.DenganKunciSabar<string>(
        () => throw new ApiException(401, "ditolak"),
        () => Task.CompletedTask, punyaTokenMasuk: true);
}
catch (SesiBerakhirException) { berakhir = true; }
Cek("alias 401 sesudah segar: sesi berakhir", berakhir, true);

// Akun berkunci alamat saja: 401 TIDAK jadi sesi berakhir,
// tidak ada penyegaran, galat biasa diteruskan (pengguna tetap masuk)
berakhir = false; segar = 0; int kodeDiteruskan = -1;
try
{
    await PenjagaSesi.DenganKunciSabar<string>(
        () => throw new ApiException(401, "ditolak"),
        () => { segar++; return Task.CompletedTask; },
        punyaTokenMasuk: false);
}
catch (SesiBerakhirException) { berakhir = true; }
catch (ApiException e) { kodeDiteruskan = e.StatusCode; }
Cek("kunci alamat saja 401: tidak dikeluarkan", berakhir, false);
Cek("kunci alamat saja 401: galat biasa diteruskan", kodeDiteruskan, 401);
Cek("kunci alamat saja 401: tanpa penyegaran", segar, 0);

// Jaringan gagal / 429 / 5xx pada panggilan alias: diteruskan
// apa adanya, tanpa penyegaran, bukan sesi berakhir
foreach (int kode in new[] { 0, 429, 500 })
{
    berakhir = false; segar = 0; kodeDiteruskan = -1;
    try
    {
        await PenjagaSesi.DenganKunciSabar<string>(
            () => throw new ApiException(kode, "gagal"),
            () => { segar++; return Task.CompletedTask; },
            punyaTokenMasuk: true);
    }
    catch (SesiBerakhirException) { berakhir = true; }
    catch (ApiException e) { kodeDiteruskan = e.StatusCode; }
    Cek($"alias kode {kode}: bukan sesi berakhir", berakhir, false);
    Cek($"alias kode {kode}: diteruskan apa adanya", kodeDiteruskan, kode);
    Cek($"alias kode {kode}: tanpa penyegaran", segar, 0);
}

// Penyegaran kunci gagal jaringan: bukan sesi berakhir
berakhir = false; kodeDiteruskan = -1;
try
{
    await PenjagaSesi.DenganKunciSabar<string>(
        () => throw new ApiException(401, "kunci lama"),
        () => throw new ApiException(0, "jaringan gagal"),
        punyaTokenMasuk: true);
}
catch (SesiBerakhirException) { berakhir = true; }
catch (ApiException e) { kodeDiteruskan = e.StatusCode; }
Cek("segarkan gagal jaringan: tidak dikeluarkan", berakhir, false);
Cek("segarkan gagal jaringan: galat jaringan diteruskan", kodeDiteruskan, 0);


// ---------- penjagaan posisi jendela di layar 0.5 ----------
// (pengguna menaruh pin di tepi kanan; pin dilepas, jendela lebar
// sebagian keluar layar). Area kerja contoh 1920x1040.
var posKanan = PosisiJendela.JagaDiLayar(1580, 200, 980, 700, 0, 0, 1920, 1040);
Cek("pin tepi kanan dilepas: digeser masuk", posKanan.X, 940);
Cek("pin tepi kanan dilepas: Y tetap", posKanan.Y, 200);
var posKiri = PosisiJendela.JagaDiLayar(-300, 200, 980, 700, 0, 0, 1920, 1040);
Cek("keluar tepi kiri: digeser masuk", posKiri.X, 0);
var posAtas = PosisiJendela.JagaDiLayar(200, -120, 980, 700, 0, 0, 1920, 1040);
Cek("keluar tepi atas: digeser turun", posAtas.Y, 0);
var posBawah = PosisiJendela.JagaDiLayar(200, 900, 980, 700, 0, 0, 1920, 1040);
Cek("keluar tepi bawah: digeser naik", posBawah.Y, 340);
var posNormal = PosisiJendela.JagaDiLayar(300, 150, 980, 700, 0, 0, 1920, 1040);
Cek("posisi normal: X tidak digeser", posNormal.X, 300);
Cek("posisi normal: Y tidak digeser", posNormal.Y, 150);
var posPinKanan = PosisiJendela.JagaDiLayar(1580, 460, 340, 580, 0, 0, 1920, 1040);
Cek("pin pas di tepi kanan: tidak digeser", posPinKanan.X, 1580);
var posMonitorKedua = PosisiJendela.JagaDiLayar(3500, 100, 980, 700, 1920, 0, 1920, 1040);
Cek("monitor kedua tepi kanan: digeser masuk", posMonitorKedua.X, 2860);
var posLebihBesar = PosisiJendela.JagaDiLayar(500, 300, 2400, 1200, 0, 0, 1920, 1040);
Cek("jendela lebih besar dari layar: X ke awal area", posLebihBesar.X, 0);
Cek("jendela lebih besar dari layar: Y ke awal area", posLebihBesar.Y, 0);


// ---------- sesi 0.8: terlempar keluar saat membuka versi baru ----------
// Token masuk ditolak dua kali, kunci alamat diterima = tetap masuk
int ujiKunci = 0;
var (keadaan1, _) = await PenjagaSesi.PeriksaSesiSaatBuka(
    () => throw new ApiException(401, "token masuk mati"),
    () => { ujiKunci++; return Task.CompletedTask; },
    punyaKunciAlamat: true, JedaNol);
Cek("buka: token masuk mati, kunci alamat hidup = tetap masuk",
    keadaan1, KeadaanSesi.KunciAlamatSaja);
Cek("buka: kunci alamat diuji sekali", ujiKunci, 1);

// Kedua kunci ditolak jelas dua kali = sesi berakhir
var (keadaan2, _) = await PenjagaSesi.PeriksaSesiSaatBuka(
    () => throw new ApiException(401, "ditolak"),
    () => throw new ApiException(403, "ditolak"),
    punyaKunciAlamat: true, JedaNol);
Cek("buka: kedua kunci ditolak = sesi berakhir", keadaan2, KeadaanSesi.Berakhir);

// Token masuk ditolak, tidak ada kunci alamat = sesi berakhir
var (keadaan3, _) = await PenjagaSesi.PeriksaSesiSaatBuka(
    () => throw new ApiException(401, "ditolak"),
    () => Task.CompletedTask,
    punyaKunciAlamat: false, JedaNol);
Cek("buka: token masuk saja ditolak = sesi berakhir", keadaan3, KeadaanSesi.Berakhir);

// Jaringan gagal / 429 / 5xx saat buka = tetap masuk, kunci tidak diuji
foreach (int kode in new[] { 0, 429, 500 })
{
    ujiKunci = 0;
    var (keadaan, _) = await PenjagaSesi.PeriksaSesiSaatBuka(
        () => throw new ApiException(kode, "gagal"),
        () => { ujiKunci++; return Task.CompletedTask; },
        punyaKunciAlamat: true, JedaNol);
    Cek($"buka kode {kode}: tetap masuk", keadaan, KeadaanSesi.BelumJelasTetapMasuk);
    Cek($"buka kode {kode}: kunci alamat tidak perlu diuji", ujiKunci, 0);
}

// Token masuk ditolak, uji kunci alamat gagal jaringan = tetap masuk
var (keadaan4, _) = await PenjagaSesi.PeriksaSesiSaatBuka(
    () => throw new ApiException(401, "ditolak"),
    () => throw new ApiException(0, "jaringan gagal"),
    punyaKunciAlamat: true, JedaNol);
Cek("buka: uji kunci gagal jaringan = tetap masuk",
    keadaan4, KeadaanSesi.BelumJelasTetapMasuk);

// Kunci alamat ditolak sesaat lalu diterima = tetap masuk
int cobaKunci = 0;
var (keadaan5, _) = await PenjagaSesi.PeriksaSesiSaatBuka(
    () => throw new ApiException(401, "ditolak"),
    () => { cobaKunci++; if (cobaKunci == 1) throw new ApiException(401, "sesaat"); return Task.CompletedTask; },
    punyaKunciAlamat: true, JedaNol);
Cek("buka: kunci alamat 401 sesaat = tetap masuk", keadaan5, KeadaanSesi.KunciAlamatSaja);

// Dashboard diterima = masuk penuh, dashboard diteruskan
var (keadaan6, dash6) = await PenjagaSesi.PeriksaSesiSaatBuka(
    () => Task.FromResult(DashContoh()),
    () => Task.CompletedTask,
    punyaKunciAlamat: true, JedaNol);
Cek("buka: dashboard diterima = masuk penuh", keadaan6, KeadaanSesi.MasukPenuh);
Cek("buka: dashboard diteruskan", dash6?.Username, "contoh");

// Panggilan alias: penyegaran gagal karena token masuk mati,
// tetapi kunci alamat ternyata hidup = tetap masuk, hasil kembali
int cobaAlias2 = 0;
string hasilAlias2 = await PenjagaSesi.DenganKunciSabar(() =>
{
    cobaAlias2++;
    if (cobaAlias2 == 1) throw new ApiException(401, "sesaat");
    return Task.FromResult("alias-baru@duck.com");
}, () => throw new SesiBerakhirException(), punyaTokenMasuk: true);
Cek("alias: token masuk mati, kunci alamat hidup = berhasil",
    hasilAlias2, "alias-baru@duck.com");

// Token lama terbaca versi baru: simpan data berisi token
// terenkripsi, muat ulang dari berkas yang sama (entropy DPAPI
// tetap "QwackyWindows-v1", tidak terikat versi/jalur .exe).
string pathSesi = Path.Combine(Path.GetTempPath(), "qwacky-uji-sesi-" + Guid.NewGuid() + ".json");
try
{
    var storeLama = new Store(pathSesi);
    var akunLama = storeLama.GetOrCreateAccount("contoh");
    akunLama.LoginTokenEnc = Dpapi.Protect("TOKEN-MASUK-LAMA");
    akunLama.AccessTokenEnc = Dpapi.Protect("KUNCI-ALAMAT-LAMA");
    storeLama.Data.CurrentUser = "contoh";
    storeLama.Save();
    var storeBaru = new Store(pathSesi);
    Cek("token lama terbaca: token masuk",
        Dpapi.Unprotect(storeBaru.CurrentAccount!.LoginTokenEnc), "TOKEN-MASUK-LAMA");
    Cek("token lama terbaca: kunci alamat",
        Dpapi.Unprotect(storeBaru.CurrentAccount!.AccessTokenEnc), "KUNCI-ALAMAT-LAMA");
}
finally { try { File.Delete(pathSesi); } catch { } }

// Jalur pintasan menu Start kedua lingkup: harus di folder
// Programs di dalam Start Menu (folder yang dipindai menu Start),
// nama berkas Qwacky.lnk. Desktop langsung di folder desktop.
{
    string pisah = Path.DirectorySeparatorChar.ToString();
    Cek("jalur menu Start saya",
        QwackyPemasang.Pintasan.JalurMenuStart(
            @"C:\Users\contoh\AppData\Roaming\Microsoft\Windows\Start Menu"),
        @"C:\Users\contoh\AppData\Roaming\Microsoft\Windows\Start Menu"
            + pisah + "Programs" + pisah + "Qwacky.lnk");
    Cek("jalur menu Start semua pengguna",
        QwackyPemasang.Pintasan.JalurMenuStart(
            @"C:\ProgramData\Microsoft\Windows\Start Menu"),
        @"C:\ProgramData\Microsoft\Windows\Start Menu"
            + pisah + "Programs" + pisah + "Qwacky.lnk");
    Cek("jalur desktop saya",
        QwackyPemasang.Pintasan.JalurDesktop(
            @"C:\Users\contoh\Desktop"),
        @"C:\Users\contoh\Desktop" + pisah + "Qwacky.lnk");
    Cek("jalur desktop semua pengguna",
        QwackyPemasang.Pintasan.JalurDesktop(
            @"C:\Users\Public\Desktop"),
        @"C:\Users\Public\Desktop" + pisah + "Qwacky.lnk");
}

// Pintasan .lnk cadangan pemasang: ditulis langsung tanpa COM
// (jaring pengaman bila IShellLinkW gagal; cara utama sekarang
// IShellLinkW supaya muncul di menu Start).
// Periksa struktur binernya menurut format MS-SHLLINK.
{
    var lnk = QwackyPemasang.Pintasan.Buat(
        @"C:\Users\contoh\AppData\Local\Programs\Qwacky\Qwacky.exe",
        @"C:\Users\contoh\AppData\Local\Programs\Qwacky",
        "Qwacky — kelola alias @duck.com kamu",
        @"C:\Users\contoh\AppData\Local\Programs\Qwacky\Qwacky.exe");
    uint U32(int o) => BitConverter.ToUInt32(lnk, o);
    Cek("lnk: ukuran kepala 76", U32(0), 0x4Cu);
    Cek("lnk: CLSID awal", lnk[4], (byte)0x01);
    // Bendera: LinkInfo|Name|WorkingDir|IconLocation|Unicode
    Cek("lnk: bendera", U32(20), 0xD6u);
    int info = 76;
    uint ukuranInfo = U32(info);
    Cek("lnk: kepala info 36 (ada offset Unicode)", U32(info + 4), 36u);
    Cek("lnk: bendera info volume+jalur", U32(info + 8), 1u);
    int offsetUnicode = (int)U32(info + 28);
    string jalurUnicode = System.Text.Encoding.Unicode.GetString(
        lnk, info + offsetUnicode,
        (@"C:\Users\contoh\AppData\Local\Programs\Qwacky\Qwacky.exe".Length) * 2);
    Cek("lnk: jalur tujuan Unicode utuh", jalurUnicode,
        @"C:\Users\contoh\AppData\Local\Programs\Qwacky\Qwacky.exe");
    // StringData sesudah LinkInfo: keterangan, folder kerja, ikon
    int pos = info + (int)ukuranInfo;
    string BacaTeks()
    {
        int n = BitConverter.ToUInt16(lnk, pos); pos += 2;
        string s = System.Text.Encoding.Unicode.GetString(lnk, pos, n * 2);
        pos += n * 2;
        return s;
    }
    Cek("lnk: keterangan", BacaTeks(), "Qwacky — kelola alias @duck.com kamu");
    Cek("lnk: folder kerja", BacaTeks(),
        @"C:\Users\contoh\AppData\Local\Programs\Qwacky");
    Cek("lnk: lokasi ikon", BacaTeks(),
        @"C:\Users\contoh\AppData\Local\Programs\Qwacky\Qwacky.exe");
    Cek("lnk: penutup nol di akhir", U32(pos), 0u);
    Cek("lnk: tidak ada bita sisa", pos + 4, lnk.Length);
}

Console.WriteLine(gagal == 0 ? "SEMUA UJI LULUS" : $"{gagal} UJI GAGAL");
return gagal;
