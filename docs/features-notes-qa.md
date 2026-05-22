# Features, Notes & Q&A - Agentic Research Pipeline

## Table of Contents
1. [Core Features](#core-features)
2. [Technical Notes](#technical-notes)
3. [Architecture Decisions](#architecture-decisions)
4. [Questions & Answers](#questions--answers)
5. [Common Pitfalls](#common-pitfalls)
6. [Performance Tips](#performance-tips)
7. [Debugging Guide](#debugging-guide)

---

## Core Features

### 1. DAG-Based Task Decomposition
**What**: LLM decomposes research queries into directed acyclic graph of subtasks
**Why**: Enables parallel execution while respecting dependencies
**How**: 
- Planning LLM receives query
- Generates JSON with subtasks and dependencies
- DFS validates no cycles exist
- Stores in PostgreSQL adjacency list

**Example**:
```
Query: "Research AI trends and create report"
→ Subtask 1: Search recent AI papers [DataAgent]
→ Subtask 2: Extract key findings [ReasoningAgent] (depends on 1)
→ Subtask 3: Search AI market data [DataAgent]
→ Subtask 4: Analyze trends [ReasoningAgent] (depends on 2, 3)
→ Subtask 5: Generate PDF report [FormatterAgent] (depends on 4)
```

### 2. Transactional Outbox Pattern
**What**: Ensures reliable message delivery without distributed transactions
**Why**: Prevents task loss if system crashes between DB write and Redis dispatch
**How**:
- Single PostgreSQL transaction writes:
  - Task record (status: PENDING)
  - Outbox event (processed: false)
- Separate relay service polls outbox → dispatches to Redis → marks processed
- Idempotent: Relay can retry safely

**Benefits**:
- No lost tasks
- No distributed transaction complexity
- Easy to reason about

### 3. Typed Redis Streams per Agent
**What**: Separate streams for DataAgent, ReasoningAgent, FormatterAgent
**Why**: 
- Scale each worker pool independently
- Different processing characteristics (DataAgent = I/O bound, ReasoningAgent = CPU bound)
- Isolate failures

**Stream Names**:
- `stream:dataagent`
- `stream:reasoningagent`
- `stream:formatteragent`

**Consumer Groups**:
- `group:dataagent-workers`
- `group:reasoningagent-workers`
- `group:formatteragent-workers`

### 4. Exactly-Once Execution
**What**: Guarantee each subtask processes once despite retries/crashes
**How**:
- Worker uses `SETNX lock:subtask:{id}` before processing
- If lock acquired → process → write result → XACK → release lock
- If lock exists → another worker already processing → skip

**Redis Lock**:
```
Key: lock:subtask:abc-123
Value: worker-id-5
TTL: 300 seconds (auto-release if worker crashes)
```

### 5. Event-Driven Dependency Resolution
**What**: No polling - dependencies checked only when subtask completes
**Why**: Efficient, scalable, real-time
**How**:
1. Worker completes subtask → publishes `SubtaskCompleted` event (MediatR)
2. DependencyResolver handler receives event
3. Queries DAG: "Are all dependencies of downstream subtasks now COMPLETED?"
4. Dispatches newly unblocked subtasks to Redis
5. No timers, no polling, no waste

### 6. Watchdog Recovery
**What**: Detects and recovers stuck/crashed tasks
**Why**: Workers can crash, tasks can hang
**How**:
- Every 60 seconds:
  - Scan Redis `XPENDING` for messages pending >5 minutes
  - Check PostgreSQL for subtasks in RUNNING state >5 minutes
  - Requeue to Redis (increments retry count)
  - After 3 retries → move to DLQ

### 7. Multi-Tenancy with Isolation
**What**: Multiple tenants share infrastructure but data isolated
**Why**: Learn production patterns (SaaS applications)
**How**:
- `tenant_id` column in all tables
- Row-level security (RLS) in PostgreSQL
- Qdrant namespaces per tenant: `tenant:abc123`
- Tenant context passed via HTTP headers → propagates through system

**Database Schema**:
```sql
CREATE TABLE tasks (
    task_id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,
    query TEXT,
    status VARCHAR(20),
    created_at TIMESTAMPTZ DEFAULT NOW()
);

-- Row-level security
ALTER TABLE tasks ENABLE ROW LEVEL SECURITY;
CREATE POLICY tenant_isolation ON tasks
    USING (tenant_id = current_setting('app.current_tenant')::UUID);
```

### 8. Synthesis Agent Aggregation
**What**: Final agent combines all subtask results into coherent report
**Why**: Subtasks produce fragments; need intelligent aggregation
**How**:
1. Triggered when all leaf subtasks COMPLETED
2. Fetches all subtask results from PostgreSQL
3. Uses Ollama LLM to synthesize final report
4. Generates structured output (markdown + PDF)
5. Stores in database + optional file storage

### 9. Tool Calling for DataAgent
**What**: DataAgent has access to multiple tools for data gathering
**Why**: Research requires diverse data sources
**Tools**:
- **WebScraper**: Extract content from URLs (HtmlAgilityPack)
- **ApiCaller**: Make HTTP requests to REST APIs
- **FileReader**: Read local files (CSV, JSON, TXT)
- **SearchEngine**: Query search APIs (Brave Search, SerpAPI)
- **DatabaseQuery**: Query external databases (optional)

**Tool Selection**: 
- LLM in Planning phase determines which tools each DataAgent subtask needs
- Stored in subtask metadata JSONB column

### 10. Distributed Tracing
**What**: Follow request flow across all services with correlation
**Why**: Debug issues, measure performance, understand system behavior
**How**:
- OpenTelemetry Activity API creates spans
- `task_id` propagated in all logs/traces
- Jaeger visualizes complete trace tree
- Metrics: TTFT, token counts, queue depth, success rate

---

## Technical Notes

### PostgreSQL Schema Details

#### Tasks Table
```sql
CREATE TABLE tasks (
    task_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    tenant_id UUID NOT NULL,
    query TEXT NOT NULL,
    status VARCHAR(20) NOT NULL CHECK (status IN ('PENDING', 'RUNNING', 'COMPLETED', 'FAILED')),
    created_at TIMESTAMPTZ DEFAULT NOW(),
    completed_at TIMESTAMPTZ,
    metadata JSONB
);

CREATE INDEX idx_tasks_tenant ON tasks(tenant_id);
CREATE INDEX idx_tasks_status ON tasks(status);
```

#### Subtasks Table
```sql
CREATE TABLE subtasks (
    subtask_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    task_id UUID NOT NULL REFERENCES tasks(task_id) ON DELETE CASCADE,
    agent_type VARCHAR(50) NOT NULL CHECK (agent_type IN ('DataAgent', 'ReasoningAgent', 'FormatterAgent')),
    status VARCHAR(20) NOT NULL CHECK (status IN ('PENDING', 'RUNNING', 'COMPLETED', 'FAILED')),
    description TEXT,
    tools JSONB, -- Array of tool names needed
    result JSONB, -- Output from agent
    retry_count INT DEFAULT 0,
    created_at TIMESTAMPTZ DEFAULT NOW(),
    started_at TIMESTAMPTZ,
    completed_at TIMESTAMPTZ,
    error_message TEXT
);

CREATE INDEX idx_subtasks_task ON subtasks(task_id);
CREATE INDEX idx_subtasks_status ON subtasks(status);
CREATE INDEX idx_subtasks_agent_type ON subtasks(agent_type);
```

#### DAG Dependencies Table
```sql
CREATE TABLE subtask_dependencies (
    subtask_id UUID NOT NULL REFERENCES subtasks(subtask_id) ON DELETE CASCADE,
    depends_on_subtask_id UUID NOT NULL REFERENCES subtasks(subtask_id) ON DELETE CASCADE,
    PRIMARY KEY (subtask_id, depends_on_subtask_id)
);

CREATE INDEX idx_deps_subtask ON subtask_dependencies(subtask_id);
CREATE INDEX idx_deps_depends_on ON subtask_dependencies(depends_on_subtask_id);
```

#### Outbox Table
```sql
CREATE TABLE outbox_events (
    event_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    event_type VARCHAR(100) NOT NULL,
    aggregate_id UUID NOT NULL, -- task_id or subtask_id
    payload JSONB NOT NULL,
    created_at TIMESTAMPTZ DEFAULT NOW(),
    processed_at TIMESTAMPTZ,
    processed BOOLEAN DEFAULT FALSE
);

CREATE INDEX idx_outbox_processed ON outbox_events(processed, created_at);
```

### Redis Streams Structure

#### Message Format
```json
{
  "subtask_id": "abc-123-def",
  "task_id": "parent-task-456",
  "tenant_id": "tenant-789",
  "agent_type": "DataAgent",
  "description": "Search for AI research papers from 2024",
  "tools": ["WebScraper", "ApiCaller"],
  "metadata": {
    "url": "https://arxiv.org",
    "search_query": "artificial intelligence 2024"
  }
}
```

#### Consumer Group Commands
```bash
# Create stream and consumer group
XGROUP CREATE stream:dataagent group:dataagent-workers $ MKSTREAM

# Worker reads messages (blocking, 5 second timeout)
XREADGROUP GROUP group:dataagent-workers worker-1 BLOCK 5000 COUNT 1 STREAMS stream:dataagent >

# Worker acknowledges after processing
XACK stream:dataagent group:dataagent-workers <message-id>

# Watchdog checks pending messages
XPENDING stream:dataagent group:dataagent-workers - + 10
```

### Ollama Integration

#### Installation (Local)
```bash
# macOS
brew install ollama

# Start Ollama service
ollama serve

# Pull models
ollama pull llama3.1:8b
ollama pull nomic-embed-text  # For embeddings
```

#### API Calls
```csharp
// Generate completion
var request = new {
    model = "llama3.1:8b",
    prompt = "Decompose this research query: ...",
    stream = false,
    options = new {
        temperature = 0.7,
        num_ctx = 4096  // Context window
    }
};

var response = await httpClient.PostAsJsonAsync("http://localhost:11434/api/generate", request);

// Generate embeddings
var embeddingRequest = new {
    model = "nomic-embed-text",
    prompt = "Document text to embed"
};

var embeddingResponse = await httpClient.PostAsJsonAsync("http://localhost:11434/api/embeddings", embeddingRequest);
```

### Qdrant Setup

#### Docker Compose
```yaml
qdrant:
  image: qdrant/qdrant:latest
  ports:
    - "6333:6333"
  volumes:
    - qdrant_data:/qdrant/storage
```

#### Collection Creation
```csharp
// Create collection with tenant namespace
await qdrantClient.CreateCollectionAsync(
    collectionName: "research_documents",
    vectorsConfig: new VectorParams {
        Size = 768,  // nomic-embed-text dimension
        Distance = Distance.Cosine
    }
);

// Upsert with tenant filter
await qdrantClient.UpsertAsync(
    collectionName: "research_documents",
    points: new[] {
        new PointStruct {
            Id = new PointId { Uuid = Guid.NewGuid().ToString() },
            Vectors = embedding,
            Payload = new Dictionary<string, object> {
                { "tenant_id", tenantId },
                { "content", documentText },
                { "source_url", url }
            }
        }
    }
);

// Search with tenant isolation
var searchResult = await qdrantClient.SearchAsync(
    collectionName: "research_documents",
    vector: queryEmbedding,
    limit: 5,
    filter: new Filter {
        Must = new[] {
            new Condition {
                Field = new FieldCondition {
                    Key = "tenant_id",
                    Match = new Match { Value = tenantId }
                }
            }
        }
    }
);
```

---

## Architecture Decisions

### ADR-001: Why Outbox Pattern Instead of Direct Redis Dispatch?

**Context**: Need to ensure tasks never lost between DB write and Redis dispatch.

**Decision**: Use transactional outbox pattern with relay service.

**Consequences**:
- **Pros**: 
  - Guaranteed delivery (at-least-once)
  - Survives crashes between write and dispatch
  - Simple to implement and reason about
- **Cons**:
  - Slight latency (relay polling every 1 second)
  - Additional table and service

**Alternatives Considered**:
- Direct dispatch: Risk of task loss on crash
- Distributed transaction (2PC): Too complex, poor performance
- Change Data Capture (CDC): Overkill for learning project

### ADR-002: Why Redis Streams Instead of RabbitMQ/Kafka?

**Context**: Need reliable message queue with consumer groups and acknowledgement.

**Decision**: Use Redis Streams.

**Consequences**:
- **Pros**:
  - Simpler setup (Redis already needed for locks)
  - Consumer groups built-in
  - XPENDING for watchdog detection
  - Lower resource usage
  - Sufficient for learning scale
- **Cons**:
  - Less mature than Kafka for high-scale production
  - No strong durability guarantees like Kafka

**Alternatives Considered**:
- RabbitMQ: More complex setup, not needed for this scale
- Kafka: Overkill for learning project, higher resource usage
- Azure Service Bus / AWS SQS: Cloud-specific, cost

### ADR-003: Why .NET Instead of Python?

**Context**: Need performant, type-safe system with good async support.

**Decision**: Use .NET Core 8.

**Consequences**:
- **Pros**:
  - Strong typing catches errors at compile-time
  - Excellent async/await performance
  - Native BackgroundService for workers
  - Lower memory usage than Python
  - Good production patterns (dependency injection, configuration)
- **Cons**:
  - Steeper learning curve than Python
  - Smaller ecosystem for ML/AI tools

**Note**: We're using LangGraph concepts, but implementing orchestration in .NET rather than using Python LangGraph library.

### ADR-004: Why PostgreSQL Instead of MongoDB?

**Context**: Need to store tasks, subtasks, DAG, and ensure ACID properties.

**Decision**: Use PostgreSQL with JSONB for flexible fields.

**Consequences**:
- **Pros**:
  - Strong ACID guarantees for transactional outbox
  - JSONB for flexible metadata
  - Great query performance with proper indexes
  - Mature ecosystem and tooling
- **Cons**:
  - Less "document-like" than MongoDB for nested data

**Alternatives Considered**:
- MongoDB: Weaker ACID (pre-4.0), less suitable for transactional outbox
- CosmosDB: Cloud-only, expensive
- SQLite: Not suitable for concurrent worker writes

### ADR-005: Why MediatR for Event Bus?

**Context**: Need in-process pub/sub for SubtaskCompleted events.

**Decision**: Use MediatR library.

**Consequences**:
- **Pros**:
  - Decouples worker completion from dependency resolution
  - Easy to add more event handlers later
  - Familiar pattern in .NET ecosystem
- **Cons**:
  - In-process only (fine for monolith)

**Alternatives Considered**:
- Direct method calls: Tight coupling
- External message bus (Redis pub/sub): Overkill for in-process events

---

## Questions & Answers

### Q1: Why not use a traditional job queue like Hangfire or Quartz?

**A**: Traditional job queues are based on time-based scheduling or immediate execution, but lack:
- Consumer groups (multiple workers competing for tasks)
- Typed streams (DataAgent vs ReasoningAgent)
- Built-in acknowledgement and redelivery (XACK, XPENDING)
- Event streaming paradigm

Redis Streams is designed for exactly this use case: multiple workers processing messages with at-least-once delivery.

### Q2: How does the system prevent duplicate processing?

**A**: Three layers of protection:
1. **SETNX Lock**: Before processing, worker acquires distributed lock with `SET lock:subtask:{id} worker-{id} NX EX 300`. Only one worker succeeds.
2. **Idempotent Write**: Result written to PostgreSQL with subtask_id as primary key. Duplicate writes are ignored.
3. **XACK Only After Success**: Message acknowledged only after result persisted. If worker crashes, message redelivered.

### Q3: What happens if Ollama is down?

**A**: 
1. ReasoningAgent worker catches exception
2. Doesn't XACK the message → stays in XPENDING
3. Watchdog detects pending message after timeout
4. Requeues to Redis (increments retry_count)
5. After 3 retries → moves to Dead Letter Queue
6. Admin can manually retry from DLQ when Ollama is back

### Q4: How does dependency resolution avoid polling?

**A**:
- **Event-Driven**: Worker publishes `SubtaskCompleted` event via MediatR
- **Handler**: DependencyResolver handles event, queries DAG
- **Check**: "SELECT * FROM subtask_dependencies WHERE depends_on_subtask_id = @completedId"
- **Evaluate**: For each dependent subtask, check if ALL its dependencies are COMPLETED
- **Dispatch**: If yes, dispatch to Redis immediately
- **No Timer**: No polling loop, purely reactive

### Q5: Why separate streams per agent type instead of one queue?

**A**: Different characteristics:
- **DataAgent**: I/O bound (waiting for HTTP, scraping). Can run 100s concurrently.
- **ReasoningAgent**: CPU/GPU bound (LLM inference). Limited by Ollama concurrency (usually 1-4).
- **FormatterAgent**: CPU bound (PDF generation). Medium concurrency (10-20).

Separate streams allow independent scaling and backpressure management.

### Q6: How does multi-tenancy work in practice?

**A**:
1. **API Request**: `Authorization: Bearer {jwt}` → extract tenant_id
2. **Database**: All queries use `WHERE tenant_id = @tenantId`
3. **Redis**: Message payload includes tenant_id
4. **Qdrant**: Filter `{ "tenant_id": { "match": "tenant-123" } }`
5. **Row-Level Security**: PostgreSQL RLS enforces isolation automatically

**Demo**: Run two tasks from different tenants, verify results don't mix.

### Q7: What's the difference between task_id and subtask_id?

**A**:
- **task_id**: User's original research query (parent)
- **subtask_id**: Individual unit of work in the DAG (child)

Example: 
- Task: "Research AI trends" (task_id: abc-123)
- Subtasks:
  - subtask_id: sub-1 → "Search papers"
  - subtask_id: sub-2 → "Analyze findings"
  - subtask_id: sub-3 → "Generate PDF"

### Q8: How do you test the Watchdog without waiting 5 minutes?

**A**: 
- Configurable timeout: `WatchdogOptions.StuckTaskThresholdSeconds = 10` (for testing)
- Simulate stuck task:
  1. Start worker
  2. Process message but crash before XACK
  3. Watchdog detects XPENDING entry
  4. Requeues immediately (testing mode)

### Q9: Can I query task status while it's running?

**A**: Yes, add `GET /tasks/{taskId}/status` endpoint:
```csharp
public async Task<TaskStatusDto> GetTaskStatus(Guid taskId)
{
    var task = await _taskRepository.GetByIdAsync(taskId);
    var subtasks = await _subtaskRepository.GetByTaskIdAsync(taskId);
    
    return new TaskStatusDto {
        TaskId = taskId,
        Status = task.Status,
        Progress = new {
            Total = subtasks.Count,
            Completed = subtasks.Count(s => s.Status == SubtaskStatus.Completed),
            Failed = subtasks.Count(s => s.Status == SubtaskStatus.Failed)
        },
        Subtasks = subtasks.Select(s => new {
            s.SubtaskId,
            s.Description,
            s.Status,
            s.AgentType
        })
    };
}
```

### Q10: How do I add a new tool to DataAgent?

**A**:
1. Create tool class implementing `ITool`:
```csharp
public class TwitterScraperTool : ITool
{
    public string Name => "TwitterScraper";
    
    public async Task<ToolResult> ExecuteAsync(ToolInput input)
    {
        // Implementation
    }
}
```

2. Register in DI:
```csharp
services.AddScoped<ITool, TwitterScraperTool>();
```

3. Update Planning LLM prompt to know about new tool

4. DataAgent worker automatically discovers via DI

---

## Common Pitfalls

### Pitfall 1: Forgetting to XACK Messages
**Problem**: Worker processes message but forgets to XACK → message redelivered → duplicate processing

**Solution**: 
- Always XACK in `finally` block (or structured try-catch)
- Use SETNX lock to catch duplicates
- Log warning if lock already exists

### Pitfall 2: Creating Cycles in DAG
**Problem**: Subtask A depends on B, B depends on C, C depends on A → deadlock

**Solution**: 
- DFS cycle detection in Planning phase
- Reject entire task if cycle found
- Return 400 error to user with explanation

### Pitfall 3: Not Propagating tenant_id
**Problem**: Tenant context lost in async flow → data leakage between tenants

**Solution**:
- Use `AsyncLocal<Guid>` to store tenant_id
- Set in API middleware from JWT
- Include in all DB queries and Redis messages

### Pitfall 4: Synchronous Ollama Calls Blocking Workers
**Problem**: Worker thread blocks on Ollama call → starves other messages

**Solution**:
- Always use `HttpClient` with async/await
- Configure timeout: `httpClient.Timeout = TimeSpan.FromSeconds(30)`
- Handle `TaskCanceledException` gracefully

### Pitfall 5: Not Handling Partial Failures in Synthesis
**Problem**: 1 subtask fails → entire task fails → lose all work

**Solution**:
- Synthesis Agent checks if critical subtasks completed
- Can proceed with partial results if non-critical subtask failed
- Include "data quality warning" in final report

### Pitfall 6: Watchdog Requeuing Too Aggressively
**Problem**: Slow LLM call (3 minutes) → Watchdog requeues → duplicate processing

**Solution**:
- Conservative timeout (5+ minutes)
- Check SETNX lock before requeuing
- Increment retry_count and check max retries

### Pitfall 7: Unbounded Memory Growth in Worker
**Problem**: Worker processes thousands of messages → memory leak → OOM

**Solution**:
- Graceful shutdown after N messages: `HostOptions.ShutdownTimeout`
- Monitor memory with dotnet-counters
- Use `using` statements for IDisposable resources

### Pitfall 8: Not Indexing PostgreSQL Properly
**Problem**: Query "get all pending subtasks" scans entire table → slow

**Solution**:
- Index on `(status, created_at)` for watchdog queries
- Index on `task_id` for subtask lookups
- Use `EXPLAIN ANALYZE` to verify index usage

---

## Performance Tips

### Tip 1: Batch Ollama Calls When Possible
Instead of:
```csharp
foreach (var subtask in subtasks) {
    var result = await ollama.GenerateAsync(subtask.Description);
}
```

Use:
```csharp
var prompt = string.Join("\n", subtasks.Select(s => s.Description));
var result = await ollama.GenerateAsync(prompt);
// Parse batched result
```

### Tip 2: Use Connection Pooling
```csharp
// PostgreSQL
services.AddDbContext<AppDbContext>(options => 
    options.UseNpgsql(connectionString, npgsqlOptions => {
        npgsqlOptions.MaxPoolSize(100);
        npgsqlOptions.EnableRetryOnFailure();
    })
);

// Redis
services.AddSingleton<IConnectionMultiplexer>(
    ConnectionMultiplexer.Connect("localhost:6379,abortConnect=false,connectRetry=5")
);
```

### Tip 3: Optimize Ollama Context Window
```csharp
var options = new {
    num_ctx = 2048,  // Smaller context = faster inference
    num_predict = 256,  // Limit output tokens
    temperature = 0.7
};
```

### Tip 4: Parallel Subtask Dispatch
```csharp
// Instead of sequential dispatch
await Task.WhenAll(
    subtasks.Select(s => _redisProducer.PublishAsync(s))
);
```

### Tip 5: Use Compiled Queries (EF Core)
```csharp
private static readonly Func<AppDbContext, Guid, Task<Subtask>> GetSubtaskById =
    EF.CompileAsyncQuery((AppDbContext db, Guid id) =>
        db.Subtasks.FirstOrDefault(s => s.SubtaskId == id)
    );

// Usage
var subtask = await GetSubtaskById(dbContext, subtaskId);
```

### Tip 6: Implement Result Caching
```csharp
// Cache DataAgent results (web scraping)
var cacheKey = $"scrape:{url.GetHashCode()}";
var cached = await _cache.GetAsync(cacheKey);
if (cached != null) return cached;

var result = await _scraper.ScrapeAsync(url);
await _cache.SetAsync(cacheKey, result, TimeSpan.FromHours(1));
```

---

## Debugging Guide

### Debug Worker Not Consuming Messages
1. Check Redis stream exists: `XINFO STREAM stream:dataagent`
2. Check consumer group exists: `XINFO GROUPS stream:dataagent`
3. Check pending messages: `XPENDING stream:dataagent group:dataagent-workers`
4. Check worker logs for exceptions
5. Verify Redis connection: `PING`

### Debug Subtask Stuck in PENDING
1. Check outbox processed: `SELECT * FROM outbox_events WHERE processed = false`
2. Check Redis stream has message: `XLEN stream:dataagent`
3. Check worker is running: Health endpoint or logs
4. Check for SETNX lock: `GET lock:subtask:{id}`
5. Manually dispatch: `XADD stream:dataagent * subtask_id {id} ...`

### Debug Dependency Not Resolving
1. Check DAG: `SELECT * FROM subtask_dependencies WHERE subtask_id = @id`
2. Check all dependencies completed: 
```sql
SELECT sd.depends_on_subtask_id, s.status
FROM subtask_dependencies sd
JOIN subtasks s ON s.subtask_id = sd.depends_on_subtask_id
WHERE sd.subtask_id = @targetSubtaskId;
```
3. Check MediatR handler registered: `services.AddMediatR`
4. Check event published: Add logging in worker completion

### Debug Ollama Not Responding
1. Check Ollama running: `curl http://localhost:11434/api/tags`
2. Check model pulled: `ollama list`
3. Check timeout not too short: `httpClient.Timeout`
4. Check Ollama logs: `docker logs ollama` (if containerized)

### Debug High Memory Usage
1. Profile with dotnet-trace: `dotnet-trace collect -p {pid}`
2. Check for undisposed HttpClient: Should be singleton
3. Check EF Core tracking: Use `AsNoTracking()` for read-only queries
4. Check caching unbounded: Implement eviction policy

### Debug Slow Query Performance
1. Enable query logging: `options.LogTo(Console.WriteLine, LogLevel.Information)`
2. Use EXPLAIN ANALYZE:
```sql
EXPLAIN ANALYZE
SELECT * FROM subtasks WHERE status = 'PENDING' AND created_at < NOW() - INTERVAL '5 minutes';
```
3. Add missing indexes
4. Consider partitioning large tables

---

## Additional Resources

### Learning Materials
- **.NET BackgroundService**: https://learn.microsoft.com/en-us/aspnet/core/fundamentals/host/hosted-services
- **Redis Streams**: https://redis.io/docs/data-types/streams/
- **PostgreSQL JSONB**: https://www.postgresql.org/docs/current/datatype-json.html
- **OpenTelemetry .NET**: https://opentelemetry.io/docs/instrumentation/net/
- **Qdrant**: https://qdrant.tech/documentation/

### Tools
- **Ollama**: https://ollama.ai/
- **DBeaver**: PostgreSQL GUI
- **RedisInsight**: Redis GUI
- **Jaeger**: Distributed tracing UI
- **k6**: Load testing

### Similar Projects
- **LangGraph (Python)**: https://github.com/langchain-ai/langgraph
- **Temporal.io**: Workflow orchestration
- **Apache Airflow**: DAG-based task orchestration

---

**Last Updated**: Phase 1 (Foundation)
**Next Review**: After Phase 3 (Worker Infrastructure)
