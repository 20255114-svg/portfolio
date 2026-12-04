using Portfolio.Services;

namespace Portfolio.Models;

/// <summary>One row of project_image. image_path holds a Storage path (uploaded file) or a GitHub URL.</summary>
public class ProjectImage
{
    public int ProjectImageId { get; set; }
    public int ProjectId { get; set; }
    public string ImagePath { get; set; } = "";

    // Filled by joins
    public string? ProjectTitle { get; set; }
    public string? CourseCode { get; set; }

    public string Kind => MediaHelper.Kind(ImagePath);
    public string DisplayName => MediaHelper.DisplayName(ImagePath);
}