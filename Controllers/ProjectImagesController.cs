using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Npgsql;
using Portfolio.Data;
using Portfolio.Models;
using Portfolio.Repositories;
using Portfolio.Services;

namespace Portfolio.Controllers;

/// <summary>Editor CRUD screens for the project_image table (files and links attached to projects).</summary>
[Authorize]
public class ProjectImagesController : Controller
{
    private readonly ProjectImageRepository _images;
    private readonly ProjectRepository _projects;
    private readonly ProjectService _service;
    private readonly StorageService _storage;

    public ProjectImagesController(ProjectImageRepository images, ProjectRepository projects,
                                   ProjectService service, StorageService storage)
    {
        _images = images;
        _projects = projects;
        _service = service;
        _storage = storage;
    }

    private async Task LoadProjectsAsync()
    {
        ViewBag.Projects = (await _projects.SearchAsync(null, null))
            .OrderBy(p => p.CourseCode).ThenBy(p => p.Title)
            .Select(p => new SelectListItem($"{p.CourseCode} - {p.Title}", p.ProjectId.ToString()))
            .ToList();
    }

    public async Task<IActionResult> Index() => View(await _images.GetAllAsync());

    public async Task<IActionResult> Create(int? projectId)
    {
        await LoadProjectsAsync();
        return View(new ProjectImageForm { ProjectId = projectId ?? 0 });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProjectImageForm form)
    {
        var files = form.Files.Where(f => f.Length > 0).ToList();
        var link = string.IsNullOrWhiteSpace(form.GithubLink) ? null : form.GithubLink.Trim();
        if (files.Count == 0 && link == null)
            ModelState.AddModelError("", "Choose at least one file from your computer or enter a GitHub link.");
        foreach (var e in StorageService.ValidateFiles(files)) ModelState.AddModelError(nameof(ProjectImageForm.Files), e);

        if (ModelState.IsValid)
        {
            try
            {
                var uploaded = await _storage.UploadFilesAsync(files);
                if (link != null) uploaded.Add(link);
                await _service.AddFilesAsync(form.ProjectId, uploaded);
                TempData["Success"] = "File(s) added to the project.";
                return RedirectToAction(nameof(Index));
            }
            catch (StorageException ex) { ModelState.AddModelError("", ex.Message); }
            catch (NpgsqlException ex) { ModelState.AddModelError("", DbErrors.Friendly(ex)); }
        }

        await LoadProjectsAsync();
        return View(form);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var item = await _images.GetByIdAsync(id);
        if (item == null) return NotFound();
        await LoadProjectsAsync();
        return View(new ProjectImageForm
        {
            ProjectImageId = item.ProjectImageId,
            ProjectId = item.ProjectId,
            CurrentPath = item.ImagePath
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ProjectImageForm form)
    {
        if (id != form.ProjectImageId) return BadRequest();
        var files = form.Files.Where(f => f.Length > 0).ToList();
        var link = string.IsNullOrWhiteSpace(form.GithubLink) ? null : form.GithubLink.Trim();
        if (files.Count > 1) ModelState.AddModelError(nameof(ProjectImageForm.Files), "Choose only one file to replace this one.");
        foreach (var e in StorageService.ValidateFiles(files)) ModelState.AddModelError(nameof(ProjectImageForm.Files), e);

        if (ModelState.IsValid)
        {
            try
            {
                string? newPath = null;
                if (files.Count == 1) newPath = (await _storage.UploadFilesAsync(files)).First();
                else if (link != null) newPath = link;

                if (!await _service.ReplaceImageAsync(id, form.ProjectId, newPath)) return NotFound();
                TempData["Success"] = "File entry updated.";
                return RedirectToAction(nameof(Index));
            }
            catch (StorageException ex) { ModelState.AddModelError("", ex.Message); }
            catch (NpgsqlException ex) { ModelState.AddModelError("", DbErrors.Friendly(ex)); }
        }

        var current = await _images.GetByIdAsync(id);
        form.CurrentPath = current?.ImagePath;
        await LoadProjectsAsync();
        return View(form);
    }

    public async Task<IActionResult> Delete(int id)
    {
        var item = await _images.GetByIdAsync(id);
        return item == null ? NotFound() : View(item);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        try
        {
            if (!await _service.DeleteImageAsync(id)) return NotFound();
            TempData["Success"] = "File entry deleted.";
        }
        catch (NpgsqlException ex)
        {
            TempData["Error"] = DbErrors.Friendly(ex);
        }
        return RedirectToAction(nameof(Index));
    }
}