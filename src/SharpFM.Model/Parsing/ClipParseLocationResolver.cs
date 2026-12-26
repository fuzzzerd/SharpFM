using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace SharpFM.Model.Parsing;

/// <summary>Resolves the /Root/Child[n]/@Attr paths emitted by XmlRoundTripDiff.</summary>
public static class ClipParseLocationResolver
{
    private const int MaxLength = 300;
    private static readonly Regex IndexedSegment = new(
        @"^(?<name>[^\[\]/@]+)\[(?<index>\d+)\]$", RegexOptions.Compiled);

    public static string Resolve(string rawXml, string location) =>
        ResolveSnippet(rawXml, location) ?? "(not found in current XML)";

    public static string? ResolveSnippet(string rawXml, string location)
    {
        XElement root;
        try
        {
            root = XElement.Parse(rawXml);
        }
        catch (XmlException)
        {
            return null;
        }

        return FindSource(root, location) switch
        {
            XAttribute attr => $"{attr.Name.LocalName}=\"{attr.Value}\"".Truncate(MaxLength),
            XElement element => element.ToString().Truncate(MaxLength),
            _ => null,
        };
    }

    internal static (int Line, int Column)? ResolvePosition(XElement root, string location)
    {
        // A document-level diagnostic can show the root snippet without pointing at its opening tag.
        if (location is "" or "/" || FindSource(root, location) is not IXmlLineInfo info || !info.HasLineInfo())
            return null;

        return (info.LineNumber, info.LinePosition);
    }

    private static XObject? FindSource(XElement root, string location)
    {
        var segments = location.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
            return root;
        if (segments[0] != root.Name.LocalName)
            return null;

        var current = root;
        for (var i = 1; i < segments.Length; i++)
        {
            var segment = segments[i];
            if (segment.StartsWith('@'))
            {
                var attribute = segment[1..];
                return i == segments.Length - 1
                    ? current.Attributes().FirstOrDefault(a => a.Name.ToString() == attribute)
                    : null;
            }

            var match = IndexedSegment.Match(segment);
            if (!match.Success || !int.TryParse(match.Groups["index"].Value, out var index) || index < 1)
                return null;

            var name = match.Groups["name"].Value;
            current = current.Elements().Where(e => e.Name.LocalName == name).ElementAtOrDefault(index - 1);
            if (current is null)
                return null;
        }

        return current;
    }
}
