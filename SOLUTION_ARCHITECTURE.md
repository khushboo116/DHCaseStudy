# Real-Time Streaming Platform for Online Shopping Network
## Technical Leadership Case Study Solution
**Prepared by: Khushboo Modi, Staff Engineer**

---

## Executive Summary

This document presents a comprehensive architecture design for a real-time streaming platform that processes customer interactions, ad engagements, and events from online shopping networks. The solution leverages modern cloud-native technologies to deliver high-performance, scalable, and cost-effective real-time analytics.

---

## 1. System Architecture Overview

### 1.1 High-Level Architecture

```
Event Sources → API Gateway → Event Ingestion → Stream Processing → Storage Layer → Insights API
                                    ↓                    ↓                ↓              ↓
                              Event Validation    Aggregation       Multi-DB        Consumers
                              Rate Limiting       Enrichment        Strategy        (Marketers)
                              Authentication      Windowing                         (Retailers)
```

### 1.2 Core Components

1. **Event Ingestion Layer**: Apache Kafka / AWS Kinesis
2. **Stream Processing**: Apache Flink / Kafka Streams
3. **Storage Layer**: 
   - Real-time: Redis, Cassandra
   - Analytics: Snowflake, ClickHouse
   - Raw Events: S3/Azure Blob (Data Lake)
4. **API Layer**: .NET Core 8 with GraphQL/REST
5. **Orchestration**: Kubernetes (EKS/AKS)
6. **Monitoring**: Datadog, Prometheus, Grafana, ELK Stack

---

## 2. Detailed Component Design

### 2.1 Event Ingestion Layer

**Technology Choice: Apache Kafka + AWS Kinesis**

**Rationale:**
- **Kafka**: Open-source, proven at scale (LinkedIn, Uber), excellent for multi-tenant scenarios
- **Kinesis**: AWS-managed, seamless integration with AWS ecosystem
- Both support millions of events/second with low latency (<10ms)

**Architecture:**
```
Retailer Websites → Load Balancer → Event Gateway API (Node.js/Go)
                                            ↓
                                     Schema Validation
                                            ↓
                                    Kafka Topics (Partitioned)
                                    - customer-events
                                    - ad-events
                                    - cart-events
```

**Key Features:**
- **Partitioning Strategy**: By tenant_id (retailer) and user_id for parallelism
- **Replication Factor**: 3 for fault tolerance
- **Retention**: 7 days for raw events
- **Compression**: LZ4 for optimal throughput/CPU trade-off

**Event Schema Example:**
```json
{
  "event_id": "uuid-v4",
  "tenant_id": "retailer_001",
  "event_type": "ad_click|ad_impression|add_to_cart|product_view",
  "timestamp": "2026-01-18T10:30:00.000Z",
  "user_id": "hashed_user_id",
  "session_id": "session_uuid",
  "campaign_id": "camp_12345",
  "product_id": "prod_67890",
  "metadata": {
    "device_type": "mobile|desktop|tablet",
    "location": "geo_coordinates",
    "referrer": "source_url"
  }
}
```

### 2.2 Stream Processing Layer

**Technology Choice: Apache Flink**

**Rationale:**
- True stream processing (not micro-batching like Spark)
- Excellent state management with RocksDB backend
- Exactly-once semantics
- Low latency (milliseconds)
- Native support for event time processing

**Processing Pipeline:**

```
Kafka Source → Deserialization → Filtering → Enrichment → Aggregation → Sink
                                     ↓            ↓            ↓
                               Validation    User Profile   Windowing
                               Deduplication  Geo Data      - Tumbling (1min, 5min, 1hr)
                                                            - Sliding (Last 24hrs)
                                                            - Session (30min timeout)
```

**Stateful Processing:**

```java
// Session tracking example
DataStream<Event> events = kafkaSource
    .keyBy(event -> event.getUserId())
    .window(EventTimeSessionWindows.withGap(Time.minutes(30)))
    .aggregate(new SessionAggregator());
```

**State Management:**
- **State Backend**: RocksDB (persistent, supports large state)
- **Checkpointing**: Every 60 seconds to S3/HDFS
- **Savepoints**: For version upgrades without data loss

