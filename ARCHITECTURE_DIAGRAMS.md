# System Architecture Diagrams
## Real-Time Streaming Platform

This document provides detailed ASCII diagrams and descriptions for the architecture. These can be recreated in Draw.io, Lucidchart, or any design tool.

---

## 1. High-Level System Architecture

```
┌─────────────────────────────────────────────────────────────────────────────┐
│                          EVENT SOURCES (Retailer Websites)                   │
│  ┌─────────────┐  ┌─────────────┐  ┌─────────────┐  ┌─────────────┐       │
│  │  Amazon.com │  │ Walmart.com │  │ Target.com  │  │  Flipkart   │       │
│  └──────┬──────┘  └──────┬──────┘  └──────┬──────┘  └──────┬──────┘       │
└─────────┼─────────────────┼─────────────────┼─────────────────┼─────────────┘
          │                 │                 │                 │
          │  Product Views  │  Ad Clicks      │  Add to Cart    │  Impressions
          │                 │                 │                 │
          └─────────────────┴─────────────────┴─────────────────┘
                                      │
                                      ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│                    CDN / WAF (CloudFlare / CloudFront)                       │
│                    ┌─────────────────────────────────┐                      │
│                    │  DDoS Protection, SSL, Caching  │                      │
│                    └────────────┬────────────────────┘                      │
└─────────────────────────────────┼───────────────────────────────────────────┘
                                  ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│                      API GATEWAY (Kong / AWS API Gateway)                    │
│  ┌───────────────┐  ┌───────────────┐  ┌───────────────┐                  │
│  │ Rate Limiting │  │ Authentication│  │   Routing     │                  │
│  │ (Per Tenant)  │  │  (OAuth 2.0)  │  │  (Load Bal.)  │                  │
│  └───────────────┘  └───────────────┘  └───────────────┘                  │
└─────────────────────────────────┬───────────────────────────────────────────┘
                                  │
                    ┌─────────────┴─────────────┐
                    │                           │
                    ▼                           ▼
    ┌───────────────────────────┐   ┌───────────────────────────┐
    │   EVENT INGESTION API     │   │    INSIGHTS QUERY API     │
    │    (Node.js / Go)         │   │    (.NET Core 8)          │
    │                           │   │                           │
    │  - Schema Validation      │   │  - Query Routing          │
    │  - Enrichment             │   │  - Cache Layer            │
    │  - Deduplication          │   │  - Result Aggregation     │
    └───────────┬───────────────┘   └───────────┬───────────────┘
                │                               │
                ▼                               ▼
    ┌───────────────────────────┐   ┌───────────────────────────┐
    │    APACHE KAFKA CLUSTER   │   │    REDIS CLUSTER          │
    │                           │   │                           │
    │  Topics (Partitioned):    │   │  - Real-time Cache        │
    │  - customer-events        │   │  - Session State          │
    │  - ad-events              │   │  - Aggregated Metrics     │
    │  - cart-events            │   │  - TTL: 1-4 hours         │
    │                           │   │                           │
    │  Replication Factor: 3    │   └───────────────────────────┘
    │  Retention: 7 days        │
    └───────────┬───────────────┘
                │
                ▼
    ┌───────────────────────────────────────────────────┐
    │       STREAM PROCESSING (Apache Flink)            │
    │                                                   │
    │  ┌─────────────┐  ┌─────────────┐  ┌──────────┐ │
    │  │ Filtering   │→ │ Enrichment  │→ │ Window   │ │
    │  │ Validation  │  │ Aggregation │  │ Function │ │
    │  └─────────────┘  └─────────────┘  └────┬─────┘ │
    │                                          │       │
    │  State Backend: RocksDB                  │       │
    │  Checkpointing: 60s to S3                │       │
    └──────────────────────────────────────────┼───────┘
                                               │
                    ┌──────────────────────────┴──────────────────────────┐
                    │                                                     │
                    ▼                                                     ▼
    ┌───────────────────────────┐                       ┌───────────────────────────┐
    │   STORAGE LAYER (HOT)     │                       │  STORAGE LAYER (WARM)     │
    │                           │                       │                           │
    │  REDIS CLUSTER            │                       │  APACHE CASSANDRA         │
    │  - Sub-ms latency         │                       │  - Time-series data       │
    │  - 1 hour retention       │                       │  - 7 days retention       │
    │                           │                       │  - Partition by:          │
    │  CASSANDRA                │                       │    tenant_id, campaign_id │
    │  - 7 days retention       │                       │                           │
    │  - Real-time queries      │                       │  CLICKHOUSE               │
    │                           │                       │  - Columnar OLAP          │
    └───────────────────────────┘                       │  - 90 days retention      │
                                                        │  - Batch analytics        │
                                                        └───────────────────────────┘
                                                                    │
                                                                    ▼
                                                        ┌───────────────────────────┐
                                                        │ DATA LAKE (S3 / Blob)     │
                                                        │                           │
                                                        │  - Parquet format         │
                                                        │  - Partitioned by:        │
                                                        │    tenant/year/month/day  │
                                                        │  - Retention: 7 years     │
                                                        │  - Lifecycle: → Glacier   │
                                                        └───────────────────────────┘
```

---

## 2. Data Flow Architecture

