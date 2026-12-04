using Npgsql;
using Portfolio.Models;

namespace Portfolio.Repositories;

/// <summary>All SQL for the project table.</summary>
public class ProjectRepository
{
    private readonly NpgsqlDataSource _ds;
    public ProjectRepository(NpgsqlDataSource ds) { _ds = ds; }

    private const string SelectSql = @"
        SELECT p.project_id, p.course_id, p.title, p.description, p.youtube_url, p.featured,
               p.created_at, p.updated_at, c.course_code, c.course_name,
               (SELECT pi.image_path FROM project_image pi
                 WHERE pi.project_id = p.project_id
                   AND lower(pi.image_path) ~ '\.(jpe?g|png|gif|webp|svg)$'
                 ORDER BY pi.project_image_id LIMIT 1) AS cover_path,
               (SELECT count(*) FROM project_image pi WHERE pi.project_id = p.project_id) AS file_count
        FROM project p
        JOIN course c ON c.course_id = p.course_id";

    private const string OrderSql = " ORDER BY p.featured DESC, p.updated_at DESC, p.project_id DESC";

    private static Project Map(NpgsqlDataReader r) => new()
    {
        ProjectId = r.GetInt32(0),
        CourseId = r.GetInt32(1),
        Title = r.GetString(2),
        Description = r.IsDBNull(3) ? null : r.GetString(3),
        YoutubeUrl = r.IsDBNull(4) ? null : r.GetString(4),
        Featured = r.GetBoolean(5),
        CreatedAt = r.GetDateTime(6),
        UpdatedAt = r.GetDateTime(7),
        CourseCode = r.GetString(8),
        CourseName = r.GetString(9),
        CoverPath = r.IsDBNull(10) ? null : r.GetString(10),
        FileCount = (int)r.GetInt64(11)
    };

    private static async Task<List<Project>> ReadAllAsync(NpgsqlCommand cmd)
    {
        await using var r = await cmd.ExecuteReaderAsync();
        var list = new List<Project>();
        while (await r.ReadAsync()) list.Add(Map(r));
        return list;
    }

    private static string EscapeLike(string s) =>
        s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    public async Task<List<Project>> SearchAsync(string? query, int? courseId)
    {
        var sql = SelectSql + " WHERE 1 = 1";
        await using var cmd = _ds.CreateCommand();
        if (courseId.HasValue)
        {
            sql += " AND p.course_id = @cid";
            cmd.Parameters.AddWithValue("cid", courseId.Value);
        }
        if (!string.IsNullOrWhiteSpace(query))
        {
            sql += " AND (p.title ILIKE @pat OR COALESCE(p.description, '') ILIKE @pat OR c.course_code ILIKE @pat OR c.course_name ILIKE @pat)";
            cmd.Parameters.AddWithValue("pat", "%" + EscapeLike(query.Trim()) + "%");
        }
        cmd.CommandText = sql + OrderSql;
        return await ReadAllAsync(cmd);
    }

    public async Task<List<Project>> GetFeaturedAsync(int take)
    {
        await using var cmd = _ds.CreateCommand(SelectSql + " WHERE p.featured = true" + OrderSql + " LIMIT @take");
        cmd.Parameters.AddWithValue("take", take);
        return await ReadAllAsync(cmd);
    }

    public async Task<Project?> GetByIdAsync(int id)
    {
        await using var cmd = _ds.CreateCommand(SelectSql + " WHERE p.project_id = @id");
        cmd.Parameters.AddWithValue("id", id);
        var list = await ReadAllAsync(cmd);
        return list.FirstOrDefault();
    }

    /// <summary>Insert inside an existing transaction (used by ProjectService).</summary>
    public async Task<int> InsertAsync(NpgsqlConnection conn, NpgsqlTransaction tx, Project p)
    {
        await using var cmd = new NpgsqlCommand(
            @"INSERT INTO project (course_id, title, description, youtube_url, featured)
              VALUES (@cid, @title, @desc, @yt, @feat) RETURNING project_id", conn, tx);
        cmd.Parameters.AddWithValue("cid", p.CourseId);
        cmd.Parameters.AddWithValue("title", p.Title);
        cmd.Parameters.AddWithValue("desc", (object?)p.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("yt", (object?)p.YoutubeUrl ?? DBNull.Value);
        cmd.Parameters.AddWithValue("feat", p.Featured);
        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    /// <summary>Update inside an existing transaction (used by ProjectService).</summary>
    public async Task<bool> UpdateAsync(NpgsqlConnection conn, NpgsqlTransaction tx, Project p)
    {
        await using var cmd = new NpgsqlCommand(
            @"UPDATE project
                 SET course_id = @cid, title = @title, description = @desc,
                     youtube_url = @yt, featured = @feat, updated_at = now()
               WHERE project_id = @id", conn, tx);
        cmd.Parameters.AddWithValue("cid", p.CourseId);
        cmd.Parameters.AddWithValue("title", p.Title);
        cmd.Parameters.AddWithValue("desc", (object?)p.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("yt", (object?)p.YoutubeUrl ?? DBNull.Value);
        cmd.Parameters.AddWithValue("feat", p.Featured);
        cmd.Parameters.AddWithValue("id", p.ProjectId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    /// <summary>Deletes the project; its project_image rows are removed by ON DELETE CASCADE.</summary>
    public async Task<bool> DeleteAsync(int id)
    {
        await using var cmd = _ds.CreateCommand("DELETE FROM project WHERE project_id = @id");
        cmd.Parameters.AddWithValue("id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }
}