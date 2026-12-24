using System.Text;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Copia lo importante del usuario a otro disco antes de formatear o cambiar de equipo.</summary>
public sealed partial class BackupPage : ModulePage
{
    private sealed record Item(string Title, string Detail, bool Default, Func<string, StringBuilder, Task> Run);

    private readonly List<(Item Item, CheckBox Box)> _items = [];
    private readonly ComboBox _drives = new() { Width = 360 };
    private readonly StackPanel _log = new() { Spacing = 4 };
    private bool _busy;

    private static string Profile => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    public BackupPage() : base("Respaldo rápido", "Copia tus archivos y ajustes a otro disco antes de formatear.")
    {
        Actions.Children.Add(Kit.Button("Hacer el respaldo", RunAsync, accent: true));

        Body.Children.Add(Kit.Muted("Elige a dónde copiar. Lo ideal es un disco externo o un pendrive, no el mismo disco del sistema."));
        Body.Children.Add(Kit.Row(Kit.Muted("Destino"), _drives, Kit.Button("Actualizar discos", () => { LoadDrives(); })));

        Item[] items =
        [
            Folder("Documentos", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), true),
            Folder("Escritorio", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), true),
            Folder("Imágenes", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), true),
            Folder("Descargas", Path.Combine(Profile, "Downloads"), false),
            Folder("Música", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), false),
            Folder("Vídeos", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), false),
            new("Favoritos de Chrome y Edge", "Los marcadores del perfil principal de cada navegador.", true, BookmarksAsync),
            new("Firmas de correo", "Las firmas de Outlook de este usuario.", true, (dest, log) =>
            {
                log.Append($"{ProfileBackup.BackupSignatures(dest)} archivo(s)");
                return Task.CompletedTask;
            }),
            new("Unidades e impresoras de red", "Qué carpetas e impresoras compartidas tiene conectadas. No guarda contraseñas.", true, async (dest, log) =>
            {
                var (printers, drives) = await ProfileBackup.BackupResourcesAsync(dest);
                log.Append($"{printers} impresora(s), {drives} unidad(es)");
            }),
            new("Claves Wi-Fi", "Exporta las redes guardadas con su clave en texto claro. Guarda el respaldo en un lugar seguro.", false, WifiAsync),
            new("Lista de programas (winget)", "Un archivo para volver a instalar los programas con «winget import».", true, WingetAsync),
        ];

        foreach (var item in items)
        {
            var box = new CheckBox { IsChecked = item.Default, Content = Kit.Stack(0, Kit.Text(item.Title, 14, bold: true), Kit.Muted(item.Detail)) };
            _items.Add((item, box));
            Body.Children.Add(Kit.Card(box));
        }

        Body.Children.Add(Kit.Card(Kit.Stack(10, Kit.Text("Traer a este equipo", 15, bold: true),
            Kit.Muted("Restaura favoritos, firmas, unidades e impresoras desde un respaldo hecho con esta app."),
            Kit.Row(_backups, Kit.Button("Restaurar respaldo", RestoreAsync)))));
        Body.Children.Add(_log);
        LoadDrives();
    }

    private readonly ComboBox _backups = new() { Width = 420, PlaceholderText = "No hay respaldos en los discos" };

    private async Task RestoreAsync()
    {
        if (_busy || _backups.SelectedItem is not string backup)
        {
            Notify("Conecta el disco con el respaldo y pulsa «Actualizar discos».", InfoBarSeverity.Warning);
            return;
        }
        if (!await Kit.ConfirmAsync(this, "¿Restaurar este respaldo?",
                $"{backup}{Environment.NewLine}{Environment.NewLine}Los favoritos de Chrome y Edge se reemplazan (se guarda una copia). Las firmas, unidades e impresoras solo se agregan. Cierra los navegadores antes.", "Restaurar"))
        {
            return;
        }

        _busy = true;
        _log.Children.Clear();
        try
        {
            (string Title, Func<Task<string>> Run)[] steps =
            [
                ("Favoritos", () => Task.FromResult(ProfileBackup.RestoreBookmarks(backup))),
                ("Firmas", () => Task.FromResult(ProfileBackup.RestoreSignatures(backup))),
                ("Unidades e impresoras", () => ProfileBackup.RestoreResourcesAsync(backup)),
            ];
            foreach (var (title, run) in steps)
            {
                try
                {
                    _log.Children.Add(Kit.Muted($"{title}: {await run()}"));
                }
                catch (Exception ex)
                {
                    _log.Children.Add(Kit.Muted($"{title}: error, {ex.Message}"));
                }
            }
            ActivityLog.Write("Respaldo restaurado desde " + backup);
        }
        finally
        {
            _busy = false;
        }
    }

    private static Item Folder(string title, string path, bool isDefault)
        => new(title, path, isDefault, (dest, log) => CopyFolderAsync(title, path, dest, log));

    private void LoadDrives()
    {
        _drives.Items.Clear();
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable or DriveType.Network))
        {
            var kind = drive.DriveType == DriveType.Removable ? "USB" : drive.DriveType == DriveType.Network ? "Red" : "Disco";
            var system = string.Equals(drive.Name, Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase);
            _drives.Items.Add(new ComboBoxItem
            {
                Tag = drive.Name,
                Content = $"{drive.Name}  {kind}  {drive.VolumeLabel}  ·  {drive.AvailableFreeSpace / 1073741824.0:N0} GB libres" + (system ? "  (sistema)" : ""),
            });
        }

        // Se prefiere el primer disco extraíble o, si no hay, el primero que no sea el del sistema.
        var preferred = _drives.Items.OfType<ComboBoxItem>().FirstOrDefault(i => ((string)i.Tag) is { } d
            && new DriveInfo(d).DriveType == DriveType.Removable)
            ?? _drives.Items.OfType<ComboBoxItem>().FirstOrDefault(i => !((string)i.Content).EndsWith("(sistema)"))
            ?? _drives.Items.OfType<ComboBoxItem>().FirstOrDefault();
        _drives.SelectedItem = preferred;

        _backups.Items.Clear();
        foreach (var backup in ProfileBackup.Find(_drives.Items.OfType<ComboBoxItem>().Select(i => (string)i.Tag)))
        {
            _backups.Items.Add(backup);
        }
        _backups.SelectedIndex = _backups.Items.Count > 0 ? 0 : -1;
    }

    private async Task RunAsync()
    {
        if (_busy || _drives.SelectedItem is not ComboBoxItem { Tag: string root })
        {
            Notify("Conecta un disco o pendrive, pulsa «Actualizar discos» y elige el destino.", InfoBarSeverity.Warning);
            return;
        }

        var chosen = _items.Where(i => i.Box.IsChecked == true).Select(i => i.Item).ToList();
        if (chosen.Count == 0)
        {
            return;
        }

        var dest = Path.Combine(root, $"Respaldo-{Environment.MachineName}-{DateTime.Now:yyyyMMdd-HHmm}");
        if (!await Kit.ConfirmAsync(this, "¿Hacer el respaldo?", $"Se copiará a:\n{dest}\n\n{chosen.Count} elemento(s). Puede tardar bastante si hay muchos archivos.", "Copiar"))
        {
            return;
        }

        _busy = true;
        _log.Children.Clear();
        try
        {
            Directory.CreateDirectory(dest);
            foreach (var item in chosen)
            {
                var line = new StringBuilder();
                var ring = new ProgressRing { IsActive = true, Width = 16, Height = 16 };
                var status = Kit.Muted(item.Title + "…");
                _log.Children.Add(Kit.Row(ring, status));
                try
                {
                    await item.Run(dest, line);
                    status.Text = $"{item.Title}: {(line.Length > 0 ? line.ToString().Trim() : "listo")}";
                }
                catch (Exception ex)
                {
                    status.Text = $"{item.Title}: error, {ex.Message}";
                }

                ring.IsActive = false;
                ring.Visibility = Visibility.Collapsed;
            }

            ActivityLog.Write("Respaldo hecho en " + dest);
            _log.Children.Add(Kit.Text("Respaldo terminado en " + dest, 14, "OkBrush", bold: true));
            _log.Children.Add(Kit.Row(Kit.Button("Abrir carpeta", () => Shell.Open("explorer.exe", $"\"{dest}\""))));
        }
        finally
        {
            _busy = false;
        }
    }

    private static async Task CopyFolderAsync(string title, string source, string dest, StringBuilder log)
    {
        if (!Directory.Exists(source))
        {
            log.Append("no existe en este equipo");
            return;
        }

        var target = Path.Combine(dest, title);
        // Evita copiar el respaldo dentro de sí mismo si el destino cae dentro de la carpeta de origen.
        if (Path.GetFullPath(target).StartsWith(Path.GetFullPath(source).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
        {
            log.Append("omitido: el destino está dentro de la carpeta de origen");
            return;
        }

        var (code, _) = await Shell.RunAsync(Path.Combine(Environment.SystemDirectory, "robocopy.exe"),
            source, target, "/E", "/R:1", "/W:1", "/XJ", "/MT:8", "/NFL", "/NDL", "/NP", "/NJH", "/NJS");
        // Robocopy usa códigos de 0 a 7 para "correcto" (con o sin archivos copiados).
        log.Append(code < 8 ? "copiado" : $"terminó con avisos (código {code}); algún archivo pudo no copiarse");
    }

    private static Task BookmarksAsync(string dest, StringBuilder log)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var count = 0;
        foreach (var (name, path) in new[]
                 {
                     ("Chrome", Path.Combine(local, @"Google\Chrome\User Data\Default\Bookmarks")),
                     ("Edge", Path.Combine(local, @"Microsoft\Edge\User Data\Default\Bookmarks")),
                 })
        {
            if (File.Exists(path))
            {
                var folder = Directory.CreateDirectory(Path.Combine(dest, "Favoritos"));
                File.Copy(path, Path.Combine(folder.FullName, $"Bookmarks-{name}"), overwrite: true);
                count++;
            }
        }

        log.Append(count == 0 ? "no se encontraron" : $"{count} navegador(es)");
        return Task.CompletedTask;
    }

    private static async Task WifiAsync(string dest, StringBuilder log)
    {
        var folder = Directory.CreateDirectory(Path.Combine(dest, "WiFi")).FullName;
        await Shell.RunAsync(Path.Combine(Environment.SystemDirectory, "netsh.exe"),
            "wlan", "export", "profile", "folder=" + folder, "key=clear");
        log.Append($"{Directory.GetFiles(folder, "*.xml").Length} red(es)");
    }

    private static async Task WingetAsync(string dest, StringBuilder log)
    {
        var (code, output) = await Shell.RunAsync("winget.exe", "export", "-o", Path.Combine(dest, "programas-winget.json"),
            "--accept-source-agreements", "--disable-interactivity");
        log.Append(code == 0 ? "exportada" : "winget avisó: " + output.Split('\n').LastOrDefault(l => l.Trim().Length > 0)?.Trim());
    }
}