**Processing Logic:**

1. **Real-time Aggregations:**
   - Ad clicks/impressions per campaign (1-min, 5-min, 1-hour windows)
   - Click-to-basket conversions
   - User engagement scores
   - Campaign performance metrics

2. **Enrichment:**
   - User profile data (from cache/database)
   - Product metadata
   - Geographic information

3. **Complex Event Processing:**
   - Detect fraud patterns
   - Identify high-value user journeys
   - Anomaly detection

### 2.3 Data Storage Layer

**Multi-Database Strategy:**

#### 2.3.1 Hot Data (Real-time queries < 100ms)

**Technology: Redis Cluster + Cassandra**

**Redis:**
- Pre-aggregated metrics (last 1 hour)
- Session state
- User activity cache
- TTL: 1-4 hours

**Cassandra:**
- Time-series data for last 7 days
- Partition key: (tenant_id, campaign_id, date)
- Clustering key: timestamp
- Replication factor: 3

**Schema:**
```cql
CREATE TABLE campaign_metrics (
    tenant_id text,
    campaign_id text,
    date text,
    timestamp timestamp,
    metric_type text,
    metric_value counter,
    PRIMARY KEY ((tenant_id, campaign_id, date), timestamp, metric_type)
) WITH CLUSTERING ORDER BY (timestamp DESC);
```

#### 2.3.2 Warm Data (Historical analytics)

**Technology: ClickHouse**

**Rationale:**
- Columnar database optimized for OLAP
- 100-1000x faster than traditional RDBMS
- Excellent compression (10:1 ratio)
- Built-in aggregation functions

**Schema:**
```sql
CREATE TABLE ad_events (
    tenant_id String,
    campaign_id String,
    event_type Enum('click', 'impression', 'conversion'),
    user_id String,
    timestamp DateTime,
    product_id String,
    session_id String,
    device_type String
) ENGINE = MergeTree()
PARTITION BY toYYYYMM(timestamp)
ORDER BY (tenant_id, campaign_id, timestamp)
TTL timestamp + INTERVAL 90 DAY;
```

#### 2.3.3 Cold Data (Data Lake)

**Technology: AWS S3 / Azure Blob Storage**

- Raw events in Parquet format
- Partitioned by: tenant/year/month/day/hour
- Lifecycle policy: Archive to Glacier after 90 days
- Used for batch analytics, ML training, compliance

**Data Retention Strategy:**

| Data Type | Hot (Redis) | Warm (Cassandra/ClickHouse) | Cold (S3/Blob) |
|-----------|-------------|------------------------------|----------------|
| Real-time Metrics | 1 hour | 7 days | 2 years |
| Aggregated Data | 4 hours | 90 days | 5 years |
| Raw Events | - | 7 days | 7 years |

### 2.4 Insights API Layer

**Technology: .NET Core 8 + ASP.NET Core Web API**

**Rationale:**
- High performance (benchmarks show .NET Core among fastest frameworks)
- Strong typing with C#
- Excellent async/await support
- Built-in dependency injection
- OpenAPI/Swagger support
- Aligns with my expertise (10+ years .NET experience)

**Architecture:**

```
Client → API Gateway (Kong/APIGEE) → Load Balancer → API Pods (Kubernetes)
                                                          ↓
                                                    Cache Layer (Redis)
                                                          ↓
                                            Query Router (Read Strategy)
                                            ↓                    ↓
                                        Redis/Cassandra    ClickHouse
                                        (Real-time)        (Historical)
```

**API Design Pattern: CQRS (Command Query Responsibility Segregation)**

**API Endpoints:**

```
GET /api/v1/ad/{campaignId}/clicks?timeRange=1h&tenantId=xyz
GET /api/v1/ad/{campaignId}/impressions?from=2026-01-01&to=2026-01-18
GET /api/v1/ad/{campaignId}/clickToBasket?realTime=true
GET /api/v1/ad/{campaignId}/analytics?metrics=clicks,impressions,ctr
GET /api/v1/campaigns/{tenantId}/performance?topN=10
```

