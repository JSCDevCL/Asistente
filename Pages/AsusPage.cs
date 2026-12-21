using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Accesos, estado y soporte para equipos ASUS. Los ajustes se hacen en las apps oficiales.</summary>
public sealed partial class AsusPage : ModulePage
{
    // Solo consulta: apps del menú Inicio y servicios cuyo nombre es de ASUS.
    private const string Script = """
        $marca = '\b(ASUS|MyASUS|ROG|Armoury|AURA|GameFirst|DisplayWidget|Wattage|DriverHub)\b'
        $apps = Get-StartApps | Where-Object { $_.Name -match $marca -and $_.Name -notmatch '^(Uninstall|Desinstalar|Edit )' -and $_.AppID -notmatch '\.(ini|txt|pdf|chm|url)$' } |
          Sort-Object Name | ForEach-Object { @{ name = $_.Name; id = $_.AppID } }
        $servicios = Get-CimInstance Win32_Service | Where-Object { $_.DisplayName -match '\b(ASUS|ROG|Armoury|AURA)\b' } |
          Sort-Object DisplayName | ForEach-Object { @{ name = $_.Name; title = $_.DisplayName; running = ($_.State -eq 'Running') } }
        $bios = Get-CimInstance Win32_BIOS
        $placa = Get-CimInstance Win32_BaseBoard
        $cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
        $gpu = (Get-CimInstance Win32_VideoController | Where-Object { $_.Name -notmatch 'Basic|Remote|Virtual' } | ForEach-Object { $_.Name }) -join ', '
        $ram = [math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory / 1GB)
        try { $seguro = if (Confirm-SecureBootUEFI) { 'Activado' } else { 'Desactivado' } } catch { $seguro = '' }
        try { $tpm = Get-CimInstance -ErrorAction Stop -Namespace 'root\cimv2\Security\MicrosoftTpm' Win32_Tpm; $tpmTexto = if ($tpm.IsEnabled_InitialValue) { "Activo (v$(($tpm.SpecVersion -split ',')[0]))" } else { 'Desactivado' } } catch { $tpmTexto = '' }
        @{ apps = @($apps); services = @($servicios)
           systemSerial = "$($bios.SerialNumber)"; boardSerial = "$($placa.SerialNumber)"
           biosMaker = "$($bios.Manufacturer)"; biosVersion = "$($bios.SMBIOSBIOSVersion)"
           biosDate = if ($bios.ReleaseDate) { $bios.ReleaseDate.ToString('dd-MM-yyyy') } else { '' }
           cpu = "$($cpu.Name)".Trim(); ram = "$ram GB"; gpu = $gpu; secureBoot = $seguro; tpm = $tpmTexto
           boardVersion = "$($placa.Version)" }
        """;

    public AsusPage() : base("Equipo ASUS", "Las herramientas de ASUS instaladas en este equipo.")
    {
        Actions.Children.Add(Kit.Button("Volver a leer", LoadAsync));
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        Busy("Buscando las herramientas de ASUS…");
        try
        {
            var data = await Shell.QueryAsync(Script);
            Body.Children.Clear();
            var (serialLabel, serial) = Serial(data);
            AddSummary(serialLabel, serial, data);
            AddApps(data.GetProperty("apps"));
            AddServices(data.GetProperty("services"));
            AddSupport(serial);
        }
        catch (Exception ex)
        {
            Body.Children.Clear();
            Body.Children.Add(Kit.Text("No se pudo leer la información de ASUS: " + ex.Message));
        }
    }

    private void Section(string title)
    {
        var text = Kit.Text(title, 18, bold: true);
        text.Margin = new Thickness(0, 12, 0, 0);
        Body.Children.Add(text);
    }

    // El del equipo si existe (portátiles y equipos de marca); en los PC armados, el de la placa.
    private static (string Label, string Value) Serial(JsonElement data)
    {
        var system = Clean(data.GetProperty("systemSerial").GetString());
        return system.Length > 0
            ? ("N.º de serie", system)
            : ("Serie de placa", Clean(data.GetProperty("boardSerial").GetString()));
    }

