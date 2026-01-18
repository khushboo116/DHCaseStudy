using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using InsightsAPI.Models;
using InsightsAPI.Services;
using Prometheus;

namespace InsightsAPI.Controllers;

/// <summary>
/// API controller for ad campaign insights and metrics
/// </summary>
[ApiController]
[Route("api/v1/ad")]
[Authorize]
public class AdInsightsController : ControllerBase
{
    private readonly IAdMetricsService _metricsService;
    private readonly ITenantService _tenantService;
    private readonly ILogger<AdInsightsController> _logger;
    
    // Prometheus metrics
    private static readonly Counter RequestCounter = Metrics.CreateCounter(
        "api_requests_total", 
        "Total API requests", 
        new CounterConfiguration { LabelNames = new[] { "endpoint", "tenant_id", "status_code" } });
    
    private static readonly Histogram RequestDuration = Metrics.CreateHistogram(
        "api_request_duration_seconds", 
        "API request duration in seconds",
        new HistogramConfiguration { LabelNames = new[] { "endpoint", "tenant_id" } });

    public AdInsightsController(
        IAdMetricsService metricsService,
        ITenantService tenantService,
        ILogger<AdInsightsController> logger)
    {
        _metricsService = metricsService ?? throw new ArgumentNullException(nameof(metricsService));
        _tenantService = tenantService ?? throw new ArgumentNullException(nameof(tenantService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Get the number of clicks for a specific campaign
    /// </summary>
    /// <param name="campaignId">The campaign identifier</param>
    /// <param name="timeRange">Time range for the query (1h, 24h, 7d, 30d). Default: 1h</param>
    /// <param name="from">Start date for custom range (ISO 8601 format)</param>
    /// <param name="to">End date for custom range (ISO 8601 format)</param>
    /// <param name="realTime">If true, queries real-time cache. Default: true</param>
    /// <returns>Campaign click metrics</returns>
    /// <response code="200">Returns the click metrics</response>
    /// <response code="400">Invalid request parameters</response>
    /// <response code="401">Unauthorized</response>
    /// <response code="404">Campaign not found</response>
    [HttpGet("{campaignId}/clicks")]
    [ProducesResponseType(typeof(ApiResponse<CampaignMetrics>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCampaignClicks(
        string campaignId,
        [FromQuery] string timeRange = "1h",
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] bool realTime = true)
    {
        using (RequestDuration.WithLabels("GetCampaignClicks", GetTenantId()).NewTimer())
        {
            try
            {
                _logger.LogInformation(
                    "Fetching clicks for campaign {CampaignId}, timeRange: {TimeRange}, realTime: {RealTime}",
                    campaignId, timeRange, realTime);

                // Validate tenant access to campaign
                if (!await _tenantService.HasAccessToCampaignAsync(GetTenantId(), campaignId))
                {
                    RequestCounter.WithLabels("GetCampaignClicks", GetTenantId(), "403").Inc();
                    return Forbid();
                }

                var (startDate, endDate) = ParseTimeRange(timeRange, from, to);

                var metrics = await _metricsService.GetCampaignClicksAsync(
                    GetTenantId(),
                    campaignId,
                    startDate,
                    endDate,
                    realTime);

                if (metrics == null)
                {
                    RequestCounter.WithLabels("GetCampaignClicks", GetTenantId(), "404").Inc();
                    return NotFound(new ErrorResponse
                    {
                        Status = "error",
                        Message = $"Campaign {campaignId} not found or has no data",
                        Code = "CAMPAIGN_NOT_FOUND"
                    });
                }

                RequestCounter.WithLabels("GetCampaignClicks", GetTenantId(), "200").Inc();

                return Ok(new ApiResponse<CampaignMetrics>
                {
                    Status = "success",
                    Data = metrics,
                    Metadata = new ResponseMetadata
                    {
                        QueryTimeMs = (int)(DateTime.UtcNow - startDate).TotalMilliseconds,
                        DataSource = realTime ? "real-time" : "historical",
                        CacheHit = metrics.FromCache
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching clicks for campaign {CampaignId}", campaignId);
                RequestCounter.WithLabels("GetCampaignClicks", GetTenantId(), "500").Inc();
                throw;
            }
        }
    }

    /// <summary>
    /// Get the number of impressions for a specific campaign
    /// </summary>
    /// <param name="campaignId">The campaign identifier</param>
    /// <param name="timeRange">Time range for the query (1h, 24h, 7d, 30d). Default: 1h</param>
    /// <param name="from">Start date for custom range (ISO 8601 format)</param>
    /// <param name="to">End date for custom range (ISO 8601 format)</param>
    /// <param name="realTime">If true, queries real-time cache. Default: true</param>
    /// <returns>Campaign impression metrics</returns>
    [HttpGet("{campaignId}/impressions")]
    [ProducesResponseType(typeof(ApiResponse<CampaignMetrics>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetCampaignImpressions(
        string campaignId,
        [FromQuery] string timeRange = "1h",
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] bool realTime = true)
    {
        using (RequestDuration.WithLabels("GetCampaignImpressions", GetTenantId()).NewTimer())
        {
            try
            {
                _logger.LogInformation(
                    "Fetching impressions for campaign {CampaignId}, timeRange: {TimeRange}",
                    campaignId, timeRange);

                if (!await _tenantService.HasAccessToCampaignAsync(GetTenantId(), campaignId))
                {
                    RequestCounter.WithLabels("GetCampaignImpressions", GetTenantId(), "403").Inc();
                    return Forbid();
                }

                var (startDate, endDate) = ParseTimeRange(timeRange, from, to);

                var metrics = await _metricsService.GetCampaignImpressionsAsync(
                    GetTenantId(),
                    campaignId,
                    startDate,
                    endDate,
                    realTime);

                if (metrics == null)
                {
                    RequestCounter.WithLabels("GetCampaignImpressions", GetTenantId(), "404").Inc();
                    return NotFound(new ErrorResponse
                    {
                        Status = "error",
                        Message = $"Campaign {campaignId} not found or has no data",
                        Code = "CAMPAIGN_NOT_FOUND"
                    });
                }

                RequestCounter.WithLabels("GetCampaignImpressions", GetTenantId(), "200").Inc();

                return Ok(new ApiResponse<CampaignMetrics>
                {
                    Status = "success",
                    Data = metrics,
                    Metadata = new ResponseMetadata
                    {
                        QueryTimeMs = (int)(DateTime.UtcNow - startDate).TotalMilliseconds,
                        DataSource = realTime ? "real-time" : "historical",
                        CacheHit = metrics.FromCache
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching impressions for campaign {CampaignId}", campaignId);
                RequestCounter.WithLabels("GetCampaignImpressions", GetTenantId(), "500").Inc();
                throw;
            }
        }
    }

    /// <summary>
    /// Get the number of customers who added a product to cart after clicking on an ad
    /// </summary>
    /// <param name="campaignId">The campaign identifier</param>
    /// <param name="timeRange">Time range for the query (1h, 24h, 7d, 30d). Default: 1h</param>
    /// <param name="from">Start date for custom range (ISO 8601 format)</param>
    /// <param name="to">End date for custom range (ISO 8601 format)</param>
    /// <param name="realTime">If true, queries real-time cache. Default: true</param>
    /// <returns>Campaign click-to-basket conversion metrics</returns>
    [HttpGet("{campaignId}/clickToBasket")]
    [ProducesResponseType(typeof(ApiResponse<ConversionMetrics>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetClickToBasket(
        string campaignId,
        [FromQuery] string timeRange = "1h",
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null,
        [FromQuery] bool realTime = true)
    {
        using (RequestDuration.WithLabels("GetClickToBasket", GetTenantId()).NewTimer())
        {
            try
            {
                _logger.LogInformation(
                    "Fetching click-to-basket conversions for campaign {CampaignId}, timeRange: {TimeRange}",
                    campaignId, timeRange);

                if (!await _tenantService.HasAccessToCampaignAsync(GetTenantId(), campaignId))
                {
                    RequestCounter.WithLabels("GetClickToBasket", GetTenantId(), "403").Inc();
                    return Forbid();
                }

                var (startDate, endDate) = ParseTimeRange(timeRange, from, to);

                var metrics = await _metricsService.GetClickToBasketAsync(
                    GetTenantId(),
                    campaignId,
                    startDate,
                    endDate,
                    realTime);

                if (metrics == null)
                {
                    RequestCounter.WithLabels("GetClickToBasket", GetTenantId(), "404").Inc();
                    return NotFound(new ErrorResponse
                    {
                        Status = "error",
                        Message = $"Campaign {campaignId} not found or has no data",
                        Code = "CAMPAIGN_NOT_FOUND"
                    });
                }

                RequestCounter.WithLabels("GetClickToBasket", GetTenantId(), "200").Inc();

                return Ok(new ApiResponse<ConversionMetrics>
                {
                    Status = "success",
                    Data = metrics,
                    Metadata = new ResponseMetadata
                    {
                        QueryTimeMs = (int)(DateTime.UtcNow - startDate).TotalMilliseconds,
                        DataSource = realTime ? "real-time" : "historical",
                        CacheHit = metrics.FromCache
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching click-to-basket for campaign {CampaignId}", campaignId);
                RequestCounter.WithLabels("GetClickToBasket", GetTenantId(), "500").Inc();
                throw;
            }
        }
    }

    /// <summary>
    /// Get comprehensive analytics for a campaign (clicks, impressions, CTR, conversions)
    /// </summary>
    /// <param name="campaignId">The campaign identifier</param>
    /// <param name="timeRange">Time range for the query (1h, 24h, 7d, 30d). Default: 24h</param>
    /// <param name="metrics">Comma-separated list of metrics to include (clicks,impressions,ctr,conversions)</param>
    /// <returns>Comprehensive campaign analytics</returns>
    [HttpGet("{campaignId}/analytics")]
    [ProducesResponseType(typeof(ApiResponse<CampaignAnalytics>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCampaignAnalytics(
        string campaignId,
        [FromQuery] string timeRange = "24h",
        [FromQuery] string metrics = "clicks,impressions,ctr,conversions")
    {
        using (RequestDuration.WithLabels("GetCampaignAnalytics", GetTenantId()).NewTimer())
        {
            try
            {
                _logger.LogInformation(
                    "Fetching analytics for campaign {CampaignId}, timeRange: {TimeRange}, metrics: {Metrics}",
                    campaignId, timeRange, metrics);

                if (!await _tenantService.HasAccessToCampaignAsync(GetTenantId(), campaignId))
                {
                    RequestCounter.WithLabels("GetCampaignAnalytics", GetTenantId(), "403").Inc();
                    return Forbid();
                }

                var (startDate, endDate) = ParseTimeRange(timeRange, null, null);
                var requestedMetrics = metrics.Split(',').Select(m => m.Trim()).ToList();

                var analytics = await _metricsService.GetCampaignAnalyticsAsync(
                    GetTenantId(),
                    campaignId,
                    startDate,
                    endDate,
                    requestedMetrics);

                RequestCounter.WithLabels("GetCampaignAnalytics", GetTenantId(), "200").Inc();

                return Ok(new ApiResponse<CampaignAnalytics>
                {
                    Status = "success",
                    Data = analytics,
                    Metadata = new ResponseMetadata
                    {
                        QueryTimeMs = (int)(DateTime.UtcNow - startDate).TotalMilliseconds,
                        DataSource = "aggregated",
                        CacheHit = analytics.FromCache
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching analytics for campaign {CampaignId}", campaignId);
                RequestCounter.WithLabels("GetCampaignAnalytics", GetTenantId(), "500").Inc();
                throw;
            }
        }
    }

    #region Private Helper Methods

    private string GetTenantId()
    {
        return HttpContext.Items["TenantId"]?.ToString() 
            ?? throw new InvalidOperationException("TenantId not found in context");
    }

    private (DateTime startDate, DateTime endDate) ParseTimeRange(
        string timeRange, 
        DateTime? from, 
        DateTime? to)
    {
        // Custom range
        if (from.HasValue && to.HasValue)
        {
            return (from.Value, to.Value);
        }

        // Predefined ranges
        var endDate = DateTime.UtcNow;
        var startDate = timeRange.ToLower() switch
        {
            "1h" => endDate.AddHours(-1),
            "24h" or "1d" => endDate.AddDays(-1),
            "7d" => endDate.AddDays(-7),
            "30d" => endDate.AddDays(-30),
            "90d" => endDate.AddDays(-90),
            _ => endDate.AddHours(-1) // Default to 1 hour
        };

        return (startDate, endDate);
    }

    #endregion
}
