using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Xml.Linq;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

public sealed partial class NetworkPage : ModulePage
{
    private readonly StackPanel _results = new() { Spacing = 6 };
    private readonly StackPanel _wifi = new() { Spacing = 8 };
    private readonly StackPanel _speed = new() { Spacing = 6 };
    private readonly Button _startSpeed;
    private readonly Button _cancelSpeed;
    private CancellationTokenSource? _speedToken;

    private static string Netsh => Path.Combine(Environment.SystemDirectory, "netsh.exe");

    public NetworkPage() : base("Diagnóstico de red", "Comprueba la conexión y corrige los fallos más comunes.")
    {
        Body.Children.Add(Kit.Card(Kit.Stack(10,
            Kit.Row(Kit.Button("Probar conexión", TestAsync, accent: true)), _results)));

        _cancelSpeed = Kit.Button("Cancelar", () => _speedToken?.Cancel());
        _cancelSpeed.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
        _startSpeed = Kit.Button("Medir velocidad", SpeedAsync, accent: true);
        Body.Children.Add(Kit.Card(Kit.Stack(10,
            Kit.Text("Velocidad de Internet", 15, bold: true),
            Kit.Muted("Mide contra speed.cloudflare.com, que verá tu dirección IP. En conexiones rápidas puede gastar cientos de MB: evítalo con datos móviles."),
            Kit.Row(_startSpeed, _cancelSpeed), _speed)));

        Body.Children.Add(Kit.ActionCard("Limpiar caché DNS", "Cuando una web no abre o apunta a una dirección antigua.",
            Kit.Button("Limpiar", FlushDnsAsync)));
        Body.Children.Add(Kit.ActionCard("Renovar la dirección IP", "La red se corta unos segundos. Pide administrador.",
            Kit.Button("Renovar", () => AdminAsync("Renovar la dirección IP", "La conexión se cortará unos segundos, incluidas las sesiones remotas.", "ipconfig /release & ipconfig /renew"))));
        Body.Children.Add(Kit.ActionCard("Restablecer la red", "Reinicia Winsock y TCP/IP. Último recurso: exige reiniciar.",
            Kit.Button("Restablecer", () => AdminAsync("Restablecer la red", "Se pierden ajustes de red personalizados y habrá que reiniciar el equipo.", "netsh winsock reset & netsh int ip reset"))));

        Body.Children.Add(Kit.Card(Kit.Stack(10,
            Kit.Text("Redes Wi-Fi guardadas", 15, bold: true),
            Kit.Muted("La clave solo se muestra al pedirla y no se guarda en el registro."),
            Kit.Row(Kit.Button("Ver redes guardadas", LoadWifiAsync)), _wifi)));
    }

    private async Task SpeedAsync()
    {
        using var source = new CancellationTokenSource();
        _speedToken = source;
        _cancelSpeed.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
        _speed.Children.Clear();
        var latency = Kit.Text("Latencia: midiendo…");
        var download = Kit.Text("Bajada: en espera");
        var upload = Kit.Text("Subida: en espera");
        foreach (var line in new[] { latency, download, upload })
        {
            _speed.Children.Add(line);
        }

        try
        {
            var milliseconds = await SpeedTest.LatencyAsync(source.Token);
            latency.Text = $"Latencia: {milliseconds:N0} ms";
            var down = await SpeedTest.DownloadAsync(v => download.Text = $"Bajada: {v:N1} Mbps…", source.Token);
            download.Text = $"Bajada: {down:N1} Mbps";
            var up = await SpeedTest.UploadAsync(v => upload.Text = $"Subida: {v:N1} Mbps…", source.Token);
            upload.Text = $"Subida: {up:N1} Mbps";
            ActivityLog.Write($"Prueba de velocidad: bajada {down:N1} Mbps, subida {up:N1} Mbps, latencia {milliseconds:N0} ms");
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested)
        {
            _speed.Children.Add(Kit.Muted("Prueba cancelada."));
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException)
        {
            _speed.Children.Add(Kit.Text("No se pudo medir: " + ex.Message));
        }
        finally
        {
            _speedToken = null;
            _cancelSpeed.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
        }
    }

    private void Result(bool ok, string text)
    {
        var icon = new FontIcon { Glyph = ok ? "\uE73E" : "\uE711", FontSize = 14, Foreground = Kit.Brush(ok ? "OkBrush" : "WarnBrush") };
        _results.Children.Add(Kit.Row(icon, Kit.Text(text)));
    }

    private async Task TestAsync()
    {
        _results.Children.Clear();

        var adapter = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .Select(n => (n.Name, Properties: n.GetIPProperties()))
            .FirstOrDefault(n => n.Properties.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork));
        if (adapter.Properties is null)
        {
            Result(false, "No hay ninguna conexión con puerta de enlace. Revisa el cable o el Wi-Fi.");
            return;
        }

        var ip = adapter.Properties.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address;
        var gateway = adapter.Properties.GatewayAddresses.First(g => g.Address.AddressFamily == AddressFamily.InterNetwork).Address;
        Result(true, $"Adaptador «{adapter.Name}», IP {ip}");
        Result(true, "Servidores DNS: " + string.Join(", ", adapter.Properties.DnsAddresses));

        await PingAsync(gateway.ToString(), "Puerta de enlace");
        await PingAsync("1.1.1.1", "Internet (sin DNS)");

