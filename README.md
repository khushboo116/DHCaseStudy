# Real-Time Streaming Platform - Insights API

## Overview

This repository contains the **Insights API** implementation for a real-time streaming platform designed for online shopping networks (Amazon, Walmart, Target, Flipkart). The API provides real-time and historical analytics for ad campaign performance, including clicks, impressions, and conversions.


## Architecture

### High-Level Design

```
Client → API Gateway → Insights API → Cache Layer (Redis/Memory) → Cassandra DB
                            ↓
                      Prometheus Metrics
                      Serilog Logging
```

### Technology Stack

| Component | Technology | Purpose |
|-----------|-----------|---------|
| **API Framework** | .NET Core 8 | High-performance, cross-platform API |
| **Cache (L1)** | In-Memory Cache | Sub-millisecond response for hot data |
| **Cache (L2)** | Redis | Distributed cache for real-time metrics |
| **Database** | Apache Cassandra | Time-series data storage |
| **Authentication** | JWT Bearer | Secure API access |
| **Logging** | Serilog | Structured logging |
| **Metrics** | Prometheus | Performance monitoring |
| **Testing** | xUnit + Moq | Unit and integration testing |
| **Containerization** | Docker | Deployment packaging |
| **Orchestration** | Kubernetes | Container orchestration |

---

## API Endpoints

### 1. Get Campaign Clicks

```http
GET /api/v1/ad/{campaignId}/clicks?timeRange=1h&realTime=true
```

**Response:**
```json
{
  "status": "success",
  "data": {
    "campaignId": "camp_12345",
    "tenantId": "retailer_001",
    "timeRange": {
      "from": "2026-01-18T09:00:00Z",
      "to": "2026-01-18T10:00:00Z"
    },
    "count": 15432,
    "breakdownByHour": {
      "2026-01-18 09:00": 7215,
      "2026-01-18 10:00": 8217
    },
    "breakdownByDevice": {
      "mobile": 9876,
      "desktop": 4321,
      "tablet": 1235
    },
    "fromCache": true
  },
  "metadata": {
    "queryTimeMs": 45,
    "dataSource": "real-time",
    "cacheHit": true,
    "timestamp": "2026-01-18T10:00:00Z"
  }
}
```

### 2. Get Campaign Impressions

```http
GET /api/v1/ad/{campaignId}/impressions?timeRange=24h
```

### 3. Get Click-to-Basket Conversions

```http
GET /api/v1/ad/{campaignId}/clickToBasket?from=2026-01-01&to=2026-01-18
```

**Response:**
```json
{
  "status": "success",
  "data": {
    "campaignId": "camp_12345",
    "tenantId": "retailer_001",
    "timeRange": {
      "from": "2026-01-01T00:00:00Z",
      "to": "2026-01-18T00:00:00Z"
    },
    "totalClicks": 150000,
    "conversions": 12000,
    "conversionRate": 8.0,
    "averageOrderValue": 75.50,
    "topConvertingProducts": [
      {
        "productId": "prod_123",
        "productName": "Wireless Headphones",
        "conversions": 1500,
        "revenue": 112500.00
      }
    ]
  }
}
```

### 4. Get Comprehensive Analytics

```http
GET /api/v1/ad/{campaignId}/analytics?timeRange=7d&metrics=clicks,impressions,ctr,conversions
```

**Response:**
```json
{
  "status": "success",
  "data": {
    "campaignId": "camp_12345",
    "tenantId": "retailer_001",
    "clicks": 50000,
    "impressions": 1000000,
    "clickThroughRate": 5.0,
    "conversions": 4000,
    "conversionRate": 8.0,
    "revenue": 300000.00,
    "costPerClick": 0.50,
    "returnOnAdSpend": 12.0,
    "trend": {
      "clicksChangePercent": 15.5,
      "impressionsChangePercent": 12.3,
      "conversionRateChangePercent": 8.7,
      "trendDirection": "up"
    }
  }
}
```

---

## Design Patterns & Best Practices

### 1. **SOLID Principles**

- **Single Responsibility**: Each service/class has one responsibility
  - `AdMetricsService`: Handles metrics retrieval logic
  - `TenantService`: Manages tenant operations
  - `CacheService`: Handles caching operations

- **Open/Closed**: Extensible through interfaces
  - `IAdMetricsService`, `ICacheService`, `ITenantService`

- **Liskov Substitution**: Interface-based design allows easy mocking and replacement

- **Interface Segregation**: Focused interfaces for specific functionality

- **Dependency Inversion**: Depends on abstractions, not concretions

### 2. **Repository Pattern**

Abstracts data access logic from business logic:
```csharp
public interface ICassandraRepository
{
    Task<CampaignMetrics?> GetCampaignMetricsAsync(...);
}
```

### 3. **Multi-Tier Caching Strategy**

