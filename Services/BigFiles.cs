using System.Security.Cryptography;

namespace AsistenteWindows.Services;

public sealed record FoundFile(string Path, long Size, DateTime Created, DateTime Modified);

public sealed record DuplicateGroup(long Size, List<FoundFile> Files);

/// <summary>Busca archivos grandes y copias idénticas. Solo lee: borrar lo decide el usuario.</summary>
public static class BigFiles
{
    private static readonly string[] SkippedFolders =
        ["Windows", "$Recycle.Bin", "System Volume Information", "Program Files", "Program Files (x86)", "ProgramData", "Recovery", "$WinREAgent"];

    /// <summary>Lugares que se pueden revisar. La carpeta de usuario deja fuera AppData, que no es suya.</summary>
    public static IReadOnlyList<(string Name, string Path)> Places()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string Known(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
        var list = new List<(string, string)>
        {
            ("Mi carpeta de usuario", profile),
            ("Descargas", Path.Combine(profile, "Downloads")),
            ("Escritorio", Known(Environment.SpecialFolder.DesktopDirectory)),
            ("Documentos", Known(Environment.SpecialFolder.MyDocuments)),
            ("Imágenes", Known(Environment.SpecialFolder.MyPictures)),
            ("Vídeos", Known(Environment.SpecialFolder.MyVideos)),
            ("Música", Known(Environment.SpecialFolder.MyMusic)),
            ("Todo el disco de Windows", Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\"),
        };
        return list.Where(p => p.Item2.Length > 0 && Directory.Exists(p.Item2)).ToList();
    }

    private static IEnumerable<FoundFile> Enumerate(string root, long minSize, CancellationToken token)
    {
        var skipAppData = Path.GetFullPath(root).TrimEnd('\\').Equals(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        var pending = new Stack<string>();
        pending.Push(root);
        var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System };
        while (pending.Count > 0)
        {
            token.ThrowIfCancellationRequested();
            var dir = pending.Pop();
            IEnumerable<string> subdirs;
            try
            {
                subdirs = Directory.EnumerateDirectories(dir, "*", options).ToList();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var sub in subdirs)
            {
                var name = Path.GetFileName(sub);
                if (SkippedFolders.Contains(name, StringComparer.OrdinalIgnoreCase)
                    || (skipAppData && name.Equals("AppData", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }
                pending.Push(sub);
            }

            IEnumerable<FileInfo> files;
            try
            {
                files = new DirectoryInfo(dir).EnumerateFiles("*", options).ToList();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files)
            {
                long length;
                try
                {
                    length = file.Length;
                }
                catch (IOException)
                {
                    continue;
                }

                if (length >= minSize)
                {
                    yield return new FoundFile(file.FullName, length, file.CreationTime, file.LastWriteTime);
                }
            }
        }
    }

    public static Task<List<FoundFile>> LargestAsync(string root, long minSize, int top, IProgress<string> progress, CancellationToken token)
        => Task.Run(() =>
        {
            var found = new List<FoundFile>();
            foreach (var file in Enumerate(root, minSize, token))
            {
                found.Add(file);
                if (found.Count % 20 == 0)
                {
                    progress.Report($"Buscando… {found.Count} archivos grandes");
                }
            }
            return found.OrderByDescending(f => f.Size).Take(top).ToList();
        }, token);

    public static Task<List<DuplicateGroup>> DuplicatesAsync(string root, long minSize, IProgress<string> progress, CancellationToken token)
        => Task.Run(() =>
        {
            var bySize = new Dictionary<long, List<FoundFile>>();
            var seen = 0;
            foreach (var file in Enumerate(root, minSize, token))
            {
                if (!bySize.TryGetValue(file.Size, out var list))
                {
                    bySize[file.Size] = list = [];
                }
                list.Add(file);
                if (++seen % 200 == 0)
                {
                    progress.Report($"Buscando… {seen} archivos revisados");
                }
            }

            var candidates = bySize.Values.Where(l => l.Count > 1).ToList();
            var groups = new List<DuplicateGroup>();
            var done = 0;
            foreach (var sameSize in candidates)
            {
                token.ThrowIfCancellationRequested();
                progress.Report($"Comparando… {++done} de {candidates.Count} grupos");

                // Primero un trozo del principio: descarta casi todo sin leer los archivos enteros.
                foreach (var sameStart in sameSize.GroupBy(f => Hash(f.Path, 64 * 1024)).Where(g => g.Key is not null && g.Count() > 1))
                {
                    foreach (var identical in sameStart.GroupBy(f => Hash(f.Path, long.MaxValue)).Where(g => g.Key is not null && g.Count() > 1))
                    {
                        groups.Add(new DuplicateGroup(identical.First().Size, identical.OrderBy(f => f.Created).ToList()));
                    }
                }
            }
            return groups.OrderByDescending(g => g.Size * (g.Files.Count - 1)).ToList();
        }, token);

    private static string? Hash(string path, long limit)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 81920, FileOptions.SequentialScan);
            using var sha = SHA256.Create();
            if (limit == long.MaxValue)
            {
                return Convert.ToHexString(sha.ComputeHash(stream));
            }

            var buffer = new byte[Math.Min(limit, 81920)];
            var read = stream.Read(buffer, 0, buffer.Length);
            return Convert.ToHexString(sha.ComputeHash(buffer, 0, read));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
