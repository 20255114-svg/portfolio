using System.ComponentModel.DataAnnotations;

namespace Portfolio.Models;

public class Course
{
    public int CourseId { get; set; }

    private string _code = "";

    [Required(ErrorMessage = "Course code is required.")]
    [StringLength(20, ErrorMessage = "Course code can be at most 20 characters.")]
    [RegularExpression(@"^[A-Za-z]+[0-9]+$", ErrorMessage = "Use letters followed by numbers, for example DBWEB1.")]
    [Display(Name = "Course code")]
    public string CourseCode
    {
        get => _code;
        set => _code = (value ?? "").Trim().ToUpperInvariant();
    }

    [Required(ErrorMessage = "Course name is required.")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "Course name must be 2 to 150 characters.")]
    [RegularExpression(@"^[\p{L}\p{N} .,:;&'()/+#!?\-]+$", ErrorMessage = "Course name contains characters that are not allowed.")]
    [Display(Name = "Course name")]
    public string CourseName { get; set; } = "";

    public int ProjectCount { get; set; }
}