```
Request → L1 Cache (In-Memory) → L2 Cache (Redis) → Database (Cassandra)
          <1ms                    <10ms              <50ms
```

### 4. **Middleware Pipeline**

1. **TenantContextMiddleware**: Extracts and validates tenant
2. **RequestLoggingMiddleware**: Structured logging with correlation IDs
3. **ExceptionHandlingMiddleware**: Global error handling

### 5. **Async/Await Throughout**

All I/O operations are asynchronous for maximum throughput:
```csharp
public async Task<CampaignMetrics?> GetCampaignClicksAsync(...)
{
    // Non-blocking operations
}
```

### 6. **Dependency Injection**

All services registered in `Program.cs`:
```csharp
builder.Services.AddScoped<IAdMetricsService, AdMetricsService>();
builder.Services.AddSingleton<ICacheService, RedisCacheService>();
```

---

## Setup & Installation

### Prerequisites

- .NET 8 SDK
- Docker Desktop
- Redis (optional: can use Docker)
- Cassandra (optional: can use Docker)

### Local Development

1. **Clone the repository**
```bash
git clone https://github.com/yourusername/insights-api.git
cd insights-api/src/InsightsAPI
```

2. **Restore dependencies**
```bash
dotnet restore
```

3. **Start dependencies (Redis & Cassandra) using Docker**
```bash
docker run -d -p 6379:6379 redis:latest
docker run -d -p 9042:9042 cassandra:latest
```

4. **Update appsettings.json**
```json
{
  "ConnectionStrings": {
    "Redis": "localhost:6379",
    "Cassandra": "localhost:9042"
  }
}
```

5. **Run the application**
```bash
dotnet run
```

6. **Access Swagger UI**
```
https://localhost:5001/swagger
```

### Running Tests

```bash
cd src/InsightsAPI.Tests
dotnet test --collect:"XPlat Code Coverage"
```

### Docker Build & Run

1. **Build Docker image**
```bash
docker build -t insights-api:latest -f src/InsightsAPI/Dockerfile src/InsightsAPI
```

2. **Run container**
```bash
docker run -d -p 8080:8080 \
  -e ConnectionStrings__Redis="redis:6379" \
  -e ConnectionStrings__Cassandra="cassandra:9042" \
  --name insights-api \
  insights-api:latest
```

### Kubernetes Deployment

1. **Apply Kubernetes manifests**
```bash
kubectl apply -f k8s/namespace.yaml
kubectl apply -f k8s/configmap.yaml
kubectl apply -f k8s/secret.yaml
kubectl apply -f k8s/deployment.yaml
kubectl apply -f k8s/service.yaml
kubectl apply -f k8s/hpa.yaml
```

2. **Verify deployment**
```bash
kubectl get pods -n insights-api
kubectl get svc -n insights-api
```

3. **Access the API**
```bash
kubectl port-forward svc/insights-api-service 8080:80 -n insights-api
```

---

## Performance Considerations

### 1. **Caching Strategy**

- **L1 (In-Memory)**: 5-minute TTL, sub-millisecond access
- **L2 (Redis)**: 1-60 minute TTL based on data freshness requirements
- **Cache Keys**: Structured as `{metric}:{tenant}:{campaign}:{timeRange}`

### 2. **Database Optimization**

- **Cassandra Partition Key**: `(tenant_id, campaign_id, date)`
- **Clustering Key**: `timestamp DESC` for time-series queries
- **Prepared Statements**: Pre-compiled queries for performance
- **Consistency Level**: `LocalQuorum` for balance of consistency and performance

### 3. **Connection Pooling**

- HTTP client pooling for downstream services
- Database connection pooling configured

### 4. **Horizontal Scaling**

- Stateless API design
- Kubernetes HPA (Horizontal Pod Autoscaler) configured
- Target: 70% CPU utilization, 1000 RPS per pod

---

## Monitoring & Observability

### Prometheus Metrics

```
# API request metrics
api_requests_total{endpoint="GetCampaignClicks",tenant_id="retailer_001",status_code="200"}
api_request_duration_seconds{endpoint="GetCampaignClicks",tenant_id="retailer_001"}

# Cache metrics
cache_hit_rate{cache_type="redis"}

# Custom business metrics
events_processed_total{tenant_id="retailer_001"}
```

### Structured Logging

```json
{
  "timestamp": "2026-01-18T10:30:00.000Z",
  "level": "INFO",
  "requestId": "abc123-def456",
  "tenantId": "retailer_001",
  "method": "GET",
  "path": "/api/v1/ad/camp_123/clicks",
  "durationMs": 45,
  "statusCode": 200,
  "message": "Request completed successfully"
}
```

### Health Checks

- **Liveness**: `/health/live` - Checks if app is running
- **Readiness**: `/health/ready` - Checks if app can serve traffic (DB connectivity)

---

## Security

### Authentication

- **JWT Bearer tokens** required for all endpoints
- Token claims include `tenant_id` for multi-tenancy

