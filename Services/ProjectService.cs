using Npgsql;
using Portfolio.Models;
using Portfolio.Repositories;

namespace Portfolio.Services;

/// <summary>
/// Multi-step operations. Saving a project together with its images happens inside ONE
/// database transaction: either everything is saved or nothing is.
/// </summary>
public class ProjectService
{
    private readonly NpgsqlDataSource _ds;
    private readonly CourseRepository _courses;
    private readonly ProjectRepository _projects;
    private readonly ProjectImageRepository _images;
    private readonly StorageService _storage;

    public ProjectService(NpgsqlDataSource ds, CourseRepository courses, ProjectRepository projects,
                          ProjectImageRepository images, StorageService storage)
    {
        _ds = ds;
        _courses = courses;
        _projects = projects;
        _images = images;
        _storage = storage;
    }

    /// <summary>Featured projects first, then the saved drag-and-drop order, then newest first.</summary>
    public static List<Project> ApplyOrder(IEnumerable<Project> items, IList<int> order) =>
        items.OrderByDescending(p => p.Featured)
             .ThenBy(p => { var i = order.IndexOf(p.ProjectId); return i < 0 ? int.MaxValue : i; })
             .ThenByDescending(p => p.UpdatedAt)
             .ToList();

    public async Task<int> CreateAsync(Project project, IReadOnlyCollection<string> paths)
    {
        try
        {
            await using var conn = await _ds.OpenConnectionAsync();
            await using var tx = await conn.BeginTransactionAsync();
            try
            {
                var id = await _projects.InsertAsync(conn, tx, project);
                foreach (var path in paths.Distinct())
                    await _images.InsertAsync(conn, tx, id, path);
                await tx.CommitAsync();
                return id;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }
        catch
        {
            await _storage.DeleteManyAsync(paths);   // do not leave orphan files behind
            throw;
        }
    }

    public async Task<bool> UpdateAsync(Project project, IReadOnlyCollection<string> newPaths, IReadOnlyCollection<int> removeIds)
    {
        var removed = new List<string>();
        try
        {
            await using var conn = await _ds.OpenConnectionAsync();
            await using var tx = await conn.BeginTransactionAsync();
            try
            {
                if (!await _projects.UpdateAsync(conn, tx, project))
                {
                    await tx.RollbackAsync();
                    await _storage.DeleteManyAsync(newPaths);
                    return false;
                }
                if (removeIds.Count > 0)
                    removed = await _images.DeleteByIdsAsync(conn, tx, project.ProjectId, removeIds);
                foreach (var path in newPaths.Distinct())
                    await _images.InsertAsync(conn, tx, project.ProjectId, path);
                await tx.CommitAsync();
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }
        catch
        {
            await _storage.DeleteManyAsync(newPaths);
            throw;
        }
        await _storage.DeleteManyAsync(removed);
        return true;
    }

    public async Task AddFilesAsync(int projectId, IReadOnlyCollection<string> paths)
    {
        try
        {
            await using var conn = await _ds.OpenConnectionAsync();
            await using var tx = await conn.BeginTransactionAsync();
            try
            {
                foreach (var path in paths.Distinct())
                    await _images.InsertAsync(conn, tx, projectId, path);
                await tx.CommitAsync();
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }
        catch
        {
            await _storage.DeleteManyAsync(paths);
            throw;
        }
    }

    public async Task<bool> ReplaceImageAsync(int imageId, int projectId, string? newPath)
    {
        var existing = await _images.GetByIdAsync(imageId);
        if (existing == null)
        {
            if (newPath != null) await _storage.DeleteManyAsync(new[] { newPath });
            return false;
        }
        var finalPath = newPath ?? existing.ImagePath;
        try
        {
            await _images.UpdateAsync(imageId, projectId, finalPath);
        }
        catch
        {
            if (newPath != null) await _storage.DeleteManyAsync(new[] { newPath });
            throw;
        }
        if (newPath != null && newPath != existing.ImagePath)
            await _storage.DeleteManyAsync(new[] { existing.ImagePath });
        return true;
    }

    public async Task<bool> DeleteCourseAsync(int courseId)
    {
        var paths = await _images.GetPathsByCourseAsync(courseId);
        var ok = await _courses.DeleteAsync(courseId);
        if (ok) await _storage.DeleteManyAsync(paths);
        return ok;
    }

    public async Task<bool> DeleteProjectAsync(int projectId)
    {
        var paths = await _images.GetPathsByProjectAsync(projectId);
        var ok = await _projects.DeleteAsync(projectId);
        if (ok) await _storage.DeleteManyAsync(paths);
        return ok;
    }

    public async Task<bool> DeleteImageAsync(int imageId)
    {
        var existing = await _images.GetByIdAsync(imageId);
        if (existing == null) return false;
        var ok = await _images.DeleteAsync(imageId);
        if (ok) await _storage.DeleteManyAsync(new[] { existing.ImagePath });
        return ok;
    }
}