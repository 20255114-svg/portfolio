using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using Portfolio.Data;
using Portfolio.Models;
using Portfolio.Repositories;
using Portfolio.Services;

namespace Portfolio.Controllers;

public class CoursesController : Controller
{
    private readonly CourseRepository _courses;
    private readonly ProjectRepository _projects;
    private readonly ProjectService _service;
    private readonly StorageService _storage;

    public CoursesController(CourseRepository courses, ProjectRepository projects,
                             ProjectService service, StorageService storage)
    {
        _courses = courses;
        _projects = projects;
        _service = service;
        _storage = storage;
    }

    // ----- viewer screens (public) -----

    public async Task<IActionResult> Index() => View(await _courses.GetAllAsync());

    public async Task<IActionResult> Details(int id)
    {
        var course = await _courses.GetByIdAsync(id);
        if (course == null) return NotFound();
        var projects = await _projects.SearchAsync(null, id);
        var order = await _storage.GetOrderAsync(id);
        return View(new CourseDetailsViewModel
        {
            Course = course,
            Projects = ProjectService.ApplyOrder(projects, order)
        });
    }

    // ----- editor screens (login required) -----

    [Authorize]
    public IActionResult Create() => View(new Course());

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("CourseCode,CourseName")] Course model)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            var id = await _courses.InsertAsync(model);
            TempData["Success"] = $"Course {model.CourseCode} was added.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (NpgsqlException ex)
        {
            ModelState.AddModelError("", DbErrors.Friendly(ex));
            return View(model);
        }
    }

    [Authorize]
    public async Task<IActionResult> Edit(int id)
    {
        var course = await _courses.GetByIdAsync(id);
        return course == null ? NotFound() : View(course);
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("CourseId,CourseCode,CourseName")] Course model)
    {
        if (id != model.CourseId) return BadRequest();
        if (!ModelState.IsValid) return View(model);
        try
        {
            if (!await _courses.UpdateAsync(model)) return NotFound();
            TempData["Success"] = "Course updated.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (NpgsqlException ex)
        {
            ModelState.AddModelError("", DbErrors.Friendly(ex));
            return View(model);
        }
    }

    [Authorize]
    public async Task<IActionResult> Delete(int id)
    {
        var course = await _courses.GetByIdAsync(id);
        return course == null ? NotFound() : View(course);
    }

    [Authorize, HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        try
        {
            if (!await _service.DeleteCourseAsync(id)) return NotFound();
            TempData["Success"] = "Course deleted (its projects and files were removed too).";
            return RedirectToAction(nameof(Index));
        }
        catch (NpgsqlException ex)
        {
            TempData["Error"] = DbErrors.Friendly(ex);
            return RedirectToAction(nameof(Delete), new { id });
        }
    }
}