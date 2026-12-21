using Microsoft.VisualBasic.FileIO;

namespace AsistenteWindows.Services;

/// <summary>Envía archivos y carpetas a la papelera de Windows, de modo que se pueden recuperar.</summary>
public static class Trash
{
    public static void Recycle(string path)
    {
        if (Directory.Exists(path))
        {
            FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }
        else if (File.Exists(path))
        {
            FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }
    }
}