**Response Format:**
```json
{
  "status": "success",
  "data": {
    "campaign_id": "camp_12345",
    "tenant_id": "retailer_001",
    "time_range": {
      "from": "2026-01-18T09:00:00Z",
      "to": "2026-01-18T10:00:00Z"
    },
    "metrics": {
      "clicks": 15432,
      "impressions": 250000,
      "ctr": 6.17,
      "conversions": 1234,
      "conversion_rate": 8.0
    }
  },
  "metadata": {
    "query_time_ms": 45,
    "data_source": "real-time",
    "cache_hit": true
  }
}
```

**API Features:**

1. **Query Optimization:**
   - Smart routing (real-time vs historical)
   - Multi-level caching (L1: In-memory, L2: Redis)
   - Query result pagination
   - GraphQL support for flexible queries

2. **Performance:**
   - Response time SLA: <100ms (p95)
   - Connection pooling
   - Async I/O throughout
   - Result streaming for large datasets

3. **Security:**
   - OAuth 2.0 / OIDC authentication
   - JWT tokens with refresh
   - Rate limiting per tenant
   - API key management
   - Row-level security (tenant isolation)

### 2.5 Multi-Tenancy Design

**Approach: Hybrid (Shared Infrastructure, Isolated Data)**

**Tenant Isolation Levels:**

1. **Data Isolation:**
   - Logical: tenant_id in every table/partition
   - Physical: Separate Kafka topics for enterprise clients
   - Encryption: Tenant-specific encryption keys (AWS KMS/Azure Key Vault)

2. **Resource Isolation:**
   - Kubernetes namespaces per tier (free/premium/enterprise)
   - Resource quotas and limits
   - Dedicated node pools for enterprise tenants

3. **Configuration Management:**
   - Tenant-specific configs in PostgreSQL/DynamoDB
   - Rate limits, retention policies, feature flags
   - Hot-reloadable without service restart

**Tenant Onboarding:**
```yaml
tenant:
  id: retailer_001
  tier: enterprise
  config:
    rate_limit: 10000/min
    data_retention: 365 days
    features: [real-time-alerts, custom-dashboards, api-access]
    kafka_topic: dedicated
    resource_quota:
      cpu: 16 cores
      memory: 64 GB
      storage: 1 TB
```

**Multi-Tenant Security:**

```csharp
// Tenant context middleware
public class TenantContextMiddleware
{
    public async Task InvokeAsync(HttpContext context)
    {
        var tenantId = ExtractTenantId(context);
        
        // Validate tenant access
        if (!await _tenantService.IsActiveAsync(tenantId))
            throw new UnauthorizedException();
        
        // Set tenant context for downstream services
        context.Items["TenantId"] = tenantId;
        
        await _next(context);
    }
}

// Repository with tenant isolation
public class CampaignRepository
{
    public async Task<Campaign> GetByIdAsync(string campaignId, string tenantId)
    {
        // Tenant filter applied automatically
        return await _context.Campaigns
            .Where(c => c.TenantId == tenantId && c.Id == campaignId)
            .FirstOrDefaultAsync();
    }
}
```

---

## 3. Scalability Strategy

### 3.1 Horizontal Scaling

**Auto-scaling Policies:**

```yaml
# Kubernetes HPA (Horizontal Pod Autoscaler)
apiVersion: autoscaling/v2
kind: HorizontalPodAutoscaler
metadata:
  name: api-service-hpa
spec:
  scaleTargetRef:
    apiVersion: apps/v1
    kind: Deployment
    name: insights-api
  minReplicas: 10
  maxReplicas: 200
  metrics:
  - type: Resource
    resource:
      name: cpu
      target:
        type: Utilization
        averageUtilization: 70
  - type: Pods
    pods:
      metric:
        name: requests_per_second
      target:
        type: AverageValue
        averageValue: "1000"
  behavior:
    scaleUp:
      stabilizationWindowSeconds: 60
      policies:
      - type: Percent
        value: 100
        periodSeconds: 60
    scaleDown:
      stabilizationWindowSeconds: 300
```

**Component Scaling:**

