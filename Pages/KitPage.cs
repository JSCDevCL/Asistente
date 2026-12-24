using System.Text.Json;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

public sealed partial class KitPage : ModulePage
{
    private static readonly string[] DefaultKit =
    [
        "Google.Chrome", "Mozilla.Firefox", "7zip.7zip", "Adobe.Acrobat.Reader.64-bit",
        "VideoLAN.VLC", "Notepad++.Notepad++", "Microsoft.PowerToys", "AnyDesk.AnyDesk",
    ];

    // Perfiles de fábrica. «Mi kit» es el de siempre; los demás se pueden editar y restablecer.
    private const string MyKit = "Mi kit";
    private static readonly Dictionary<string, string[]> Presets = new()
    {
        [MyKit] = DefaultKit,
        ["Gamer"] =
        [
            "Valve.Steam", "EpicGames.EpicGamesLauncher", "Blizzard.BattleNet", "Discord.Discord",
            "GOG.Galaxy", "Ubisoft.Connect", "ElectronicArts.EADesktop",
        ],
        ["Oficina"] =
        [
            "TheDocumentFoundation.LibreOffice", "Adobe.Acrobat.Reader.64-bit", "Google.Chrome", "7zip.7zip",
            "Zoom.Zoom", "Microsoft.Teams", "Notepad++.Notepad++", "AnyDesk.AnyDesk",
        ],
        ["Multimedia"] =
        [
            "VideoLAN.VLC", "OBSProject.OBSStudio", "Audacity.Audacity", "HandBrake.HandBrake",
            "GIMP.GIMP", "Inkscape.Inkscape", "ShareX.ShareX", "Spotify.Spotify",
        ],
        ["Desarrollo"] =
        [
            "Microsoft.VisualStudioCode", "Git.Git", "GitHub.cli", "GitHub.GitHubDesktop", "Python.Python.3.13",
            "OpenJS.NodeJS.LTS", "Microsoft.DotNet.SDK.10", "Docker.DockerDesktop", "Microsoft.WindowsTerminal",
            "Microsoft.PowerShell", "Postman.Postman",
        ],
    };

    /// <summary>Nombres de los perfiles, los de fábrica y los que haya guardado el usuario.</summary>
    public static IReadOnlyList<string> ProfileNames()
    {
        var names = new List<string>(Presets.Keys);
        try
        {
            if (File.Exists(ProfilesFile)
                && JsonSerializer.Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(ProfilesFile)) is { } saved)
            {
                names.AddRange(saved.Keys.Except(names));
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            // Sin el archivo, quedan los de fábrica.
        }
        return names;
    }

    /// <summary>Programas de un perfil, con los cambios que haya guardado el usuario.</summary>
    public static IReadOnlyList<string> ProfileIds(string name)
    {
        try
        {
            if (File.Exists(ProfilesFile)
                && JsonSerializer.Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(ProfilesFile)) is { } saved
                && saved.TryGetValue(name, out var ids))
            {
                return ids;
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            // Sin el archivo, quedan los de fábrica.
        }
        return name == MyKit && Read(KitFile) is { } mine ? mine : Presets.GetValueOrDefault(name) ?? [];
    }

    /// <summary>Perfil con el que se abrirá la pantalla (al continuar la preparación de un equipo).</summary>
    public static string? Requested { get; set; }

    private readonly PackageList _list = new();
    private readonly ComboBox _profiles = new() { Width = 200 };
    private Dictionary<string, List<string>> _all = [];
    private string _profile = MyKit;
    private readonly TextBox _newId = new() { PlaceholderText = "Id de winget, p. ej. Zoom.Zoom", Width = 320 };
    private readonly TextBlock _summary = Kit.Muted("");
    private List<string> _ids = [];
    private bool _busy;