        try
        {
            var addresses = await System.Net.Dns.GetHostAddressesAsync("www.microsoft.com");
            Result(addresses.Length > 0, "Resolución de nombres (DNS) correcta");
        }
        catch (SocketException)
        {
            Result(false, "El DNS no resuelve nombres. Prueba a limpiar la caché o cambiar de servidor DNS.");
        }
        ActivityLog.Write("Prueba de conexión ejecutada");
    }

    private async Task PingAsync(string address, string label)
    {
        using var ping = new Ping();
        try
        {
            var reply = await ping.SendPingAsync(address, 3000);
            var ok = reply.Status == IPStatus.Success;
            Result(ok, ok ? $"{label} {address}: {reply.RoundtripTime} ms" : $"{label} {address}: sin respuesta ({reply.Status})");
        }
        catch (PingException)
        {
            Result(false, $"{label} {address}: no se pudo enviar el ping");
        }
    }

    private async Task FlushDnsAsync()
    {
        var (code, output) = await Shell.RunAsync(Path.Combine(Environment.SystemDirectory, "ipconfig.exe"), "/flushdns");
        ActivityLog.Write($"Limpiar caché DNS (código {code})");
        Notify(code == 0 ? "Caché DNS limpiada." : "No se pudo limpiar: " + output.Trim(), code == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Error);
    }

    private async Task AdminAsync(string title, string warning, string command)
    {
        if (await Kit.ConfirmAsync(this, title + "?", warning, "Continuar"))
        {
            Shell.RunAsAdmin(command);
        }
    }

    private async Task LoadWifiAsync()
    {
        _wifi.Children.Clear();
        // Se exporta a una carpeta temporal (sin claves) para no depender del idioma de netsh.
        var names = await ExportProfilesAsync(clearKeys: false, name: null);
        if (names.Count == 0)
        {
            _wifi.Children.Add(Kit.Muted("No hay redes guardadas o este equipo no tiene Wi-Fi."));
            return;
        }

        foreach (var (name, _) in names.OrderBy(n => n.Name))
        {
            _wifi.Children.Add(Kit.ActionCard(name, "Red guardada",
                Kit.Button("Mostrar clave", async () =>
                {
                    var profile = (await ExportProfilesAsync(clearKeys: true, name)).FirstOrDefault();
                    ActivityLog.Write("Se consultó la clave Wi-Fi de " + name);
                    await Kit.MessageAsync(this, name,
                        profile.Key ?? "No hay clave visible: la red es abierta, corporativa o requiere administrador.");
                }),
                Kit.Button("Código QR", () => ShowQrAsync(name))));
        }
    }

    // Formato estándar de los móviles: WIFI:T:WPA;S:nombre;P:clave;;  (los símbolos ; , : " \ se escapan con \)
    private async Task ShowQrAsync(string name)
    {
        var profile = (await ExportProfilesAsync(clearKeys: true, name)).FirstOrDefault();
        if (profile.Key is null)
        {
            Notify("No hay clave visible en «" + name + "»: la red es abierta o corporativa.", InfoBarSeverity.Warning);
            return;
        }

        await ShowQrDialogAsync(name, profile.Key);
    }

    private async Task ShowQrDialogAsync(string name, string key)
    {
        static string Escape(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"([\\;,:""])", @"\$1");
        var payload = $"WIFI:T:WPA;S:{Escape(name)};P:{Escape(key)};;";
        using var generator = new QRCoder.QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCoder.QRCodeGenerator.ECCLevel.M);
        var png = new QRCoder.PngByteQRCode(data).GetGraphic(12);

        using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        await stream.WriteAsync(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(png));
        stream.Seek(0);
        var image = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage();
        await image.SetSourceAsync(stream);

        ActivityLog.Write("Se generó el QR de la red Wi-Fi " + name);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            Title = name,
            CloseButtonText = "Cerrar",
            Content = Kit.Stack(10,
                new Image { Source = image, Width = 280, Height = 280 },
                Kit.Muted("Escanéalo con la cámara del móvil para conectarse. Quien lo vea podrá conectarse a la red.")),
        };
        await dialog.ShowAsync();
    }

    private static async Task<List<(string Name, string? Key)>> ExportProfilesAsync(bool clearKeys, string? name)
    {
        var folder = Directory.CreateTempSubdirectory("jsc-wifi-").FullName;
        try
        {
            var arguments = new List<string> { "wlan", "export", "profile", "folder=" + folder };
            if (name is not null)
            {
                arguments.Add("name=" + name);
            }
            if (clearKeys)
            {
                arguments.Add("key=clear");
            }
            await Shell.RunAsync(Netsh, [.. arguments]);

            XNamespace ns = "http://www.microsoft.com/networking/WLAN/profile/v1";
            return Directory.GetFiles(folder, "*.xml").Select(file =>
            {
                var xml = XDocument.Load(file);
                var isProtected = xml.Descendants(ns + "protected").FirstOrDefault()?.Value == "true";
                var key = isProtected ? null : xml.Descendants(ns + "keyMaterial").FirstOrDefault()?.Value;
                return (xml.Root!.Element(ns + "name")!.Value, clearKeys ? key : null);
            }).ToList();
        }
        finally
        {
            // Los archivos pueden contener claves: se borran siempre.
            Directory.Delete(folder, recursive: true);
        }
    }
}
