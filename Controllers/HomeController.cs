using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Npgsql;
using Portfolio.Data;
using Portfolio.Models;
using Portfolio.Repositories;

namespace Portfolio.Controllers;

public class HomeController : Controller
{
    private readonly CourseRepository _courses;
    private readonly ProjectRepository _projects;
    private readonly IWebHostEnvironment _env;
    private readonly ProfileOptions _profile;

    public HomeController(CourseRepository courses, ProjectRepository projects,
                          IWebHostEnvironment env, IOptions<ProfileOptions> profile)
    {
        _courses = courses;
        _projects = projects;
        _env = env;
        _profile = profile.Value;
    }

    public async Task<IActionResult> Index()
    {
        var vm = new HomeViewModel
        {
            Courses = await _courses.GetAllAsync(),
            Featured = await _projects.GetFeaturedAsync(6),
            CvFile = _profile.CvFile
        };
        vm.HasCv = !string.IsNullOrWhiteSpace(vm.CvFile)
                   && System.IO.File.Exists(Path.Combine(_env.WebRootPath, "cv", vm.CvFile));
        return View(vm);
    }

    public IActionResult Error()
    {
        var feature = HttpContext.Features.Get<IExceptionHandlerFeature>();
        var ex = feature?.Error;
        var vm = new ErrorViewModel
        {
            Code = 500,
            Friendly = ex is NpgsqlException ? DbErrors.Friendly(ex) : null,
            Detail = _env.IsDevelopment() ? ex?.Message : null
        };
        Response.StatusCode = 500;
        return View(vm);
    }

    public IActionResult Status(int code)
    {
        return View("Error", new ErrorViewModel
        {
            Code = code,
            Friendly = code == 404 ? "We could not find that page." : "Something went wrong."
        });
    }
}