    private static string KitFile => Path.Combine(ActivityLog.Folder, "kit.json");
    private static string ProfilesFile => Path.Combine(ActivityLog.Folder, "perfiles.json");
    private string SharedFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        _profile == MyKit ? "kit-jscdev.json" : $"kit-jscdev-{_profile.ToLowerInvariant()}.json");

    public KitPage() : base("Kit para PC nuevo", "Elige un perfil y instala sus programas de una vez.")
    {
        LoadProfiles();
        Actions.Children.Add(Kit.Button("Instalar seleccionados", InstallAsync, accent: true));
        foreach (var name in _all.Keys)
        {
            _profiles.Items.Add(name);
        }

        _profiles.SelectedItem = _profile;
        _profiles.SelectionChanged += async (_, _) =>
        {
            if (_profiles.SelectedItem is string name && name != _profile && !_busy)
            {
                _profile = name;
                _ids = _all[name];
                await LoadAsync();
            }
        };
        Body.Children.Add(Kit.Row(Kit.Muted("Perfil"), _profiles, Kit.Button("Restablecer perfil", ResetAsync)));
        Body.Children.Add(Kit.Row(_newId,
            Kit.Button("Añadir", AddAsync),
            Kit.Button("Quitar", RemoveAsync),
            Kit.Button("Exportar", ExportAsync),
            Kit.Button("Importar", ImportAsync)));
        Body.Children.Add(Kit.Muted("Exportar e Importar usan un archivo kit-jscdev*.json del Escritorio, para llevar el perfil a otro PC."));
        Body.Children.Add(Kit.ActionCard("RustDesk (control remoto)",
            "Alternativa libre a AnyDesk. No está en winget: descárgalo desde su página oficial.",
            Kit.Button("Abrir descarga", () => Shell.Open("https://github.com/rustdesk/rustdesk/releases/latest"))));
        Body.Children.Add(_summary);
        _list.Notify = (message, severity) => Notify(message, severity);
        Body.Children.Add(_list);
        _ = LoadAsync();
    }

    // Une los perfiles guardados con los de fábrica. El kit de versiones anteriores pasa a «Mi kit».
    private void LoadProfiles()
    {
        try
        {
            if (File.Exists(ProfilesFile))
            {
                _all = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(ProfilesFile)) ?? [];
            }
        }
        catch (JsonException)
        {
            _all = [];
        }

        foreach (var (name, ids) in Presets)
        {
            if (!_all.ContainsKey(name))
            {
                _all[name] = name == MyKit ? Read(KitFile) ?? [.. ids] : [.. ids];
            }
        }

        if (Requested is { } requested && _all.ContainsKey(requested))
        {
            _profile = requested;
        }
        _ids = _all[_profile];
    }

    private async Task ResetAsync()
    {
        if (_busy || !Presets.TryGetValue(_profile, out var original)
            || !await Kit.ConfirmAsync(this, "¿Restablecer el perfil?",
                $"«{_profile}» volverá a su lista original y perderás tus cambios en él.", "Restablecer"))
        {
            return;
        }

        _ids = [.. original];
        _all[_profile] = _ids;
        Save();
        await LoadAsync();
    }

    private static List<string>? Read(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<List<string>>(File.ReadAllText(path)) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void Save()
    {
        Directory.CreateDirectory(ActivityLog.Folder);
        _all[_profile] = _ids;
        File.WriteAllText(ProfilesFile, JsonSerializer.Serialize(_all));
    }

    private async Task LoadAsync()
    {
        _list.Reset();
        _summary.Text = "Consultando winget…";
        try
        {
            var apps = _ids.Count == 0 ? [] : await WingetService.GetByIdsAsync(_ids);
            _list.Reset();
            foreach (var id in _ids)
            {
                var app = apps.FirstOrDefault(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
                var detail = app is null ? "No encontrado en winget" : app.IsInstalled ? $"{id}  ·  ya instalado" : id;
                _list.Add(id, app?.Name ?? id, detail, app is { IsInstalled: false } ? app : null);
            }
            _summary.Text = $"{_ids.Count} programas en «{_profile}»";
        }
        catch (Exception ex)
        {
            _summary.Text = ex.Message;
        }
    }

    private async Task AddAsync()
    {
        var id = _newId.Text.Trim();
        if (_busy || id.Length == 0 || _ids.Contains(id, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }
        var found = await WingetService.GetByIdsAsync([id]);
        if (found.Count == 0)
        {
            Notify("No hay ningún programa con ese identificador. Búscalo en «Instalar y desinstalar».", InfoBarSeverity.Warning);
            return;
        }
        _ids.Add(found[0].Id);
        _newId.Text = "";
        Save();
        await LoadAsync();
    }

    private async Task RemoveAsync()
    {
        var id = _newId.Text.Trim();
        if (_busy || _ids.RemoveAll(i => i.Equals(id, StringComparison.OrdinalIgnoreCase)) == 0)
        {
            Notify("Escribe en la caja el identificador que quieres quitar.", InfoBarSeverity.Warning);
            return;
        }
        _newId.Text = "";
        Save();
        await LoadAsync();
    }

    private async Task ExportAsync()
    {
        if (File.Exists(SharedFile) &&
            !await Kit.ConfirmAsync(this, "¿Reemplazar el archivo?", SharedFile, "Reemplazar"))
        {
            return;
        }
        await File.WriteAllTextAsync(SharedFile, JsonSerializer.Serialize(_ids));
        Notify("Perfil exportado a " + SharedFile);
    }

    private async Task ImportAsync()
    {
        var ids = Read(SharedFile);
        if (ids is null)
        {
            Notify("No hay un archivo válido en " + SharedFile, InfoBarSeverity.Error);
            return;
        }
        if (_busy || !await Kit.ConfirmAsync(this, $"¿Reemplazar «{_profile}»?", string.Join('\n', ids), "Importar"))
        {
            return;
        }
        _ids = ids;
        Save();
        await LoadAsync();
    }

    private async Task InstallAsync()
    {
        if (_busy)
        {
            return;
        }
        _busy = true;
        try
        {
            await _list.RunSelectedAsync("Instalar",
                "Al continuar aceptas sus acuerdos de licencia. Windows puede pedir permisos.", WingetService.InstallAsync);
        }
        finally
        {
            _busy = false;
        }
    }
}
