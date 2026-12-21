namespace AsistenteWindows.Services;

public enum RestoreResult
{
    Created,
    RecentExists,
    Failed,
}

/// <summary>Puntos de restauración de Windows, como red de seguridad antes de cambiar cosas.</summary>
public static class RestorePoint
{
    public static async Task<(RestoreResult Result, string Detail)> CreateAsync()
    {
        // Windows solo crea uno cada 24 horas: si omite la orden, el número del último no cambia.
        var (code, output) = await Shell.PowerShellAsync(
            "$ErrorActionPreference='Stop'; try { " +
            "$before = (Get-ComputerRestorePoint | Measure-Object SequenceNumber -Maximum).Maximum; " +
            "Checkpoint-Computer -Description 'JSCDev Asistente' -RestorePointType MODIFY_SETTINGS -WarningAction SilentlyContinue; " +
            "$after = (Get-ComputerRestorePoint | Measure-Object SequenceNumber -Maximum).Maximum; " +
            "if ($after -eq $before) { exit 3 } } catch { Write-Output $_.Exception.Message; exit 1 }");
        var result = code switch
        {
            0 => RestoreResult.Created,
            3 => RestoreResult.RecentExists,
            _ => RestoreResult.Failed,
        };
        ActivityLog.Write($"Punto de restauración: {result} {output.Trim()}");
        return (result, output.Trim());
    }

    /// <summary>Activa la protección del sistema en el disco de Windows.</summary>
    public static async Task<(bool Ok, string Detail)> EnableAsync()
    {
        var (code, output) = await Shell.PowerShellAsync(
            "$ErrorActionPreference='Stop'; try { Enable-ComputerRestore -Drive \"$env:SystemDrive\\\" } catch { Write-Output $_.Exception.Message; exit 1 }");
        ActivityLog.Write($"Activar Restaurar sistema (código {code})");
        return (code == 0, output.Trim());
    }
}