    // Descarta los textos de relleno que dejan algunos fabricantes.
    private static string Clean(string? serial)
    {
        var value = (serial ?? "").Trim();
        return Regex.IsMatch(value, @"^$|^0+$|System Serial Number|Default string|O\.E\.M|Not Applicable|^None$",
            RegexOptions.IgnoreCase) ? "" : value;
    }

    private static string Text(JsonElement data, string name) => data.GetProperty(name).GetString()?.Trim() ?? "";

    private void AddSummary(string serialLabel, string serial, JsonElement data)
    {
        // La versión se muestra tal como la usa ASUS en su página de descargas (p. ej. 1234).
        var biosVersion = Text(data, "biosVersion") is { Length: > 0 } v ? v : Vendor.BiosVersion;
        var biosDate = Text(data, "biosDate") is { Length: > 0 } d ? d : Vendor.BiosDate;
        var rows = new[]
        {
            ("Placa base", Vendor.Board),
            ("Modelo", Vendor.Model),
            ("Versión BIOS", biosVersion),
            ("Fecha BIOS", biosDate),
            ("Fabricante BIOS", Text(data, "biosMaker")),
            ("Procesador", Text(data, "cpu")),
            ("Memoria RAM", Text(data, "ram")),
            ("Gráficos", Text(data, "gpu")),
            ("Arranque seguro", Text(data, "secureBoot")),
            ("TPM", Text(data, "tpm")),
            (serialLabel, serial),
        };
        Body.Children.Add(Kit.Card(Kit.Stack(6, [.. rows.Where(r => r.Item2.Length > 0).Select(r =>
        {
            var value = Kit.Text(r.Item2);
            value.IsTextSelectionEnabled = true;
            var label = Kit.Muted(r.Item1);
            label.Width = 130;
            var row = Kit.Row(label, value);
            if (r.Item1 == serialLabel)
            {
                row.Children.Add(CopyButton(serial));
            }

            return (UIElement)row;
        })])));
    }

    private static Button CopyButton(string text)
    {
        var button = new Button { Content = "Copiar", Padding = new Thickness(10, 2, 10, 3), FontSize = 12 };
        button.Click += (_, _) =>
        {
            var package = new Windows.ApplicationModel.DataTransfer.DataPackage();
            package.SetText(text);
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
            button.Content = "Copiado";
        };
        return button;
    }

    private void AddApps(JsonElement apps)
    {
        Section("Aplicaciones");
        if (apps.GetArrayLength() == 0)
        {
            Body.Children.Add(Kit.Muted("No hay herramientas de ASUS instaladas. Puedes obtenerlas en la página de soporte."));
        }

        foreach (var app in apps.EnumerateArray())
        {
            var name = app.GetProperty("name").GetString()!;
            var id = app.GetProperty("id").GetString()!;
            Body.Children.Add(Kit.ActionCard(IconFor(id), name, "Abrir la herramienta oficial",
                Kit.Button("Abrir", () => Shell.Open("explorer.exe", $"\"shell:AppsFolder\\{id}\""))));
        }
    }

    private void AddServices(JsonElement services)
    {
        if (services.GetArrayLength() == 0)
        {
            return;
        }

        Section("Servicios");
        Body.Children.Add(Kit.Muted("Si fallan las luces o los ventiladores, reinicia su servicio. Los de actualización suelen estar detenidos."));
        foreach (var service in services.EnumerateArray())
        {
            var name = service.GetProperty("name").GetString()!;
            var title = service.GetProperty("title").GetString()!;
            var running = service.GetProperty("running").GetBoolean();
            var dot = new FontIcon
            {
                Glyph = running ? "\uE73E" : "\uE769",
                FontSize = 18,
                Width = 32,
                Foreground = Kit.Brush(running ? "OkBrush" : "MutedBrush"),
            };
            var verb = running ? "Reiniciar" : "Iniciar";
            Body.Children.Add(Kit.ActionCard(dot, title, running ? "En ejecución" : "Detenido",
                Kit.Button(verb, () => RestartAsync(name, title, running))));
        }
    }

