using InsightsAPI.Models;
using InsightsAPI.Repositories;
using Microsoft.Extensions.Caching.Memory;

namespace InsightsAPI.Services;

/// <summary>
/// Service for retrieving ad campaign metrics with caching and query optimization
/// </summary>
public class AdMetricsService : IAdMetricsService
{
    private readonly ICacheService _cacheService;
    private readonly ICassandraRepository _cassandraRepository;
    private readonly IMemoryCache _memoryCache;
    private readonly ILogger<AdMetricsService> _logger;

    public AdMetricsService(
        ICacheService cacheService,
        ICassandraRepository cassandraRepository,
        IMemoryCache memoryCache,
        ILogger<AdMetricsService> logger)
    {
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
        _cassandraRepository = cassandraRepository ?? throw new ArgumentNullException(nameof(cassandraRepository));
        _memoryCache = memoryCache ?? throw new ArgumentNullException(nameof(memoryCache));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<CampaignMetrics?> GetCampaignClicksAsync(
        string tenantId,
        string campaignId,
        DateTime startDate,
        DateTime endDate,
        bool realTime)
    {
        var cacheKey = $"clicks:{tenantId}:{campaignId}:{startDate:yyyyMMddHHmm}:{endDate:yyyyMMddHHmm}";

        // Try L1 cache (in-memory)
        if (_memoryCache.TryGetValue(cacheKey, out CampaignMetrics? cachedMetrics))
        {
            _logger.LogDebug("Cache hit (L1) for key: {CacheKey}", cacheKey);
            if (cachedMetrics != null)
            {
                cachedMetrics.FromCache = true;
                return cachedMetrics;
            }
        }

        // Try L2 cache (Redis) for real-time queries
        if (realTime)
        {
            var redisCached = await _cacheService.GetAsync<CampaignMetrics>(cacheKey);
            if (redisCached != null)
            {
                _logger.LogDebug("Cache hit (L2-Redis) for key: {CacheKey}", cacheKey);
                redisCached.FromCache = true;
                
                // Populate L1 cache
                _memoryCache.Set(cacheKey, redisCached, TimeSpan.FromMinutes(5));
                
                return redisCached;
            }
        }

        // Cache miss - query database
        _logger.LogInformation("Cache miss for key: {CacheKey}, querying database", cacheKey);

        var metrics = await _cassandraRepository.GetCampaignMetricsAsync(
            tenantId,
            campaignId,
            "click",
            startDate,
            endDate);

        if (metrics == null)
        {
            return null;
        }

        // Populate caches
        var cacheExpiration = realTime ? TimeSpan.FromMinutes(1) : TimeSpan.FromHours(1);
        await _cacheService.SetAsync(cacheKey, metrics, cacheExpiration);
        _memoryCache.Set(cacheKey, metrics, TimeSpan.FromMinutes(5));

        metrics.FromCache = false;
        return metrics;
    }

    public async Task<CampaignMetrics?> GetCampaignImpressionsAsync(
        string tenantId,
        string campaignId,
        DateTime startDate,
        DateTime endDate,
        bool realTime)
    {
        var cacheKey = $"impressions:{tenantId}:{campaignId}:{startDate:yyyyMMddHHmm}:{endDate:yyyyMMddHHmm}";

        // Try L1 cache
        if (_memoryCache.TryGetValue(cacheKey, out CampaignMetrics? cachedMetrics))
        {
            _logger.LogDebug("Cache hit (L1) for key: {CacheKey}", cacheKey);
            if (cachedMetrics != null)
            {
                cachedMetrics.FromCache = true;
                return cachedMetrics;
            }
        }

        // Try L2 cache (Redis)
        if (realTime)
        {
            var redisCached = await _cacheService.GetAsync<CampaignMetrics>(cacheKey);
            if (redisCached != null)
            {
                _logger.LogDebug("Cache hit (L2-Redis) for key: {CacheKey}", cacheKey);
                redisCached.FromCache = true;
                _memoryCache.Set(cacheKey, redisCached, TimeSpan.FromMinutes(5));
                return redisCached;
            }
        }

        // Query database
        var metrics = await _cassandraRepository.GetCampaignMetricsAsync(
            tenantId,
            campaignId,
            "impression",
            startDate,
            endDate);

        if (metrics == null)
        {
            return null;
        }

        // Populate caches
        var cacheExpiration = realTime ? TimeSpan.FromMinutes(1) : TimeSpan.FromHours(1);
        await _cacheService.SetAsync(cacheKey, metrics, cacheExpiration);
        _memoryCache.Set(cacheKey, metrics, TimeSpan.FromMinutes(5));

        metrics.FromCache = false;
        return metrics;
    }

    public async Task<ConversionMetrics?> GetClickToBasketAsync(
        string tenantId,
        string campaignId,
        DateTime startDate,
        DateTime endDate,
        bool realTime)
    {
        var cacheKey = $"conversions:{tenantId}:{campaignId}:{startDate:yyyyMMddHHmm}:{endDate:yyyyMMddHHmm}";

        // Try caches
        if (_memoryCache.TryGetValue(cacheKey, out ConversionMetrics? cachedMetrics))
        {
            if (cachedMetrics != null)
            {
                cachedMetrics.FromCache = true;
                return cachedMetrics;
            }
        }

        if (realTime)
        {
            var redisCached = await _cacheService.GetAsync<ConversionMetrics>(cacheKey);
            if (redisCached != null)
            {
                redisCached.FromCache = true;
                _memoryCache.Set(cacheKey, redisCached, TimeSpan.FromMinutes(5));
                return redisCached;
            }
        }

        // Query database for conversions
        var conversions = await _cassandraRepository.GetConversionMetricsAsync(
            tenantId,
            campaignId,
            startDate,
            endDate);

        if (conversions == null)
        {
            return null;
        }

        // Populate caches
        var cacheExpiration = realTime ? TimeSpan.FromMinutes(1) : TimeSpan.FromHours(1);
        await _cacheService.SetAsync(cacheKey, conversions, cacheExpiration);
        _memoryCache.Set(cacheKey, conversions, TimeSpan.FromMinutes(5));

        conversions.FromCache = false;
        return conversions;
    }

    public async Task<CampaignAnalytics> GetCampaignAnalyticsAsync(
        string tenantId,
        string campaignId,
        DateTime startDate,
        DateTime endDate,
        List<string> requestedMetrics)
    {
        _logger.LogInformation(
            "Fetching analytics for campaign {CampaignId}, metrics: {Metrics}",
            campaignId, string.Join(", ", requestedMetrics));

        // Fetch all required metrics in parallel for better performance
        var tasks = new List<Task>();
        CampaignMetrics? clicks = null;
        CampaignMetrics? impressions = null;
        ConversionMetrics? conversions = null;

        if (requestedMetrics.Contains("clicks") || requestedMetrics.Contains("ctr"))
        {
            tasks.Add(Task.Run(async () => 
                clicks = await GetCampaignClicksAsync(tenantId, campaignId, startDate, endDate, false)));
        }

        if (requestedMetrics.Contains("impressions") || requestedMetrics.Contains("ctr"))
        {
            tasks.Add(Task.Run(async () => 
                impressions = await GetCampaignImpressionsAsync(tenantId, campaignId, startDate, endDate, false)));
        }

        if (requestedMetrics.Contains("conversions"))
        {
            tasks.Add(Task.Run(async () => 
                conversions = await GetClickToBasketAsync(tenantId, campaignId, startDate, endDate, false)));
        }

        await Task.WhenAll(tasks);

        // Calculate analytics
        var analytics = new CampaignAnalytics
        {
            CampaignId = campaignId,
            TenantId = tenantId,
            TimeRange = new TimeRange { From = startDate, To = endDate },
            Clicks = clicks?.Count ?? 0,
            Impressions = impressions?.Count ?? 0,
            Conversions = conversions?.Conversions ?? 0,
            FromCache = clicks?.FromCache ?? false || impressions?.FromCache ?? false
        };

        // Calculate CTR
        if (analytics.Impressions > 0)
        {
            analytics.ClickThroughRate = Math.Round((double)analytics.Clicks / analytics.Impressions * 100, 2);
        }

        // Calculate conversion rate
        if (analytics.Clicks > 0)
        {
            analytics.ConversionRate = Math.Round((double)analytics.Conversions / analytics.Clicks * 100, 2);
        }

        // Calculate revenue and ROAS (Return on Ad Spend)
        if (conversions != null)
        {
            analytics.Revenue = conversions.Conversions * conversions.AverageOrderValue;
            
            // Mock cost calculation (in real scenario, this would come from campaign budget data)
            var estimatedCost = analytics.Clicks * 0.50m; // $0.50 per click
            analytics.CostPerClick = analytics.Clicks > 0 ? estimatedCost / analytics.Clicks : 0;
            
            if (estimatedCost > 0)
            {
                analytics.ReturnOnAdSpend = Math.Round(analytics.Revenue / estimatedCost, 2);
            }
        }

        // Calculate trend (compare with previous period)
        analytics.Trend = await CalculateTrendAsync(tenantId, campaignId, startDate, endDate);

        return analytics;
    }

    private async Task<PerformanceTrend> CalculateTrendAsync(
        string tenantId,
        string campaignId,
        DateTime startDate,
        DateTime endDate)
    {
        try
        {
            var duration = endDate - startDate;
            var previousStart = startDate - duration;
            var previousEnd = startDate;

            // Get previous period metrics
            var previousClicks = await GetCampaignClicksAsync(tenantId, campaignId, previousStart, previousEnd, false);
            var previousImpressions = await GetCampaignImpressionsAsync(tenantId, campaignId, previousStart, previousEnd, false);
            var previousConversions = await GetClickToBasketAsync(tenantId, campaignId, previousStart, previousEnd, false);

            // Get current period metrics
            var currentClicks = await GetCampaignClicksAsync(tenantId, campaignId, startDate, endDate, false);
            var currentImpressions = await GetCampaignImpressionsAsync(tenantId, campaignId, startDate, endDate, false);
            var currentConversions = await GetClickToBasketAsync(tenantId, campaignId, startDate, endDate, false);

            var trend = new PerformanceTrend();

            // Calculate percentage changes
            if (previousClicks != null && currentClicks != null && previousClicks.Count > 0)
            {
                trend.ClicksChangePercent = Math.Round(
                    ((double)currentClicks.Count - previousClicks.Count) / previousClicks.Count * 100, 2);
            }

            if (previousImpressions != null && currentImpressions != null && previousImpressions.Count > 0)
            {
                trend.ImpressionsChangePercent = Math.Round(
                    ((double)currentImpressions.Count - previousImpressions.Count) / previousImpressions.Count * 100, 2);
            }

            if (previousConversions != null && currentConversions != null && previousConversions.ConversionRate > 0)
            {
                trend.ConversionRateChangePercent = Math.Round(
                    (currentConversions.ConversionRate - previousConversions.ConversionRate) / previousConversions.ConversionRate * 100, 2);
            }

            // Determine overall trend direction
            var avgChange = (trend.ClicksChangePercent + trend.ImpressionsChangePercent + trend.ConversionRateChangePercent) / 3;
            trend.TrendDirection = avgChange switch
            {
                > 5 => "up",
                < -5 => "down",
                _ => "stable"
            };

            return trend;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error calculating trend for campaign {CampaignId}", campaignId);
            return new PerformanceTrend { TrendDirection = "unknown" };
        }
    }
}
