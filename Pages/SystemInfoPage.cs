using System.Text;
using System.Text.Json;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace AsistenteWindows.Pages;

public sealed partial class SystemInfoPage : ModulePage
{
    private const string Script = """
        $os = Get-CimInstance Win32_OperatingSystem; $cs = Get-CimInstance Win32_ComputerSystem
        $cpu = Get-CimInstance Win32_Processor | Select-Object -First 1; $bios = Get-CimInstance Win32_BIOS
        $disks = Get-CimInstance Win32_LogicalDisk -Filter "DriveType=3" | ForEach-Object { "{0} {1:N0} GB libres de {2:N0} GB" -f $_.DeviceID, ($_.FreeSpace/1GB), ($_.Size/1GB) }
        $ips = Get-CimInstance Win32_NetworkAdapterConfiguration -Filter "IPEnabled=True" | ForEach-Object { "{0} ({1})" -f $_.IPAddress[0], $_.Description }
        [ordered]@{
          'Nombre del equipo' = $env:COMPUTERNAME
          'Usuario' = "$env:USERDOMAIN\$env:USERNAME"
          'Dominio o grupo' = $cs.Domain
          'Windows' = "$($os.Caption) $($os.OSArchitecture)"
          'Versión' = "$($os.Version) (compilación $($os.BuildNumber))"
          'Instalado el' = $os.InstallDate.ToString('dd-MM-yyyy')
          'Último arranque' = $os.LastBootUpTime.ToString('dd-MM-yyyy HH:mm')
          'Fabricante' = $cs.Manufacturer
          'Modelo' = $cs.Model
          'Número de serie' = $bios.SerialNumber
          'Procesador' = $cpu.Name.Trim()
          'Memoria RAM' = "{0:N1} GB" -f ($cs.TotalPhysicalMemory/1GB)
          'Gráficos' = (Get-CimInstance Win32_VideoController).Name -join ', '
          'Discos' = @($disks) -join [Environment]::NewLine
          'Direcciones IP' = @($ips) -join [Environment]::NewLine
        }
        """;

    private readonly StringBuilder _report = new();

    public SystemInfoPage() : base("Información del equipo", "Los datos que suele pedir soporte.")
    {
        Actions.Children.Add(Kit.Button("Volver a leer", LoadAsync));
        Actions.Children.Add(Kit.Button("Copiar", Copy));
        Actions.Children.Add(Kit.Button("Guardar informe", SaveAsync, accent: true));
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        Busy("Leyendo el equipo…");
        try
        {
            var data = await Shell.QueryAsync(Script);
            Body.Children.Clear();
            _report.Clear();
            _report.AppendLine($"Informe JSCDev Asistente - {DateTime.Now:dd-MM-yyyy HH:mm}").AppendLine();

            var grid = new Grid { ColumnSpacing = 24, RowSpacing = 10 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            var row = 0;
            foreach (var property in data.EnumerateObject())
            {
                var value = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString()! : property.Value.ToString();
                _report.AppendLine($"{property.Name}: {value.Replace(Environment.NewLine, "; ")}");

                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var label = Kit.Muted(property.Name);
                var text = Kit.Text(value);
                text.IsTextSelectionEnabled = true;
                Grid.SetRow(label, row);
                Grid.SetRow(text, row);
                Grid.SetColumn(text, 1);
                grid.Children.Add(label);
                grid.Children.Add(text);
                row++;
            }
            Body.Children.Add(Kit.Card(grid));
        }
        catch (Exception ex)
        {
            Body.Children.Clear();
            Body.Children.Add(Kit.Text("No se pudo leer el equipo: " + ex.Message));
        }
    }

    private void Copy()
    {
        var package = new DataPackage();
        package.SetText(_report.ToString());
        Clipboard.SetContent(package);
    }

    private async Task SaveAsync()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            $"Informe-{Environment.MachineName}-{DateTime.Now:yyyyMMdd-HHmm}.txt");
        await File.WriteAllTextAsync(path, _report.ToString());
        ActivityLog.Write("Informe guardado en " + path);
        Notify("Informe guardado en el Escritorio: " + Path.GetFileName(path));
    }
}
