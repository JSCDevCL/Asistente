using System.Runtime.InteropServices;
using Microsoft.Management.Deployment;
using WinRT;

namespace AsistenteWindows.Services;

/// <summary>Acceso a winget mediante su API oficial (Microsoft.Management.Deployment).</summary>
public static partial class WingetService
{
    // Identificadores COM que publica winget para apps sin paquete MSIX.
    private static readonly Guid PackageManagerClsid = new("C53A4F16-787E-42A4-B304-29EFFB4BF597");
    private static readonly Guid FindPackagesOptionsClsid = new("572DED96-9C60-4526-8F92-EE7D91D38C1A");
    private static readonly Guid CompositeCatalogOptionsClsid = new("526534B8-7E46-47C8-8416-B1685C327D37");
    private static readonly Guid InstallOptionsClsid = new("1095F097-EB96-453B-B4E6-1613637F3B14");

    public static async Task<IReadOnlyList<AppUpdate>> GetUpdatesAsync()
    {
        var manager = Create<PackageManager>(PackageManagerClsid);

        // Catálogo combinado: lo instalado en el PC cruzado con todos los orígenes.
        var options = Create<CreateCompositePackageCatalogOptions>(CompositeCatalogOptionsClsid);
        // Se recorre por índice: la lista COM de winget no admite foreach.
        var catalogs = manager.GetPackageCatalogs();
        for (var i = 0; i < catalogs.Count; i++)
        {
            options.Catalogs.Add(catalogs[i]);
        }
        options.CompositeSearchBehavior = CompositeSearchBehavior.LocalCatalogs;

        var connection = await manager.CreateCompositePackageCatalog(options).ConnectAsync();
        if (connection.Status != ConnectResultStatus.Ok)
        {
            throw new InvalidOperationException($"No se pudo conectar con los orígenes de winget ({connection.Status}).");
        }

        var search = await connection.PackageCatalog.FindPackagesAsync(
            Create<FindPackagesOptions>(FindPackagesOptionsClsid));
        if (search.Status != FindPackagesResultStatus.Ok)
        {
            throw new InvalidOperationException($"winget no pudo completar la búsqueda ({search.Status}).");
        }

        var findIcon = AppIconFinder.CreateLocator();
        var updates = new List<AppUpdate>();
        for (var i = 0; i < search.Matches.Count; i++)
        {
            var package = search.Matches[i].CatalogPackage;
            var installed = package.InstalledVersion;
            var available = package.DefaultInstallVersion;

            // Mismo criterio que "winget upgrade". No se usa IsUpdateAvailable porque oculta
            // versiones nuevas cuyo instalador difiere del que está en el equipo.
            if (available is null
                || installed.Version == "Unknown"
                || installed.CompareToVersion(available.Version) != CompareResult.Lesser)
            {
                continue;
            }

            updates.Add(new AppUpdate(
                package,
                package.Name,
                package.Id,
                installed.Version,
                available.Version,
                available.PackageCatalog.Info.Name,
                findIcon(package)));
        }

        return updates.OrderBy(u => u.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Actualiza un programa. Devuelve si salió bien y el texto para mostrar.</summary>
    public static async Task<(bool Success, string Message)> UpgradeAsync(
        AppUpdate update, IProgress<InstallProgress> progress)
    {
        // Con permisos de administrador se usa winget.exe: el servidor COM de winget siempre corre
        // sin ellos, así que cada instalador volvería a pedirlos. winget.exe hereda los de la app.
        if (Shell.IsElevated)
        {
            return await UpgradeWithCommandLineAsync(update, progress);
        }

        var manager = Create<PackageManager>(PackageManagerClsid);
        var options = Create<InstallOptions>(InstallOptionsClsid);
        options.PackageInstallMode = PackageInstallMode.Default;
        // La ventana de confirmación avisa de que actualizar implica aceptar los acuerdos.
        options.AcceptPackageAgreements = true;

        var result = await manager.UpgradePackageAsync(update.Package, options).AsTask(progress);

        if (result.Status == InstallResultStatus.Ok)
        {
            return (true, result.RebootRequired ? "Actualizado: reinicia el PC" : "Actualizado");
        }

        var reason = result.Status switch
        {
            InstallResultStatus.NoApplicableUpgrade or InstallResultStatus.NoApplicableInstallers
                => "El instalador nuevo no es compatible con el instalado",
            InstallResultStatus.DownloadError => "Falló la descarga",
            InstallResultStatus.InstallError => $"Falló el instalador (código {result.InstallerErrorCode})",
            InstallResultStatus.BlockedByPolicy => "Bloqueado por una directiva del equipo",
            _ => $"{result.Status} (0x{result.ExtendedErrorCode?.HResult ?? 0:X8})",
        };
        return (false, reason);
    }

    private static async Task<(bool Success, string Message)> UpgradeWithCommandLineAsync(
        AppUpdate update, IProgress<InstallProgress> progress)
    {
        var start = new System.Diagnostics.ProcessStartInfo("winget")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in new[]
        {
            "upgrade", "--id", update.Id, "--exact", "--source", update.Source, "--silent", "--disable-interactivity",
            "--accept-package-agreements", "--accept-source-agreements",
        })
        {
            start.ArgumentList.Add(argument);
        }

        progress.Report(new InstallProgress { State = PackageInstallProgressState.Installing });
        try
        {
            using var process = System.Diagnostics.Process.Start(start)!;
            // Se vacían las dos salidas para que winget no se quede esperando.
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            await Task.WhenAll(output, errors);

            var code = process.ExitCode;
            const int NoApplicableInstaller = unchecked((int)0x8A150010);
            const int UpdateNotApplicable = unchecked((int)0x8A15002B);
            const int TechnologyMismatch = unchecked((int)0x8A15008E);
            const int AdminCannotTouchUserScope = unchecked((int)0x8A15007D);
            return code switch
            {
                0 => (true, "Actualizado"),
                NoApplicableInstaller or UpdateNotApplicable or TechnologyMismatch
                    => (false, "El instalador nuevo no es compatible con el instalado"),
                AdminCannotTouchUserScope
                    => (false, "Está instalado solo para tu usuario: actualízalo desde la app sin administrador"),
                _ => (false, $"winget terminó con el código 0x{code:X8}"),
            };
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new InvalidOperationException(
                "Este equipo no tiene winget. Instala o actualiza «Instalador de aplicación» desde Microsoft Store.");
        }
    }

    private static T Create<T>(Guid clsid)
    {
        const uint LocalServer = 0x4;
        const uint AllowLowerTrustRegistration = 0x04000000;
        var iidInspectable = new Guid("AF86E2E0-B12D-4C6A-9C5A-D7AA65101E90");

        const int ClassNotRegistered = unchecked((int)0x80040154);
        var result = CoCreateInstance(
            clsid, IntPtr.Zero, LocalServer | AllowLowerTrustRegistration, iidInspectable, out var pointer);
        if (result == ClassNotRegistered)
        {
            throw new InvalidOperationException(
                "Este equipo no tiene winget. Instala o actualiza «Instalador de aplicación» desde Microsoft Store.");
        }
        Marshal.ThrowExceptionForHR(result);
        try
        {
            return MarshalInspectable<T>.FromAbi(pointer);
        }
        finally
        {
            Marshal.Release(pointer);
        }
    }

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(
        in Guid clsid, IntPtr outer, uint context, in Guid iid, out IntPtr instance);
}
