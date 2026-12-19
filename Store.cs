using System;
using System.IO;
using System.Text.Json;

namespace Qwacky;

/// <summary>
/// Penyimpanan data lokal: satu berkas JSON di folder data aplikasi
/// pengguna (%AppData%\Qwacky\data.json di Windows).
/// Prinsip Android berlaku: keluar akun hanya melepas kunci sesi;
/// berkas ini dan isinya tidak pernah dihapus diam-diam.
/// </summary>
public class Store
{
    public AppData Data { get; private set; } = new();
    private readonly string _path;

    public Store(string? path = null)
    {
        if (path != null)
        {
            _path = path;
        }
        else
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Qwacky");
            Directory.CreateDirectory(dir);
            _path = Path.Combine(dir, "data.json");
        }
        Load();
    }

    private void Load()
    {
        try
        {
            if (File.Exists(_path))
            {
                string json = File.ReadAllText(_path);
                Data = JsonSerializer.Deserialize(json, QwackyJsonContext.Default.AppData)
                       ?? new AppData();
            }
        }
        catch
        {
            // Berkas rusak: jangan ditimpa membabi buta. Simpan salinan
            // cadangannya, mulai dari data kosong.
            try
            {
                if (File.Exists(_path))
                    File.Copy(_path, _path + ".rusak-" +
                        DateTime.Now.ToString("yyyyMMddHHmmss"), overwrite: false);
            }
            catch { }
            Data = new AppData();
        }
    }

    public void Save()
    {
        string json = JsonSerializer.Serialize(Data, QwackyJsonContext.Default.AppData);
        string tmp = _path + ".tmp";
        File.WriteAllText(tmp, json);
        File.Move(tmp, _path, overwrite: true);
    }

    public AccountData? CurrentAccount =>
        Data.CurrentUser != null &&
        Data.Accounts.TryGetValue(Data.CurrentUser, out var acc) ? acc : null;

    public AccountData GetOrCreateAccount(string username)
    {
        if (!Data.Accounts.TryGetValue(username, out var acc))
        {
            acc = new AccountData { Username = username };
            Data.Accounts[username] = acc;
        }
        return acc;
    }
}
