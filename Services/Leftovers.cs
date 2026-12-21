namespace AsistenteWindows.Services;

public sealed record Leftover(string Path, long Size, bool Exact);

/// <summary>Busca carpetas que un programa suele dejar al desinstalarse. Solo propone: borrar lo decide el usuario.</summary>
public static class Leftovers
{
    // Carpetas compartidas por muchos programas: nunca se proponen.
    private static readonly HashSet<string> Shared = new(StringComparer.OrdinalIgnoreCase)
    {
        "microsoft", "windows", "google", "adobe", "intel", "nvidia", "amd", "apple", "common files", "packages",
        "temp", "programs", "microsoftedge", "windowsapps", "modifiablewindowsapps", "systemapps", "dotnet",
        "mozilla", "oracle", "java", "python", "nvidia corporation", "realtek", "asus", "msi", "logitech",
    };

    private static IEnumerable<string> Roots()
    {
        string F(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
        var local = F(Environment.SpecialFolder.LocalApplicationData);
        return new[]
        {
            local, Path.Combine(local, "Programs"), F(Environment.SpecialFolder.ApplicationData),
            F(Environment.SpecialFolder.CommonApplicationData), F(Environment.SpecialFolder.ProgramFiles),
            F(Environment.SpecialFolder.ProgramFilesX86),
        }.Where(p => p.Length > 0 && Directory.Exists(p)).Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private static string Normalize(string text)
        => new(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    public static List<Leftover> Find(string appName)
    {
        var wanted = Normalize(appName);
        var found = new List<Leftover>();
        if (wanted.Length < 4)
        {
            return found;
        }

        foreach (var root in Roots())
        {
            IEnumerable<string> folders;
            try
            {
                folders = Directory.EnumerateDirectories(root).ToList();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var folder in folders)
            {
                var name = Path.GetFileName(folder);
                var normalized = Normalize(name);
                if (normalized.Length < 4 || Shared.Contains(name) || Shared.Contains(normalized))
                {
                    continue;
                }

                var exact = normalized == wanted;
                // «Docker» para «Docker Desktop»: el nombre de la carpeta es el principio del nombre del programa.
                var prefix = normalized.Length >= 6 && wanted.StartsWith(normalized, StringComparison.Ordinal);
                if (!exact && !prefix)
                {
                    continue;
                }

                if ((new DirectoryInfo(folder).Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    continue;
                }
                found.Add(new Leftover(folder, SizeOf(folder), exact));
            }
        }
        return found.OrderByDescending(l => l.Exact).ThenByDescending(l => l.Size).ToList();
    }

    private static long SizeOf(string folder)
    {
        try
        {
            var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
            return new DirectoryInfo(folder).EnumerateFiles("*", options).Sum(f => f.Length);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }
}
