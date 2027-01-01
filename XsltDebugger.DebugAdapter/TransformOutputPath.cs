using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace XsltDebugger.DebugAdapter;

internal static class TransformOutputPath
{
    private static readonly XNamespace Xsl = "http://www.w3.org/1999/XSL/Transform";

    /// <summary>
    /// Returns the file the transform result goes to and makes sure its folder exists.
    /// </summary>
    public static string Prepare(string stylesheet)
    {
        var path = XsltEngineManager.OutputPath ?? GetDefault(stylesheet);
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
        return path;
    }

    /// <summary>
    /// Returns an error message when writing to <paramref name="output"/> would destroy an input or cannot work.
    /// </summary>
    public static string? Validate(string output, string stylesheet, string xml)
    {
        if (Directory.Exists(output) || Path.EndsInDirectorySeparator(output))
        {
            return $"\"output\" must be a file path, not a folder: {output}";
        }
        if (IsSameFile(output, stylesheet))
        {
            return $"\"output\" would overwrite the stylesheet: {output}";
        }
        if (IsSameFile(output, xml))
        {
            return $"\"output\" would overwrite the input XML: {output}";
        }
        return null;
    }

    private static string GetDefault(string stylesheet)
    {
        var stylesheetDir = Path.GetDirectoryName(stylesheet) ?? Directory.GetCurrentDirectory();
        return Path.Combine(stylesheetDir, "out", $"{Path.GetFileNameWithoutExtension(stylesheet)}.out{GetExtension(stylesheet)}");
    }

    private static string GetExtension(string stylesheet) =>
        FindOutputMethod(Path.GetFullPath(stylesheet), new HashSet<string>(StringComparer.Ordinal)) switch
        {
            "html" or "xhtml" => ".html",
            "text" => ".txt",
            "json" => ".json",
            _ => ".xml"
        };

    private static string? FindOutputMethod(string stylesheet, HashSet<string> visited)
    {
        if (!visited.Add(stylesheet))
        {
            return null;
        }

        XElement? root;
        try
        {
            root = XDocument.Load(stylesheet).Root;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or XmlException)
        {
            return null;
        }
        if (root == null)
        {
            return null;
        }

        // Named outputs only apply to xsl:result-document, not to the main result.
        var method = root.Elements(Xsl + "output")
            .Where(e => e.Attribute("name") == null)
            .Select(e => e.Attribute("method")?.Value.Trim())
            .LastOrDefault(m => !string.IsNullOrEmpty(m));
        if (method != null)
        {
            return method;
        }

        // Later includes and imports take precedence over earlier ones.
        return root.Elements()
            .Where(e => e.Name == Xsl + "include" || e.Name == Xsl + "import")
            .Reverse()
            .Select(e => ResolveLocalFile(stylesheet, e.Attribute("href")?.Value))
            .Where(path => path != null)
            .Select(path => FindOutputMethod(path!, visited))
            .FirstOrDefault(m => m != null);
    }

    private static string? ResolveLocalFile(string baseFile, string? href) =>
        !string.IsNullOrWhiteSpace(href) && Uri.TryCreate(new Uri(baseFile), href, out var uri) && uri.IsFile
            ? uri.LocalPath
            : null;

    // Windows and macOS file systems ignore case by default, so a case-only difference is treated as the same file.
    private static bool IsSameFile(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
}