| Component | Scaling Trigger | Min | Max | Target |
|-----------|----------------|-----|-----|--------|
| API Services | CPU 70%, RPS 1000 | 10 | 200 | Sub-100ms p95 |
| Kafka Brokers | Partition lag > 10k | 6 | 30 | Zero lag |
| Flink Workers | Backpressure > 50% | 8 | 100 | <5% backpressure |
| Cassandra Nodes | Disk 70%, Latency p99 | 9 | 50 | <10ms read |
| Redis Cluster | Memory 80%, Conn 80% | 6 | 30 | <1ms latency |

### 3.2 Load Balancing

**Traffic Management:**

```
CDN (CloudFront/CloudFlare) → Regional Load Balancers → API Gateway
                                        ↓
                              Kubernetes Ingress (NGINX)
                                        ↓
                              Service Mesh (Istio)
                              - Circuit breaking
                              - Retry logic
                              - Traffic splitting (canary)
                                        ↓
                              API Pods (Round-robin with health checks)
```

**Kafka Partitioning Strategy:**

```
Partition = hash(tenant_id + user_id) % num_partitions

Benefits:
- Even distribution of load
- User session events on same partition (stateful processing)
- Tenant isolation (can assign dedicated partitions to large tenants)
```

**Optimal Partition Count:**
```
Partitions = (Target throughput) / (Producer throughput per partition)
Example: 10M events/sec ÷ 50K events/sec/partition = 200 partitions
```

### 3.3 Peak Traffic Handling

**Black Friday / Cyber Monday Strategy:**

1. **Pre-scaling:**
   - Scale up 2x capacity 24 hours before
   - Warm up caches
   - Pre-create Kafka partitions

2. **Traffic Shaping:**
   - Rate limiting with token bucket algorithm
   - Priority queues (enterprise > premium > free)
   - Graceful degradation (serve cached data if DB overwhelmed)

3. **Cost Optimization:**
   - Use spot instances for batch processing (70% cost savings)
   - Scale down aggressively after peak (5-min evaluation window)
   - Compress older data

---

## 4. Monitoring & Observability

### 4.1 Key Metrics

**Golden Signals:**

1. **Latency:**
   - API response time (p50, p95, p99)
   - Stream processing lag
   - Database query time

2. **Traffic:**
   - Requests per second (by endpoint, tenant)
   - Events ingested per second
   - Active sessions

3. **Errors:**
   - HTTP 4xx/5xx rates
   - Event processing failures
   - Dead letter queue size

4. **Saturation:**
   - CPU/Memory utilization
   - Kafka partition lag
   - Database connections pool usage
   - Network bandwidth

**Platform-Specific Metrics:**

```javascript
// Custom metrics
metrics.histogram('api.campaign.clicks.latency');
metrics.counter('events.ingested', {tenant_id, event_type});
metrics.gauge('kafka.consumer.lag', {topic, partition});
metrics.counter('cache.hit_rate', {cache_type});
```

### 4.2 Monitoring Stack

**Tools:**

1. **Metrics:** Prometheus + Grafana
2. **Logging:** ELK Stack (Elasticsearch, Logstash, Kibana) / DataDog
3. **Tracing:** Jaeger / Zipkin (OpenTelemetry compatible)
4. **APM:** Application Insights / New Relic
5. **Alerting:** PagerDuty + Slack integration

**Observability Architecture:**

```
Services → OpenTelemetry Collector → Prometheus (metrics)
    ↓                                → Elasticsearch (logs)
    ↓                                → Jaeger (traces)
    ↓
Structured Logging (JSON)
{
  "timestamp": "2026-01-18T10:30:00.000Z",
  "level": "INFO",
  "service": "insights-api",
  "tenant_id": "retailer_001",
  "trace_id": "abc123",
  "span_id": "def456",
  "message": "Campaign metrics retrieved",
  "duration_ms": 45,
  "cache_hit": true
}
```

**Dashboards:**

1. **Platform Health:**
   - Overall system status
   - Component health checks
   - Error rates and trends

2. **Business Metrics:**
   - Events processed per tenant
   - Top campaigns by engagement
   - Revenue attribution

