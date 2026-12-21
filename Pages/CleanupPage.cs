using System.Runtime.InteropServices;
using AsistenteWindows.Services;
using AsistenteWindows.Ui;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Pages;

public sealed partial class CleanupPage : ModulePage
{
    private readonly CheckBox _temp = new() { IsChecked = true };
    private readonly CheckBox _bin = new() { IsChecked = false };
    private readonly List<(Browser Browser, CheckBox Box)> _browsers = [];
    private readonly TextBlock _summary = Kit.Muted("Pulsa «Analizar» para saber cuánto se puede liberar.");

    public CleanupPage() : base("Limpieza de disco", "Primero se calcula; nada se borra sin tu confirmación.")
    {
        Actions.Children.Add(Kit.Button("Analizar", AnalyzeAsync));
        Actions.Children.Add(Kit.Button("Limpiar lo marcado", CleanAsync, accent: true));

        _temp.Content = "Archivos temporales del usuario (con más de 24 horas)";
        _bin.Content = "Vaciar la papelera (no se puede deshacer)";
        var options = Kit.Stack(8, _temp, _bin);
        foreach (var browser in BrowserCache.Installed())
        {
            var box = new CheckBox { IsChecked = true, Content = $"Caché de {browser.Name}" };
            Kit.Tip(box, "Solo archivos temporales de páginas ya visitadas. No se tocan contraseñas, cookies, historial ni favoritos. Las webs pueden tardar un poco más en abrir la primera vez.");
            _browsers.Add((browser, box));
            options.Children.Add(box);
        }
        options.Children.Add(_summary);
        Body.Children.Add(Kit.Card(options));

        Body.Children.Add(Kit.ActionCard("Temporales de Windows", $"Vacía {WindowsTemp}. Pide administrador.",
            Kit.Button("Limpiar", () => AdminAsync($"Se borrarán los archivos de {WindowsTemp} que no estén en uso.",
                "del /f /s /q \"%windir%\\Temp\\*\""))));
        Body.Children.Add(Kit.ActionCard("Caché de Windows Update", "Borra descargas ya instaladas. Pide administrador.",
            Kit.Button("Limpiar", () => AdminAsync("Se detendrá Windows Update un momento y se borrarán sus descargas. No lo hagas si hay una actualización en curso.",
                "net stop wuauserv & del /f /s /q \"%windir%\\SoftwareDistribution\\Download\\*\" & net start wuauserv"))));
        Body.Children.Add(Kit.ActionCard("Liberador de espacio de Windows", "La herramienta oficial, con más categorías.",
            Kit.Button("Abrir", () => Shell.Open("cleanmgr.exe"))));
    }

    private static string WindowsTemp => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp");

    private static IEnumerable<FileInfo> OldTempFiles()
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            // No seguir enlaces: podrían apuntar fuera de la carpeta temporal.
            AttributesToSkip = FileAttributes.ReparsePoint,
        };
        var limit = DateTime.Now.AddHours(-24);
        return new DirectoryInfo(Path.GetTempPath())
            .EnumerateFiles("*", options)
            .Where(f => f.LastWriteTime < limit && f.CreationTime < limit);
    }

    private static string Size(long bytes) => bytes >= 1L << 30
        ? $"{bytes / (double)(1L << 30):N1} GB"
        : $"{bytes / (double)(1L << 20):N0} MB";

    private static (long Temp, long Bin) Measure()
    {
        var info = new RecycleBinInfo { Size = Marshal.SizeOf<RecycleBinInfo>() };
        _ = SHQueryRecycleBin(null, ref info);
        return (OldTempFiles().Sum(f => f.Length), info.Bytes);
    }

    private async Task AnalyzeAsync()
    {
        _summary.Text = "Calculando…";
        var (temp, bin) = await Task.Run(Measure);
        var sizes = await Task.Run(() => _browsers.Select(b => BrowserCache.Size(b.Browser)).ToList());
        for (var i = 0; i < _browsers.Count; i++)
        {
            _browsers[i].Box.Content = $"Caché de {_browsers[i].Browser.Name} ({Size(sizes[i])})";
        }
        _summary.Text = $"Temporales: {Size(temp)}   ·   Papelera: {Size(bin)}"
            + (_browsers.Count > 0 ? $"   ·   Navegadores: {Size(sizes.Sum())}" : "");
    }

    private async Task CleanAsync()
    {
        bool temp = _temp.IsChecked == true, bin = _bin.IsChecked == true;
        var chosen = _browsers.Where(b => b.Box.IsChecked == true).Select(b => b.Browser).ToList();
        if (!temp && !bin && chosen.Count == 0)
        {
            return;
        }

        var (tempSize, binSize) = await Task.Run(Measure);
        var text = (temp ? $"• Temporales: {Size(tempSize)}\n" : "")
                 + (bin ? $"• Papelera: {Size(binSize)} (se elimina de forma definitiva)\n" : "");
        foreach (var browser in chosen)
        {
            var size = await Task.Run(() => BrowserCache.Size(browser));
            text += $"• Caché de {browser.Name}: {Size(size)}" + (BrowserCache.IsRunning(browser) ? " (está abierto: lo que use se conservará)" : "") + "\n";
        }
        if (!await Kit.ConfirmAsync(this, "¿Borrar estos archivos?", text, "Borrar"))
        {
            return;
        }

        long freed = 0;
        if (temp)
        {
            freed += await Task.Run(() =>
            {
                long total = 0;
                foreach (var file in OldTempFiles())
                {
                    try
                    {
                        var length = file.Length;
                        file.Delete();
                        total += length;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        // En uso o protegido: se deja.
                    }
                }
                return total;
            });
        }
        foreach (var browser in chosen)
        {
            freed += await Task.Run(() => BrowserCache.Clear(browser));
        }
        if (bin && SHEmptyRecycleBin(IntPtr.Zero, null, 0x7) == 0)
        {
            freed += binSize;
        }

        _summary.Text = $"Liberado: {Size(freed)}";
        ActivityLog.Write($"Limpieza de disco: liberado {Size(freed)}");
    }

    private async Task AdminAsync(string warning, string command)
    {
        if (await Kit.ConfirmAsync(this, "¿Continuar?", warning, "Continuar"))
        {
            Shell.RunAsAdmin(command);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RecycleBinInfo
    {
        public int Size;
        public long Bytes;
        public long Items;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHQueryRecycleBin(string? root, ref RecycleBinInfo info);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBin(IntPtr window, string? root, uint flags);
}
