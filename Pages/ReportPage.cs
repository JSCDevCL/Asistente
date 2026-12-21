using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI.Text;

namespace AsistenteWindows.Pages;

/// <summary>Un solo informe con todo lo importante del equipo, listo para soporte o para una IA.</summary>
public sealed partial class ReportPage : ModulePage
{
    // Solo consulta. El texto se arma aquí para que sea idéntico al copiarlo y al guardarlo.
    private const string Script = """
        $L = New-Object System.Collections.Generic.List[string]
        function Seccion($t) { $L.Add(''); $L.Add("== $t ==") }
        $os = Get-CimInstance Win32_OperatingSystem; $cs = Get-CimInstance Win32_ComputerSystem
        $cpu = Get-CimInstance Win32_Processor | Select-Object -First 1; $bios = Get-CimInstance Win32_BIOS; $bb = Get-CimInstance Win32_BaseBoard
        $L.Add("Informe JSCDev Asistente - $(Get-Date -Format 'dd-MM-yyyy HH:mm')")
        Seccion 'Equipo'
        $L.Add("Nombre: $env:COMPUTERNAME   Usuario: $env:USERNAME")
        $modelo = if ("$($cs.Model)" -match 'System Product Name|To Be Filled|Default string') { '(no informado: PC armado)' } else { $cs.Model }
        $L.Add("Fabricante / modelo: $($cs.Manufacturer) / $modelo")
        $L.Add("Placa base: $($bb.Manufacturer) $($bb.Product)")
        $L.Add("BIOS: $($bios.SMBIOSBIOSVersion) ($($bios.Manufacturer)), fecha $(if ($bios.ReleaseDate) { $bios.ReleaseDate.ToString('dd-MM-yyyy') })")
        Seccion 'Sistema'
        $L.Add("$($os.Caption) $($os.OSArchitecture), versión $($os.Version), compilación $($os.BuildNumber)")
        $L.Add("Instalado el $($os.InstallDate.ToString('dd-MM-yyyy')). Encendido desde $($os.LastBootUpTime.ToString('dd-MM-yyyy HH:mm'))")
        Seccion 'Hardware'
        $L.Add("Procesador: $("$($cpu.Name)".Trim()), $($cpu.NumberOfCores) núcleos / $($cpu.NumberOfLogicalProcessors) hilos")
        $L.Add("Memoria: $([math]::Round($cs.TotalPhysicalMemory / 1GB)) GB (libre ahora: $([math]::Round($os.FreePhysicalMemory / 1MB, 1)) GB)")
        Get-CimInstance Win32_VideoController | ForEach-Object { $L.Add("Gráficos: $($_.Name), driver $($_.DriverVersion) del $(if ($_.DriverDate) { $_.DriverDate.ToString('dd-MM-yyyy') })") }
        Seccion 'Discos'
        try { Get-PhysicalDisk -ErrorAction Stop | ForEach-Object { $L.Add("$($_.FriendlyName): $($_.MediaType), $([math]::Round($_.Size / 1GB)) GB, estado $($_.HealthStatus)") } } catch { }
        Get-CimInstance Win32_LogicalDisk -Filter 'DriveType=3' | ForEach-Object { $L.Add("$($_.DeviceID) $([math]::Round($_.FreeSpace / 1GB)) GB libres de $([math]::Round($_.Size / 1GB)) GB") }
        Seccion 'Red'
        try { Get-NetIPConfiguration -ErrorAction Stop | Where-Object { $_.IPv4DefaultGateway } | ForEach-Object { $L.Add("$($_.InterfaceAlias): IP $($_.IPv4Address.IPAddress), puerta $($_.IPv4DefaultGateway.NextHop), DNS $($_.DNSServer.ServerAddresses -join ', ')") } } catch { }
        Seccion 'Dispositivos con problemas'
        $mal = @(Get-CimInstance Win32_PnPEntity | Where-Object { $_.ConfigManagerErrorCode -ne 0 })
        if ($mal.Count -eq 0) { $L.Add('Ninguno.') } else { $mal | ForEach-Object { $L.Add("$($_.Name) (código $($_.ConfigManagerErrorCode))") } }
        Seccion 'Actualizaciones de Windows instaladas (últimas 10)'
        try { Get-HotFix | Sort-Object InstalledOn -Descending | Select-Object -First 10 | ForEach-Object { $L.Add("$($_.HotFixID)  $($_.InstalledOn.ToString('dd-MM-yyyy'))") } } catch { }
        Seccion 'Errores del sistema (últimos 3 días, hasta 15)'
        $ev = @(Get-WinEvent -FilterHashtable @{ LogName = 'System'; Level = 1, 2; StartTime = (Get-Date).AddDays(-3) } -ErrorAction SilentlyContinue | Select-Object -First 15)
        if ($ev.Count -eq 0) { $L.Add('Ninguno.') } else { $ev | ForEach-Object { $m = ("$($_.Message)" -replace '\s+', ' ').Trim(); if ($m.Length -gt 220) { $m = $m.Substring(0, 220) + '...' }; $L.Add("[$($_.TimeCreated.ToString('dd-MM HH:mm'))] $($_.ProviderName) ($($_.Id)): $m") } }
        $claves = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*'
        $progs = @(Get-ItemProperty $claves -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -and -not $_.SystemComponent } | Sort-Object DisplayName -Unique)
        Seccion "Programas instalados ($($progs.Count))"
        $progs | ForEach-Object { $L.Add("$($_.DisplayName)  $($_.DisplayVersion)") }
        @{ text = ($L -join "`n") }
        """;

    private readonly TextBox _view = new()
    {
        IsReadOnly = true,
        AcceptsReturn = true,
        TextWrapping = TextWrapping.NoWrap,
        FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas"),
        FontSize = 12,
        MinHeight = 420,
        MaxHeight = 560,
    };

    private string _text = "";

    public ReportPage() : base("Informe para soporte", "Todo lo importante del equipo en un solo texto.")
    {
        Actions.Children.Add(Kit.Button("Volver a generar", LoadAsync));
        Actions.Children.Add(Portapapeles.Button("Copiar para IA", () => Portapapeles.WithPrompt(_text)));
        Actions.Children.Add(Portapapeles.Button("Copiar informe", () => _text));
        Actions.Children.Add(Kit.Button("Guardar en el Escritorio", SaveAsync, accent: true));
        ScrollViewer.SetVerticalScrollBarVisibility(_view, ScrollBarVisibility.Auto);
        ScrollViewer.SetHorizontalScrollBarVisibility(_view, ScrollBarVisibility.Auto);
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        Busy("Reuniendo la información del equipo… (puede tardar unos segundos)");
        try
        {
            var data = await Shell.QueryAsync(Script);
            _text = data.Str("text");
            Body.Children.Clear();
            Body.Children.Add(Kit.Muted("Revisa el texto antes de compartirlo: incluye el nombre del equipo, el usuario y los programas instalados."));
            _view.Text = _text;
            Body.Children.Add(_view);
        }
        catch (Exception ex)
        {
            Body.Children.Clear();
            Body.Children.Add(Kit.Text("No se pudo generar el informe: " + ex.Message));
        }
    }

    private async Task SaveAsync()
    {
        if (_text.Length == 0)
        {
            return;
        }

        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            $"Soporte-{Environment.MachineName}-{DateTime.Now:yyyyMMdd-HHmm}.txt");
        await File.WriteAllTextAsync(path, _text);
        ActivityLog.Write("Informe para soporte guardado en " + path);
        Notify("Informe guardado en el Escritorio: " + Path.GetFileName(path));
    }
}
