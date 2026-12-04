using System.Text.RegularExpressions;

namespace Portfolio.Services;

/// <summary>Small helpers: file kinds, safe names, YouTube ids, "time ago" labels.</summary>
public static class MediaHelper
{
    public const string YouTubePattern =
        @"^(https?://)?(www\.|m\.)?(youtube\.com/(watch\?v=|embed/|shorts/)|youtu\.be/)[A-Za-z0-9_-]{11}([&?#].*)?$";

    public const string GithubPattern =
        @"^https://(www\.)?github\.com/[A-Za-z0-9_.-]+(/[A-Za-z0-9_.-]+)*/?$";

    public static readonly Regex GithubRegex = new(GithubPattern, RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex YouTubeIdRegex =
        new(@"(?:v=|embed/|shorts/|youtu\.be/)([A-Za-z0-9_-]{11})", RegexOptions.Compiled);

    private static readonly HashSet<string> ImageExt = new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".svg" };
    private static readonly HashSet<string> VideoExt = new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".webm", ".mov" };
    private static readonly HashSet<string> DocExt = new(StringComparer.OrdinalIgnoreCase) { ".doc", ".docx" };
    private static readonly HashSet<string> TextExt = new(StringComparer.OrdinalIgnoreCase) { ".txt", ".md" };

    public static bool IsLink(string path) => path.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                                           || path.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    public static string Kind(string path)
    {
        if (IsLink(path)) return path.Contains("github.com", StringComparison.OrdinalIgnoreCase) ? "github" : "link";
        var ext = Path.GetExtension(path);
        if (ImageExt.Contains(ext)) return "image";
        if (VideoExt.Contains(ext)) return "video";
        if (ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase)) return "pdf";
        if (DocExt.Contains(ext)) return "doc";
        if (TextExt.Contains(ext)) return "text";
        return "file";
    }

    public static string KindLabel(string kind) => kind switch
    {
        "image" => "Image",
        "video" => "Video",
        "pdf" => "PDF document",
        "doc" => "Word document",
        "text" => "Text file",
        "github" => "GitHub repository",
        "link" => "Link",
        _ => "File"
    };

    public static string Badge(string kind) => kind switch
    {
        "image" => "IMG",
        "video" => "VID",
        "pdf" => "PDF",
        "doc" => "DOCX",
        "text" => "TXT",
        "github" => "GIT",
        "link" => "URL",
        _ => "FILE"
    };

    public static bool IsAllowed(string fileName)
    {
        var ext = Path.GetExtension(fileName);
        return ImageExt.Contains(ext) || VideoExt.Contains(ext) || DocExt.Contains(ext) || TextExt.Contains(ext)
               || ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase);
    }

    public static string SafeName(string fileName)
    {
        var name = Path.GetFileName(fileName ?? "");
        name = Regex.Replace(name, @"[^A-Za-z0-9._-]+", "-").Trim('-');
        if (name.Length > 80) name = name[^80..];
        return name.Length == 0 ? "file" : name;
    }

    /// <summary>Stored names look like "a1b2c3d4-report.pdf"; this removes the 8-character prefix.</summary>
    public static string DisplayName(string path)
    {
        if (IsLink(path)) return path.Replace("https://", "").Replace("http://", "").TrimEnd('/');
        var name = Path.GetFileName(path);
        return name.Length > 9 && name[8] == '-' ? name[9..] : name;
    }

    public static string? YouTubeId(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var m = YouTubeIdRegex.Match(url);
        return m.Success ? m.Groups[1].Value : null;
    }

    public static string TimeAgo(DateTime utc)
    {
        var span = DateTime.UtcNow - utc.ToUniversalTime();
        static string Plural(int n, string unit) => n + " " + unit + (n == 1 ? "" : "s") + " ago";
        if (span.TotalMinutes < 1) return "just now";
        if (span.TotalMinutes < 60) return Plural((int)span.TotalMinutes, "minute");
        if (span.TotalHours < 24) return Plural((int)span.TotalHours, "hour");
        if (span.TotalDays < 30) return Plural((int)span.TotalDays, "day");
        if (span.TotalDays < 365) return Plural((int)(span.TotalDays / 30), "month");
        return Plural((int)(span.TotalDays / 365), "year");
    }
}