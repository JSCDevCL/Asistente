using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

/// <summary>Servidores DNS por adaptador y edición del archivo hosts.</summary>
public sealed partial class HostsDnsPage : ModulePage
{
    private static readonly string HostsPath = Path.Combine(Environment.SystemDirectory, @"drivers\etc\hosts");
    private static string BackupPath => HostsPath + ".jscdev.bak";

    private const string DnsScript = """
        $r = @(Get-NetAdapter -Physical -ErrorAction SilentlyContinue | Where-Object { $_.Status -eq 'Up' } | ForEach-Object {
          $a = Get-DnsClientServerAddress -InterfaceIndex $_.ifIndex -AddressFamily IPv4
          @{ name = "$($_.Name)"; index = [int]$_.ifIndex; servers = (@($a.ServerAddresses) -join ', ') } })
        @{ adapters = @($r) }
        """;

    private readonly StackPanel _adapters = new() { Spacing = 6 };
    private readonly TextBox _hosts = new()
    {
        AcceptsReturn = true,
        TextWrapping = TextWrapping.NoWrap,
        FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"),
        FontSize = 12,
        MinHeight = 240,
        MaxHeight = 360,
    };

    public HostsDnsPage() : base("Hosts y DNS", "Cambia el servidor DNS y edita el archivo hosts.")
    {
        ScrollViewer.SetVerticalScrollBarVisibility(_hosts, ScrollBarVisibility.Auto);
        ScrollViewer.SetHorizontalScrollBarVisibility(_hosts, ScrollBarVisibility.Auto);

        Body.Children.Add(Kit.Text("Servidor DNS", 18, bold: true));
        Body.Children.Add(Kit.Muted("Se aplica a todos los adaptadores físicos conectados. Un DNS público suele ser más rápido y evita bloqueos del proveedor."));
        Body.Children.Add(_adapters);
        Body.Children.Add(Kit.Row(
            Kit.Button("Automático (DHCP)", () => ApplyAsync("Automático (DHCP)", null)),
            Kit.Button("Cloudflare 1.1.1.1", () => ApplyAsync("Cloudflare", "1.1.1.1','1.0.0.1")),
            Kit.Button("Google 8.8.8.8", () => ApplyAsync("Google", "8.8.8.8','8.8.4.4")),
            Kit.Button("Quad9 9.9.9.9", () => ApplyAsync("Quad9", "9.9.9.9','149.112.112.112"))));

        var title = Kit.Text("Archivo hosts", 18, bold: true);
        title.Margin = new Thickness(0, 16, 0, 0);
        Body.Children.Add(title);
        Body.Children.Add(Kit.Muted(@"Asocia nombres con direcciones antes de consultar el DNS. Antes de guardar se hace una copia (hosts.jscdev.bak). Las líneas con # son comentarios."));
        Body.Children.Add(_hosts);
        Body.Children.Add(Kit.Row(
            Kit.Button("Guardar cambios", SaveHostsAsync, accent: true),
            Kit.Button("Recargar", () => { LoadHosts(); }),
            Kit.Button("Restaurar la copia", RestoreAsync)));

        LoadHosts();
        _ = LoadDnsAsync();
    }

    private void LoadHosts()
    {
        try
        {
            _hosts.Text = File.ReadAllText(HostsPath);
        }
        catch (IOException ex)
        {
            _hosts.Text = "No se pudo leer el archivo hosts: " + ex.Message;
        }
    }

    private async Task LoadDnsAsync()
    {
        _adapters.Children.Clear();
        try
        {
            var data = await Shell.QueryAsync(DnsScript);
            var any = false;
            foreach (var a in data.List("adapters"))
            {
                any = true;
                var servers = a.Str("servers");
                _adapters.Children.Add(Kit.ActionCard(a.Str("name"),
                    servers.Length > 0 ? "DNS: " + servers : "DNS: automático (lo entrega el router)"));
            }

            if (!any)
            {
                _adapters.Children.Add(Kit.Muted("No hay adaptadores físicos conectados."));
            }
        }
        catch (Exception ex)
        {
            _adapters.Children.Add(Kit.Muted("No se pudo leer: " + ex.Message));
        }
    }

    // addresses llega ya con el formato de la lista de PowerShell: 1.1.1.1','1.0.0.1
    private async Task ApplyAsync(string label, string? addresses)
    {
        if (!await Kit.ConfirmAsync(this, $"¿Usar {label}?", "Se cambiará el DNS de todos los adaptadores conectados.", "Aplicar"))
        {
            return;
        }

        var change = addresses is null
            ? "Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ResetServerAddresses"
            : $"Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ServerAddresses ('{addresses}')";
        var (code, output) = await Shell.PowerShellAsync(
            $"Get-NetAdapter -Physical | Where-Object {{ $_.Status -eq 'Up' }} | ForEach-Object {{ {change} }}; Clear-DnsClientCache");
        ActivityLog.Write($"DNS cambiado a {label} (código {code})");
        if (code != 0)
        {
            Notify("No se pudo cambiar el DNS: " + output.Trim(), InfoBarSeverity.Error);
        }
        else
        {
            Notify($"DNS cambiado a {label}.");
        }

        await LoadDnsAsync();
    }

    private async Task SaveHostsAsync()
    {
        try
        {
            if (File.Exists(HostsPath))
            {
                File.Copy(HostsPath, BackupPath, overwrite: true);
            }

            await File.WriteAllTextAsync(HostsPath, _hosts.Text);
            ActivityLog.Write("Archivo hosts modificado");
            Notify("Hosts guardado: los cambios ya están activos. La copia anterior es hosts.jscdev.bak.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Notify("No se pudo guardar: " + ex.Message + " Si tu antivirus protege el archivo hosts, desactiva esa protección un momento.", InfoBarSeverity.Error);
        }
    }

    private async Task RestoreAsync()
    {
        if (!File.Exists(BackupPath))
        {
            Notify("Todavía no hay copia: se crea la primera vez que guardas.", InfoBarSeverity.Warning);
            return;
        }

        if (await Kit.ConfirmAsync(this, "¿Restaurar la copia?", "El archivo hosts volverá a como estaba antes de tu último guardado.", "Restaurar"))
        {
            File.Copy(BackupPath, HostsPath, overwrite: true);
            ActivityLog.Write("Archivo hosts restaurado desde la copia");
            Notify("Archivo hosts restaurado desde la copia.");
            LoadHosts();
        }
    }
}
