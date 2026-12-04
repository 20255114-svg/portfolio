using Npgsql;
using Portfolio.Models;

namespace Portfolio.Repositories;

/// <summary>All SQL for the project_image table.</summary>
public class ProjectImageRepository
{
    private readonly NpgsqlDataSource _ds;
    public ProjectImageRepository(NpgsqlDataSource ds) { _ds = ds; }

    private const string SelectSql = @"
        SELECT pi.project_image_id, pi.project_id, pi.image_path, p.title, c.course_code
        FROM project_image pi
        JOIN project p ON p.project_id = pi.project_id
        JOIN course c ON c.course_id = p.course_id";

    private static ProjectImage Map(NpgsqlDataReader r) => new()
    {
        ProjectImageId = r.GetInt32(0),
        ProjectId = r.GetInt32(1),
        ImagePath = r.GetString(2),
        ProjectTitle = r.GetString(3),
        CourseCode = r.GetString(4)
    };

    private static async Task<List<ProjectImage>> ReadAllAsync(NpgsqlCommand cmd)
    {
        await using var r = await cmd.ExecuteReaderAsync();
        var list = new List<ProjectImage>();
        while (await r.ReadAsync()) list.Add(Map(r));
        return list;
    }

    public async Task<List<ProjectImage>> GetAllAsync(int? courseId = null)
    {
        await using var cmd = _ds.CreateCommand();
        var sql = SelectSql;
        if (courseId.HasValue)
        {
            sql += " WHERE c.course_id = @cid";
            cmd.Parameters.AddWithValue("cid", courseId.Value);
        }
        cmd.CommandText = sql + " ORDER BY pi.project_image_id DESC";
        return await ReadAllAsync(cmd);
    }

    public async Task<List<ProjectImage>> GetByProjectAsync(int projectId)
    {
        await using var cmd = _ds.CreateCommand(SelectSql + " WHERE pi.project_id = @pid ORDER BY pi.project_image_id");
        cmd.Parameters.AddWithValue("pid", projectId);
        return await ReadAllAsync(cmd);
    }

    public async Task<ProjectImage?> GetByIdAsync(int id)
    {
        await using var cmd = _ds.CreateCommand(SelectSql + " WHERE pi.project_image_id = @id");
        cmd.Parameters.AddWithValue("id", id);
        var list = await ReadAllAsync(cmd);
        return list.FirstOrDefault();
    }

    public async Task<List<string>> GetPathsByCourseAsync(int courseId)
    {
        await using var cmd = _ds.CreateCommand(
            @"SELECT pi.image_path FROM project_image pi
              JOIN project p ON p.project_id = pi.project_id
              WHERE p.course_id = @cid");
        cmd.Parameters.AddWithValue("cid", courseId);
        return await ReadPathsAsync(cmd);
    }

    public async Task<List<string>> GetPathsByProjectAsync(int projectId)
    {
        await using var cmd = _ds.CreateCommand("SELECT image_path FROM project_image WHERE project_id = @pid");
        cmd.Parameters.AddWithValue("pid", projectId);
        return await ReadPathsAsync(cmd);
    }

    private static async Task<List<string>> ReadPathsAsync(NpgsqlCommand cmd)
    {
        await using var r = await cmd.ExecuteReaderAsync();
        var list = new List<string>();
        while (await r.ReadAsync()) list.Add(r.GetString(0));
        return list;
    }

    /// <summary>Insert inside an existing transaction (used when saving a project together with its images).</summary>
    public async Task<int> InsertAsync(NpgsqlConnection conn, NpgsqlTransaction tx, int projectId, string path)
    {
        await using var cmd = new NpgsqlCommand(
            "INSERT INTO project_image (project_id, image_path) VALUES (@pid, @path) RETURNING project_image_id", conn, tx);
        cmd.Parameters.AddWithValue("pid", projectId);
        cmd.Parameters.AddWithValue("path", path);
        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    /// <summary>Deletes the chosen rows of one project and returns their paths (so the files can be removed from Storage).</summary>
    public async Task<List<string>> DeleteByIdsAsync(NpgsqlConnection conn, NpgsqlTransaction tx, int projectId, IEnumerable<int> ids)
    {
        await using var cmd = new NpgsqlCommand(
            "DELETE FROM project_image WHERE project_id = @pid AND project_image_id = ANY(@ids) RETURNING image_path", conn, tx);
        cmd.Parameters.AddWithValue("pid", projectId);
        cmd.Parameters.AddWithValue("ids", ids.ToArray());
        return await ReadPathsAsync(cmd);
    }

    public async Task<bool> UpdateAsync(int id, int projectId, string path)
    {
        await using var cmd = _ds.CreateCommand(
            "UPDATE project_image SET project_id = @pid, image_path = @path WHERE project_image_id = @id");
        cmd.Parameters.AddWithValue("pid", projectId);
        cmd.Parameters.AddWithValue("path", path);
        cmd.Parameters.AddWithValue("id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        await using var cmd = _ds.CreateCommand("DELETE FROM project_image WHERE project_image_id = @id");
        cmd.Parameters.AddWithValue("id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }
}