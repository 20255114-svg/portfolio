using System.Text.RegularExpressions;

namespace Portfolio.Models;

public class Project
{
    private static readonly Regex TagRegex = new(@"(?<![\w&])#([A-Za-z][\w-]{1,24})", RegexOptions.Compiled);

    public int ProjectId { get; set; }
    public int CourseId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string? YoutubeUrl { get; set; }
    public bool Featured { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Filled by joins (not columns of the project table)
    public string CourseCode { get; set; } = "";
    public string CourseName { get; set; } = "";
    public string? CoverPath { get; set; }
    public int FileCount { get; set; }

    /// <summary>Tags are written in the description as #tag (for example #csharp #postgres).</summary>
    public IEnumerable<string> Tags =>
        TagRegex.Matches(Description ?? "").Select(m => m.Groups[1].Value)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(6);

    public string Excerpt(int max)
    {
        var t = (Description ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
        return t.Length <= max ? t : t[..max].TrimEnd() + "...";
    }
}