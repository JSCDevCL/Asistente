using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace AsistenteWindows.Ui;

/// <summary>Portapapeles y el prompt estándar para consultar a una IA.</summary>
public static class Portapapeles
{
    public const string Prompt =
        "Eres un técnico experto en Windows. Analiza el informe de mi equipo que aparece abajo. " +
        "Explícame en lenguaje sencillo qué significa cada punto, cuáles son graves y cuáles puedo ignorar, " +
        "su causa probable y los pasos concretos para solucionarlo, de lo más simple a lo más complejo. " +
        "Si te falta información, dime qué dato o comando necesitas.";

    public static string WithPrompt(string report) => Prompt + "\n\n" + report;

    public static void Copy(string text)
    {
        var package = new Windows.ApplicationModel.DataTransfer.DataPackage();
        package.SetText(text);
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
    }

    /// <summary>Botón que copia lo que devuelva <paramref name="text"/> y avisa con «Copiado».</summary>
    public static Button Button(string label, Func<string> text, bool small = false)
    {
        var button = new Button { Content = label };
        if (small)
        {
            button.Padding = new Thickness(10, 2, 10, 3);
            button.FontSize = 12;
        }

        button.Click += async (_, _) =>
        {
            Copy(text());
            button.Content = "Copiado";
            await Task.Delay(2000);
            button.Content = label;
        };
        return button;
    }
}

/// <summary>Lectura cómoda de los JSON que devuelven los scripts de consulta.</summary>
public static class Json
{
    public static string Str(this JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value.ToString().Trim() : "";

    public static int Int(this JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : 0;

    public static long Int64(this JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt64() : 0;

    public static bool Flag(this JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    public static IEnumerable<JsonElement> List(this JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
            : [];
}