    private async Task RestartAsync(string name, string title, bool running)
    {
        // El nombre va a una consola de administrador: solo se aceptan caracteres normales.
        if (!Regex.IsMatch(name, @"^[\w .\-]+$"))
        {
            Notify("El nombre del servicio tiene caracteres no admitidos.", InfoBarSeverity.Error);
            return;
        }

        var verb = running ? "Reiniciar" : "Iniciar";
        if (await Kit.ConfirmAsync(this, $"¿{verb} el servicio?", $"{title}\n\nPide permisos de administrador.", verb))
        {
            Shell.RunAsAdmin(running ? $"net stop \"{name}\" & net start \"{name}\"" : $"net start \"{name}\"");
        }
    }

    private void AddSupport(string serial)
    {
        Section("Soporte");
        Body.Children.Add(Kit.ActionCard("Consultar garantía",
            serial.Length > 0
                ? "Copia el número de serie de arriba y pégalo en la página de ASUS."
                : "Necesitarás el número de serie de la etiqueta del producto o de su caja.",
            Kit.Button("Abrir web", () => Shell.Open("https://asus.com/us/support/Warranty-Status-Inquiry"))));
        var model = Vendor.Board.Length > 0 ? Vendor.Board : Vendor.Model;
        Body.Children.Add(Kit.ActionCard("Controladores y BIOS", "Abre la búsqueda de soporte de ASUS para " + model,
            Kit.Button("Abrir web", () => Shell.Open(
                "https://www.asus.com/searchresult?searchType=support&searchKey=" + Uri.EscapeDataString(model)))));
        Body.Children.Add(Kit.ActionCard("Detectar en ASUS",
            "El centro de descargas puede detectar tu producto. Pide permiso para leer la serie y usa el agente de soporte de ASUS.",
            Kit.Button("Abrir web", () => Shell.Open("https://www.asus.com/support/download-center/"))));
        Body.Children.Add(Kit.ActionCard("Reiniciar en la BIOS", "Reinicia el equipo y entra directo a la configuración.",
            Kit.Button("Reiniciar", async () =>
            {
                if (await Kit.ConfirmAsync(this, "¿Reiniciar ahora?",
                        "Guarda tu trabajo: el equipo se reiniciará de inmediato y entrará en la BIOS.", "Reiniciar"))
                {
                    Shell.RunAsAdmin("shutdown /r /fw /t 0");
                }
            })));
    }

    /// <summary>Icono de una entrada del menú Inicio, según el tipo de identificador.</summary>
    private static Grid IconFor(string appId)
    {
        var holder = new Grid { Width = 32, Height = 32, VerticalAlignment = VerticalAlignment.Center };
        holder.Children.Add(new FontIcon { Glyph = "\uE71D", FontSize = 22, Foreground = Kit.Brush("MutedBrush") });
        _ = LoadAsync();
        return holder;

        async Task LoadAsync()
        {
            try
            {
                if (IconPath(appId) is string path && await AppIconFinder.LoadAsync(path) is { } source)
                {
                    holder.Children.Clear();
                    holder.Children.Add(new Image { Source = source });
                }
            }
            catch (Exception)
            {
                // Sin icono se queda el símbolo genérico.
            }
        }
    }

    private static string? IconPath(string appId)
    {
        // App de la Store: "Familia!App".
        if (appId.Contains('!'))
        {
            var logo = new Windows.Management.Deployment.PackageManager()
                .FindPackagesForUser("", appId.Split('!')[0]).FirstOrDefault()?.Logo;
            return logo is { IsFile: true } ? logo.LocalPath : null;
        }

        // Programa de escritorio: "{carpeta conocida}\ruta\programa.exe".
        var match = Regex.Match(appId, @"^\{([0-9A-Fa-f\-]{36})\}\\(.+\.exe)$");
        if (!match.Success)
        {
            return File.Exists(appId) ? appId : null;
        }

        Marshal.ThrowExceptionForHR(SHGetKnownFolderPath(new Guid(match.Groups[1].Value), 0, IntPtr.Zero, out var pointer));
        var folder = Marshal.PtrToStringUni(pointer)!;
        Marshal.FreeCoTaskMem(pointer);
        var path = Path.Combine(folder, match.Groups[2].Value);
        return File.Exists(path) ? path : null;
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(in Guid folder, uint flags, IntPtr token, out IntPtr path);
}
