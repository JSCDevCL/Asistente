using System.Text.Json;

namespace AsistenteWindows.Services;

public sealed record Temperature(string Name, double Celsius);

/// <summary>
/// Temperaturas que Windows y los controladores ya entregan, sin instalar ningún controlador extra.
/// El sensor del procesador casi nunca está disponible así.
/// </summary>
public static class Temperatures
{
    // La zona térmica ACPI viene en décimas de kelvin y no existe en muchos equipos.
    private const string Script = """
        $r = New-Object System.Collections.ArrayList
        Get-PhysicalDisk -ErrorAction SilentlyContinue | ForEach-Object {
          $t = ($_ | Get-StorageReliabilityCounter -ErrorAction SilentlyContinue).Temperature
          if ($t -gt 0) { [void]$r.Add(@{ name = "Disco: $($_.FriendlyName)"; c = [double]$t }) }
        }
        $n = 0
        Get-CimInstance -Namespace root\wmi -ClassName MSAcpi_ThermalZoneTemperature -ErrorAction SilentlyContinue | ForEach-Object {
          $n++; $c = $_.CurrentTemperature / 10 - 273.15
          if ($c -gt 0 -and $c -lt 130) { [void]$r.Add(@{ name = "Zona térmica de la placa $n"; c = [double]$c }) }
        }
        $smi = Join-Path $env:SystemRoot 'System32\nvidia-smi.exe'
        if (Test-Path $smi) {
          & $smi --query-gpu=name,temperature.gpu --format=csv,noheader,nounits 2>$null | ForEach-Object {
            $p = $_ -split ','
            if ($p.Count -eq 2 -and $p[1].Trim() -match '^\d+(\.\d+)?$') { [void]$r.Add(@{ name = "Gráfica: $($p[0].Trim())"; c = [double]$p[1].Trim() }) }
          }
        }
        @{ items = @($r) }
        """;

    public static async Task<List<Temperature>> ReadAsync()
    {
        var data = await Shell.QueryAsync(Script);
        return data.GetProperty("items").EnumerateArray()
            .Where(i => i.ValueKind == JsonValueKind.Object)
            .Select(i => new Temperature(i.GetProperty("name").GetString() ?? "", i.GetProperty("c").GetDouble()))
            .ToList();
    }
}
