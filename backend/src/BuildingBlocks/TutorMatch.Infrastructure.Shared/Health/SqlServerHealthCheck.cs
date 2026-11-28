using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using TutorMatch.Infrastructure.Shared.Persistence;

namespace TutorMatch.Infrastructure.Shared.Health;

/// <summary>Kiểm tra kết nối SQL Server cho endpoint /health/ready.</summary>
internal sealed class SqlServerHealthCheck(IConfiguration configuration) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var connectionString = configuration.GetConnectionString(PersistenceExtensions.ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
            return HealthCheckResult.Unhealthy("Chưa cấu hình connection string.");

        try
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT 1";
            await command.ExecuteScalarAsync(cancellationToken);
            return HealthCheckResult.Healthy($"SQL Server OK ({connection.DataSource}).");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Không kết nối được SQL Server.", ex);
        }
    }
}
