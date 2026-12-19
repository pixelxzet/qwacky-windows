using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Qwacky;

/// <summary>Hasil hitung satu jangka ringkasan penggunaan.</summary>
public class StatJangka
{
    public int Jumlah;
    public int Sebelumnya = -1; // -1 = tidak ada pembanding
    public int[] Ember = Array.Empty<int>();
    public string[] LabelEmber = Array.Empty<string>();
}

/// <summary>
/// Hitung alias yang waktu buatnya tercatat lokal pada satu jangka,
/// sama jujurnya seperti Qwacky Android:
/// hari 1 = hari ini (6 ember per 4 jam, pembanding kemarin);
/// hari 7 = 7 hari terakhir (ember per hari, pembanding 7 hari
/// sebelumnya); hari 0 = semua (angka = SELURUH alias termasuk yang
/// tanpa catatan waktu; ember per bulan yang ada datanya, paling
/// banyak 12 batang terakhir; tanpa pembanding). Alias tanpa catatan
/// waktu tidak bisa ditempatkan di batang grafik.
/// </summary>
public static class Statistik
{
    public static StatJangka Hitung(
        IReadOnlyCollection<AliasItem> alias, int hari, DateTimeOffset sekarang)
    {
        var waktu = alias.Where(a => a.CreatedAt.HasValue)
                         .Select(a => a.CreatedAt!.Value.ToLocalTime())
                         .ToList();
        var hasil = new StatJangka();
        var tengahMalam = new DateTimeOffset(
            sekarang.Year, sekarang.Month, sekarang.Day, 0, 0, 0, sekarang.Offset);
        var budaya = CultureInfo.GetCultureInfo(Teks.Inggris ? "en-US" : "id-ID");

        if (hari == 1)
        {
            hasil.Ember = new int[6];
            hasil.LabelEmber = Enumerable.Range(0, 6)
                .Select(i => (i * 4).ToString("00")).ToArray();
            hasil.Sebelumnya = 0;
            foreach (var w in waktu)
            {
                if (w >= tengahMalam && w < tengahMalam.AddDays(1))
                {
                    hasil.Jumlah++;
                    int idx = (int)((w - tengahMalam).TotalHours / 4);
                    hasil.Ember[Math.Clamp(idx, 0, 5)]++;
                }
                else if (w >= tengahMalam.AddDays(-1) && w < tengahMalam)
                    hasil.Sebelumnya++;
            }
        }
        else if (hari == 7)
        {
            var awal = tengahMalam.AddDays(-6);
            hasil.Ember = new int[7];
            hasil.LabelEmber = Enumerable.Range(0, 7)
                .Select(i => awal.AddDays(i).ToString("ddd", budaya))
                .ToArray();
            hasil.Sebelumnya = 0;
            foreach (var w in waktu)
            {
                if (w >= awal && w < awal.AddDays(7))
                {
                    hasil.Jumlah++;
                    int idx = (int)(w.Date - awal.Date).TotalDays;
                    hasil.Ember[Math.Clamp(idx, 0, 6)]++;
                }
                else if (w >= awal.AddDays(-7) && w < awal)
                    hasil.Sebelumnya++;
            }
        }
        else
        {
            hasil.Jumlah = alias.Count;
            hasil.Sebelumnya = -1;
            var perBulan = new SortedDictionary<long, int>();
            foreach (var w in waktu)
            {
                long kunci = w.Year * 12L + (w.Month - 1);
                perBulan[kunci] = perBulan.GetValueOrDefault(kunci) + 1;
            }
            var bulan = perBulan.Keys.Skip(Math.Max(0, perBulan.Count - 12)).ToList();
            hasil.Ember = bulan.Select(k => perBulan[k]).ToArray();
            hasil.LabelEmber = bulan.Select(k =>
            {
                var tgl = new DateTime((int)(k / 12), (int)(k % 12) + 1, 1);
                string label = tgl.ToString("MMM", budaya);
                if (tgl.Year != sekarang.Year)
                    label += " " + (tgl.Year % 100).ToString("00");
                return label;
            }).ToArray();
        }
        return hasil;
    }
}
