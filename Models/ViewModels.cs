using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Portfolio.Services;

namespace Portfolio.Models;

public record EmptyStateModel(string Title, string Text, string? Url = null, string? Cta = null);

public class HomeViewModel
{
    public List<Course> Courses { get; set; } = new();
    public List<Project> Featured { get; set; } = new();
    public bool HasCv { get; set; }
    public string CvFile { get; set; } = "";
}

public class CourseDetailsViewModel
{
    public Course Course { get; set; } = new();
    public List<Project> Projects { get; set; } = new();
}

public class ProjectsIndexViewModel
{
    public List<Project> Projects { get; set; } = new();
    public List<Course> Courses { get; set; } = new();
    public string? Query { get; set; }
    public int? CourseId { get; set; }
}

public class ProjectDetailsViewModel
{
    public Project Project { get; set; } = new();
    public List<ProjectImage> Files { get; set; } = new();
}

public class ImagesViewModel
{
    public List<ProjectImage> Images { get; set; } = new();
    public List<Course> Courses { get; set; } = new();
    public int? CourseId { get; set; }
}

public class VideosViewModel
{
    public List<Project> YouTube { get; set; } = new();
    public List<ProjectImage> Files { get; set; } = new();
}

public class ErrorViewModel
{
    public string? Detail { get; set; }
    public string? Friendly { get; set; }
    public int Code { get; set; }
}

public class ReorderRequest
{
    public int CourseId { get; set; }
    public List<int> Ids { get; set; } = new();
}

public class LoginViewModel
{
    [Required(ErrorMessage = "Enter your username.")]
    [RegularExpression(@"^[A-Za-z0-9._-]{3,50}$", ErrorMessage = "Usernames use letters, digits, dot, dash or underscore (3-50 characters).")]
    public string Username { get; set; } = "";

    [Required(ErrorMessage = "Enter your password.")]
    [StringLength(100, ErrorMessage = "Password is too long.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Display(Name = "Keep me signed in")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class ProjectForm
{
    public int ProjectId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Please choose a course.")]
    [Display(Name = "Course")]
    public int CourseId { get; set; }

    [Required(ErrorMessage = "Title is required.")]
    [StringLength(200, MinimumLength = 2, ErrorMessage = "Title must be 2 to 200 characters.")]
    [RegularExpression(@"^[^<>]+$", ErrorMessage = "Title cannot contain < or >.")]
    public string Title { get; set; } = "";

    [StringLength(5000, ErrorMessage = "Description can be at most 5000 characters.")]
    [RegularExpression(@"^[^<>]*$", ErrorMessage = "Description cannot contain < or >.")]
    [Display(Name = "Description (use #tags for tags)")]
    public string? Description { get; set; }

    [RegularExpression(MediaHelper.YouTubePattern, ErrorMessage = "Enter a valid YouTube link, for example https://www.youtube.com/watch?v=XXXXXXXXXXX")]
    [Display(Name = "YouTube video link (optional)")]
    public string? YoutubeUrl { get; set; }

    [Display(Name = "Featured (pin to the top)")]
    public bool Featured { get; set; }

    [Display(Name = "GitHub links (one per line)")]
    public string? GithubLinks { get; set; }

    public List<IFormFile> Files { get; set; } = new();

    public List<int> RemoveImageIds { get; set; } = new();

    [ValidateNever]
    public List<ProjectImage> ExistingFiles { get; set; } = new();
}

public class ProjectImageForm
{
    public int ProjectImageId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Please choose a project.")]
    [Display(Name = "Project")]
    public int ProjectId { get; set; }

    [RegularExpression(MediaHelper.GithubPattern, ErrorMessage = "Enter a valid GitHub link, for example https://github.com/user/repo")]
    [Display(Name = "GitHub link (optional)")]
    public string? GithubLink { get; set; }

    public List<IFormFile> Files { get; set; } = new();

    public string? CurrentPath { get; set; }
}