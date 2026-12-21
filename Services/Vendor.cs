using Microsoft.Win32;

namespace AsistenteWindows.Services;

/// <summary>
/// Identifica la marca del equipo para mostrar módulos propios. Lee lo que informa la BIOS.
/// Para añadir otra marca (Dell, HP, Lenovo) basta con otra propiedad como IsAsus.
/// </summary>
public static class Vendor
{
    private const string BiosKey = @"HARDWARE\DESCRIPTION\System\BIOS";

    private static string Read(string name)
    {
        using var key = Registry.LocalMachine.OpenSubKey(BiosKey);
        return (key?.GetValue(name) as string)?.Trim() ?? "";
    }

    public static string BoardMaker => Read("BaseBoardManufacturer");
    public static string Board => Read("BaseBoardProduct");
    public static string SystemMaker => Read("SystemManufacturer");
    // Las placas vendidas sueltas traen un texto de relleno en lugar del modelo.
    public static string Model => Read("SystemProductName") is var model && model != "System Product Name" ? model : "";
    public static string BiosVersion => Read("BIOSVersion");
    public static string BiosDate => Read("BIOSReleaseDate");

    // También por la placa: en los PC armados el fabricante del equipo suele venir vacío o genérico.
    public static bool IsAsus =>
        BoardMaker.Contains("ASUS", StringComparison.OrdinalIgnoreCase)
        || SystemMaker.Contains("ASUS", StringComparison.OrdinalIgnoreCase);
}