```
┌──────────────────────────────────────────────────────────────────────────────┐
│                              EVENT JOURNEY                                    │
└──────────────────────────────────────────────────────────────────────────────┘

User Action on Website
        │
        │  {"event": "ad_click", "campaign_id": "123", "user_id": "abc", ...}
        │
        ▼
┌───────────────────┐
│  Event Gateway    │  ← Validates schema, enriches with metadata
│  (Load Balanced)  │
└────────┬──────────┘
         │
         │  [1] Event validated & enriched
         │
         ▼
┌───────────────────┐
│  Kafka Producer   │  ← Publishes to appropriate topic/partition
└────────┬──────────┘     Partition key: hash(tenant_id + user_id)
         │
         │  [2] Event persisted in Kafka
         │
         ▼
┌───────────────────────────────────────────────┐
│           Kafka Topic: ad-events              │
│  ┌──────┐  ┌──────┐  ┌──────┐  ┌──────┐      │
│  │ P-0  │  │ P-1  │  │ P-2  │  │ P-3  │ ...  │
│  └──────┘  └──────┘  └──────┘  └──────┘      │
│  Replication Factor: 3, Retention: 7 days    │
└────────┬──────────────────────────────────────┘
         │
         │  [3] Flink consumers read from partitions
         │
         ▼
┌─────────────────────────────────────────────────────────────┐
│              Apache Flink Job: Ad Analytics                 │
│                                                             │
│  Source (Kafka)                                             │
│    ↓                                                        │
│  Deserialization (Avro/Protobuf)                           │
│    ↓                                                        │
│  Filter (Remove invalid events)                            │
│    ↓                                                        │
│  Key By (campaign_id, user_id)                             │
│    ↓                                                        │
│  Window (Tumbling: 1min, 5min, 1hr | Session: 30min)      │
│    ↓                                                        │
│  Aggregate (Count clicks, impressions, conversions)        │
│    ↓                                                        │
│  Enrich (User profile, geo data from side inputs)          │
│    ↓                                                        │
│  Sink (Write to databases)                                 │
│    ├─→ Redis (real-time cache)                             │
│    ├─→ Cassandra (time-series)                             │
│    └─→ S3 (raw events backup)                              │
│                                                             │
│  State: RocksDB (session windows, user state)              │
│  Checkpoint: Every 60s to S3                               │
└─────────────────────────────────────────────────────────────┘
         │
         │  [4] Processed data available
         │
         ▼
┌─────────────────────────────────────────────────────────────┐
│                    Storage Tiers                            │
│                                                             │
│  ┌──────────────┐  ┌──────────────┐  ┌──────────────┐     │
│  │    HOT       │  │    WARM      │  │    COLD      │     │
│  │              │  │              │  │              │     │
│  │  Redis       │  │  Cassandra   │  │  S3/Blob     │     │
│  │  <1ms query  │  │  <10ms query │  │  Batch only  │     │
│  │  1 hour      │  │  7-90 days   │  │  7 years     │     │
│  └──────────────┘  └──────────────┘  └──────────────┘     │
└─────────────────────────────────────────────────────────────┘
         │
         │  [5] API queries optimized storage
         │
         ▼
┌─────────────────────────────────────────────────────────────┐
│            Insights API (.NET Core)                         │
│                                                             │
│  Request: GET /ad/123/clicks?timeRange=1h                   │
│    ↓                                                        │
│  Authentication & Authorization                             │
│    ↓                                                        │
│  Query Router (decides storage based on query)              │
│    ├─→ Real-time (last hour) → Redis                        │
│    ├─→ Recent (last 7 days) → Cassandra                     │
│    └─→ Historical → ClickHouse                              │
│    ↓                                                        │
│  Cache Check (L1: In-memory, L2: Redis)                     │
│    ↓                                                        │
│  Execute Query with Connection Pool                         │
│    ↓                                                        │
│  Format Response (JSON)                                     │
│    ↓                                                        │
│  Return to Client                                           │
└─────────────────────────────────────────────────────────────┘
         │
         │  [6] Response delivered
         │
         ▼
┌─────────────────────────────────────────────────────────────┐
│              Client (Dashboard / Application)               │
│                                                             │
│  {                                                          │
│    "campaign_id": "123",                                    │
│    "clicks": 15432,                                         │
│    "impressions": 250000,                                   │
│    "ctr": 6.17,                                             │
│    "timestamp": "2026-01-18T10:30:00Z"                      │
│  }                                                          │
└─────────────────────────────────────────────────────────────┘

Total Latency: Event to Query Result < 5 seconds
```

---

## 3. Kubernetes Deployment Architecture

