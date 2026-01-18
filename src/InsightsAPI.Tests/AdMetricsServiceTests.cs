using Xunit;
using Moq;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Caching.Memory;
using InsightsAPI.Services;
using InsightsAPI.Models;
using InsightsAPI.Repositories;

namespace InsightsAPI.Tests;

public class AdMetricsServiceTests
{
    private readonly Mock<ICacheService> _mockCacheService;
    private readonly Mock<ICassandraRepository> _mockRepository;
    private readonly Mock<ILogger<AdMetricsService>> _mockLogger;
    private readonly IMemoryCache _memoryCache;
    private readonly AdMetricsService _service;

    public AdMetricsServiceTests()
    {
        _mockCacheService = new Mock<ICacheService>();
        _mockRepository = new Mock<ICassandraRepository>();
        _mockLogger = new Mock<ILogger<AdMetricsService>>();
        _memoryCache = new MemoryCache(new MemoryCacheOptions());

        _service = new AdMetricsService(
            _mockCacheService.Object,
            _mockRepository.Object,
            _memoryCache,
            _mockLogger.Object);
    }

    [Fact]
    public async Task GetCampaignClicksAsync_WithValidData_ReturnsMetrics()
    {
        // Arrange
        var tenantId = "test_tenant";
        var campaignId = "campaign_123";
        var startDate = DateTime.UtcNow.AddHours(-1);
        var endDate = DateTime.UtcNow;

        var expectedMetrics = new CampaignMetrics
        {
            CampaignId = campaignId,
            TenantId = tenantId,
            Count = 1000,
            TimeRange = new TimeRange { From = startDate, To = endDate }
        };

        _mockCacheService
            .Setup(x => x.GetAsync<CampaignMetrics>(It.IsAny<string>()))
            .ReturnsAsync((CampaignMetrics?)null);

        _mockRepository
            .Setup(x => x.GetCampaignMetricsAsync(tenantId, campaignId, "click", startDate, endDate))
            .ReturnsAsync(expectedMetrics);

        // Act
        var result = await _service.GetCampaignClicksAsync(tenantId, campaignId, startDate, endDate, true);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(expectedMetrics.Count, result.Count);
        Assert.Equal(campaignId, result.CampaignId);
        Assert.False(result.FromCache);

        // Verify cache was set
        _mockCacheService.Verify(
            x => x.SetAsync(It.IsAny<string>(), It.IsAny<CampaignMetrics>(), It.IsAny<TimeSpan>()),
            Times.Once);
    }

    [Fact]
    public async Task GetCampaignClicksAsync_WithCachedData_ReturnsCachedMetrics()
    {
        // Arrange
        var tenantId = "test_tenant";
        var campaignId = "campaign_123";
        var startDate = DateTime.UtcNow.AddHours(-1);
        var endDate = DateTime.UtcNow;

        var cachedMetrics = new CampaignMetrics
        {
            CampaignId = campaignId,
            TenantId = tenantId,
            Count = 500,
            TimeRange = new TimeRange { From = startDate, To = endDate }
        };

        _mockCacheService
            .Setup(x => x.GetAsync<CampaignMetrics>(It.IsAny<string>()))
            .ReturnsAsync(cachedMetrics);

        // Act
        var result = await _service.GetCampaignClicksAsync(tenantId, campaignId, startDate, endDate, true);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(cachedMetrics.Count, result.Count);
        Assert.True(result.FromCache);

        // Verify repository was not called
        _mockRepository.Verify(
            x => x.GetCampaignMetricsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>()),
            Times.Never);
    }

    [Fact]
    public async Task GetCampaignAnalyticsAsync_CalculatesCTRCorrectly()
    {
        // Arrange
        var tenantId = "test_tenant";
        var campaignId = "campaign_123";
        var startDate = DateTime.UtcNow.AddHours(-1);
        var endDate = DateTime.UtcNow;

        var clickMetrics = new CampaignMetrics { Count = 150 };
        var impressionMetrics = new CampaignMetrics { Count = 3000 };

        _mockCacheService
            .Setup(x => x.GetAsync<CampaignMetrics>(It.IsAny<string>()))
            .ReturnsAsync((CampaignMetrics?)null);

        _mockRepository
            .Setup(x => x.GetCampaignMetricsAsync(tenantId, campaignId, "click", It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .ReturnsAsync(clickMetrics);

        _mockRepository
            .Setup(x => x.GetCampaignMetricsAsync(tenantId, campaignId, "impression", It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .ReturnsAsync(impressionMetrics);

        // Act
        var result = await _service.GetCampaignAnalyticsAsync(
            tenantId, 
            campaignId, 
            startDate, 
            endDate, 
            new List<string> { "clicks", "impressions", "ctr" });

        // Assert
        Assert.NotNull(result);
        Assert.Equal(150, result.Clicks);
        Assert.Equal(3000, result.Impressions);
        Assert.Equal(5.0, result.ClickThroughRate); // (150/3000) * 100 = 5%
    }
}
