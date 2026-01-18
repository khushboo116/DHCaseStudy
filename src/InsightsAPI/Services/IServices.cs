using InsightsAPI.Models;

namespace InsightsAPI.Services;

/// <summary>
/// Interface for ad metrics service
/// </summary>
public interface IAdMetricsService
{
    Task<CampaignMetrics?> GetCampaignClicksAsync(
        string tenantId, 
        string campaignId, 
        DateTime startDate, 
        DateTime endDate, 
        bool realTime);

    Task<CampaignMetrics?> GetCampaignImpressionsAsync(
        string tenantId, 
        string campaignId, 
        DateTime startDate, 
        DateTime endDate, 
        bool realTime);

    Task<ConversionMetrics?> GetClickToBasketAsync(
        string tenantId, 
        string campaignId, 
        DateTime startDate, 
        DateTime endDate, 
        bool realTime);

    Task<CampaignAnalytics> GetCampaignAnalyticsAsync(
        string tenantId, 
        string campaignId, 
        DateTime startDate, 
        DateTime endDate, 
        List<string> requestedMetrics);
}

/// <summary>
/// Interface for tenant service
/// </summary>
public interface ITenantService
{
    Task<Tenant?> GetTenantAsync(string tenantId);
    Task<bool> IsActiveAsync(string tenantId);
    Task<bool> HasAccessToCampaignAsync(string tenantId, string campaignId);
    Task<TenantConfiguration> GetConfigurationAsync(string tenantId);
}

/// <summary>
/// Interface for cache service
/// </summary>
public interface ICacheService
{
    Task<T?> GetAsync<T>(string key) where T : class;
    Task SetAsync<T>(string key, T value, TimeSpan? expiration = null) where T : class;
    Task RemoveAsync(string key);
    Task<bool> ExistsAsync(string key);
}