3. **SLA Monitoring:**
   - API uptime (target: 99.9%)
   - Response time compliance
   - Data freshness (event-to-query delay)

### 4.3 Alerting Strategy

**Alert Levels:**

```yaml
# Critical (PagerDuty, 24/7 on-call)
- API error rate > 5%
- System down (health check fails)
- Data loss detected
- Security breach

# Warning (Slack notification)
- API latency p95 > 200ms
- Kafka lag > 100k messages
- Cache hit rate < 70%
- Disk usage > 80%

# Info (Dashboard only)
- Deployment completed
- Auto-scaling triggered
- Configuration changed
```

---

## 5. Technology Stack Summary

### 5.1 Core Technologies

| Layer | Technology | Justification |
|-------|-----------|---------------|
| **Event Ingestion** | Apache Kafka 3.x | Industry standard, proven scalability, multi-tenancy |
| **Stream Processing** | Apache Flink 1.18 | True streaming, stateful processing, exactly-once |
| **Real-time DB** | Redis Cluster 7.x | Sub-millisecond latency, high throughput |
| **Time-series DB** | Apache Cassandra 4.x | Linear scalability, no SPOF, tunable consistency |
| **Analytics DB** | ClickHouse 23.x | Columnar, blazing fast aggregations, SQL support |
| **Data Lake** | AWS S3 / Azure Blob | Cost-effective, durable, integrates with analytics |
| **API Framework** | .NET Core 8 | High performance, strong typing, excellent tooling |
| **Container Orchestration** | Kubernetes 1.28 | Industry standard, vendor-neutral, rich ecosystem |
| **Service Mesh** | Istio 1.20 | Traffic management, security, observability |
| **Monitoring** | Prometheus + Grafana | Open-source, powerful querying, extensive integrations |
| **Logging** | ELK Stack / DataDog | Centralized logging, powerful search, visualization |
| **CI/CD** | Azure DevOps / GitLab | Automated pipelines, compliance, security scanning |

### 5.2 Supporting Technologies

- **Message Format:** Protocol Buffers / Avro (schema evolution)
- **API Gateway:** Kong / AWS API Gateway (rate limiting, auth)
- **Cache:** Redis (L1), Cassandra (L2)
- **Search:** Elasticsearch (if needed for log analysis)
- **Secret Management:** HashiCorp Vault / AWS Secrets Manager
- **Infrastructure as Code:** Terraform + Helm Charts
- **Code Quality:** SonarQube, CheckMarx (security scanning)

---

## 6. Deployment Architecture

### 6.1 Cloud Provider: AWS (Multi-region)

**Regional Architecture:**

```
Region: us-east-1 (Primary)
├── VPC (10.0.0.0/16)
│   ├── Public Subnets (Load Balancers, NAT Gateways)
│   ├── Private Subnets (EKS, Databases)
│   └── Isolated Subnets (Data processing)
├── EKS Cluster (Kubernetes)
│   ├── Node Groups
│   │   ├── API Services (c6i.2xlarge, 10-100 nodes)
│   │   ├── Stream Processing (r6i.4xlarge, 8-50 nodes)
│   │   └── Background Jobs (t3.large, spot instances)
│   └── Add-ons
│       ├── AWS Load Balancer Controller
│       ├── EBS CSI Driver
│       ├── Cluster Autoscaler
│       └── Metrics Server
├── MSK (Managed Kafka) - 6 brokers (kafka.m5.2xlarge)
├── ElastiCache Redis Cluster - 6 nodes (cache.r6g.xlarge)
├── DocumentDB (Cassandra) / Self-managed on EC2
├── RDS PostgreSQL (tenant configs)
├── S3 Buckets (raw events, backups)
└── CloudFront (CDN)

Region: us-west-2 (DR/Active)
└── Same setup (async replication)
```

### 6.2 Kubernetes Deployment

**Namespace Organization:**

```
production/
├── ingestion/      (Kafka connectors, event gateway)
├── processing/     (Flink jobs)
├── api/            (Insights API services)
├── monitoring/     (Prometheus, Grafana)
└── utilities/      (Jobs, cron tasks)
```

**Deployment Manifest Example:**

