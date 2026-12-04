using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Npgsql;
using Portfolio.Data;
using Portfolio.Models;
using Portfolio.Repositories;
using Portfolio.Services;

namespace Portfolio.Controllers;

public class ProjectsController : Controller
{
    private readonly ProjectRepository _projects;
    private readonly CourseRepository _courses;
    private readonly ProjectImageRepository _images;
    private readonly ProjectService _service;
    private readonly StorageService _storage;

    public ProjectsController(ProjectRepository projects, CourseRepository courses,
                              ProjectImageRepository images, ProjectService service, StorageService storage)
    {
        _projects = projects;
        _courses = courses;
        _images = images;
        _service = service;
        _storage = storage;
    }

    // ----- viewer screens (public) -----

    public async Task<IActionResult> Index(string? q, int? course)
    {
        q = string.IsNullOrWhiteSpace(q) ? null : q.Trim();
        if (q != null && q.Length > 100) q = q[..100];
        return View(new ProjectsIndexViewModel
        {
            Query = q,
            CourseId = course,
            Courses = await _courses.GetAllAsync(),
            Projects = await _projects.SearchAsync(q, course)
        });
    }

    public async Task<IActionResult> Details(int id)
    {
        var project = await _projects.GetByIdAsync(id);
        if (project == null) return NotFound();
        return View(new ProjectDetailsViewModel
        {
            Project = project,
            Files = await _images.GetByProjectAsync(id)
        });
    }

    // ----- editor screens (login required) -----

    private async Task LoadCoursesAsync()
    {
        ViewBag.Courses = (await _courses.GetAllAsync())
            .Select(c => new SelectListItem($"{c.CourseCode} - {c.CourseName}", c.CourseId.ToString()))
            .ToList();
    }

    private static Project ToEntity(ProjectForm f) => new()
    {
        ProjectId = f.ProjectId,
        CourseId = f.CourseId,
        Title = f.Title.Trim(),
        Description = string.IsNullOrWhiteSpace(f.Description) ? null : f.Description.Trim(),
        YoutubeUrl = string.IsNullOrWhiteSpace(f.YoutubeUrl) ? null : f.YoutubeUrl.Trim(),
        Featured = f.Featured
    };

    private List<string> ParseGithubLinks(ProjectForm f)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(f.GithubLinks)) return result;
        var lines = f.GithubLinks.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var line in lines)
        {
            if (MediaHelper.GithubRegex.IsMatch(line)) result.Add(line);
            else ModelState.AddModelError(nameof(ProjectForm.GithubLinks), $"'{line}' is not a valid GitHub link (use https://github.com/user/repo).");
        }
        return result.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    [Authorize]
    public async Task<IActionResult> Create(int? courseId)
    {
        await LoadCoursesAsync();
        return View(new ProjectForm { CourseId = courseId ?? 0 });
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProjectForm form)
    {
        var links = ParseGithubLinks(form);
        var files = form.Files.Where(f => f.Length > 0).ToList();
        foreach (var e in StorageService.ValidateFiles(files)) ModelState.AddModelError(nameof(ProjectForm.Files), e);

        if (ModelState.IsValid)
        {
            try
            {
                var uploaded = await _storage.UploadFilesAsync(files);
                var paths = uploaded.Concat(links).ToList();
                var id = await _service.CreateAsync(ToEntity(form), paths);
                TempData["Success"] = "Project saved.";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (StorageException ex) { ModelState.AddModelError("", ex.Message); }
            catch (NpgsqlException ex) { ModelState.AddModelError("", DbErrors.Friendly(ex)); }
        }

        await LoadCoursesAsync();
        return View(form);
    }

    [Authorize]
    public async Task<IActionResult> Edit(int id)
    {
        var p = await _projects.GetByIdAsync(id);
        if (p == null) return NotFound();
        await LoadCoursesAsync();
        return View(new ProjectForm
        {
            ProjectId = p.ProjectId,
            CourseId = p.CourseId,
            Title = p.Title,
            Description = p.Description,
            YoutubeUrl = p.YoutubeUrl,
            Featured = p.Featured,
            ExistingFiles = await _images.GetByProjectAsync(id)
        });
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ProjectForm form)
    {
        if (id != form.ProjectId) return BadRequest();
        var links = ParseGithubLinks(form);
        var files = form.Files.Where(f => f.Length > 0).ToList();
        foreach (var e in StorageService.ValidateFiles(files)) ModelState.AddModelError(nameof(ProjectForm.Files), e);

        if (ModelState.IsValid)
        {
            try
            {
                var uploaded = await _storage.UploadFilesAsync(files);
                var paths = uploaded.Concat(links).ToList();
                if (!await _service.UpdateAsync(ToEntity(form), paths, form.RemoveImageIds)) return NotFound();
                TempData["Success"] = "Project updated.";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (StorageException ex) { ModelState.AddModelError("", ex.Message); }
            catch (NpgsqlException ex) { ModelState.AddModelError("", DbErrors.Friendly(ex)); }
        }

        form.ExistingFiles = await _images.GetByProjectAsync(id);
        await LoadCoursesAsync();
        return View(form);
    }

    [Authorize]
    public async Task<IActionResult> Delete(int id)
    {
        var p = await _projects.GetByIdAsync(id);
        return p == null ? NotFound() : View(p);
    }

    [Authorize, HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        try
        {
            var p = await _projects.GetByIdAsync(id);
            if (p == null) return NotFound();
            await _service.DeleteProjectAsync(id);
            TempData["Success"] = "Project deleted.";
            return RedirectToAction("Details", "Courses", new { id = p.CourseId });
        }
        catch (NpgsqlException ex)
        {
            TempData["Error"] = DbErrors.Friendly(ex);
            return RedirectToAction(nameof(Delete), new { id });
        }
    }

    /// <summary>Called by the drag-to-reorder script on a course page.</summary>
    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reorder([FromBody] ReorderRequest req)
    {
        if (req == null || req.CourseId <= 0 || req.Ids.Count == 0 || req.Ids.Count > 500) return BadRequest();
        try
        {
            await _storage.SaveOrderAsync(req.CourseId, req.Ids.Distinct().ToList());
            return Ok(new { saved = true });
        }
        catch (StorageException ex)
        {
            return StatusCode(502, new { saved = false, message = ex.Message });
        }
    }
}