```
┌────────────────────────────────────────────────────────────────────────────┐
│                    AWS CLOUD INFRASTRUCTURE                                 │
│                                                                            │
│  ┌──────────────────────────────────────────────────────────────────────┐ │
│  │                      VPC (10.0.0.0/16)                                │ │
│  │                                                                       │ │
│  │  ┌─────────────────────────────────────────────────────────────────┐ │ │
│  │  │                    Public Subnets                                │ │ │
│  │  │  ┌──────────────┐  ┌──────────────┐  ┌──────────────┐          │ │ │
│  │  │  │  ALB (us-1a) │  │  ALB (us-1b) │  │  ALB (us-1c) │          │ │ │
│  │  │  └──────┬───────┘  └──────┬───────┘  └──────┬───────┘          │ │ │
│  │  │         │                  │                  │                  │ │ │
│  │  │  ┌──────┴──────────────────┴──────────────────┴────────┐        │ │ │
│  │  └──┤               NAT Gateways (HA)                      │────────┘ │ │
│  │     └───────────────────────┬──────────────────────────────┘          │ │
│  │                             │                                         │ │
│  │  ┌──────────────────────────┴────────────────────────────────────┐   │ │
│  │  │                    Private Subnets                            │   │ │
│  │  │                                                               │   │ │
│  │  │  ┌────────────────────────────────────────────────────────┐  │   │ │
│  │  │  │         EKS CLUSTER (Kubernetes 1.28)                  │  │   │ │
│  │  │  │                                                        │  │   │ │
│  │  │  │  ┌──────────────────────────────────────────────────┐ │  │   │ │
│  │  │  │  │  Namespace: ingestion                            │ │  │   │ │
│  │  │  │  │  ┌────────────────┐  ┌────────────────┐         │ │  │   │ │
│  │  │  │  │  │ Event Gateway  │  │ Kafka Connect  │         │ │  │   │ │
│  │  │  │  │  │ Deployment     │  │ Pods           │         │ │  │   │ │
│  │  │  │  │  │ (10-50 pods)   │  │ (4-20 pods)    │         │ │  │   │ │
│  │  │  │  │  └────────────────┘  └────────────────┘         │ │  │   │ │
│  │  │  │  └──────────────────────────────────────────────────┘ │  │   │ │
│  │  │  │                                                        │  │   │ │
│  │  │  │  ┌──────────────────────────────────────────────────┐ │  │   │ │
│  │  │  │  │  Namespace: processing                           │ │  │   │ │
│  │  │  │  │  ┌────────────────┐  ┌────────────────┐         │ │  │   │ │
│  │  │  │  │  │ Flink          │  │ Flink          │         │ │  │   │ │
│  │  │  │  │  │ JobManager     │  │ TaskManager    │         │ │  │   │ │
│  │  │  │  │  │ (2 pods - HA)  │  │ (8-50 pods)    │         │ │  │   │ │
│  │  │  │  │  └────────────────┘  └────────────────┘         │ │  │   │ │
│  │  │  │  └──────────────────────────────────────────────────┘ │  │   │ │
│  │  │  │                                                        │  │   │ │
│  │  │  │  ┌──────────────────────────────────────────────────┐ │  │   │ │
│  │  │  │  │  Namespace: api                                  │ │  │   │ │
│  │  │  │  │  ┌────────────────┐  ┌────────────────┐         │ │  │   │ │
│  │  │  │  │  │ Insights API   │  │ API Service    │         │ │  │   │ │
│  │  │  │  │  │ Deployment     │  │ (LoadBalancer) │         │ │  │   │ │
│  │  │  │  │  │ (10-200 pods)  │  │                │         │ │  │   │ │
│  │  │  │  │  └────────────────┘  └────────────────┘         │ │  │   │ │
│  │  │  │  └──────────────────────────────────────────────────┘ │  │   │ │
│  │  │  │                                                        │  │   │ │
│  │  │  │  ┌──────────────────────────────────────────────────┐ │  │   │ │
│  │  │  │  │  Namespace: monitoring                           │ │  │   │ │
│  │  │  │  │  ┌────────────────┐  ┌────────────────┐         │ │  │   │ │
│  │  │  │  │  │ Prometheus     │  │ Grafana        │         │ │  │   │ │
│  │  │  │  │  │ (StatefulSet)  │  │ (Deployment)   │         │ │  │   │ │
│  │  │  │  │  └────────────────┘  └────────────────┘         │ │  │   │ │
│  │  │  │  └──────────────────────────────────────────────────┘ │  │   │ │
│  │  │  │                                                        │  │   │ │
│  │  │  │  Node Groups:                                          │  │   │ │
│  │  │  │  - API: c6i.2xlarge (10-100 nodes, on-demand)        │  │   │ │
│  │  │  │  - Processing: r6i.4xlarge (8-50 nodes, on-demand)   │  │   │ │
│  │  │  │  - Background: t3.large (5-30 nodes, spot 70% off)   │  │   │ │
│  │  │  └────────────────────────────────────────────────────────┘  │   │ │
│  │  │                                                               │   │ │
│  │  └───────────────────────────────────────────────────────────────┘   │ │
│  │                                                                       │ │
│  │  ┌─────────────────────────────────────────────────────────────────┐ │ │
│  │  │                 Managed Services (Private Subnets)              │ │ │
│  │  │                                                                 │ │ │
│  │  │  ┌────────────────┐  ┌────────────────┐  ┌────────────────┐  │ │ │
│  │  │  │ MSK (Kafka)    │  │ ElastiCache    │  │ RDS PostgreSQL │  │ │ │
│  │  │  │ 6 brokers      │  │ Redis Cluster  │  │ Multi-AZ       │  │ │ │
│  │  │  │ m5.2xlarge     │  │ 6 nodes        │  │ (configs)      │  │ │ │
│  │  │  └────────────────┘  └────────────────┘  └────────────────┘  │ │ │
│  │  │                                                                 │ │ │
│  │  │  ┌────────────────┐  ┌────────────────┐                       │ │ │
│  │  │  │ Cassandra      │  │ ClickHouse     │                       │ │ │
│  │  │  │ EC2 Cluster    │  │ EC2 Cluster    │                       │ │ │
│  │  │  │ 9 nodes        │  │ 6 nodes        │                       │ │ │
│  │  │  └────────────────┘  └────────────────┘                       │ │ │
│  │  └─────────────────────────────────────────────────────────────────┘ │ │
│  └────────────────────────────────────────────────────────────────────────┘ │
│                                                                            │
│  ┌────────────────────────────────────────────────────────────────────────┐ │
│  │                       Additional AWS Services                          │ │
│  │                                                                        │ │
│  │  ┌────────────┐  ┌────────────┐  ┌────────────┐  ┌────────────┐    │ │
│  │  │     S3     │  │ CloudFront │  │    KMS     │  │ Secrets    │    │ │
│  │  │ Data Lake  │  │    CDN     │  │ Encryption │  │  Manager   │    │ │
│  │  └────────────┘  └────────────┘  └────────────┘  └────────────┘    │ │
│  │                                                                        │ │
│  │  ┌────────────┐  ┌────────────┐  ┌────────────┐  ┌────────────┐    │ │
│  │  │ CloudWatch │  │    IAM     │  │   Route53  │  │  ECR       │    │ │
│  │  │ Logs       │  │ Roles      │  │    DNS     │  │  Registry  │    │ │
│  │  └────────────┘  └────────────┘  └────────────┘  └────────────┘    │ │
│  └────────────────────────────────────────────────────────────────────────┘ │
└────────────────────────────────────────────────────────────────────────────┘
```

