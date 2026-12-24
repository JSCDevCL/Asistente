using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.Json;

namespace AsistenteWindows.Services;

/// <summary>Datos que se repiten en todos los equipos de una tanda. Nunca incluye la contraseña.</summary>
public sealed class DeploymentProfile
{
    public string Domain { get; set; } = "";
    public string OrgUnit { get; set; } = "";
    public string Dns { get; set; } = "";
    public string User { get; set; } = "";
    public string Kit { get; set; } = "";
    public string NameMode { get; set; } = "manual";
    public string Prefix { get; set; } = "";
    public int Next { get; set; } = 1;
    public int Digits { get; set; } = 3;
}

/// <summary>Lo que falta hacer en un equipo después de reiniciar.</summary>
public sealed record PendingSetup(string Name, string Kit);

public sealed record JoinResult(bool Joined, bool Renamed, string Error);

/// <summary>Unión de un equipo a un dominio de Active Directory.</summary>
public static class DomainJoin
{
    private static string ProfileFile => Path.Combine(ActivityLog.Folder, "despliegue.json");
    public static string ListFile => Path.Combine(ActivityLog.Folder, "lista-equipos.csv");
    public static string InventoryFile => Path.Combine(ActivityLog.Folder, "inventario.csv");
    private static string PendingFile => Path.Combine(ActivityLog.MachineFolder, "pendiente.json");

