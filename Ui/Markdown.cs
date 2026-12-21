using System.Text.RegularExpressions;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace AsistenteWindows.Ui;

/// <summary>Muestra el Markdown básico de las notas de una release: títulos, listas, citas, tablas, negrita, código y enlaces.</summary>
public static partial class Markdown
{
    [GeneratedRegex(@"\*\*(.+?)\*\*|`([^`]+)`|\[([^\]]+)\]\(([^)]+)\)")]
    private static partial Regex InlineRegex();

    public static StackPanel Render(string markdown)
    {
        var panel = new StackPanel { Spacing = 6 };
        var inCode = false;
        foreach (var raw in markdown.Replace("\r", "").Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.TrimStart().StartsWith("```"))
            {
                inCode = !inCode;
                continue;
            }

            if (inCode)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = line,
                    FontFamily = new FontFamily("Consolas"),
                    Foreground = Kit.Brush("MutedBrush"),
                    TextWrapping = TextWrapping.Wrap,
                    IsTextSelectionEnabled = true,
                    Margin = new Thickness(12, 0, 0, 0),
                });
                continue;
            }

            if (line.Length == 0 || Regex.IsMatch(line, @"^\s*(---+|\|[\s:|-]+\|)\s*$"))
            {
                continue;
            }

            var heading = Regex.Match(line, @"^(#{1,6})\s+(.*)$");
            if (heading.Success)
            {
                var level = heading.Groups[1].Length;
                var block = Inline(heading.Groups[2].Value, level == 1 ? 18 : level == 2 ? 16 : 14, bold: true);
                block.Margin = new Thickness(0, level == 1 ? 0 : 8, 0, 0);
                panel.Children.Add(block);
            }
            else if (Regex.Match(line, @"^\s*[-*]\s+(.*)$") is { Success: true } bullet)
            {
                panel.Children.Add(Indented("•  ", bullet.Groups[1].Value, 12));
            }
            else if (line.StartsWith('>'))
            {
                var quote = Inline(line.TrimStart('>', ' '), 14, bold: false);
                panel.Children.Add(new Border
                {
                    BorderBrush = Kit.Brush("BrandBrush"),
                    BorderThickness = new Thickness(3, 0, 0, 0),
                    Padding = new Thickness(10, 2, 0, 2),
                    Child = quote,
                });
            }
            else if (line.StartsWith('|'))
            {
                var cells = line.Trim('|').Split('|').Select(c => c.Trim());
                panel.Children.Add(Indented("", string.Join("   ·   ", cells), 12));
            }
            else
            {
                panel.Children.Add(Inline(line, 14, bold: false));
            }
        }
        return panel;
    }

    private static TextBlock Indented(string marker, string text, double left)
    {
        var block = Inline(marker + text, 14, bold: false);
        block.Margin = new Thickness(left, 0, 0, 0);
        return block;
    }

    private static TextBlock Inline(string text, double size, bool bold)
    {
        var block = new TextBlock { FontSize = size, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        if (bold)
        {
            block.FontWeight = FontWeights.SemiBold;
        }

        var last = 0;
        foreach (Match m in InlineRegex().Matches(text))
        {
            if (m.Index > last)
            {
                block.Inlines.Add(new Run { Text = text[last..m.Index] });
            }

            if (m.Groups[1].Success)
            {
                block.Inlines.Add(new Run { Text = m.Groups[1].Value, FontWeight = FontWeights.SemiBold });
            }
            else if (m.Groups[2].Success)
            {
                block.Inlines.Add(new Run { Text = m.Groups[2].Value, FontFamily = new FontFamily("Consolas"), Foreground = Kit.Brush("BrandBrush") });
            }
            else
            {
                var link = new Hyperlink();
                link.Inlines.Add(new Run { Text = m.Groups[3].Value });
                if (Uri.TryCreate(m.Groups[4].Value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
                {
                    link.NavigateUri = uri;
                }
                block.Inlines.Add(link);
            }
            last = m.Index + m.Length;
        }

        if (last < text.Length)
        {
            block.Inlines.Add(new Run { Text = text[last..] });
        }
        return block;
    }
}
