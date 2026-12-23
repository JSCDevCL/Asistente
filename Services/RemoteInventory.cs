using System.Text;
using System.Text.Json;

namespace AsistenteWindows.Services;

/// <summary>Lo que se sabe de un equipo. Si «Error» tiene texto, no se pudo consultar.</summary>
public sealed record ComputerInfo(
    string Name, string Error, string System, string Version, string Maker, string Model, string Serial,
    string User, string Ip, string Mac, string Ram, string FreeC, string SizeC, string LastBoot,
    IReadOnlyList<(string Name, string Version, string Publisher)> Programs);

/// <summary>Lista de equipos del dominio e inventario de otros PC. Solo lee: no cambia nada en ellos.</summary>
public static class RemoteInventory
{
    // Se ejecuta en el equipo consultado. Todo va en una sola conexión.
    private const string Collector = """
        $os = Get-CimInstance Win32_OperatingSystem
        $cs = Get-CimInstance Win32_ComputerSystem
        $disk = Get-CimInstance Win32_LogicalDisk -Filter "DeviceID='$($env:SystemDrive)'"
        $net = @(Get-CimInstance Win32_NetworkAdapterConfiguration -Filter 'IPEnabled=True' | Where-Object { $_.DefaultIPGateway })
        $keys = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*'
        $programs = @(Get-ItemProperty $keys -ErrorAction SilentlyContinue |
          Where-Object { $_.DisplayName -and $_.SystemComponent -ne 1 -and -not $_.ParentKeyName } |
          Sort-Object DisplayName, DisplayVersion -Unique |
          ForEach-Object { @{ n = "$($_.DisplayName)"; v = "$($_.DisplayVersion)"; p = "$($_.Publisher)" } })
        @{
          system = "$($os.Caption)".Trim(); version = "$($os.Version)"; maker = "$($cs.Manufacturer)"; model = "$($cs.Model)"
          serial = "$((Get-CimInstance Win32_BIOS).SerialNumber)"; user = "$($cs.UserName)"
          ip = "$(@($net | ForEach-Object { $_.IPAddress } | Where-Object { $_ -match '^\d+\.' }) -join ' ')"
          mac = "$(@($net | ForEach-Object { $_.MACAddress }) -join ' ')"
          ram = "$([math]::Round($cs.TotalPhysicalMemory / 1GB))"
          free = "$([math]::Round($disk.FreeSpace / 1GB))"; size = "$([math]::Round($disk.Size / 1GB))"
          boot = "$($os.LastBootUpTime.ToString('yyyy-MM-dd HH:mm'))"
          programs = $programs
        }
        """;

    /// <summary>Equipos habilitados del dominio de quien usa la app. No necesita las herramientas de administración.</summary>
    public static async Task<List<string>> DomainComputersAsync()
    {
        var data = await Shell.QueryAsync("""
            try {
              if (-not (Get-CimInstance Win32_ComputerSystem).PartOfDomain) { @{ error = 'Este equipo no está unido a un dominio.' }; return }
              $s = [adsisearcher]'(&(objectCategory=computer)(!(userAccountControl:1.2.840.113556.1.4.803:=2)))'
              $s.PageSize = 1000
              $null = $s.PropertiesToLoad.Add('name')
              @{ error = ''; names = @($s.FindAll() | ForEach-Object { "$($_.Properties['name'][0])" } | Sort-Object) }
            } catch { @{ error = "No se pudo consultar el dominio: $($_.Exception.Message)" } }
            """);
        var error = data.GetProperty("error").GetString();
        if (!string.IsNullOrEmpty(error))
        {
            throw new InvalidOperationException(error);
        }
        return [.. data.GetProperty("names").EnumerateArray().Select(n => n.GetString() ?? "").Where(n => n.Length > 0)];
    }

    /// <summary>Con «local» se recogen los datos de este equipo, sin conexión remota (sirve para probar).</summary>
    public static async Task<ComputerInfo> ReadAsync(string computer, bool local = false)
    {
        var run = local
            ? $"$r = & {{ {Collector}\n }}"
            : $"$o = New-PSSessionOption -OpenTimeout 15000 -OperationTimeout 120000\n"
              + $"$r = Invoke-Command -ComputerName {Shell.PsQuote(computer)} -SessionOption $o -ErrorAction Stop -ScriptBlock {{ {Collector}\n }}";
        try
        {
            var data = await Shell.QueryAsync($"try {{\n$ErrorActionPreference = 'Stop'\n{run}\n"
                + "@{ error = ''; system = $r.system; version = $r.version; maker = $r.maker; model = $r.model; serial = $r.serial; "
                + "user = $r.user; ip = $r.ip; mac = $r.mac; ram = $r.ram; free = $r.free; size = $r.size; boot = $r.boot; "
                + "programs = @($r.programs | ForEach-Object { @{ n = $_.n; v = $_.v; p = $_.p } }) }\n"
                + "} catch { @{ error = $_.Exception.Message } }");

            var error = Get(data, "error");
            if (error.Length > 0)
            {
                return Failed(computer, error);
            }
            var programs = data.GetProperty("programs").EnumerateArray()
                .Select(p => (Get(p, "n"), Get(p, "v"), Get(p, "p"))).ToList();
            return new ComputerInfo(computer, "", Get(data, "system"), Get(data, "version"), Get(data, "maker"),
                Get(data, "model"), Get(data, "serial"), Get(data, "user"), Get(data, "ip"), Get(data, "mac"),
                Get(data, "ram"), Get(data, "free"), Get(data, "size"), Get(data, "boot"), programs);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return Failed(computer, "Respuesta no válida: " + ex.Message);
        }
    }

    private static ComputerInfo Failed(string name, string error)
        => new(name, error, "", "", "", "", "", "", "", "", "", "", "", "", []);

    private static string Get(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";

    // Los textos vienen de otros equipos: que Excel no los tome como fórmulas.
    private static string Cell(string text)
    {
        var clean = text.Replace(';', ',').ReplaceLineEndings(" ").Trim();
        return clean.Length > 0 && clean[0] is '=' or '+' or '-' or '@' ? "'" + clean : clean;
    }

    private static string Line(params string[] cells) => string.Join(';', cells.Select(Cell));

    /// <summary>Guarda «equipos.csv» y «programas.csv» en una carpeta nueva y devuelve su ruta.</summary>
    public static string Export(IReadOnlyList<ComputerInfo> computers)
    {
        var folder = Path.Combine(ActivityLog.Folder, "inventarios", DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"));
        Directory.CreateDirectory(folder);
        // Con marca UTF-8 para que Excel muestre bien las tildes.
        var utf8 = new UTF8Encoding(true);

        var summary = new List<string>
        {
            "equipo;resultado;sistema;version;fabricante;modelo;serie;usuario;ip;mac;ram GB;libre GB;disco GB;encendido desde",
        };
        summary.AddRange(computers.Select(c => Line(c.Name, c.Error.Length == 0 ? "correcto" : c.Error, c.System, c.Version,
            c.Maker, c.Model, c.Serial, c.User, c.Ip, c.Mac, c.Ram, c.FreeC, c.SizeC, c.LastBoot)));
        File.WriteAllLines(Path.Combine(folder, "equipos.csv"), summary, utf8);

        var programs = new List<string> { "equipo;programa;version;editor" };
        programs.AddRange(computers.SelectMany(c => c.Programs.Select(p => Line(c.Name, p.Name, p.Version, p.Publisher))));
        File.WriteAllLines(Path.Combine(folder, "programas.csv"), programs, utf8);
        return folder;
    }
}
