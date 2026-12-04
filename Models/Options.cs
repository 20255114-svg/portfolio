namespace Portfolio.Models;

public class SupabaseOptions
{
    public string Url { get; set; } = "";
    public string AnonKey { get; set; } = "";
    public string ServiceKey { get; set; } = "";
    public string Bucket { get; set; } = "portfolio";
}

public class EditorOptions
{
    public string Username { get; set; } = "editor";
    public string PasswordHash { get; set; } = "";
    public int MaxFailedAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
}

public class ProfileOptions
{
    public string Name { get; set; } = "Your Name";
    public string Tagline { get; set; } = "Student developer.";
    public string Bio { get; set; } = "";
    public string GitHub { get; set; } = "";
    public string LinkedIn { get; set; } = "";
    public string Email { get; set; } = "";
    public string CvFile { get; set; } = "cv.pdf";
}