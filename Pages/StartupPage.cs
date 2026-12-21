using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Win32;

namespace AsistenteWindows.Pages;

/// <summary>
/// Activa o desactiva programas de inicio igual que el Administrador de tareas:
/// no borra nada, solo marca la entrada en StartupApproved.
/// </summary>
public sealed partial class StartupPage : ModulePage
{
    private const string Run = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string Run32 = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
    private const string Approved = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    private sealed record Entry(string Name, string Command, bool Machine, string ApprovedKey);

    public StartupPage() : base("Programas de inicio", "Desactivar no desinstala nada y se puede revertir.")
    {
        Actions.Children.Add(Kit.Button("Volver a leer", Load));
        Load();
    }

    private static IEnumerable<Entry> Entries()
    {
        foreach (var (machine, path, approved) in new[]
        {
            (false, Run, "Run"), (true, Run, "Run"), (true, Run32, "Run32"),
        })
        {
            using var key = (machine ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(path);
            foreach (var name in key?.GetValueNames() ?? [])
            {
                if (name.Length > 0)
                {
                    yield return new Entry(name, key!.GetValue(name)?.ToString() ?? "", machine, approved);
                }
            }
        }

        foreach (var (machine, folder) in new[]
        {
            (false, Environment.SpecialFolder.Startup), (true, Environment.SpecialFolder.CommonStartup),
        })
        {
            var path = Environment.GetFolderPath(folder);
            foreach (var file in Directory.Exists(path) ? Directory.GetFiles(path) : [])
            {
                if (!Path.GetFileName(file).Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
                {
                    yield return new Entry(Path.GetFileName(file), file, machine, "StartupFolder");
                }
            }
        }
    }

    private static bool IsStartupEnabled(Entry entry)
    {
        using var key = (entry.Machine ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(Approved + entry.ApprovedKey);
        // Primer byte par = activado; impar = desactivado. Sin valor = activado.
        return key?.GetValue(entry.Name) is not byte[] { Length: > 0 } data || data[0] % 2 == 0;
    }

    /// <summary>Archivo del que sacar el icono: el programa que se ejecuta al arrancar.</summary>
    private static string? IconPath(Entry entry)
    {
        try
        {
            if (entry.ApprovedKey == "StartupFolder")
            {
                return entry.Command.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)
                    ? AppIconFinder.ShortcutTarget(entry.Command)
                    : entry.Command;
            }

            // La línea puede venir como "C:\ruta\app.exe" --opciones, o sin comillas.
            var command = Environment.ExpandEnvironmentVariables(entry.Command).Trim();
            var end = command.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            var path = command.StartsWith('"') ? command.Split('"')[1]
                : end > 0 ? command[..(end + 4)] : command;

            // Apps como Discord arrancan con Update.exe: el icono está en la carpeta de la versión.
            var real = System.Text.RegularExpressions.Regex.Match(command, "--processStart\\s+\"?([^\"\\s]+\\.exe)");
            if (real.Success)
            {
                var found = Directory.GetDirectories(Path.GetDirectoryName(path)!, "app-*")
                    .OrderByDescending(Directory.GetLastWriteTime)
                    .Select(folder => Path.Combine(folder, real.Groups[1].Value))
                    .FirstOrDefault(File.Exists);
                path = found ?? path;
            }

            // rundll32 es solo un lanzador: su icono no dice nada del programa.
            return File.Exists(path) && !path.EndsWith("rundll32.exe", StringComparison.OrdinalIgnoreCase) ? path : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Muestra un símbolo genérico y lo cambia por el icono real cuando lo encuentra.</summary>
    private static Grid IconFor(Entry entry)
    {
        var holder = new Grid { Width = 32, Height = 32, VerticalAlignment = VerticalAlignment.Center };
        holder.Children.Add(new FontIcon { Glyph = "\uE71D", FontSize = 22, Foreground = Kit.Brush("MutedBrush") });
        _ = LoadIconAsync();
        return holder;

        async Task LoadIconAsync()
        {
            if (IconPath(entry) is string path && await AppIconFinder.LoadAsync(path) is { } source)
            {
                holder.Children.Clear();
                holder.Children.Add(new Image { Source = source });
            }
        }
    }

    private void Load()
    {
        Body.Children.Clear();
        foreach (var entry in Entries().OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var toggle = new ToggleSwitch { IsOn = IsStartupEnabled(entry), OnContent = "Activado", OffContent = "Desactivado", MinWidth = 0 };
            var reverting = false;
            toggle.Toggled += async (_, _) =>
            {
                if (reverting)
                {
                    return;
                }
                if (!await SetAsync(entry, toggle.IsOn))
                {
                    reverting = true;
                    toggle.IsOn = !toggle.IsOn;
                    reverting = false;
                }
            };
            var scope = entry.Machine ? "Todos los usuarios (pide administrador)" : "Solo tu usuario";
            Body.Children.Add(Kit.ActionCard(IconFor(entry), entry.Name, $"{scope}\n{entry.Command}", toggle));
        }

        if (Body.Children.Count == 0)
        {
            Body.Children.Add(Kit.Muted("No hay programas de inicio en el Registro ni en la carpeta Inicio."));
        }
    }

    private async Task<bool> SetAsync(Entry entry, bool enabled)
    {
        var data = new byte[12];
        data[0] = (byte)(enabled ? 2 : 3);
        try
        {
            if (!entry.Machine)
            {
                using var key = Registry.CurrentUser.CreateSubKey(Approved + entry.ApprovedKey);
                key.SetValue(entry.Name, data, RegistryValueKind.Binary);
            }
            else
            {
                // Los nombres vienen del Registro: se pasan como argumentos, nunca por una consola.
                var start = new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "reg.exe"))
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden,
                };
                foreach (var argument in new[] { "add", @"HKLM\" + Approved + entry.ApprovedKey, "/v", entry.Name,
                             "/t", "REG_BINARY", "/d", Convert.ToHexString(data), "/f", "/reg:64" })
                {
                    start.ArgumentList.Add(argument);
                }
                using var process = System.Diagnostics.Process.Start(start)!;
                await process.WaitForExitAsync();
                if (process.ExitCode != 0)
                {
                    return false;
                }
            }
            ActivityLog.Write($"Inicio: {entry.Name} {(enabled ? "activado" : "desactivado")}");
            return true;
        }
        catch (Exception ex)
        {
            Notify("No se pudo cambiar: " + ex.Message, InfoBarSeverity.Error);
            return false;
        }
    }
}