```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: insights-api
  namespace: api
spec:
  replicas: 10
  selector:
    matchLabels:
      app: insights-api
  template:
    metadata:
      labels:
        app: insights-api
        version: v2.1.0
    spec:
      containers:
      - name: api
        image: acr.io/insights-api:v2.1.0
        ports:
        - containerPort: 8080
        env:
        - name: ASPNETCORE_ENVIRONMENT
          value: "Production"
        - name: REDIS_CONNECTION
          valueFrom:
            secretKeyRef:
              name: redis-secret
              key: connection-string
        resources:
          requests:
            memory: "2Gi"
            cpu: "1000m"
          limits:
            memory: "4Gi"
            cpu: "2000m"
        livenessProbe:
          httpGet:
            path: /health/live
            port: 8080
          initialDelaySeconds: 30
          periodSeconds: 10
        readinessProbe:
          httpGet:
            path: /health/ready
            port: 8080
          initialDelaySeconds: 20
          periodSeconds: 5
---
apiVersion: v1
kind: Service
metadata:
  name: insights-api-service
  namespace: api
spec:
  selector:
    app: insights-api
  ports:
  - protocol: TCP
    port: 80
    targetPort: 8080
  type: ClusterIP
```

### 6.3 CI/CD Pipeline

**Azure DevOps Pipeline:**

```yaml
trigger:
  branches:
    include:
    - main
    - develop

stages:
- stage: Build
  jobs:
  - job: BuildAndTest
    steps:
    - task: DotNetCoreCLI@2
      displayName: 'Restore packages'
      inputs:
        command: 'restore'
    
    - task: DotNetCoreCLI@2
      displayName: 'Build solution'
      inputs:
        command: 'build'
        arguments: '--configuration Release'
    
    - task: DotNetCoreCLI@2
      displayName: 'Run unit tests'
      inputs:
        command: 'test'
        arguments: '--configuration Release --collect:"XPlat Code Coverage"'
    
    - task: SonarCloudAnalyze@1
      displayName: 'Run SonarQube analysis'
    
    - task: Docker@2
      displayName: 'Build and push Docker image'
      inputs:
        containerRegistry: 'ACR-Connection'
        repository: 'insights-api'
        command: 'buildAndPush'
        Dockerfile: '**/Dockerfile'
        tags: |
          $(Build.BuildId)
          latest

- stage: DeployDev
  dependsOn: Build
  jobs:
  - deployment: DeployToDev
    environment: 'development'
    strategy:
      runOnce:
        deploy:
          steps:
          - task: KubernetesManifest@0
            inputs:
              action: 'deploy'
              kubernetesServiceConnection: 'EKS-Dev'
              namespace: 'api'
              manifests: 'k8s/deployment.yaml'

- stage: DeployProd
  dependsOn: DeployDev
  condition: and(succeeded(), eq(variables['Build.SourceBranch'], 'refs/heads/main'))
  jobs:
  - deployment: DeployToProd
    environment: 'production'
    strategy:
      canary:
        increments: [10, 25, 50, 100]
        deploy:
          steps:
          - task: KubernetesManifest@0
            inputs:
              action: 'deploy'
              kubernetesServiceConnection: 'EKS-Prod'
              namespace: 'api'
              manifests: 'k8s/deployment.yaml'
          - task: RunLoadTest@1
            inputs:
              testPlan: 'loadtest.jmx'
```

---

## 7. Cost Optimization

### 7.1 Cost Structure (Monthly estimate for 10M events/day)

| Component | Tier | Monthly Cost | Optimization Strategy |
|-----------|------|--------------|----------------------|
| **EKS Cluster** | - | $8,000 | Spot instances (70% savings), rightsizing |
| **Kafka (MSK)** | m5.2xlarge x 6 | $3,500 | Tiered storage, compression |
| **Redis** | r6g.xlarge x 6 | $2,400 | Reserved instances (40% off) |
| **Cassandra** | i3.2xlarge x 9 | $6,000 | On-demand backups, compression |
| **ClickHouse** | Self-hosted | $2,000 | Efficient compression, TTL policies |
| **S3 Storage** | 100 TB | $2,300 | Lifecycle policies, Glacier |
| **Data Transfer** | - | $1,500 | CloudFront caching, regional endpoints |
| **Monitoring** | DataDog | $1,000 | Sample rates, log filtering |
| **Load Balancers** | ALB | $500 | Consolidation |
| **Misc** | - | $1,800 | - |
| **Total** | | **$29,000** | **Target: $25K with optimizations** |