---

## 4. Multi-Tenancy Architecture

```
┌──────────────────────────────────────────────────────────────────────────────┐
│                          MULTI-TENANT ISOLATION                               │
└──────────────────────────────────────────────────────────────────────────────┘

                            ┌─────────────────┐
                            │  Request        │
                            │  (API Gateway)  │
                            └────────┬────────┘
                                     │
                                     │  Extract tenant_id from JWT
                                     │
                                     ▼
                        ┌────────────────────────┐
                        │  Tenant Context        │
                        │  Middleware            │
                        │  - Validate tenant     │
                        │  - Load config         │
                        │  - Set context         │
                        └────────┬───────────────┘
                                 │
                    ┌────────────┼────────────┐
                    │                         │
                    ▼                         ▼
        ┌──────────────────────┐  ┌──────────────────────┐
        │  Tenant Tier: Free   │  │ Tenant Tier: Enterprise│
        │  - Shared resources  │  │ - Dedicated resources │
        │  - Rate: 100 req/min │  │ - Rate: 10K req/min   │
        └──────────┬───────────┘  └──────────┬────────────┘
                   │                         │
                   │                         │
                   └────────────┬────────────┘
                                │
                                ▼
                    ┌───────────────────────┐
                    │  Data Isolation       │
                    │                       │
                    │  All queries have:    │
                    │  WHERE tenant_id = ?  │
                    └───────────┬───────────┘
                                │
                ┌───────────────┼───────────────┐
                │               │               │
                ▼               ▼               ▼
    ┌─────────────────┐ ┌─────────────┐ ┌─────────────┐
    │  Kafka Topics   │ │  Databases  │ │  Storage    │
    │                 │ │             │ │             │
    │  Free tenants:  │ │  Cassandra: │ │  S3:        │
    │  - Shared topic │ │  tenant_id  │ │  tenant/    │
    │                 │ │  partition  │ │  year/month │
    │  Enterprise:    │ │  key        │ │             │
    │  - Dedicated    │ │             │ │  Encryption:│
    │    topic        │ │  Redis:     │ │  Per-tenant │
    │                 │ │  tenant_id  │ │  KMS key    │
    │                 │ │  prefix     │ │             │
    └─────────────────┘ └─────────────┘ └─────────────┘

┌──────────────────────────────────────────────────────────────────────────────┐
│                     TENANT RESOURCE ALLOCATION                                │
│                                                                              │
│  Kubernetes Namespaces by Tier:                                             │
│                                                                              │
│  ┌────────────────────────────────────────────────────────────────────────┐ │
│  │  namespace: tenants-free                                               │ │
│  │  ┌──────────────────────────────────────────────────────────────────┐ │ │
│  │  │  Resource Quotas:                                                 │ │ │
│  │  │  - CPU: 50 cores total                                            │ │ │
│  │  │  - Memory: 100 GB total                                           │ │ │
│  │  │  - Pods: 500 max                                                  │ │ │
│  │  │                                                                    │ │ │
│  │  │  Pod Limits (per tenant):                                         │ │ │
│  │  │  - CPU: 500m                                                      │ │ │
│  │  │  - Memory: 1 GB                                                   │ │ │
│  │  └──────────────────────────────────────────────────────────────────┘ │ │
│  └────────────────────────────────────────────────────────────────────────┘ │
│                                                                              │
│  ┌────────────────────────────────────────────────────────────────────────┐ │
│  │  namespace: tenants-premium                                            │ │
│  │  ┌──────────────────────────────────────────────────────────────────┐ │ │
│  │  │  Resource Quotas:                                                 │ │ │
│  │  │  - CPU: 200 cores total                                           │ │ │
│  │  │  - Memory: 500 GB total                                           │ │ │
│  │  │  - Pods: 2000 max                                                 │ │ │
│  │  │                                                                    │ │ │
│  │  │  Pod Limits (per tenant):                                         │ │ │
│  │  │  - CPU: 2 cores                                                   │ │ │
│  │  │  - Memory: 4 GB                                                   │ │ │
│  │  └──────────────────────────────────────────────────────────────────┘ │ │
│  └────────────────────────────────────────────────────────────────────────┘ │
│                                                                              │
│  ┌────────────────────────────────────────────────────────────────────────┐ │
│  │  namespace: tenants-enterprise                                         │ │
│  │  ┌──────────────────────────────────────────────────────────────────┐ │ │
│  │  │  Dedicated Node Pool:                                             │ │ │
│  │  │  - Node affinity to enterprise-labeled nodes                      │ │ │
│  │  │  - No resource sharing with other tiers                           │ │ │
│  │  │                                                                    │ │ │
│  │  │  Per-Tenant Resources:                                            │ │ │
│  │  │  - CPU: 16 cores dedicated                                        │ │ │
│  │  │  - Memory: 64 GB dedicated                                        │ │ │
│  │  │  - Storage: 1 TB dedicated                                        │ │ │
│  │  └──────────────────────────────────────────────────────────────────┘ │ │
│  └────────────────────────────────────────────────────────────────────────┘ │
└──────────────────────────────────────────────────────────────────────────────┘
```

