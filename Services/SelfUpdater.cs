using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AsistenteWindows.Services;

/// <summary>Una versión publicada en GitHub Releases.</summary>
public sealed record AppRelease(Version Version, string Tag, string Notes, string AssetName, string DownloadUrl, string? Sha256, long Size);

/// <summary>Busca e instala nuevas versiones de la propia app desde las Releases de GitHub.</summary>
public static class SelfUpdater
{
    private static readonly HttpClient Http = CreateClient();

    public static Version Current { get; } = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);

    /// <summary>Última versión nueva encontrada en esta sesión (null si no hay o aún no se buscó).</summary>
    public static AppRelease? Available { get; private set; }

    public static string CurrentText => $"{Current.Major}.{Current.Minor}.{Math.Max(Current.Build, 0)}";

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("JSCDevAsistente");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    public static bool IsValidRepository(string repo)
        => System.Text.RegularExpressions.Regex.IsMatch(repo, @"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$");

    /// <summary>Consulta la última release. Devuelve null si no hay una más nueva que la instalada.</summary>
    public static async Task<AppRelease?> CheckAsync(string repo)
    {
        if (!IsValidRepository(repo))
        {
            throw new InvalidOperationException("El repositorio debe tener el formato usuario/repositorio.");
        }

        using var response = await Http.GetAsync($"https://api.github.com/repos/{repo}/releases/latest");
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            // Aún no hay ninguna release publicada: no hay nada que instalar.
            Available = null;
            return null;
        }

        response.EnsureSuccessStatusCode();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        var tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var version))
        {
            throw new InvalidOperationException($"La etiqueta «{tag}» no es una versión válida (usa algo como v1.2.0).");
        }

        if (version <= new Version(Current.Major, Current.Minor, Math.Max(Current.Build, 0)))
        {
            Available = null;
            return null;
        }

        var assets = root.GetProperty("assets").EnumerateArray()
            .Where(a => a.GetProperty("name").GetString()!.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var asset = assets.FirstOrDefault(a => a.GetProperty("name").GetString()!.Contains("win-x64", StringComparison.OrdinalIgnoreCase));
        if (asset.ValueKind == JsonValueKind.Undefined && assets.Count > 0)
        {
            asset = assets[0];
        }

        if (asset.ValueKind == JsonValueKind.Undefined)
        {
            throw new InvalidOperationException($"La release {tag} no tiene ningún archivo .zip para descargar.");
        }

        string? sha = null;
        if (asset.TryGetProperty("digest", out var digest) && digest.GetString() is { } text
            && text.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
        {
            sha = text[7..];
        }

        Available = new AppRelease(version, tag, root.GetProperty("body").GetString() ?? "",
            asset.GetProperty("name").GetString()!, asset.GetProperty("browser_download_url").GetString()!,
            sha, asset.GetProperty("size").GetInt64());
        return Available;
    }

    /// <summary>
    /// Descarga la release, la comprueba y deja un script que reemplaza los archivos cuando la app se cierre.
    /// Después hay que cerrar la app (el script espera y la vuelve a abrir).
    /// </summary>
    public static async Task PrepareAsync(AppRelease release, IProgress<double> progress)
    {
        var work = Directory.CreateTempSubdirectory("jsc-update-").FullName;
        var zip = Path.Combine(work, release.AssetName);

        using (var response = await Http.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead))
        {
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength ?? release.Size;
            await using var input = await response.Content.ReadAsStreamAsync();
            await using var output = File.Create(zip);
            var buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await input.ReadAsync(buffer)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read));
                done += read;
                if (total > 0)
                {
                    progress.Report((double)done / total);
                }
            }
        }

        if (release.Sha256 is not null)
        {
            await using var stream = File.OpenRead(zip);
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream));
            if (!hash.Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(zip);
                throw new InvalidOperationException("La descarga no coincide con la firma (SHA-256) publicada. No se instaló nada.");
            }
        }

        var extracted = Path.Combine(work, "nuevo");
        ZipFile.ExtractToDirectory(zip, extracted);

        // Algunos zip traen una carpeta raíz: se usa la que contiene el ejecutable.
        var exeName = Path.GetFileName(Environment.ProcessPath!);
        var source = extracted;
        if (!File.Exists(Path.Combine(source, exeName)))
        {
            source = Directory.GetDirectories(extracted).FirstOrDefault(d => File.Exists(Path.Combine(d, exeName)))
                ?? throw new InvalidOperationException($"El archivo descargado no contiene {exeName}.");
        }

        const string script = """
            param($ProcessId, $Source, $Target, $Exe, $Work)
            Wait-Process -Id $ProcessId -Timeout 60 -ErrorAction SilentlyContinue
            Start-Sleep -Seconds 1
            & robocopy.exe $Source $Target /E /R:5 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
            Start-Process -FilePath $Exe
            Start-Sleep -Seconds 3
            Remove-Item -LiteralPath $Work -Recurse -Force -ErrorAction SilentlyContinue
            """;
        var scriptPath = Path.Combine(work, "actualizar.ps1");
        await File.WriteAllTextAsync(scriptPath, script, new UTF8Encoding(true));

        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in new[]
                 {
                     "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-File", scriptPath,
                     Environment.ProcessId.ToString(), source, AppContext.BaseDirectory.TrimEnd('\\'),
                     Environment.ProcessPath!, work,
                 })
        {
            info.ArgumentList.Add(argument);
        }

        Process.Start(info);
        ActivityLog.Write($"Actualización de la app a {release.Tag} preparada");
    }
}
