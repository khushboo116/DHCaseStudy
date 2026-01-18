using InsightsAPI.Models;

namespace InsightsAPI.Services;

/// <summary>
/// Service for managing tenant information and access control
/// </summary>
public class TenantService : ITenantService
{
    private readonly ICacheService _cacheService;
    private readonly ILogger<TenantService> _logger;
    
    // In production, this would query a database
    private static readonly Dictionary<string, Tenant> MockTenants = new()
    {
        ["retailer_001"] = new Tenant
        {
            TenantId = "retailer_001",
            Name = "Amazon Retail",
            Tier = "enterprise",
            IsActive = true,
            Configuration = new TenantConfiguration
            {
                RateLimitPerMinute = 10000,
                DataRetentionDays = 365,
                EnabledFeatures = new List<string> { "real-time-alerts", "custom-dashboards", "api-access" },
                ResourceQuota = new ResourceQuota { CpuCores = 16, MemoryGb = 64, StorageTb = 1 }
            }
        },
        ["retailer_002"] = new Tenant
        {
            TenantId = "retailer_002",
            Name = "Walmart Connect",
            Tier = "premium",
            IsActive = true,
            Configuration = new TenantConfiguration
            {
                RateLimitPerMinute = 1000,
                DataRetentionDays = 90,
                EnabledFeatures = new List<string> { "api-access", "custom-dashboards" },
                ResourceQuota = new ResourceQuota { CpuCores = 8, MemoryGb = 32, StorageTb = 0 }
            }
        }
    };

    public TenantService(ICacheService cacheService, ILogger<TenantService> logger)
    {
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<Tenant?> GetTenantAsync(string tenantId)
    {
        var cacheKey = $"tenant:{tenantId}";
        
        // Try cache first
        var cachedTenant = await _cacheService.GetAsync<Tenant>(cacheKey);
        if (cachedTenant != null)
        {
            return cachedTenant;
        }

        // Mock database query
        if (MockTenants.TryGetValue(tenantId, out var tenant))
        {
            await _cacheService.SetAsync(cacheKey, tenant, TimeSpan.FromHours(24));
            return tenant;
        }

        return null;
    }

    public async Task<bool> IsActiveAsync(string tenantId)
    {
        var tenant = await GetTenantAsync(tenantId);
        return tenant?.IsActive ?? false;
    }

    public async Task<bool> HasAccessToCampaignAsync(string tenantId, string campaignId)
    {
        // In production, this would query database to verify tenant owns the campaign
        // For now, we'll assume all active tenants have access to their campaigns
        var isActive = await IsActiveAsync(tenantId);
        
        if (!isActive)
        {
            _logger.LogWarning("Inactive tenant {TenantId} attempted to access campaign {CampaignId}", 
                tenantId, campaignId);
            return false;
        }

        return true;
    }

    public async Task<TenantConfiguration> GetConfigurationAsync(string tenantId)
    {
        var tenant = await GetTenantAsync(tenantId);
        return tenant?.Configuration ?? new TenantConfiguration
        {
            RateLimitPerMinute = 100,
            DataRetentionDays = 30,
            EnabledFeatures = new List<string>(),
            ResourceQuota = new ResourceQuota()
        };
    }
}
