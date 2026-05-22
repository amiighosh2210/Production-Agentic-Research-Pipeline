# Agentic Research Pipeline - Input/Output Examples

## Table of Contents
1. [Example 1: Simple Research Query](#example-1-simple-research-query)
2. [Example 2: Technical Deep Dive](#example-2-technical-deep-dive)
3. [Example 3: Comparative Analysis](#example-3-comparative-analysis)
4. [System Architecture Flow](#system-architecture-flow)

---

## Example 1: Simple Research Query

### Input (POST /api/Tasks)
```json
{
  "query": "What are the key benefits of using Redis for caching in microservices?"
}
```

### Processing Flow
```
1. API receives request
2. Creates Task entity (status: Pending)
3. Creates OutboxEvent (TaskCreated)
4. OutboxProcessor picks up event → publishes to Redis Stream
5. PlanningEngine consumes event → calls Ollama LLM
6. Ollama decomposes into subtasks with dependencies:
   - Subtask 1 (DataAgent): Gather Redis caching information
   - Subtask 2 (ReasoningAgent): Analyze benefits → depends on Subtask 1
   - Subtask 3 (FormatterAgent): Format final report → depends on Subtask 2
7. SubtaskWorker executes tools in order:
   - web_scrape → analyze → format_markdown
8. Task status updated to Completed
```

### Output (GET /api/Tasks/{id})
```json
{
  "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "query": "What are the key benefits of using Redis for caching in microservices?",
  "status": "Completed",
  "createdAt": "2026-05-21T10:30:00Z",
  "updatedAt": "2026-05-21T10:30:45Z",
  "subtasks": [
    {
      "id": "1a2b3c4d-5e6f-7g8h-9i0j-1k2l3m4n5o6p",
      "taskId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "agentType": "DataAgent",
      "description": "Gather information about Redis caching benefits",
      "tools": ["web_scrape"],
      "status": "Completed",
      "result": "Redis is an in-memory data structure store...",
      "createdAt": "2026-05-21T10:30:10Z",
      "completedAt": "2026-05-21T10:30:25Z"
    },
    {
      "id": "2b3c4d5e-6f7g-8h9i-0j1k-2l3m4n5o6p7q",
      "taskId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "agentType": "ReasoningAgent",
      "description": "Analyze the benefits and trade-offs",
      "tools": ["analyze", "summarize"],
      "status": "Completed",
      "result": "Key Benefits:\n1. Speed: Sub-millisecond latency...",
      "dependencies": ["1a2b3c4d-5e6f-7g8h-9i0j-1k2l3m4n5o6p"],
      "createdAt": "2026-05-21T10:30:10Z",
      "completedAt": "2026-05-21T10:30:35Z"
    },
    {
      "id": "3c4d5e6f-7g8h-9i0j-1k2l-3m4n5o6p7q8r",
      "taskId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "agentType": "FormatterAgent",
      "description": "Format the research into a comprehensive report",
      "tools": ["format_markdown"],
      "status": "Completed",
      "result": "# Redis Caching in Microservices\n\n## Executive Summary\n...",
      "dependencies": ["2b3c4d5e-6f7g-8h9i-0j1k-2l3m4n5o6p7q"],
      "createdAt": "2026-05-21T10:30:10Z",
      "completedAt": "2026-05-21T10:30:45Z"
    }
  ]
}
```

### Final Report (from Subtask 3 result)
```markdown
# Redis Caching in Microservices

## Executive Summary
Redis is an in-memory data structure store that provides sub-millisecond latency for caching operations in distributed microservices architectures.

## Key Benefits

### 1. Performance
- Sub-millisecond read/write latency
- 100,000+ operations per second on standard hardware
- Reduces database load by 80-90%

### 2. Scalability
- Horizontal scaling with Redis Cluster
- Replication for high availability
- Supports millions of concurrent connections

### 3. Data Structures
- Strings, Lists, Sets, Sorted Sets, Hashes
- Pub/Sub messaging
- Streams for event-driven architectures

### 4. Use Cases in Microservices
- Session management
- API response caching
- Rate limiting
- Real-time analytics
- Message queuing

## Trade-offs
- Memory-bound (requires RAM)
- Data persistence options add complexity
- Requires monitoring and maintenance

## Conclusion
Redis is ideal for microservices caching due to its speed, versatility, and proven scalability in production environments.
```

---

## Example 2: Technical Deep Dive

### Input
```json
{
  "query": "Compare PostgreSQL vs MongoDB for handling time-series IoT sensor data with 10M records/day"
}
```

### Expected Subtask Breakdown
```
Subtask 1 (DataAgent):
  - Description: "Gather technical specs for PostgreSQL and MongoDB time-series handling"
  - Tools: ["web_scrape", "api_call"]
  - Dependencies: []

Subtask 2 (DataAgent):
  - Description: "Research IoT data patterns and storage requirements"
  - Tools: ["web_scrape", "file_read"]
  - Dependencies: []

Subtask 3 (ReasoningAgent):
  - Description: "Compare database performance metrics for time-series workloads"
  - Tools: ["compare", "analyze"]
  - Dependencies: [Subtask 1, Subtask 2]

Subtask 4 (ReasoningAgent):
  - Description: "Evaluate scalability and operational complexity"
  - Tools: ["analyze", "summarize"]
  - Dependencies: [Subtask 1, Subtask 2]

Subtask 5 (FormatterAgent):
  - Description: "Create comprehensive comparison report with recommendations"
  - Tools: ["format_markdown", "create_report"]
  - Dependencies: [Subtask 3, Subtask 4]
```

### Output Structure
```json
{
  "id": "...",
  "query": "Compare PostgreSQL vs MongoDB for handling time-series IoT sensor data...",
  "status": "Completed",
  "subtasks": [
    { "id": "...", "agentType": "DataAgent", "status": "Completed", ... },
    { "id": "...", "agentType": "DataAgent", "status": "Completed", ... },
    { "id": "...", "agentType": "ReasoningAgent", "status": "Completed", ... },
    { "id": "...", "agentType": "ReasoningAgent", "status": "Completed", ... },
    { "id": "...", "agentType": "FormatterAgent", "status": "Completed", ... }
  ]
}
```

---

## Example 3: Comparative Analysis

### Input
```json
{
  "query": "Analyze the pros and cons of using gRPC vs REST APIs for a high-throughput trading platform"
}
```

### Expected Output Highlights
- **Data Collection**: Web scraping of gRPC and REST documentation
- **Reasoning**: Comparative analysis with scoring (CompareTool)
- **Formatting**: JSON report with structured comparison table

### Sample Final Report Section
```markdown
## Performance Comparison

| Metric           | gRPC      | REST      | Winner |
|------------------|-----------|-----------|--------|
| Latency          | 0.5ms     | 2.5ms     | gRPC   |
| Throughput       | 100K rps  | 50K rps   | gRPC   |
| Payload Size     | Protobuf  | JSON      | gRPC   |
| Browser Support  | Limited   | Universal | REST   |

## Recommendation
For a high-throughput trading platform, **gRPC is recommended** due to:
1. 5x lower latency
2. Binary serialization efficiency
3. Built-in streaming support
4. Strong typing with Protocol Buffers

REST should be used for public-facing APIs and mobile clients.
```

---

## System Architecture Flow

### End-to-End Pipeline
```
┌──────────────┐
│   Client     │
│  (HTTP API)  │
└──────┬───────┘
       │ POST /api/Tasks
       ▼
┌──────────────────────────────────────────────────────────────┐
│                      API Service                              │
│  ┌─────────────┐        ┌──────────────┐                    │
│  │TasksController│──────▶│TaskRepository│──────▶PostgreSQL   │
│  └─────────────┘        └──────────────┘                    │
│         │                      │                              │
│         │               ┌──────▼────────┐                    │
│         └──────────────▶│OutboxRepository│──────▶PostgreSQL  │
│                         └───────────────┘                    │
└──────────────────────────────────────────────────────────────┘
                                  │
                                  ▼
┌──────────────────────────────────────────────────────────────┐
│                   OutboxProcessor (Background)                │
│  - Polls outbox_events every 5s                               │
│  - Publishes to Redis Streams                                 │
│  - Marks events as processed                                  │
└─────────────────────────┬────────────────────────────────────┘
                          │
                          ▼
                  Redis Streams
          ┌───────────────────────────┐
          │ planning-engine:task-created │
          └───────────┬───────────────┘
                      │
                      ▼
┌──────────────────────────────────────────────────────────────┐
│                   PlanningEngine (Background)                 │
│  - Consumes TaskCreated events                                │
│  - Calls Ollama LLM for decomposition                         │
│  - Creates subtasks with dependencies (DAG)                   │
│  - Creates SubtaskCreated outbox events                       │
└─────────────────────────┬────────────────────────────────────┘
                          │
                          ▼
                  Redis Streams
            ┌─────────────────────────┐
            │ workers:subtask-created │
            └───────────┬─────────────┘
                        │
                        ▼
┌──────────────────────────────────────────────────────────────┐
│                   SubtaskWorker (Background)                  │
│  - Consumes SubtaskCreated events                             │
│  - Checks dependencies completion                             │
│  - Executes tools sequentially                                │
│  - Passes context from dependencies                           │
│  - Updates subtask status to Completed                        │
└──────────────────────────────────────────────────────────────┘
```

### Data Flow Example
```
1. User Request:
   Query: "Research Redis caching benefits"

2. Task Creation:
   Task ID: abc-123
   Status: Pending → InProgress

3. Ollama Decomposition:
   {
     "subtasks": [
       {
         "id": 1,
         "agent_type": "DataAgent",
         "description": "Gather Redis information",
         "tools": ["web_scrape"],
         "dependencies": []
       },
       {
         "id": 2,
         "agent_type": "ReasoningAgent",
         "description": "Analyze benefits",
         "tools": ["analyze", "summarize"],
         "dependencies": [1]
       },
       {
         "id": 3,
         "agent_type": "FormatterAgent",
         "description": "Format report",
         "tools": ["format_markdown"],
         "dependencies": [2]
       }
     ]
   }

4. Execution Order:
   Subtask 1 → web_scrape → Result: "Raw Redis docs..."
   Subtask 2 → analyze(context from 1) → Result: "Benefits: 1. Speed..."
   Subtask 3 → format_markdown(context from 2) → Result: "# Redis Report..."

5. Final Status:
   Task Status: Completed
   All Subtasks: Completed
   Final Report: Available in Subtask 3 result field
```

---

## Tool Execution Examples

### DataAgent Tools
```bash
# web_scrape
Input: {"url": "https://redis.io/docs/"}
Output: "Redis is an open source, in-memory data structure store..."

# api_call
Input: {"url": "https://api.example.com/stats", "method": "GET"}
Output: {"response_time": 1.2, "throughput": 50000}

# file_read
Input: {"file_path": "research_notes.txt"}
Output: "Previous findings: Redis supports..."
```

### ReasoningAgent Tools
```bash
# analyze
Input: "Redis provides sub-millisecond latency with in-memory storage..."
Context: [Previous subtask results]
Output: "Analysis: Redis excels in speed due to RAM-based architecture..."

# summarize
Input: "Long technical documentation about Redis..."
Output: "Redis offers: 1) Speed 2) Scalability 3) Rich data structures"

# compare
Input: "PostgreSQL: ACID, SQL, Relational" vs "MongoDB: Document, NoSQL, Flexible"
Output: "PostgreSQL scores higher for consistency (9/10), MongoDB for flexibility (8/10)"
```

### FormatterAgent Tools
```bash
# format_markdown
Input: "Redis benefits: speed, scalability, data structures"
Output: "# Redis Benefits\n\n## 1. Speed\n...\n## 2. Scalability..."

# format_json
Input: "Comparison results with scores"
Output: {"databases": [{"name": "PostgreSQL", "score": 85}, ...]}

# create_report
Input: "Final research data"
Output: "╔═══════════════════════════════╗\n║  Research Report  ║..."
```

---

## Performance Metrics

### Typical Processing Times
- **Simple Query** (3 subtasks): 15-30 seconds
- **Complex Query** (5-7 subtasks): 45-90 seconds
- **Comparative Analysis**: 60-120 seconds

### System Throughput
- **API Response Time**: <100ms (task creation)
- **Ollama Decomposition**: 3-8 seconds (depends on model)
- **Tool Execution**: 1-5 seconds per tool
- **Concurrent Tasks**: 10+ tasks in parallel (limited by CPU/RAM)

### Resource Usage
- **API Memory**: ~100MB
- **Workers Memory**: ~200MB
- **PostgreSQL**: ~50MB (small dataset)
- **Redis**: ~30MB
- **Ollama**: ~2GB (llama3.2:3b model)

---

## Testing the System

### 1. Create a Research Task
```bash
curl -X POST http://localhost:5133/api/Tasks \
  -H "Content-Type: application/json" \
  -d '{
    "query": "What are the benefits of using Redis for caching?"
  }'
```

### 2. Get Task Status
```bash
curl http://localhost:5133/api/Tasks/{task-id}
```

### 3. List All Tasks
```bash
curl http://localhost:5133/api/Tasks
```

### 4. Monitor Logs
```bash
# API logs
tail -f /tmp/api.log

# Workers logs
tail -f /tmp/workers.log
```

### 5. Check Redis Streams
```bash
docker exec -it redis redis-cli
XREAD COUNT 10 STREAMS planning-engine:task-created 0
XREAD COUNT 10 STREAMS workers:subtask-created 0
```

### 6. Query PostgreSQL
```bash
docker exec -it postgres psql -U postgres -d research_pipeline
SELECT * FROM tasks ORDER BY created_at DESC LIMIT 5;
SELECT * FROM subtasks WHERE task_id = '{task-id}' ORDER BY created_at;
SELECT * FROM subtask_dependencies WHERE subtask_id = '{subtask-id}';
```

---

## Error Handling Examples

### Scenario 1: Ollama Service Down
```
Request: POST /api/Tasks
Response: 200 OK (task created)

PlanningEngine logs:
ERROR: Failed to connect to Ollama at http://localhost:11434
INFO: Retrying in 5 seconds (attempt 1/3)...
```

### Scenario 2: Redis Connection Lost
```
OutboxProcessor logs:
ERROR: Redis connection timeout
INFO: Exponential backoff - waiting 2s before retry
INFO: Retry attempt 1/10
```

### Scenario 3: Subtask Execution Failure
```
SubtaskWorker logs:
ERROR: Tool 'web_scrape' failed - network timeout
INFO: Incrementing retry count (1/3)
INFO: Subtask will be retried on next worker cycle
```

### Scenario 4: Circular Dependency Detected
```
Ollama decomposition result:
{
  "error": "Circular dependency detected: Subtask 1 → 2 → 3 → 1",
  "subtasks": []
}

PlanningEngine logs:
ERROR: Invalid DAG structure from Ollama
INFO: Retrying decomposition with improved prompt
```

---

## Next Steps
1. Run production readiness improvements (Serilog, exponential backoff, circuit breakers)
2. Add OpenTelemetry tracing to visualize the full pipeline
3. Implement Prometheus metrics for monitoring
4. Create Grafana dashboards
5. Add integration tests with example scenarios
