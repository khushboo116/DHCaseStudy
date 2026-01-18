namespace InsightsAPI.Models;

/// <summary>
/// Generic API response wrapper
/// </summary>
public class ApiResponse<T>
{
    public string Status { get; set; } = "success";
    public T? Data { get; set; }
    public ResponseMetadata? Metadata { get; set; }
}

/// <summary>
/// Response metadata including query performance information
/// </summary>
public class ResponseMetadata
{
    public int QueryTimeMs { get; set; }
    public string DataSource { get; set; } = string.Empty;
    public bool CacheHit { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Error response model
/// </summary>
public class ErrorResponse
{
    public string Status { get; set; } = "error";
    public string Message { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public Dictionary<string, string[]>? ValidationErrors { get; set; }
}

/// <summary>
/// Campaign metrics model
/// </summary>
public class CampaignMetrics
{
    public string CampaignId { get; set; } = string.Empty;
    public string TenantId { get; set; } = string.Empty;
    public TimeRange TimeRange { get; set; } = new();
    public long Count { get; set; }
    public Dictionary<string, long>? BreakdownByHour { get; set; }
    public Dictionary<string, long>? BreakdownByDevice { get; set; }
    public bool FromCache { get; set; }
}

/// <summary>
/// Conversion metrics model (click-to-basket)
/// </summary>
public class ConversionMetrics
{
    public string CampaignId { get; set; } = string.Empty;
    public string TenantId { get; set; } = string.Empty;
    public TimeRange TimeRange { get; set; } = new();
    public long TotalClicks { get; set; }
    public long Conversions { get; set; }
    public double ConversionRate { get; set; }
    public decimal AverageOrderValue { get; set; }
    public List<TopProduct>? TopConvertingProducts { get; set; }
    public bool FromCache { get; set; }
}

/// <summary>
/// Comprehensive campaign analytics
/// </summary>
public class CampaignAnalytics
{
    public string CampaignId { get; set; } = string.Empty;
    public string TenantId { get; set; } = string.Empty;
    public TimeRange TimeRange { get; set; } = new();
    public long Clicks { get; set; }
    public long Impressions { get; set; }
    public double ClickThroughRate { get; set; }
    public long Conversions { get; set; }
    public double ConversionRate { get; set; }
    public decimal Revenue { get; set; }
    public decimal CostPerClick { get; set; }
    public decimal ReturnOnAdSpend { get; set; }
    public PerformanceTrend? Trend { get; set; }
    public bool FromCache { get; set; }
}

/// <summary>
/// Time range for query
/// </summary>
public class TimeRange
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
}

/// <summary>
/// Top converting product
/// </summary>
public class TopProduct
{
    public string ProductId { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public long Conversions { get; set; }
    public decimal Revenue { get; set; }
}

/// <summary>
/// Performance trend indicators
/// </summary>
public class PerformanceTrend
{
    public double ClicksChangePercent { get; set; }
    public double ImpressionsChangePercent { get; set; }
    public double ConversionRateChangePercent { get; set; }
    public string TrendDirection { get; set; } = string.Empty; // "up", "down", "stable"
}

/// <summary>
/// Tenant information
/// </summary>
public class Tenant
{
    public string TenantId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Tier { get; set; } = string.Empty; // free, premium, enterprise
    public TenantConfiguration Configuration { get; set; } = new();
    public bool IsActive { get; set; }
}

/// <summary>
/// Tenant-specific configuration
/// </summary>
public class TenantConfiguration
{
    public int RateLimitPerMinute { get; set; }
    public int DataRetentionDays { get; set; }
    public List<string> EnabledFeatures { get; set; } = new();
    public ResourceQuota ResourceQuota { get; set; } = new();
}

/// <summary>
/// Resource quota for tenant
/// </summary>
public class ResourceQuota
{
    public int CpuCores { get; set; }
    public int MemoryGb { get; set; }
    public int StorageTb { get; set; }
}
