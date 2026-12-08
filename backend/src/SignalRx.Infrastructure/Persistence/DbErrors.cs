using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace SignalRx.Infrastructure.Persistence;

public static class DbErrors
{
    /// <summary>Whether a unique index refused the change.</summary>
    public static bool IsDuplicate(this DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
