using Npgsql;

namespace Portfolio.Data;

/// <summary>Turns database exceptions into messages a visitor/editor can understand.</summary>
public static class DbErrors
{
    public static string Friendly(Exception ex)
    {
        if (ex is PostgresException pg)
        {
            var constraint = pg.ConstraintName ?? "";
            switch (pg.SqlState)
            {
                case "23503": // foreign_key_violation
                    return "That change links to a course or project that does not exist (or that is still in use). Please pick a valid one and try again.";

                case "23505": // unique_violation
                    if (constraint.Contains("course_code"))
                        return "That course code is already in use. Please choose a different code.";
                    if (constraint.Contains("project_image"))
                        return "That file or link is already attached to this project.";
                    return "That entry already exists. Please use a different value.";

                case "23514": // check_violation
                    if (constraint.Contains("course_code"))
                        return "Course codes must be letters followed by numbers, for example DBWEB1.";
                    return "One of the values does not meet the rules for its field. Please check your input.";

                case "23502": // not_null_violation
                    return "A required value is missing. Please fill in every required field.";

                case "22001": // string too long
                    return "One of the values is too long. Please shorten it and try again.";
            }
            return "The database reported a problem (code " + pg.SqlState + "). Please try again.";
        }

        if (ex is NpgsqlException || ex is TimeoutException)
            return "The database cannot be reached right now. Check the connection string in appsettings.json and try again.";

        return "Something went wrong. Please try again.";
    }
}