    public static DeploymentProfile Load()
    {
        try
        {
            return File.Exists(ProfileFile)
                ? JsonSerializer.Deserialize<DeploymentProfile>(File.ReadAllText(ProfileFile)) ?? new()
                : new();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public static void Save(DeploymentProfile profile)
    {
        Directory.CreateDirectory(ActivityLog.Folder);
        File.WriteAllText(ProfileFile, JsonSerializer.Serialize(profile, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Por qué el nombre no sirve, o null si es válido.</summary>
    public static string? NameError(string name)
    {
        if (name.Length == 0)
        {
            return "Escribe el nombre del equipo.";
        }
        if (name.Length > 15)
        {
            return $"El nombre tiene {name.Length} caracteres y el máximo es 15.";
        }
        if (!name.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
        {
            return "Solo se permiten letras sin tilde, números y guiones.";
        }
        if (name.StartsWith('-') || name.EndsWith('-'))
        {
            return "El nombre no puede empezar ni terminar con guion.";
        }
        return name.All(char.IsAsciiDigit) ? "El nombre no puede ser solo números." : null;
    }

    public static string Correlative(string prefix, int number, int digits)
        => prefix + number.ToString("D" + Math.Clamp(digits, 1, 8));

    /// <summary>Busca el número de serie en lista-equipos.csv (serie;nombre por línea).</summary>
    public static string? NameFromList(string serial)
    {
        if (serial.Length == 0 || !File.Exists(ListFile))
        {
            return null;
        }
        foreach (var line in File.ReadLines(ListFile))
        {
            var parts = line.Split([';', ','], StringSplitOptions.TrimEntries);
            if (parts.Length >= 2 && parts[0].Trim('"').Equals(serial, StringComparison.OrdinalIgnoreCase))
            {
                return parts[1].Trim('"');
            }
        }
        return null;
    }

    public static string[] DnsServers(string text)
        => text.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries);

    public static bool ValidDns(string text) => DnsServers(text).All(s => IPAddress.TryParse(s, out _));

    /// <summary>Windows Home no puede unirse a un dominio.</summary>
    public static bool IsHomeEdition
    {
        get
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            return (key?.GetValue("EditionID") as string)?.StartsWith("Core", StringComparison.OrdinalIgnoreCase) == true;
        }
    }

    /// <summary>Número de serie y dominio actual (vacío si está en un grupo de trabajo).</summary>
    public static async Task<(string Serial, string Domain)> MachineAsync()
    {
        var data = await Shell.QueryAsync("""
            $cs = Get-CimInstance Win32_ComputerSystem
            @{ serial = "$((Get-CimInstance Win32_BIOS).SerialNumber)".Trim(); domain = $(if ($cs.PartOfDomain) { $cs.Domain } else { '' }) }
            """);
        var serial = data.GetProperty("serial").GetString() ?? "";
        return (IsPlaceholderSerial(serial) ? "" : serial, data.GetProperty("domain").GetString() ?? "");
    }

    // Las placas armadas traen un texto de relleno que se repite entre equipos: no sirve para identificarlos.
    private static bool IsPlaceholderSerial(string serial)
        => serial.Equals("System Serial Number", StringComparison.OrdinalIgnoreCase)
           || serial.Equals("Default string", StringComparison.OrdinalIgnoreCase)
           || serial.StartsWith("To be filled", StringComparison.OrdinalIgnoreCase)
           || serial.All(c => c == '0');

    /// <summary>Cambia el DNS de los adaptadores físicos conectados, para poder encontrar el dominio.</summary>
    public static async Task SetDnsAsync(string[] servers)
    {
        var list = string.Join(",", servers.Select(Shell.PsQuote));
        var (code, output) = await Shell.PowerShellAsync(
            "$ErrorActionPreference='Stop'; Get-NetAdapter -Physical | Where-Object Status -eq 'Up' | " +
            $"ForEach-Object {{ Set-DnsClientServerAddress -InterfaceIndex $_.ifIndex -ServerAddresses @({list}) }}; Clear-DnsClientCache");
        ActivityLog.Write($"DNS cambiado a {string.Join(", ", servers)} (código {code})");
        if (code != 0)
        {
            throw new InvalidOperationException("No se pudo cambiar el DNS: " + output.Trim());
        }
    }

    /// <summary>¿Se encuentra un controlador de dominio con el DNS actual?</summary>
    public static async Task<bool> FindControllerAsync(string domain)
    {
        var (code, _) = await Shell.PowerShellAsync(
            "$ErrorActionPreference='Stop'; $r = Resolve-DnsName -Type SRV -Name " +
            Shell.PsQuote("_ldap._tcp.dc._msdcs." + domain) +
            "; if (-not ($r | Where-Object Type -eq 'SRV')) { exit 1 }");
        return code == 0;
    }

    /// <summary>«usuario» se completa como usuario@dominio.</summary>
    public static string FullUser(string user, string domain)
        => user.Contains('\\') || user.Contains('@') ? user : $"{user}@{domain}";

    /// <summary>Une al dominio y cambia el nombre en un solo paso. La contraseña viaja por la entrada estándar.</summary>
    public static async Task<JoinResult> JoinAsync(DeploymentProfile profile, string name, string password)
    {
        var script = $$"""
            $ErrorActionPreference = 'Stop'
            $secret = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String([Console]::In.ReadLine()))
            $credential = New-Object System.Management.Automation.PSCredential({{Shell.PsQuote(FullUser(profile.User, profile.Domain))}}, (ConvertTo-SecureString $secret -AsPlainText -Force))
            $secret = $null
            $join = @{ DomainName = {{Shell.PsQuote(profile.Domain)}}; Credential = $credential; Force = $true }
            $ou = {{Shell.PsQuote(profile.OrgUnit)}}
            if ($ou) { $join.OUPath = $ou }
            $name = {{Shell.PsQuote(name)}}
            if ($name -ne $env:COMPUTERNAME) { $join.NewName = $name }
            $failure = ''
            try { Add-Computer @join -WarningAction SilentlyContinue } catch { $failure = $_.Exception.Message }
            $pending = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\ComputerName\ComputerName').ComputerName
            @{ joined = [bool](Get-CimInstance Win32_ComputerSystem).PartOfDomain; renamed = ($pending -eq $name); error = $failure } | ConvertTo-Json -Compress
            """;
        var output = await Shell.PowerShellWithInputAsync(script, Convert.ToBase64String(Encoding.UTF8.GetBytes(password)));
        var json = output.Split('\n').LastOrDefault(l => l.TrimStart().StartsWith('{'))
            ?? throw new InvalidOperationException("Windows no devolvió el resultado de la unión.");
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var result = new JoinResult(root.GetProperty("joined").GetBoolean(), root.GetProperty("renamed").GetBoolean(),
            root.GetProperty("error").GetString() ?? "");
        ActivityLog.Write($"Unión a {profile.Domain} como {name}: unido={result.Joined}, nombre={result.Renamed} {result.Error}");
        return result;
    }

    /// <summary>
    /// Cambia el DNS, busca el dominio, une, avanza el correlativo y anota en el inventario.
    /// «Reached» es falso si no se encontró el dominio (no se cambió nada salvo el DNS).
    /// </summary>
    public static async Task<(bool Reached, JoinResult Result)> RunAsync(
        DeploymentProfile profile, string name, string serial, string password, Action<string> progress)
    {
        var dns = DnsServers(profile.Dns);
        if (dns.Length > 0)
        {
            await SetDnsAsync(dns);
        }

        progress("Buscando el controlador de dominio…");
        if (!await FindControllerAsync(profile.Domain))
        {
            return (false, new JoinResult(false, false,
                $"No hay respuesta de «{profile.Domain}». No se cambió el nombre ni se unió el equipo."
                + (dns.Length > 0 ? " El DNS quedó cambiado: puedes volver al automático en «Hosts y DNS»." : "")));
        }

        progress("Uniendo al dominio…");
        var result = await JoinAsync(profile, name, password);
        if (!result.Joined)
        {
            AddToInventory(name, serial, profile.Domain, "Error: " + result.Error);
            return (true, result);
        }

        // El correlativo solo avanza cuando el equipo quedó unido.
        if (profile.NameMode == "correlativo" && result.Renamed
            && name.Equals(Correlative(profile.Prefix, profile.Next, profile.Digits), StringComparison.OrdinalIgnoreCase))
        {
            profile.Next++;
            Save(profile);
        }
        AddToInventory(name, serial, profile.Domain, result.Renamed ? "Unido" : "Unido sin cambiar el nombre: " + result.Error);
        return (true, result);
    }

    public static void AddToInventory(string name, string serial, string domain, string outcome)
    {
        var mac = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback
                        && n.GetIPProperties().GatewayAddresses.Count > 0)
            .Select(n => Convert.ToHexString(n.GetPhysicalAddress().GetAddressBytes()))
            .FirstOrDefault() ?? "";
        static string Cell(string text) => text.Replace(';', ',').ReplaceLineEndings(" ");
        var line = string.Join(';', new[]
        {
            DateTime.Now.ToString("yyyy-MM-dd HH:mm"), name, Environment.MachineName, serial, mac, domain, outcome,
        }.Select(Cell));

        Directory.CreateDirectory(ActivityLog.Folder);
        // Con marca UTF-8 para que Excel muestre bien las tildes.
        if (!File.Exists(InventoryFile))
        {
            File.WriteAllText(InventoryFile, "fecha;nombre;nombre anterior;serie;mac;dominio;resultado" + Environment.NewLine, new UTF8Encoding(true));
        }
        File.AppendAllText(InventoryFile, line + Environment.NewLine);
    }

    public static void SavePending(PendingSetup pending)
    {
        Directory.CreateDirectory(ActivityLog.MachineFolder);
        File.WriteAllText(PendingFile, JsonSerializer.Serialize(pending));
    }

    /// <summary>Lo pendiente de este equipo, solo si ya reinició (tiene el nombre nuevo). Se entrega una vez.</summary>
    public static PendingSetup? TakePending()
    {
        try
        {
            if (!File.Exists(PendingFile)
                || JsonSerializer.Deserialize<PendingSetup>(File.ReadAllText(PendingFile)) is not { } pending
                || !pending.Name.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
            File.Delete(PendingFile);
            return pending;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