### 7.2 Cost Optimization Strategies

1. **Compute:**
   - Spot instances for non-critical workloads (70% savings)
   - Reserved instances for baseline capacity (40% savings)
   - Auto-scaling with aggressive scale-down policies
   - Container bin-packing (higher node utilization)

2. **Storage:**
   - S3 lifecycle policies (Standard → IA → Glacier)
   - Data compression (Parquet with Snappy: 10:1 ratio)
   - TTL-based deletion (automated cleanup)
   - Deduplicate events before storage

3. **Data Transfer:**
   - Regional processing (avoid cross-region transfers)
   - CloudFront caching (80% cache hit rate)
   - Compression (gzip/brotli for API responses)

4. **Monitoring:**
   - Sample trace data (1% sampling in production)
   - Log filtering (only ERROR/WARN to central logging)
   - Metric aggregation (reduce cardinality)

### 7.3 Cost Monitoring

**Tools:**
- AWS Cost Explorer + Budgets
- Kubecost (Kubernetes cost allocation)
- Custom dashboards (cost per tenant, per feature)

**Alerts:**
- Daily spend > $1,200 (>10% above baseline)
- Cost anomaly detection (ML-based)
- Per-tenant cost tracking (chargeback)

---

## 8. Challenges & Trade-offs

### 8.1 Technical Challenges

| Challenge | Impact | Mitigation |
|-----------|--------|-----------|
| **Event Deduplication** | Duplicate events inflate metrics | Use event_id + timestamp in Flink state, TTL 1 hour |
| **Late Arriving Events** | Out-of-order processing affects accuracy | Watermarks with 5-min allowed lateness |
| **State Management** | Large state (millions of sessions) | RocksDB backend, incremental checkpoints, state TTL |
| **Schema Evolution** | Breaking changes break consumers | Avro/Protobuf with schema registry, backward compatibility |
| **Multi-region Consistency** | Event ordering across regions | Single Kafka cluster per region, async replication |
| **Hot Partitions** | Uneven load distribution | Composite partition key, monitor lag per partition |
| **Cold Start** | API latency spike after scale-up | Keep warm pool, connection pre-warming |

### 8.2 Trade-off Decisions

**1. Real-time vs. Accuracy**

| Approach | Latency | Accuracy | Choice |
|----------|---------|----------|--------|
| Immediate processing | <100ms | 95-98% | ✅ Default for dashboards |
| Wait for late events | 5-10 min | 99.5% | ✅ For billing/reporting |
| Batch reconciliation | 1 hour | 99.99% | ✅ For analytics |

**Decision:** Hybrid approach - fast results with eventual corrections

**2. Consistency vs. Availability (CAP Theorem)**

- **Choice:** AP (Availability + Partition tolerance)
- **Rationale:** Better to serve slightly stale data than to fail
- **Implementation:** Eventual consistency, read-your-writes for same user

**3. Cost vs. Performance**

| Feature | High Performance | Cost-Effective | Choice |
|---------|------------------|----------------|--------|
| API response | Hot cache (Redis) | Query on-demand | ✅ Hybrid |
| Data retention | Keep all raw events | Aggregate & delete | ✅ Tiered |
| Infrastructure | Over-provisioned | Right-sized | ✅ Auto-scale |

**4. Flexibility vs. Complexity**

- **GraphQL**: More flexible but complex to optimize
- **REST**: Simple, cacheable, predictable performance
- **Choice:** REST for public API, GraphQL for internal tools

### 8.3 Risk Mitigation

**Data Loss Prevention:**
- Kafka replication factor: 3
- Flink checkpointing: Every 60 seconds
- S3 backup: All raw events retained
- Multi-region replication