---

## 5. Monitoring & Observability Architecture

```
┌──────────────────────────────────────────────────────────────────────────────┐
│                        OBSERVABILITY STACK                                    │
└──────────────────────────────────────────────────────────────────────────────┘

                        ┌─────────────────────────┐
                        │  APPLICATION SERVICES   │
                        │  (API, Flink, Gateway)  │
                        └────────────┬────────────┘
                                     │
                                     │  Instrumented with OpenTelemetry SDK
                                     │
                                     ▼
                        ┌─────────────────────────┐
                        │  OpenTelemetry          │
                        │  Collector              │
                        │  (Sidecar / DaemonSet)  │
                        └────────────┬────────────┘
                                     │
                ┌────────────────────┼────────────────────┐
                │                    │                    │
                ▼                    ▼                    ▼
    ┌───────────────────┐ ┌──────────────────┐ ┌────────────────────┐
    │     METRICS       │ │      LOGS        │ │      TRACES        │
    └───────────────────┘ └──────────────────┘ └────────────────────┘
                │                    │                    │
                ▼                    ▼                    ▼
    ┌───────────────────┐ ┌──────────────────┐ ┌────────────────────┐
    │   Prometheus      │ │  Elasticsearch   │ │      Jaeger        │
    │   (Time-series)   │ │  (Full-text)     │ │  (Distributed)     │
    │                   │ │                  │ │                    │
    │   Retention:      │ │   Retention:     │ │   Retention:       │
    │   - 15 days       │ │   - 30 days      │ │   - 7 days         │
    │                   │ │                  │ │                    │
    │   Queries:        │ │   Queries:       │ │   Queries:         │
    │   - PromQL        │ │   - Lucene       │ │   - TraceID        │
    └─────────┬─────────┘ └────────┬─────────┘ └──────────┬─────────┘
              │                    │                       │
              │                    │                       │
              └────────────────────┼───────────────────────┘
                                   │
                                   ▼
                        ┌─────────────────────────┐
                        │       Grafana           │
                        │  (Unified Dashboard)    │
                        │                         │
                        │  ┌───────────────────┐  │
                        │  │ System Health     │  │
                        │  │ - Uptime          │  │
                        │  │ - Error rates     │  │
                        │  │ - Latency (p95)   │  │
                        │  └───────────────────┘  │
                        │                         │
                        │  ┌───────────────────┐  │
                        │  │ Business Metrics  │  │
                        │  │ - Events/sec      │  │
                        │  │ - Top campaigns   │  │
                        │  │ - Revenue         │  │
                        │  └───────────────────┘  │
                        │                         │
                        │  ┌───────────────────┐  │
                        │  │ Infrastructure    │  │
                        │  │ - CPU/Memory      │  │
                        │  │ - Network         │  │
                        │  │ - Disk I/O        │  │
                        │  └───────────────────┘  │
                        └────────────┬────────────┘
                                     │
                                     │  Alerts triggered
                                     │
                                     ▼
                        ┌─────────────────────────┐
                        │   Alert Manager         │
                        │   (Prometheus)          │
                        │                         │
                        │   Rules:                │
                        │   - API error > 5%      │
                        │   - Latency p95 > 200ms │
                        │   - Kafka lag > 100K    │
                        │   - Disk usage > 80%    │
                        └────────────┬────────────┘
                                     │
                    ┌────────────────┼────────────────┐
                    │                                 │
                    ▼                                 ▼
        ┌───────────────────────┐       ┌───────────────────────┐
        │      PagerDuty        │       │        Slack          │
        │   (Critical alerts)   │       │   (Warning alerts)    │
        │   - On-call rotation  │       │   - Team channels     │
        │   - Escalation policy │       │   - Incident threads  │
        └───────────────────────┘       └───────────────────────┘

┌──────────────────────────────────────────────────────────────────────────────┐
│                          KEY METRICS DASHBOARD                                │
│                                                                              │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  Golden Signals (Last 1 hour)                                       │   │
│  │                                                                      │   │
│  │  Latency:        p50: 45ms  │  p95: 89ms  │  p99: 156ms           │   │
│  │  Traffic:        12,500 req/s                                       │   │
│  │  Errors:         0.12% (15/12500)                                   │   │
│  │  Saturation:     CPU: 68%   │  Memory: 72%  │  Disk: 45%          │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  Event Processing                                                    │   │
│  │                                                                      │   │
│  │  Events Ingested:     8.5M/sec                                      │   │
│  │  Kafka Lag:           2,340 messages (< 1 sec)                      │   │
│  │  Flink Backpressure:  1.2%                                          │   │
│  │  Processing Time:     avg: 3.2s  │  p95: 4.8s                      │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  API Performance (by endpoint)                                       │   │
│  │                                                                      │   │
│  │  GET /ad/{id}/clicks        │  Avg: 42ms  │  p95: 78ms  │  QPS: 4K │   │
│  │  GET /ad/{id}/impressions   │  Avg: 38ms  │  p95: 71ms  │  QPS: 5K │   │
│  │  GET /ad/{id}/clickToBasket │  Avg: 51ms  │  p95: 95ms  │  QPS: 2K │   │
│  │                                                                      │   │
│  │  Cache Hit Rate:  85%                                                │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
│                                                                              │
│  ┌─────────────────────────────────────────────────────────────────────┐   │
│  │  Business Metrics                                                    │   │
│  │                                                                      │   │
│  │  Active Campaigns:      1,245                                       │   │
│  │  Active Tenants:        127                                         │   │
│  │  Total Ad Clicks:       12.4M (today)                               │   │
│  │  Total Impressions:     245M (today)                                │   │
│  │  Avg CTR:               5.06%                                       │   │
│  │  Conversion Rate:       7.8%                                        │   │
│  └─────────────────────────────────────────────────────────────────────┘   │
└──────────────────────────────────────────────────────────────────────────────┘
```

