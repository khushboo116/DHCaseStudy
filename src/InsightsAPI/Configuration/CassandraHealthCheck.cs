using Microsoft.Extensions.Diagnostics.HealthChecks;
using InsightsAPI.Repositories;

namespace InsightsAPI.Configuration;

/// <summary>
/// Health check for Cassandra database connectivity
/// </summary>
public class CassandraHealthCheck : IHealthCheck
{
    private readonly ICassandraRepository _repository;
    private readonly ILogger<CassandraHealthCheck> _logger;

    public CassandraHealthCheck(ICassandraRepository repository, ILogger<CassandraHealthCheck> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Attempt a simple query to verify connectivity
            var testQuery = await _repository.GetCampaignMetricsAsync(
                "health_check",
                "test",
                "click",
                DateTime.UtcNow.AddMinutes(-1),
                DateTime.UtcNow);

            return HealthCheckResult.Healthy("Cassandra is reachable");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Cassandra health check failed");
            return HealthCheckResult.Unhealthy("Cassandra is not reachable", ex);
        }
    }
}