**Security Risks:**
- DDoS: CloudFlare + rate limiting
- Data breach: Encryption at rest/transit, least privilege access
- Injection attacks: Parameterized queries, input validation
- Audit logging: All tenant access logged

**Operational Risks:**
- Runbook for common incidents
- Chaos engineering (controlled failure testing)
- Regular DR drills
- On-call rotation with escalation

---

## 9. Future Enhancements

### 9.1 Phase 2 Features (3-6 months)

1. **Machine Learning Integration:**
   - Predictive analytics (campaign performance forecasting)
   - Anomaly detection (fraud, bot traffic)
   - Recommendation engine (optimal ad placement)

2. **Advanced Analytics:**
   - User journey mapping
   - Attribution modeling (multi-touch)
   - A/B testing framework

3. **Self-Service BI:**
   - Embedded dashboards (Tableau/PowerBI integration)
   - Custom report builder
   - Scheduled reports

### 9.2 Phase 3 Features (6-12 months)

1. **Real-time Personalization:**
   - Dynamic ad targeting
   - Content recommendations
   - Price optimization

2. **Data Marketplace:**
   - Tenant data sharing (anonymized)
   - Third-party data enrichment
   - Industry benchmarks

3. **Edge Computing:**
   - CDN edge processing (CloudFlare Workers)
   - Reduce latency to <50ms globally

---

## 10. Compliance & Governance

### 10.1 Data Privacy

- **GDPR Compliance:**
  - Right to be forgotten (automated deletion)
  - Data portability (export API)
  - Consent management

- **CCPA Compliance:**
  - User data access requests
  - Opt-out mechanisms

- **Data Residency:**
  - Regional data isolation (EU data stays in EU)
  - Multi-region deployment

### 10.2 Security Standards

- **SOC 2 Type II:** Annual audit
- **PCI DSS:** If handling payment data
- **ISO 27001:** Information security management
- **Penetration Testing:** Quarterly

### 10.3 Data Quality

- **Validation Rules:**
  - Schema enforcement
  - Range checks (e.g., timestamp not in future)
  - Referential integrity

- **Data Lineage:**
  - Track data flow from source to insight
  - Audit trail for data transformations

---

## 11. Success Metrics

### 11.1 Technical KPIs

| Metric | Target | Current Baseline |
|--------|--------|------------------|
| API Uptime | 99.9% (43 min downtime/month) | - |
| API Latency (p95) | <100ms | - |
| Event Ingestion Rate | 10M events/sec | - |
| End-to-End Latency | <5 seconds (event to queryable) | - |
| Data Accuracy | >99.5% | - |
| Cost per Million Events | <$10 | - |

### 11.2 Business KPIs

- **Customer Satisfaction (CSAT):** >4.5/5
- **Time to Insight:** <1 minute (real-time queries)
- **Platform Adoption:** 80% of tenants use API
- **Revenue Impact:** 15% increase in ad effectiveness

---

## 12. Conclusion

This architecture provides a robust, scalable, and cost-effective solution for real-time streaming analytics in the e-commerce advertising space. Key strengths:

1. **Performance:** Sub-100ms API responses, millions of events/sec throughput
2. **Scalability:** Horizontal scaling with auto-scaling, handles 10x traffic spikes
3. **Reliability:** 99.9% uptime, multi-region DR, zero data loss
4. **Cost-Effective:** $25K/month for 10M events/day (2.5 events per dollar)
5. **Multi-Tenancy:** Secure isolation, tenant-specific configurations
6. **Developer-Friendly:** REST/GraphQL APIs, comprehensive documentation

The design leverages battle-tested technologies (Kafka, Flink, Cassandra, .NET Core) while maintaining flexibility for future enhancements. With my 10+ years of experience in full-stack development, cloud platforms, and team leadership, I'm confident in delivering this solution on time and within budget.

---

**Next Steps:**
1. Review architecture with stakeholders
2. Create detailed implementation roadmap
3. Set up development environment
4. Develop MVP (Minimum Viable Product) for Phase 1
5. Conduct load testing and performance tuning

---

**Document Version:** 1.0  
**Last Updated:** January 18, 2026  
**Author:** Khushboo Modi, Staff Engineer
