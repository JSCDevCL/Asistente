using Microsoft.Management.Deployment;

namespace AsistenteWindows.Services;

/// <summary>Buscar, instalar y desinstalar con la API de winget.</summary>
public static partial class WingetService
{
    private static readonly Guid UninstallOptionsClsid = new("E1D9A11E-9F85-4D87-9C17-2B93143ADB8D");
    private static readonly Guid PackageMatchFilterClsid = new("D02C9DAF-99DC-429C-B503-4E504E4AB000");

    /// <summary>Todo lo que hay instalado en el equipo.</summary>
    public static Task<IReadOnlyList<WingetApp>> GetInstalledAsync()
        => FindAsync(CompositeSearchBehavior.LocalCatalogs, Create<FindPackagesOptions>(FindPackagesOptionsClsid));

    /// <summary>Busca por nombre o identificador en el catálogo de winget.</summary>
    public static Task<IReadOnlyList<WingetApp>> SearchAsync(string text)
    {
        var options = Create<FindPackagesOptions>(FindPackagesOptionsClsid);
        options.Selectors.Add(Filter(PackageMatchField.CatalogDefault, PackageFieldMatchOption.ContainsCaseInsensitive, text));
        options.ResultLimit = 60;
        return FindAsync(CompositeSearchBehavior.RemotePackagesFromAllCatalogs, options);
    }

    /// <summary>Datos de una lista concreta de identificadores (el kit).</summary>
    public static Task<IReadOnlyList<WingetApp>> GetByIdsAsync(IEnumerable<string> ids)
    {
        var options = Create<FindPackagesOptions>(FindPackagesOptionsClsid);
        foreach (var id in ids)
        {
            options.Selectors.Add(Filter(PackageMatchField.Id, PackageFieldMatchOption.EqualsCaseInsensitive, id));
        }
        return FindAsync(CompositeSearchBehavior.RemotePackagesFromAllCatalogs, options);
    }

    public static async Task<(bool Success, string Message)> InstallAsync(WingetApp app)
    {
        var options = Create<InstallOptions>(InstallOptionsClsid);
        options.PackageInstallMode = PackageInstallMode.Default;
        options.AcceptPackageAgreements = true;
        var result = await Create<PackageManager>(PackageManagerClsid).InstallPackageAsync(app.Package, options);
        return result.Status == InstallResultStatus.Ok
            ? (true, result.RebootRequired ? "Instalado: reinicia el PC" : "Instalado")
            : (false, $"No se instaló: {result.Status} (código {result.InstallerErrorCode})");
    }

    public static async Task<(bool Success, string Message)> UninstallAsync(WingetApp app)
    {
        var options = Create<UninstallOptions>(UninstallOptionsClsid);
        var result = await Create<PackageManager>(PackageManagerClsid).UninstallPackageAsync(app.Package, options);
        return result.Status == UninstallResultStatus.Ok
            ? (true, result.RebootRequired ? "Desinstalado: reinicia el PC" : "Desinstalado")
            : (false, $"No se desinstaló: {result.Status} (código {result.UninstallerErrorCode})");
    }

    private static PackageMatchFilter Filter(PackageMatchField field, PackageFieldMatchOption option, string value)
    {
        var filter = Create<PackageMatchFilter>(PackageMatchFilterClsid);
        filter.Field = field;
        filter.Option = option;
        filter.Value = value;
        return filter;
    }

    private static Task<IReadOnlyList<WingetApp>> FindAsync(CompositeSearchBehavior behavior, FindPackagesOptions find)
        => Task.Run(async () =>
        {
            var manager = Create<PackageManager>(PackageManagerClsid);
            var options = Create<CreateCompositePackageCatalogOptions>(CompositeCatalogOptionsClsid);
            var catalogs = manager.GetPackageCatalogs();
            for (var i = 0; i < catalogs.Count; i++)
            {
                // La búsqueda usa solo el catálogo comunitario; lo instalado, todos.
                if (behavior == CompositeSearchBehavior.LocalCatalogs || catalogs[i].Info.Name == "winget")
                {
                    options.Catalogs.Add(catalogs[i]);
                }
            }
            options.CompositeSearchBehavior = behavior;

            var connection = await manager.CreateCompositePackageCatalog(options).ConnectAsync();
            if (connection.Status != ConnectResultStatus.Ok)
            {
                throw new InvalidOperationException($"No se pudo conectar con winget ({connection.Status}).");
            }
            var search = await connection.PackageCatalog.FindPackagesAsync(find);
            if (search.Status != FindPackagesResultStatus.Ok)
            {
                throw new InvalidOperationException($"winget no pudo completar la búsqueda ({search.Status}).");
            }

            var apps = new List<WingetApp>();
            for (var i = 0; i < search.Matches.Count; i++)
            {
                var package = search.Matches[i].CatalogPackage;
                var installed = package.InstalledVersion;
                var version = installed?.Version ?? package.DefaultInstallVersion?.Version ?? "";
                apps.Add(new WingetApp(package, package.Name, package.Id, version, installed is not null));
            }
            return (IReadOnlyList<WingetApp>)apps.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        });
}

public sealed record WingetApp(CatalogPackage Package, string Name, string Id, string Version, bool IsInstalled);