---

## 6. CI/CD Pipeline Architecture

```
┌──────────────────────────────────────────────────────────────────────────────┐
│                          CI/CD PIPELINE FLOW                                  │
└──────────────────────────────────────────────────────────────────────────────┘

Developer Commit
       │
       │  git push origin feature/new-api
       │
       ▼
┌─────────────────┐
│  GitHub/GitLab  │
│  Repository     │
└────────┬────────┘
         │
         │  Webhook trigger
         │
         ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│                      Azure DevOps / GitLab CI                                │
│                                                                              │
│  ┌────────────────────────────────────────────────────────────────────────┐ │
│  │  STAGE 1: Build & Test                                                 │ │
│  │                                                                         │ │
│  │  ┌──────────────┐  ┌──────────────┐  ┌──────────────┐                │ │
│  │  │   Restore    │→ │    Build     │→ │  Unit Tests  │                │ │
│  │  │   Packages   │  │  (Release)   │  │  (Coverage)  │                │ │
│  │  └──────────────┘  └──────────────┘  └──────┬───────┘                │ │
│  │                                              │                         │ │
│  │                                              │  Coverage > 80% ✓       │ │
│  │                                              │                         │ │
│  │  ┌──────────────┐  ┌──────────────┐  ┌──────────────┐                │ │
│  │  │  SonarQube   │  │  CheckMarx   │  │  Dependency  │                │ │
│  │  │  Analysis    │  │  Security    │  │  Scan        │                │ │
│  │  │  (Code Qual) │  │  Scan        │  │  (Snyk)      │                │ │
│  │  └──────┬───────┘  └──────┬───────┘  └──────┬───────┘                │ │
│  │         │                 │                 │                         │ │
│  │         │  Quality Gate   │  No Critical    │  No High Vulns          │ │
│  │         │  Passed ✓       │  Issues ✓       │  ✓                      │ │
│  │         │                 │                 │                         │ │
│  │  ┌──────┴─────────────────┴─────────────────┴───────┐                │ │
│  │  │          Build Docker Image                      │                │ │
│  │  │          docker build -t insights-api:v2.1.0     │                │ │
│  │  └──────────────────────┬───────────────────────────┘                │ │
│  │                         │                                             │ │
│  │  ┌──────────────────────┴───────────────────────────┐                │ │
│  │  │     Push to Container Registry (ACR/ECR)         │                │ │
│  │  │     - Tag: build-id, latest, v2.1.0              │                │ │
│  │  └──────────────────────┬───────────────────────────┘                │ │
│  └─────────────────────────┼──────────────────────────────────────────────┘ │
│                            │                                               │
│  ┌─────────────────────────┼──────────────────────────────────────────────┐ │
│  │  STAGE 2: Deploy to DEV                                                │ │
│  │                         │                                               │ │
│  │  ┌──────────────────────┴───────────────────────────┐                 │ │
│  │  │     Update Kubernetes Manifests                  │                 │ │
│  │  │     - Update image tag in deployment.yaml        │                 │ │
│  │  └──────────────────────┬───────────────────────────┘                 │ │
│  │                         │                                              │ │
│  │  ┌──────────────────────┴───────────────────────────┐                 │ │
│  │  │     kubectl apply -f k8s/                        │                 │ │
│  │  │     Namespace: development                       │                 │ │
│  │  └──────────────────────┬───────────────────────────┘                 │ │
│  │                         │                                              │ │
│  │  ┌──────────────────────┴───────────────────────────┐                 │ │
│  │  │     Wait for rollout complete                    │                 │ │
│  │  │     kubectl rollout status deployment/api        │                 │ │
│  │  └──────────────────────┬───────────────────────────┘                 │ │
│  │                         │                                              │ │
│  │  ┌──────────────────────┴───────────────────────────┐                 │ │
│  │  │     Integration Tests                            │                 │ │
│  │  │     - Health check endpoints                     │                 │ │
│  │  │     - Smoke tests                                │                 │ │
│  │  │     - Contract tests                             │                 │ │
│  │  └──────────────────────┬───────────────────────────┘                 │ │
│  │                         │  All tests passed ✓                         │ │
│  └─────────────────────────┼──────────────────────────────────────────────┘ │
│                            │                                               │
│  ┌─────────────────────────┼──────────────────────────────────────────────┐ │
│  │  STAGE 3: Deploy to STAGING                                            │ │
│  │                         │                                               │ │
│  │  ┌──────────────────────┴───────────────────────────┐                 │ │
│  │  │     Manual Approval Gate (QA team)               │                 │ │
│  │  └──────────────────────┬───────────────────────────┘                 │ │
│  │                         │  Approved ✓                                 │ │
│  │  ┌──────────────────────┴───────────────────────────┐                 │ │
│  │  │     Deploy to staging (same as DEV steps)        │                 │ │
│  │  └──────────────────────┬───────────────────────────┘                 │ │
│  │                         │                                              │ │
│  │  ┌──────────────────────┴───────────────────────────┐                 │ │
│  │  │     E2E Tests (Selenium/Playwright)              │                 │ │
│  │  │     Load Tests (JMeter/K6)                       │                 │ │
│  │  │     - 1000 concurrent users                      │                 │ │
│  │  │     - Target: p95 < 100ms                        │                 │ │
│  │  └──────────────────────┬───────────────────────────┘                 │ │
│  │                         │  Tests passed ✓                             │ │
│  └─────────────────────────┼──────────────────────────────────────────────┘ │
│                            │                                               │
│  ┌─────────────────────────┼──────────────────────────────────────────────┐ │
│  │  STAGE 4: Deploy to PRODUCTION                                         │ │
│  │                         │                                               │ │
│  │  ┌──────────────────────┴───────────────────────────┐                 │ │
│  │  │     Manual Approval Gate (Engineering Lead)      │                 │ │
│  │  └──────────────────────┬───────────────────────────┘                 │ │
│  │                         │  Approved ✓                                 │ │
│  │  ┌──────────────────────┴───────────────────────────┐                 │ │
│  │  │     Canary Deployment Strategy                   │                 │ │
│  │  │                                                  │                 │ │
│  │  │     Step 1: Deploy to 10% of pods                │                 │ │
│  │  │     - Monitor for 10 minutes                     │                 │ │
│  │  │     - Check error rate, latency                  │                 │ │
│  │  │                                                  │                 │ │
│  │  │     Step 2: Scale to 25%                         │                 │ │
│  │  │     - Monitor for 10 minutes                     │                 │ │
│  │  │                                                  │                 │ │
│  │  │     Step 3: Scale to 50%                         │                 │ │
│  │  │     - Monitor for 10 minutes                     │                 │ │
│  │  │                                                  │                 │ │
│  │  │     Step 4: Scale to 100%                        │                 │ │
│  │  │     - Full rollout complete                      │                 │ │
│  │  │                                                  │                 │ │
│  │  │     Auto-rollback if:                            │                 │ │
│  │  │     - Error rate > 1%                            │                 │ │
│  │  │     - Latency p95 > 150ms                        │                 │ │
│  │  │     - Health check fails                         │                 │ │
│  │  └──────────────────────┬───────────────────────────┘                 │ │
│  │                         │  Deployment successful ✓                    │ │
│  │  ┌──────────────────────┴───────────────────────────┐                 │ │
│  │  │     Post-Deployment                              │                 │ │
│  │  │     - Update documentation                       │                 │ │
│  │  │     - Tag release in Git                         │                 │ │
│  │  │     - Notify team in Slack                       │                 │ │
│  │  └──────────────────────────────────────────────────┘                 │ │
│  └────────────────────────────────────────────────────────────────────────┘ │
└──────────────────────────────────────────────────────────────────────────────┘

Total Pipeline Time:
- Build & Test: 10 minutes
- Deploy to DEV: 5 minutes
- Deploy to Staging: 10 minutes
- Deploy to Production: 30 minutes (canary)
- Total: ~55 minutes (automated) + approval times
```

