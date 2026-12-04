using Npgsql;
using Portfolio.Models;

namespace Portfolio.Repositories;

/// <summary>All SQL for the course table.</summary>
public class CourseRepository
{
    private readonly NpgsqlDataSource _ds;
    public CourseRepository(NpgsqlDataSource ds) { _ds = ds; }

    private const string SelectSql = @"
        SELECT c.course_id, c.course_code, c.course_name,
               (SELECT count(*) FROM project p WHERE p.course_id = c.course_id) AS project_count
        FROM course c";

    private static Course Map(NpgsqlDataReader r) => new()
    {
        CourseId = r.GetInt32(0),
        CourseCode = r.GetString(1),
        CourseName = r.GetString(2),
        ProjectCount = (int)r.GetInt64(3)
    };

    public async Task<List<Course>> GetAllAsync()
    {
        await using var cmd = _ds.CreateCommand(SelectSql + " ORDER BY c.course_code");
        await using var r = await cmd.ExecuteReaderAsync();
        var list = new List<Course>();
        while (await r.ReadAsync()) list.Add(Map(r));
        return list;
    }

    public async Task<Course?> GetByIdAsync(int id)
    {
        await using var cmd = _ds.CreateCommand(SelectSql + " WHERE c.course_id = @id");
        cmd.Parameters.AddWithValue("id", id);
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? Map(r) : null;
    }

    public async Task<int> InsertAsync(Course c)
    {
        await using var cmd = _ds.CreateCommand(
            "INSERT INTO course (course_code, course_name) VALUES (@code, @name) RETURNING course_id");
        cmd.Parameters.AddWithValue("code", c.CourseCode);
        cmd.Parameters.AddWithValue("name", c.CourseName.Trim());
        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    public async Task<bool> UpdateAsync(Course c)
    {
        await using var cmd = _ds.CreateCommand(
            "UPDATE course SET course_code = @code, course_name = @name WHERE course_id = @id");
        cmd.Parameters.AddWithValue("code", c.CourseCode);
        cmd.Parameters.AddWithValue("name", c.CourseName.Trim());
        cmd.Parameters.AddWithValue("id", c.CourseId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    /// <summary>Deletes the course; its projects and their image rows are removed by ON DELETE CASCADE.</summary>
    public async Task<bool> DeleteAsync(int id)
    {
        await using var cmd = _ds.CreateCommand("DELETE FROM course WHERE course_id = @id");
        cmd.Parameters.AddWithValue("id", id);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }
}