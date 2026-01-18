using Cassandra;
using InsightsAPI.Models;

namespace InsightsAPI.Repositories;

/// <summary>
/// Interface for Cassandra repository
/// </summary>
public interface ICassandraRepository
{
    Task<CampaignMetrics?> GetCampaignMetricsAsync(
        string tenantId,
        string campaignId,
        string metricType,
        DateTime startDate,
        DateTime endDate);

    Task<ConversionMetrics?> GetConversionMetricsAsync(
        string tenantId,
        string campaignId,
        DateTime startDate,
        DateTime endDate);
}

/// <summary>
/// Cassandra repository for querying campaign metrics
/// </summary>
public class CassandraRepository : ICassandraRepository, IDisposable
{
    private readonly ICluster _cluster;
    private readonly ISession _session;
    private readonly ILogger<CassandraRepository> _logger;
    private readonly PreparedStatement _metricsQuery;
    private readonly PreparedStatement _conversionsQuery;

    public CassandraRepository(IConfiguration configuration, ILogger<CassandraRepository> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        var contactPoints = configuration.GetSection("CassandraOptions:ContactPoints").Get<string[]>() 
            ?? new[] { "localhost" };
        var port = configuration.GetValue<int>("CassandraOptions:Port", 9042);
        var keyspace = configuration.GetValue<string>("CassandraOptions:Keyspace", "insights");

        _cluster = Cluster.Builder()
            .AddContactPoints(contactPoints)
            .WithPort(port)
            .WithQueryOptions(new QueryOptions().SetConsistencyLevel(ConsistencyLevel.LocalQuorum))
            .WithReconnectionPolicy(new ExponentialReconnectionPolicy(1000, 10000))
            .WithLoadBalancingPolicy(new TokenAwarePolicy(new DCAwareRoundRobinPolicy()))
            .Build();

        _session = _cluster.Connect(keyspace);

        // Prepare statements for better performance
        _metricsQuery = _session.Prepare(
            @"SELECT timestamp, metric_value, device_type 
              FROM campaign_metrics 
              WHERE tenant_id = ? AND campaign_id = ? AND date = ? AND metric_type = ? AND timestamp >= ? AND timestamp <= ?");

        _conversionsQuery = _session.Prepare(
            @"SELECT COUNT(*) as conversions, SUM(order_value) as total_value 
              FROM conversion_events 
              WHERE tenant_id = ? AND campaign_id = ? AND date = ? AND timestamp >= ? AND timestamp <= ?");

        _logger.LogInformation("Cassandra repository initialized with contact points: {ContactPoints}", 
            string.Join(", ", contactPoints));
    }

    public async Task<CampaignMetrics?> GetCampaignMetricsAsync(
        string tenantId,
        string campaignId,
        string metricType,
        DateTime startDate,
        DateTime endDate)
    {
        try
        {
            var metrics = new CampaignMetrics
            {
                CampaignId = campaignId,
                TenantId = tenantId,
                TimeRange = new TimeRange { From = startDate, To = endDate },
                Count = 0,
                BreakdownByHour = new Dictionary<string, long>(),
                BreakdownByDevice = new Dictionary<string, long>()
            };

            // Query each day in the range (Cassandra partitioning strategy)
            var currentDate = startDate.Date;
            while (currentDate <= endDate.Date)
            {
                var dateKey = currentDate.ToString("yyyy-MM-dd");
                
                var boundStatement = _metricsQuery.Bind(
                    tenantId,
                    campaignId,
                    dateKey,
                    metricType,
                    startDate,
                    endDate);

                var rows = await _session.ExecuteAsync(boundStatement);

                foreach (var row in rows)
                {
                    metrics.Count++;

                    // Aggregate by hour
                    var timestamp = row.GetValue<DateTime>("timestamp");
                    var hourKey = timestamp.ToString("yyyy-MM-dd HH:00");
                    metrics.BreakdownByHour[hourKey] = metrics.BreakdownByHour.GetValueOrDefault(hourKey, 0) + 1;

                    // Aggregate by device
                    var deviceType = row.GetValue<string>("device_type");
                    metrics.BreakdownByDevice[deviceType] = metrics.BreakdownByDevice.GetValueOrDefault(deviceType, 0) + 1;
                }

                currentDate = currentDate.AddDays(1);
            }

            return metrics.Count > 0 ? metrics : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, 
                "Error querying Cassandra for metrics: tenant={TenantId}, campaign={CampaignId}, type={MetricType}",
                tenantId, campaignId, metricType);
            throw;
        }
    }

    public async Task<ConversionMetrics?> GetConversionMetricsAsync(
        string tenantId,
        string campaignId,
        DateTime startDate,
        DateTime endDate)
    {
        try
        {
            var conversions = new ConversionMetrics
            {
                CampaignId = campaignId,
                TenantId = tenantId,
                TimeRange = new TimeRange { From = startDate, To = endDate },
                TopConvertingProducts = new List<TopProduct>()
            };

            // Get total clicks for conversion rate calculation
            var clicks = await GetCampaignMetricsAsync(tenantId, campaignId, "click", startDate, endDate);
            conversions.TotalClicks = clicks?.Count ?? 0;

            var currentDate = startDate.Date;
            long totalConversions = 0;
            decimal totalValue = 0;

            while (currentDate <= endDate.Date)
            {
                var dateKey = currentDate.ToString("yyyy-MM-dd");
                
                var boundStatement = _conversionsQuery.Bind(
                    tenantId,
                    campaignId,
                    dateKey,
                    startDate,
                    endDate);

                var row = (await _session.ExecuteAsync(boundStatement)).FirstOrDefault();
                
                if (row != null)
                {
                    totalConversions += row.GetValue<long>("conversions");
                    totalValue += row.GetValue<decimal>("total_value");
                }

                currentDate = currentDate.AddDays(1);
            }

            conversions.Conversions = totalConversions;
            conversions.AverageOrderValue = totalConversions > 0 ? totalValue / totalConversions : 0;
            conversions.ConversionRate = conversions.TotalClicks > 0 
                ? Math.Round((double)totalConversions / conversions.TotalClicks * 100, 2) 
                : 0;

            return conversions;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, 
                "Error querying Cassandra for conversions: tenant={TenantId}, campaign={CampaignId}",
                tenantId, campaignId);
            throw;
        }
    }

    public void Dispose()
    {
        _session?.Dispose();
        _cluster?.Dispose();
        GC.SuppressFinalize(this);
    }
}