---

## 7. Disaster Recovery Architecture

```
┌──────────────────────────────────────────────────────────────────────────────┐
│                      MULTI-REGION DR STRATEGY                                 │
└──────────────────────────────────────────────────────────────────────────────┘

┌────────────────────────────────────┐      ┌────────────────────────────────────┐
│    PRIMARY REGION (us-east-1)      │      │     DR REGION (us-west-2)          │
│                                    │      │                                    │
│  ┌──────────────────────────────┐  │      │  ┌──────────────────────────────┐  │
│  │  Route53 Health Check        │  │      │  │  Route53 Health Check        │  │
│  │  - HTTP /health endpoint     │  │      │  │  - HTTP /health endpoint     │  │
│  │  - Check every 30s           │  │      │  │  - Check every 30s           │  │
│  └──────────────────────────────┘  │      │  └──────────────────────────────┘  │
│               │                    │      │               │                    │
│               │  Healthy           │      │               │  Standby           │
│               ▼                    │      │               ▼                    │
│  ┌──────────────────────────────┐  │      │  ┌──────────────────────────────┐  │
│  │  EKS Cluster (Active)        │  │      │  │  EKS Cluster (Active)        │  │
│  │  - 100 API pods              │  │      │  │  - 20 API pods (scaled down) │  │
│  │  - 50 Flink pods             │  │      │  │  - 10 Flink pods             │  │
│  └──────────────────────────────┘  │      │  └──────────────────────────────┘  │
│               │                    │      │               │                    │
│               ▼                    │      │               ▼                    │
│  ┌──────────────────────────────┐  │      │  ┌──────────────────────────────┐  │
│  │  MSK Kafka (Active)          │  │      │  │  MSK Kafka (Active)          │  │
│  │  - 6 brokers                 │  │◄────┼──│  - 6 brokers                 │  │
│  │  - Async replication ────────┼──┼─────►  │  - Async replication         │  │
│  │    (MirrorMaker 2)           │  │      │    (MirrorMaker 2)             │  │
│  └──────────────────────────────┘  │      │  └──────────────────────────────┘  │
│               │                    │      │               │                    │
│               ▼                    │      │               ▼                    │
│  ┌──────────────────────────────┐  │      │  ┌──────────────────────────────┐  │
│  │  Databases                   │  │      │  │  Databases                   │  │
│  │  - Cassandra (9 nodes)       │  │      │  │  - Cassandra (6 nodes)       │  │
│  │  - Redis (6 nodes)           │  │◄────┼──│  - Redis (4 nodes)           │  │
│  │  - RDS (Multi-AZ)            │  │      │  │  - RDS (Read Replica)        │  │
│  │                              │  │      │  │                              │  │
│  │  Replication:                │  │      │  │  Replication:                │  │
│  │  - Cassandra: Cross-DC       │  │      │  │  - Cassandra: Cross-DC       │  │
│  │  - Redis: Async replication  │  │      │  │  - Redis: Async replication  │  │
│  │  - RDS: Snapshot restore     │  │      │  │  - RDS: Continuous sync      │  │
│  └──────────────────────────────┘  │      │  └──────────────────────────────┘  │
│               │                    │      │               │                    │
│               ▼                    │      │               ▼                    │
│  ┌──────────────────────────────┐  │      │  ┌──────────────────────────────┐  │
│  │  S3 Data Lake                │  │◄────┼──│  S3 Data Lake                │  │
│  │  - Cross-region replication──┼──┼─────►  │  - Cross-region replication  │  │
│  │  - Versioning enabled        │  │      │  - Versioning enabled          │  │
│  └──────────────────────────────┘  │      │  └──────────────────────────────┘  │
└────────────────────────────────────┘      └────────────────────────────────────┘
             │                                          ▲
             │                                          │
             │  Primary fails                           │  Failover
             │                                          │
             └──────────────────────────────────────────┘

FAILOVER PROCESS (RTO: 5 minutes, RPO: 1 minute):

1. Detection (30 seconds):
   - Route53 health checks fail 3 consecutive times
   - CloudWatch alarm triggers

2. Traffic Rerouting (1 minute):
   - Route53 automatically switches DNS to us-west-2
   - CloudFront origin failover activates

3. Scale Up DR Region (2 minutes):
   - Kubernetes HPA scales API pods: 20 → 100
   - Flink jobs scale: 10 → 50
   - Database connections redirected

4. Verify & Monitor (1.5 minutes):
   - Health checks pass in DR region
   - Monitor for errors and latency
   - Alert team of failover event

5. Post-Failover:
   - Primary region recovery
   - Data synchronization
   - Planned failback (during maintenance window)

DATA LOSS PREVENTION:
- Kafka: Async replication (< 1 minute lag)
- Cassandra: Multi-DC replication (< 10 seconds lag)
- S3: Cross-region replication (< 1 minute)
- RDS: Continuous replication (< 30 seconds lag)
```

---

## Diagram Legend

```
Symbols Used:
├─  Branch/Connection
│   Vertical flow
└─  End of branch
→   Data flow direction
▼   Process flow
↓   Continues downward
◄   Bidirectional flow
►   Bidirectional flow
┌─┐ Box/Container start
└─┘ Box/Container end
✓   Success/Completion
```

---

**Note:** These ASCII diagrams can be recreated in visual tools:
- **Draw.io**: Use the AWS Architecture, Kubernetes, and Networking shape libraries
- **Lucidchart**: Import AWS, Azure, and Kubernetes templates
- **Cloudcraft**: For 3D AWS architecture diagrams
- **Mermaid**: For code-based diagrams in documentation

**Recommendation**: For the interview, create professional diagrams using Draw.io with:
1. Proper AWS/Azure icons
2. Color coding (red for critical path, blue for data flow, green for monitoring)
3. Clear labels and annotations
4. Legend explaining symbols and colors

---

**Document Version:** 1.0  
**Last Updated:** January 18, 2026  
**Author:** Khushboo Modi, Staff Engineer
