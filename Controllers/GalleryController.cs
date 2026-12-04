using Microsoft.AspNetCore.Mvc;
using Portfolio.Models;
using Portfolio.Repositories;

namespace Portfolio.Controllers;

/// <summary>Public viewer screens for images and videos.</summary>
public class GalleryController : Controller
{
    private readonly ProjectImageRepository _images;
    private readonly ProjectRepository _projects;
    private readonly CourseRepository _courses;

    public GalleryController(ProjectImageRepository images, ProjectRepository projects, CourseRepository courses)
    {
        _images = images;
        _projects = projects;
        _courses = courses;
    }

    public async Task<IActionResult> Images(int? course)
    {
        var all = await _images.GetAllAsync(course);
        return View(new ImagesViewModel
        {
            CourseId = course,
            Courses = await _courses.GetAllAsync(),
            Images = all.Where(i => i.Kind == "image").ToList()
        });
    }

    public async Task<IActionResult> Videos()
    {
        var projects = await _projects.SearchAsync(null, null);
        var all = await _images.GetAllAsync();
        return View(new VideosViewModel
        {
            YouTube = projects.Where(p => !string.IsNullOrWhiteSpace(p.YoutubeUrl)).ToList(),
            Files = all.Where(i => i.Kind == "video").ToList()
        });
    }
}