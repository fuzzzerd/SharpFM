using System;
using System.Text.RegularExpressions;

namespace SharpFM.ViewModels;

internal static class XmlSourceSnippet
{
    internal static string Extract(string xml, int line, int contextLines = 3)
    {
        var first = Math.Max(1, line - contextLines);
        var start = 0;
        var current = 1;
        foreach (var newline in Regex.EnumerateMatches(xml, @"\r\n|[\r\n]"))
        {
            if (current == line + contextLines)
                return xml[start..newline.Index];

            current++;
            if (current == first)
                start = newline.Index + newline.Length;
        }

        return current < line ? string.Empty : xml[start..];
    }
}
