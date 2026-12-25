using AsistenteWindows.Ui;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace AsistenteWindows.Services;

public enum ThreatFix { None, Notification, RunEntry, Task, Shortcut, Exclusion }

/// <summary>Algo encontrado en la revisión. Con <c>Fix</c> distinto de None se puede quitar.</summary>
public sealed record Finding(string Group, string Title, string Detail, ThreatFix Fix = ThreatFix.None, string Target = "", string Extra = "");

/// <summary>
/// Busca lo que suele causar los avisos falsos de «tu equipo tiene virus»: permisos de notificación, extensiones,
/// páginas de inicio, arranques raros, accesos directos alterados y ajustes cambiados. No decide que algo sea un virus.
/// </summary>
public static partial class ThreatScan
{
    public const string Notifications = "Páginas que pueden enviar notificaciones";
    public const string Extensions = "Extensiones del navegador";
    public const string Pages = "Inicio y buscador del navegador";
    public const string Startup = "Arranques y tareas sospechosos";
    public const string Shortcuts = "Accesos directos que abren una web";
    public const string Settings = "Ajustes del sistema cambiados";

    public static string UsersRoot { get; set; } =
        Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))!;

    public static readonly (string Name, string Folder, string Process)[] Browsers =
    [
        ("Chrome", @"AppData\Local\Google\Chrome\User Data", "chrome"),
        ("Edge", @"AppData\Local\Microsoft\Edge\User Data", "msedge"),
        ("Brave", @"AppData\Local\BraveSoftware\Brave-Browser\User Data", "brave"),
    ];

    private static string RemovedFile => Path.Combine(ActivityLog.MachineFolder, "amenazas-quitadas.json");

    [GeneratedRegex("""https?://|\bmshta\b|\bwscript\b|\bcscript\b|-enc(odedcommand)?\b|\bfrombase64|\\Temp\\|\\Users\\Public\\|cmd(\.exe)?"? /c start""", RegexOptions.IgnoreCase)]
    private static partial Regex Odd();

    [GeneratedRegex("""\\AppData\\|\\ProgramData\\""", RegexOptions.IgnoreCase)]
    private static partial Regex UserFolder();

    /// <summary>Muchos programas legítimos viven en AppData: ahí solo se señala lo que no está firmado.</summary>
    public static bool IsSuspicious(string command, bool signed)
        => Odd().IsMatch(command) || (!signed && UserFolder().IsMatch(command));

    // ---------- Navegadores ----------

    public static List<Finding> ScanBrowsers()
    {
        var found = new List<Finding>();
        foreach (var user in Folders(UsersRoot))
        {
            foreach (var browser in Browsers)
            {
                var data = Path.Combine(user, browser.Folder);
                foreach (var profile in Folders(data).Where(f => Path.GetFileName(f) is var n && (n == "Default" || n.StartsWith("Profile "))))
                {
                    var where = $"{browser.Name} · {Path.GetFileName(user)} · {Path.GetFileName(profile)}";
                    ScanProfile(found, profile, where);
                }
            }
        }
        return found;
    }

    private static void ScanProfile(List<Finding> found, string profile, string where)
    {
        var preferences = Path.Combine(profile, "Preferences");
        var prefs = Read(preferences);
        if (prefs?["profile"]?["content_settings"]?["exceptions"]?["notifications"] is JsonObject sites)
        {
            foreach (var (key, value) in sites)
            {
                // 1 = permitido.
                if (value?["setting"] is JsonValue setting && setting.TryGetValue(out int allowed) && allowed == 1)
                {
                    found.Add(new(Notifications, key.Split(',')[0].Replace(":443", ""), where, ThreatFix.Notification, preferences, key));
                }
            }
        }

        // El inicio y el buscador están protegidos por el navegador: se muestran para cambiarlos en él.
        foreach (var source in new[] { prefs, Read(Path.Combine(profile, "Secure Preferences")) })
        {
            if (source?["session"]?["startup_urls"] is JsonArray urls)
            {
                foreach (var url in urls)
                {
                    Add(found, new(Pages, "Abre al iniciar: " + url, where));
                }
            }
            if (source?["homepage"] is JsonValue home && home.ToString().Length > 0)
            {
                Add(found, new(Pages, "Página principal: " + home, where));
            }
            if (source?["default_search_provider_data"]?["template_url_data"]?["url"] is JsonValue search)
            {
                Add(found, new(Pages, "Buscador: " + search, where));
            }
        }

        foreach (var extension in Folders(Path.Combine(profile, "Extensions")))
        {
            var version = Folders(extension).OrderByDescending(f => f).FirstOrDefault();
            if (version is null || Read(Path.Combine(version, "manifest.json")) is not JsonObject manifest)
            {
                continue;
            }
            var all = manifest.ToJsonString();
            var broad = all.Contains("<all_urls>") || all.Contains("*://*/*");
            found.Add(new(Extensions, ExtensionName(version, manifest),
                $"{where} · {Path.GetFileName(extension)}{(broad ? " · puede leer todas las páginas" : "")}"));
        }
    }

    private static string ExtensionName(string folder, JsonObject manifest)
    {
        var name = manifest["name"]?.ToString() ?? "(sin nombre)";
        if (!name.StartsWith("__MSG_"))
        {
            return name;
        }
        var key = name[6..].TrimEnd('_');
        var locale = manifest["default_locale"]?.ToString() ?? "en";
        var messages = Read(Path.Combine(folder, "_locales", locale, "messages.json")) as JsonObject;
        var entry = messages?.FirstOrDefault(m => m.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Value;
        return entry?["message"]?.ToString() ?? name;
    }

    private static void Add(List<Finding> found, Finding finding)
    {
        if (!found.Contains(finding))
        {
            found.Add(finding);
        }
    }

    private static string[] Folders(string path)
    {
        try
        {
            return Directory.Exists(path) ? Directory.GetDirectories(path) : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static JsonNode? Read(string file)
    {
        try
        {
            return File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file)) : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Navegadores abiertos que habría que cerrar antes de quitar permisos: si no, los vuelven a escribir.</summary>
    public static List<string> OpenBrowsers(IEnumerable<Finding> chosen)
    {
        var files = chosen.Where(f => f.Fix == ThreatFix.Notification).Select(f => f.Target).ToList();
        return [.. Browsers.Where(b => files.Any(f => f.Contains(b.Folder, StringComparison.OrdinalIgnoreCase))
            && Process.GetProcessesByName(b.Process).Length > 0).Select(b => b.Name)];
    }

    public static async Task CloseBrowsersAsync(IEnumerable<string> names)
    {
        foreach (var browser in Browsers.Where(b => names.Contains(b.Name)))
        {
            foreach (var process in Process.GetProcessesByName(browser.Process))
            {
                process.CloseMainWindow();
            }
            await Task.Delay(2000);
            foreach (var process in Process.GetProcessesByName(browser.Process))
            {
                try
                {
                    process.Kill();
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    // Ya terminó o no se puede cerrar: al quitar se avisará.
                }
            }
        }
        await Task.Delay(1000);
    }

    public static void RemoveNotifications(string preferences, IEnumerable<string> keys)
    {
        var root = JsonNode.Parse(File.ReadAllText(preferences))!;
        var sites = (JsonObject)root["profile"]!["content_settings"]!["exceptions"]!["notifications"]!;
        File.Copy(preferences, preferences + ".antes-de-limpiar", overwrite: true);
        foreach (var key in keys)
        {
            sites.Remove(key);
        }
        File.WriteAllText(preferences, root.ToJsonString());
    }

    // ---------- Sistema ----------

    private const string SystemScript = """
        function Exe($c) { if ($c -match '^\s*"([^"]+)"') { $matches[1] } elseif ($c -match '^\s*(.+?\.exe)') { $matches[1] } else { '' } }
        function Signed($c) { $e = [Environment]::ExpandEnvironmentVariables((Exe $c)); [bool]($e -and (Test-Path -LiteralPath $e) -and (Get-AuthenticodeSignature -LiteralPath $e).Status -eq 'Valid') }
        $runs = @(); $policies = @(); $proxy = @()
        $roots = @('HKEY_LOCAL_MACHINE') + @(Get-ChildItem Registry::HKEY_USERS -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -match '^S-1-(5-21|12-1)-[\d-]+$' } | ForEach-Object { $_.Name })
        foreach ($root in $roots) {
          foreach ($sub in 'SOFTWARE\Microsoft\Windows\CurrentVersion\Run', 'SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce', 'SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run') {
            $key = Get-Item "Registry::$root\$sub" -ErrorAction SilentlyContinue
            if ($key) { foreach ($n in $key.GetValueNames()) { $c = "$($key.GetValue($n))"; $runs += @{ key = "$root\$sub"; name = $n; command = $c; signed = (Signed $c) } } }
          }
          foreach ($b in 'Google\Chrome', 'Microsoft\Edge') {
            foreach ($list in 'ExtensionInstallForcelist', 'NotificationsAllowedForUrls') {
              $key = Get-Item "Registry::$root\SOFTWARE\Policies\$b\$list" -ErrorAction SilentlyContinue
              if ($key) { foreach ($n in $key.GetValueNames()) { $policies += "$b $($list): $($key.GetValue($n))" } }
            }
          }
          $i = Get-ItemProperty "Registry::$root\SOFTWARE\Microsoft\Windows\CurrentVersion\Internet Settings" -ErrorAction SilentlyContinue
          if ($i.ProxyEnable -eq 1) { $proxy += "Proxy activo: $($i.ProxyServer)" }
          if ($i.AutoConfigURL) { $proxy += "Script de configuración de proxy: $($i.AutoConfigURL)" }
        }
        $tasks = @(Get-ScheduledTask -ErrorAction SilentlyContinue | Where-Object { $_.TaskPath -notlike '\Microsoft\*' -and $_.State -ne 'Disabled' } | ForEach-Object {
          $t = $_
          foreach ($a in $t.Actions) { if ($a.Execute) { $c = "$($a.Execute) $($a.Arguments)"; @{ path = $t.TaskPath; name = $t.TaskName; command = $c; signed = (Signed $a.Execute) } } }
        })
        $shell = New-Object -ComObject WScript.Shell
        $places = @("$env:PUBLIC\Desktop", "$env:ProgramData\Microsoft\Windows\Start Menu") + @(Get-ChildItem "$env:SystemDrive\Users" -Directory -ErrorAction SilentlyContinue | ForEach-Object {
          "$($_.FullName)\Desktop"; "$($_.FullName)\OneDrive\Desktop"; "$($_.FullName)\AppData\Roaming\Microsoft\Windows\Start Menu"; "$($_.FullName)\AppData\Roaming\Microsoft\Internet Explorer\Quick Launch" })
        $links = @($places | Where-Object { Test-Path -LiteralPath $_ } | ForEach-Object { Get-ChildItem -LiteralPath $_ -Filter *.lnk -Recurse -ErrorAction SilentlyContinue } | ForEach-Object {
          $l = $shell.CreateShortcut($_.FullName)
          if ($l.TargetPath -match '\\(chrome|msedge|firefox|brave|iexplore|opera|launcher)\.exe$' -and $l.Arguments -match 'https?://') { @{ path = $_.FullName; arguments = $l.Arguments } }
        })
        $exclusions = @()
        try { $m = Get-MpPreference -ErrorAction Stop
          foreach ($kind in 'ExclusionPath', 'ExclusionProcess', 'ExclusionExtension') { foreach ($v in $m.$kind) { if ($v -and $v -notlike 'N/A*') { $exclusions += @{ kind = $kind; value = $v } } } } } catch { }
        $hosts = @(Get-Content "$env:SystemRoot\System32\drivers\etc\hosts" -ErrorAction SilentlyContinue | Where-Object { $_.Trim() -and -not $_.Trim().StartsWith('#') } | ForEach-Object { "$_" })
        @{ runs = @($runs); tasks = @($tasks); links = @($links); exclusions = @($exclusions); policies = @($policies); proxy = @($proxy); hosts = @($hosts) }
        """;

    public static async Task<List<Finding>> ScanSystemAsync()
    {
        var data = await Shell.QueryAsync(SystemScript);
        var found = new List<Finding>();
        foreach (var run in data.List("runs").Where(r => IsSuspicious(r.Str("command"), r.Flag("signed"))))
        {
            found.Add(new(Startup, "Al iniciar: " + run.Str("name"), run.Str("command"), ThreatFix.RunEntry, run.Str("key"), run.Str("name")));
        }
        foreach (var task in data.List("tasks").Where(t => IsSuspicious(t.Str("command"), t.Flag("signed"))))
        {
            found.Add(new(Startup, "Tarea: " + task.Str("name"), task.Str("command"), ThreatFix.Task, task.Str("path"), task.Str("name")));
        }
        foreach (var link in data.List("links"))
        {
            found.Add(new(Shortcuts, Path.GetFileNameWithoutExtension(link.Str("path")), $"{link.Str("path")} → {link.Str("arguments")}",
                ThreatFix.Shortcut, link.Str("path"), link.Str("arguments")));
        }
        foreach (var exclusion in data.List("exclusions"))
        {
            found.Add(new(Settings, "Defender no analiza: " + exclusion.Str("value"), "Exclusión del antivirus",
                ThreatFix.Exclusion, exclusion.Str("kind"), exclusion.Str("value")));
        }
        foreach (var (name, title) in new[] { ("policies", "Directiva del navegador"), ("proxy", "Conexión"), ("hosts", "Archivo hosts") })
        {
            foreach (var line in data.GetProperty(name).EnumerateArray())
            {
                Add(found, new(Settings, line.GetString()!, title));
            }
        }
        return found;
    }

    // ---------- Limpieza ----------

    /// <summary>Quita lo marcado y lo anota. Devuelve los problemas; vacío si todo salió bien.</summary>
    public static async Task<List<string>> RemoveAsync(IReadOnlyList<Finding> chosen)
    {
        var errors = new List<string>();
        var removed = new List<Finding>();
        foreach (var group in chosen.Where(f => f.Fix == ThreatFix.Notification).GroupBy(f => f.Target))
        {
            try
            {
                if (OpenBrowsers(group).Count > 0)
                {
                    errors.Add("El navegador sigue abierto: " + group.First().Detail);
                    continue;
                }
                RemoveNotifications(group.Key, group.Select(f => f.Extra));
                removed.AddRange(group);
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                errors.Add($"{group.First().Detail}: {ex.Message}");
            }
        }

        foreach (var finding in chosen.Where(f => f.Fix is not (ThreatFix.Notification or ThreatFix.None)))
        {
            var target = Shell.PsQuote(finding.Target);
            var extra = Shell.PsQuote(finding.Extra);
            var command = finding.Fix switch
            {
                ThreatFix.RunEntry => $"Remove-ItemProperty -LiteralPath {Shell.PsQuote("Registry::" + finding.Target)} -Name {extra}",
                // Las tareas se desactivan, no se borran.
                ThreatFix.Task => $"Disable-ScheduledTask -TaskPath {target} -TaskName {extra} | Out-Null",
                ThreatFix.Shortcut => $"$l = (New-Object -ComObject WScript.Shell).CreateShortcut({target}); $l.Arguments = ''; $l.Save()",
                _ => $"Remove-MpPreference -{(finding.Target is "ExclusionProcess" or "ExclusionExtension" ? finding.Target : "ExclusionPath")} {extra}",
            };
            var (code, output) = await Shell.PowerShellAsync("$ErrorActionPreference='Stop'; " + command);
            if (code == 0)
            {
                removed.Add(finding);
            }
            else
            {
                errors.Add($"{finding.Title}: {output.Trim().Split('\n')[0].Trim()}");
            }
        }

        Record(removed);
        ActivityLog.Write($"Virus y amenazas: {removed.Count} elementos quitados, {errors.Count} errores");
        return errors;
    }

    private static void Record(List<Finding> removed)
    {
        if (removed.Count == 0)
        {
            return;
        }
        var list = Read(RemovedFile) as JsonArray ?? [];
        foreach (var f in removed)
        {
            list.Add(new JsonObject
            {
                ["fecha"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                ["tipo"] = f.Fix.ToString(),
                ["nombre"] = f.Title,
                ["detalle"] = f.Detail,
                ["origen"] = f.Target,
                ["valor"] = f.Extra,
            });
        }
        Directory.CreateDirectory(ActivityLog.MachineFolder);
        File.WriteAllText(RemovedFile, list.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }
}
