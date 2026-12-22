using System.ComponentModel;
using System.Runtime.InteropServices;

namespace AsistenteWindows.Services;

/// <summary>Conexión temporal a una carpeta compartida (SMB). Las credenciales no se guardan.</summary>
public static class NetworkShare
{
    public static bool IsNetworkPath(string path) => path.StartsWith(@"\\", StringComparison.Ordinal);

    /// <summary>De \\servidor\recurso\carpeta se queda con \\servidor\recurso, que es a lo que se conecta.</summary>
    public static string Root(string path)
    {
        var parts = path.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 ? $@"\\{parts[0]}\{parts[1]}" : path;
    }

    public static void Connect(string path, string user, string password)
    {
        const int disk = 1, temporary = 4;
        var resource = new NetResource { Type = disk, RemoteName = Root(path) };
        var code = WNetAddConnection2(ref resource, password, user, temporary);
        if (code != 0)
        {
            throw new InvalidOperationException(new Win32Exception(code).Message);
        }
        ActivityLog.Write($"Conectado a {resource.RemoteName} como {user}");
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NetResource
    {
        public int Scope;
        public int Type;
        public int DisplayType;
        public int Usage;
        public string? LocalName;
        public string? RemoteName;
        public string? Comment;
        public string? Provider;
    }

    [DllImport("mpr.dll", EntryPoint = "WNetAddConnection2W", CharSet = CharSet.Unicode)]
    private static extern int WNetAddConnection2(ref NetResource resource, string? password, string? user, int flags);
}