### Authorization

- Tenant-level access control
- Row-level security (queries filtered by `tenant_id`)

### Rate Limiting

- Per-tenant rate limits based on tier:
  - Free: 100 requests/minute
  - Premium: 1,000 requests/minute
  - Enterprise: 10,000 requests/minute

### Data Protection

- HTTPS only in production
- Secrets stored in Azure Key Vault / AWS Secrets Manager
- Encryption at rest (database level)

---

## Multi-Tenancy

### Design Approach

**Logical Isolation** with shared infrastructure:

1. **Data Isolation**: `tenant_id` in all database queries
2. **Configuration**: Per-tenant settings (rate limits, features)
3. **Resource Quotas**: Kubernetes namespace quotas by tier

### Tenant Context Flow

```
JWT Token → Extract tenant_id → Validate tenant → Set HttpContext.Items["TenantId"]
                                                            ↓
                                                    All queries filtered by tenant_id
```

---

## Trade-offs & Decisions

### 1. **Real-time vs. Accuracy**

- **Decision**: Hybrid approach
- **Real-time** (< 1 min old): 95-98% accuracy, served from Redis
- **Near real-time** (5-10 min): 99.5% accuracy, allows late events
- **Batch reconciliation** (hourly): 99.99% accuracy for billing

### 2. **Consistency vs. Availability (CAP)**

- **Decision**: AP (Availability + Partition Tolerance)
- Eventual consistency acceptable for analytics
- Better to serve slightly stale data than fail requests

### 3. **Cost vs. Performance**

- **L1 Cache**: Free (in-memory), fastest
- **L2 Cache**: Moderate cost (Redis), fast
- **Database**: Higher cost, slower but durable
- **Strategy**: Cache hot data aggressively

### 4. **Code Structure vs. Simplicity**

- **Decision**: Favor maintainability
- Interfaces for testability
- Middleware for cross-cutting concerns
- May seem over-engineered for small projects, but scales well

---

## Testing

### Unit Tests

Located in `InsightsAPI.Tests`:
- Service layer tests with mocks
- Repository tests
- Controller tests
- 80%+ code coverage target

### Integration Tests

- Docker Compose for local environment
- TestContainers for isolated testing
- End-to-end API tests

### Load Testing

```bash
# Using k6
k6 run loadtest.js --vus 100 --duration 60s
```

**Target**: 
- 1000 RPS per pod
- p95 latency < 100ms
- Error rate < 0.1%

---

## CI/CD Pipeline

### Azure DevOps / GitHub Actions

1. **Build Stage**
   - Restore packages
   - Build solution
   - Run unit tests
   - Code coverage (80%+ required)
   - SonarQube analysis
   - Security scan (CheckMarx)

2. **Package Stage**
   - Build Docker image
   - Push to ACR/ECR
   - Tag: build-id, latest, version

3. **Deploy Stage**
   - Dev: Automatic on commit
   - Staging: Manual approval
   - Production: Canary deployment (10% → 25% → 50% → 100%)

---

## Documentation

- **Architecture Design**: See `SOLUTION_ARCHITECTURE.md`
- **Diagrams**: See `ARCHITECTURE_DIAGRAMS.md`
- **API Documentation**: Swagger UI at `/swagger`
- **Code Comments**: XML documentation on public APIs

---

## Key Metrics (SLAs)

| Metric | Target | Monitoring |
|--------|--------|------------|
| Uptime | 99.9% (43 min/month) | Health checks |
| API Latency (p95) | < 100ms | Prometheus |
| API Latency (p99) | < 200ms | Prometheus |
| Error Rate | < 0.1% | Logs + Metrics |
| Cache Hit Rate | > 80% | Custom metrics |
| Data Freshness | < 5 seconds | Event timestamps |

---

## License

This is a case study project for technical evaluation purposes.

---

## Appendix: Design Decisions Rationale

### Why .NET Core 8?

1. **Performance**: Among the fastest web frameworks
2. **Type Safety**: C# strong typing catches errors at compile time
3. **Ecosystem**: Rich libraries, excellent tooling (Visual Studio, Rider)
4. **Experience**: Aligns with my 10+ years of .NET experience
5. **Cross-platform**: Runs on Linux containers efficiently

### Why Cassandra?

1. **Linear Scalability**: Add nodes without downtime
2. **Time-Series Optimized**: Perfect for event data
3. **No Single Point of Failure**: Distributed architecture
4. **Tunable Consistency**: Balance performance vs. consistency
5. **High Write Throughput**: Handles millions of events/sec

### Why Redis?

1. **Sub-millisecond Latency**: Fastest cache available
2. **Rich Data Structures**: Not just key-value
3. **Persistence Options**: Can survive restarts
4. **Clustering**: Horizontal scaling built-in
5. **Industry Standard**: Well-understood, proven

---

**End of Documentation**
