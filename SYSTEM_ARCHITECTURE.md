# 🏗️ System Architecture - Agentic Research Pipeline

## 📋 Table of Contents
1. [Project Overview](#project-overview)
2. [Technology Stack](#technology-stack)
3. [Architecture Diagram](#architecture-diagram)
4. [Request-to-Response Flow](#request-to-response-flow)
5. [Major Concepts by Technology](#major-concepts-by-technology)
6. [File Reference Guide](#file-reference-guide)
7. [Use Cases](#use-cases)
8. [Key Design Patterns](#key-design-patterns)
9. [Troubleshooting Guide](#troubleshooting-guide)

---

## 📖 Project Overview

### What is the Agentic Research Pipeline?

A **production-grade AI-powered research task orchestration system** that:
- Decomposes complex research questions into smaller subtasks
- Executes subtasks in parallel using DAG (Directed Acyclic Graph) based dependency resolution
- Uses local LLM (Ollama) for task planning and execution
- Implements event-driven architecture with Redis Streams
- Provides enterprise-grade observability (logs, traces, metrics)

### Project Scope

**Goal:** Build a scalable, resilient, observable system for AI-driven research tasks using .NET 8 microservices

**Constraints:**
- 100% local deployment (no cloud dependencies)
- Free/open-source tools only (Ollama, PostgreSQL, Redis)
- Multi-tenancy support (future-ready)
- Zero-cost learning environment

**Scale:**
- Development/learning scale (not production load)
- Supports 10-100 concurrent tasks
- Demonstrates enterprise patterns at small scale

---

## 🛠️ Technology Stack

| Technology | Version | Purpose | Why Chosen |
|------------|---------|---------|------------|
| **.NET 8** | 8.0 | API & Workers | Modern, high-performance, cross-platform |
| **PostgreSQL** | 14+ | Primary database | ACID compliance, JSON support, mature |
| **Redis Streams** | 7.0+ | Event streaming | Lightweight message broker, consumer groups |
| **Ollama** | 0.24.0 | Local LLM | Free, privacy-focused, runs locally |
| **Entity Framework Core** | 8.0 | ORM | Code-first migrations, strong typing |
| **Serilog** | 3.1+ | Structured logging | Flexible, high-performance logging |
| **OpenTelemetry** | 1.9+ | Distributed tracing | Industry standard, vendor-neutral |
| **Prometheus** | - | Metrics collection | Pull-based metrics, battle-tested |
| **Jaeger** | Latest | Trace visualization | CNCF project, excellent UI |
| **Polly** | 8.0+ | Resilience patterns | Retry, circuit breaker, timeout |
| **Docker Compose** | Latest | Container orchestration | Easy local development setup |

---

## 🏛️ Architecture Diagram

### High-Level System Architecture

```
┌─────────────────────────────────────────────────────────────────────────────┐
│                           CLIENT APPLICATION                                 │
│                     (Postman, curl, Frontend App)                           │
└──────────────────────────────────┬──────────────────────────────────────────┘
                                   │ HTTP POST /api/Tasks
                                   ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│                          API SERVICE (Port 5133)                            │
│  ┌────────────────────────────────────────────────────────────────────┐    │
│  │  Controllers Layer                                                  │    │
│  │  • TasksController.cs                                              │    │
│  │    - POST /api/Tasks (Create task)                                 │    │
│  │    - GET /api/Tasks/{id} (Get task status)                         │    │
│  │    - GET /api/Tasks (List all tasks)                               │    │
│  └────────────────────────────────────────────────────────────────────┘    │
│  ┌────────────────────────────────────────────────────────────────────┐    │
│  │  Background Services                                                │    │
│  │  • OutboxProcessor (Polls every 5s)                                │    │
│  │  • PlanningEngine (Redis consumer)                                 │    │
│  └────────────────────────────────────────────────────────────────────┘    │
│  ┌────────────────────────────────────────────────────────────────────┐    │
│  │  Observability                                                      │    │
│  │  • Serilog: logs/api-{date}.log                                    │    │
│  │  • OpenTelemetry: Traces to Jaeger                                 │    │
│  │  • Prometheus: /metrics endpoint                                   │    │
│  └────────────────────────────────────────────────────────────────────┘    │
└──────────┬─────────────────────┬──────────────────────┬───────────────────┘
           │                     │                      │
           │ Writes Task         │ Publishes Events     │ Calls LLM
           ▼                     ▼                      ▼
┌──────────────────┐  ┌────────────────────┐  ┌──────────────────┐
│   PostgreSQL     │  │   Redis Streams    │  │  Ollama (LLM)    │
│   (Port 5432)    │  │   (Port 6379)      │  │  (Port 11434)    │
├──────────────────┤  ├────────────────────┤  ├──────────────────┤
│ Tables:          │  │ Streams:           │  │ Model:           │
│ • tasks          │  │ • planning-engine: │  │ • llama3.2:3b    │
│ • subtasks       │  │   task-created     │  │   (2GB)          │
│ • subtask_       │  │ • workers:         │  │                  │
│   dependencies   │  │   subtask-created  │  │ API:             │
│ • outbox_events  │  │                    │  │ • POST /api/     │
│ • dead_letter_   │  │ Consumer Groups:   │  │   generate       │
│   queue          │  │ • planning-engine- │  │ • GET /api/      │
│                  │  │   group            │  │   tags           │
│ Indexes:         │  │ • workers-group    │  │                  │
│ • 10+ for        │  │                    │  │ Format:          │
│   performance    │  │ Features:          │  │ • JSON mode      │
│                  │  │ • XACK (auto ack)  │  │ • Streaming      │
│                  │  │ • XREADGROUP       │  │                  │
│                  │  │ • Consumer group   │  │                  │
│                  │  │   failover         │  │                  │
└──────────────────┘  └────────────────────┘  └──────────────────┘
           ▲                     ▲                      ▲
           │ Reads Subtasks      │ Consumes Events      │ Calls for
           │                     │                      │ Execution
           │                     │                      │
┌──────────┴─────────────────────┴──────────────────────┴───────────────────┐
│                        WORKERS SERVICE                                     │
│  ┌────────────────────────────────────────────────────────────────────┐   │
│  │  Background Services                                                │   │
│  │  • SubtaskWorker (Redis consumer)                                  │   │
│  │    - Checks dependencies                                           │   │
│  │    - Executes tools                                                │   │
│  │    - Retries up to 3 times                                         │   │
│  │    - Moves to DLQ on failure                                       │   │
│  └────────────────────────────────────────────────────────────────────┘   │
│  ┌────────────────────────────────────────────────────────────────────┐   │
│  │  Tool Execution Engine                                              │   │
│  │  • ToolFactory (DI-based tool creation)                            │   │
│  │  • 9 Tools across 3 categories:                                    │   │
│  │    - Data: WebScrapeTool, ApiCallTool, FileReadTool               │   │
│  │    - Reasoning: AnalyzeTool, SummarizeTool, CompareTool           │   │
│  │    - Formatting: FormatMarkdownTool, FormatJsonTool, CreateReport │   │
│  └────────────────────────────────────────────────────────────────────┘   │
│  ┌────────────────────────────────────────────────────────────────────┐   │
│  │  Observability                                                      │   │
│  │  • Serilog: logs/workers-{date}.log                                │   │
│  │  • OpenTelemetry: Traces to Jaeger                                 │   │
│  └────────────────────────────────────────────────────────────────────┘   │
└────────────────────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────────────────────┐
│                    OBSERVABILITY STACK (Docker)                             │
│  ┌──────────────┐  ┌──────────────┐  ┌──────────────┐  ┌──────────────┐  │
│  │   Jaeger     │  │    Qdrant    │  │    Redis     │  │    Redis     │  │
│  │ (Port 16686) │  │ (Port 6333)  │  │  Commander   │  │    (Port     │  │
│  │              │  │              │  │ (Port 8081)  │  │    6379)     │  │
│  │ UI: Traces   │  │ Vector DB    │  │              │  │              │  │
│  │ OTLP: 4317   │  │ (Future use) │  │ Web UI for   │  │ In-memory    │  │
│  │              │  │              │  │ Redis data   │  │ streams      │  │
│  └──────────────┘  └──────────────┘  └──────────────┘  └──────────────┘  │
└─────────────────────────────────────────────────────────────────────────────┘
```

---

## 🔄 Request-to-Response Flow

### Complete End-to-End Example

**User Query:** "Explain the benefits of Redis Streams for event-driven microservices"

### Step-by-Step Flow with Timing

```
TIME | COMPONENT          | ACTION                              | FILE REFERENCE
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:00│ Client             │ POST /api/Tasks                     │ N/A
     │                    │ Body: {"query": "..."}              │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:01│ API/Controller     │ Receives request                    │ src/Api/Controllers/
     │                    │ Validates input                     │   TasksController.cs:30
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:02│ API/Repository     │ BEGIN TRANSACTION                   │ src/Infrastructure/
     │                    │ INSERT INTO tasks (...)             │   Persistence/TaskRepository
     │                    │ INSERT INTO outbox_events (...)     │   .cs:25
     │                    │ COMMIT                              │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:03│ API/Controller     │ Returns task ID to client           │ TasksController.cs:45
     │                    │ Status: 201 Created                 │
─────┴────────────────────┴─────────────────────────────────────┴─────────────────────────────

[CLIENT RECEIVES RESPONSE - Total: 3ms]

Response: {
  "taskId": "123e4567-e89b-12d3-a456-426614174000",
  "status": "Pending",
  "query": "Explain the benefits of Redis Streams...",
  "createdAt": "2026-05-20T20:00:00Z",
  "message": "Task created successfully and queued for processing"
}

─────┬────────────────────┬─────────────────────────────────────┬─────────────────────────────
     │ BACKGROUND PROCESSING (Asynchronous)                     │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:05│ OutboxProcessor    │ Polls outbox_events table           │ src/Infrastructure/Services/
     │ (Every 5s)         │ SELECT * FROM outbox_events         │   OutboxProcessor.cs:57
     │                    │ WHERE NOT processed LIMIT 100       │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:06│ OutboxProcessor    │ XADD planning-engine:task-created   │ src/Infrastructure/Redis/
     │ (With Retry)       │ Retries: 5 attempts, 500ms base     │   RedisStreamProducer.cs:40
     │                    │ Exponential backoff with jitter     │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:07│ OutboxProcessor    │ UPDATE outbox_events                │ OutboxProcessor.cs:75
     │                    │ SET processed = true                │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:08│ PlanningEngine     │ XREADGROUP planning-engine-group    │ src/Planning/Services/
     │                    │ FROM planning-engine:task-created   │   PlanningEngine.cs:50
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:09│ PlanningEngine     │ Calls Ollama DecomposeTaskAsync     │ src/Infrastructure/AI/
     │                    │ POST http://localhost:11434/api/    │   OllamaClient.cs:56
     │                    │   generate                          │
     │                    │ With retry: 3 attempts, 2s base     │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:10│ Ollama (LLM)       │ Processes prompt with llama3.2:3b   │ N/A (External)
  to │                    │ Generates JSON with subtasks        │
00:25│                    │ Returns structured response         │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:26│ PlanningEngine     │ Validates response (cycle check)    │ OllamaClient.cs:150
     │                    │ DFS-based dependency validation     │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:27│ PlanningEngine     │ INSERT INTO subtasks (3 rows)       │ src/Infrastructure/
     │                    │ INSERT INTO subtask_dependencies    │   Persistence/
     │                    │ INSERT INTO outbox_events (3 rows)  │   SubtaskRepository.cs:45
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:28│ PlanningEngine     │ UPDATE tasks SET status='InProgress'│ PlanningEngine.cs:120
     │                    │ XACK (acknowledge Redis message)    │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:30│ OutboxProcessor    │ Polls again, finds 3 SubtaskCreated │ OutboxProcessor.cs:57
     │                    │ XADD workers:subtask-created (x3)   │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:35│ SubtaskWorker      │ XREADGROUP workers-group            │ src/Workers/Services/
     │ (Instance 1)       │ FROM workers:subtask-created        │   SubtaskWorker.cs:50
     │                    │ Gets: DataAgent subtask             │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:36│ SubtaskWorker      │ Checks dependencies                 │ src/Infrastructure/
     │                    │ AreDependenciesCompletedAsync()     │   Persistence/
     │                    │ Result: No dependencies, proceed    │   SubtaskRepository.cs:120
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:37│ SubtaskWorker      │ Creates tool: WebScrapeTool         │ src/Workers/Services/
     │                    │ ToolFactory.CreateTool("webscrape") │   ToolFactory.cs:25
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:38│ WebScrapeTool      │ Executes: HTTP GET to target URL    │ src/Workers/Tools/Data/
  to │                    │ Fetches Redis Streams documentation │   WebScrapeTool.cs:30
00:45│                    │ Returns: Plain text content         │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:46│ SubtaskWorker      │ UPDATE subtasks SET status=         │ SubtaskWorker.cs:150
     │                    │ 'Completed', result='...'           │
     │                    │ XACK Redis message                  │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:50│ SubtaskWorker      │ Gets: ReasoningAgent subtask        │ SubtaskWorker.cs:50
     │                    │ Checks dependencies: DataAgent done ✓│
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:51│ SubtaskWorker      │ Creates tool: AnalyzeTool           │ ToolFactory.cs:25
     │                    │ Passes context: DataAgent result    │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
00:52│ AnalyzeTool        │ Calls Ollama with prompt:           │ src/Workers/Tools/Reasoning/
  to │                    │ "Analyze this data: {context}"      │   AnalyzeTool.cs:35
01:10│                    │ LLM generates analysis              │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
01:11│ SubtaskWorker      │ UPDATE subtasks (Completed)         │ SubtaskWorker.cs:150
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
01:15│ SubtaskWorker      │ Gets: FormatterAgent subtask        │ SubtaskWorker.cs:50
     │                    │ Dependencies: Data + Reasoning ✓    │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
01:16│ SubtaskWorker      │ Creates tool: FormatMarkdownTool    │ ToolFactory.cs:25
     │                    │ Context: Both previous results      │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
01:17│ FormatMarkdownTool │ Generates Markdown report           │ src/Workers/Tools/Formatting/
  to │                    │ Sections: Intro, Benefits, Examples │   FormatMarkdownTool.cs:30
01:25│                    │ Returns: Complete report            │
─────┼────────────────────┼─────────────────────────────────────┼─────────────────────────────
01:26│ SubtaskWorker      │ UPDATE subtasks (Completed)         │ SubtaskWorker.cs:150
     │                    │ UPDATE tasks SET status='Completed' │
─────┴────────────────────┴─────────────────────────────────────┴─────────────────────────────

[TASK COMPLETED - Total: 86 seconds]

Final State:
- Task status: Completed
- 3 subtasks: All Completed
- Final report stored in subtasks.result column
```

### Observability During Execution

```
LOGS (Serilog)
─────────────────────────────────────────────────────────────────────────────
[02:00:01 INF] TasksController Creating task with query: Explain the benefits...
[02:00:02 INF] TaskRepository Task created: 123e4567-e89b-12d3-a456-426614174000
[02:00:05 INF] OutboxProcessor Processing 1 outbox events
[02:00:06 INF] RedisStreamProducer Published to planning-engine:task-created
[02:00:08 INF] PlanningEngine Received TaskCreated event
[02:00:09 INF] OllamaClient Decomposing task with query: Explain the benefits...
[02:00:26 INF] OllamaClient Received 3 subtasks from Ollama
[02:00:27 INF] SubtaskRepository Created 3 subtasks with 2 dependencies
[02:00:35 INF] SubtaskWorker Processing subtask: DataAgent
[02:00:46 INF] SubtaskWorker Subtask completed successfully
...

TRACES (OpenTelemetry → Jaeger)
─────────────────────────────────────────────────────────────────────────────
Trace ID: 7f8a3b2c1d4e5f6a
├─ POST /api/Tasks (3ms)
│  └─ TaskRepository.CreateAsync (2ms)
├─ OutboxProcessor.ProcessOutboxEventsAsync (150ms)
│  └─ RedisStreamProducer.PublishAsync (8ms)
│     ├─ Retry attempt 1 (2ms) ✓
│     └─ XADD command (6ms)
├─ PlanningEngine.ProcessTaskCreatedAsync (18s)
│  ├─ OllamaClient.DecomposeTaskAsync (15s)
│  │  ├─ HTTP POST /api/generate (15s)
│  │  └─ Cycle detection (100ms)
│  └─ SubtaskRepository.CreateWithDependenciesAsync (200ms)
└─ SubtaskWorker.ProcessSubtaskAsync (3x parallel)
   ├─ WebScrapeTool.ExecuteAsync (7s)
   ├─ AnalyzeTool.ExecuteAsync (18s)
   └─ FormatMarkdownTool.ExecuteAsync (8s)

METRICS (Prometheus)
─────────────────────────────────────────────────────────────────────────────
http_server_request_duration_seconds{endpoint="/api/Tasks",status="201"} 0.003
http_server_request_duration_seconds{endpoint="/metrics",status="200"} 0.001
http_client_request_duration_seconds{url="localhost:11434",method="POST"} 15.2
kestrel_active_connections 2
redis_stream_length{stream="planning-engine:task-created"} 0
redis_stream_length{stream="workers:subtask-created"} 0
```

---

## 🧩 Major Concepts by Technology

### 1. PostgreSQL - Relational Database

#### Concept: Transactional Outbox Pattern
**What:** Ensures reliable message delivery by writing events to database in same transaction as business data.

**Why:** Prevents data inconsistency if Redis is down. Events are guaranteed to be published eventually.

**How:**
1. Create task + outbox event in single transaction
2. Background service polls outbox table
3. Publishes to Redis and marks as processed
4. Atomic operation prevents data loss

**File Reference:**
```
src/Core/Entities/OutboxEvent.cs               # Entity definition
src/Infrastructure/Persistence/AppDbContext.cs # DbSet configuration
src/Infrastructure/Services/OutboxProcessor.cs # Polling and publishing
```

**SQL Example:**
```sql
BEGIN;
  INSERT INTO tasks (task_id, query, status) VALUES (...);
  INSERT INTO outbox_events (event_id, event_type, aggregate_id, payload) VALUES (...);
COMMIT;
```

**Interview Questions:**
1. Q: Why use outbox pattern instead of direct messaging?
   A: Guarantees at-least-once delivery, prevents dual-write problem (database + message broker)

2. Q: What if OutboxProcessor crashes after publishing but before marking processed?
   A: Message is published again (idempotency required in consumers)

3. Q: How to handle high-volume outbox events?
   A: Batch processing (100 events), multiple processor instances, archival strategy

---

#### Concept: Database Indexes for Performance
**What:** B-tree indexes on foreign keys and query columns.

**Why:** Speed up JOIN operations and WHERE clause filtering (10-1000x faster).

**How:**
```sql
CREATE INDEX idx_subtasks_task_id ON subtasks(task_id);
CREATE INDEX idx_subtasks_status ON subtasks(status);
CREATE INDEX idx_dependencies_depends_on ON subtask_dependencies(depends_on_subtask_id);
```

**File Reference:**
```
src/Infrastructure/Persistence/AppDbContext.cs:85  # Index configuration
```

**Interview Questions:**
1. Q: When should you NOT create an index?
   A: Small tables (<1000 rows), write-heavy tables (indexes slow INSERTs), columns with low cardinality

2. Q: Difference between clustered and non-clustered index?
   A: Clustered: Physical row order (1 per table, usually PK). Non-clustered: Separate structure with pointers

---

#### Concept: EF Core Migrations
**What:** Version control for database schema changes.

**Why:** Track schema evolution, deploy to multiple environments consistently.

**How:**
```bash
dotnet ef migrations add InitialCreate
dotnet ef database update
```

**File Reference:**
```
src/Infrastructure/Migrations/20240520_InitialCreate.cs
src/Infrastructure/Migrations/20240521_AddDeadLetterQueue.cs
```

**Interview Questions:**
1. Q: How to rollback a migration?
   A: `dotnet ef database update PreviousMigrationName`

2. Q: What if two developers create migrations simultaneously?
   A: Merge conflict in ModelSnapshot.cs - manually resolve and regenerate

---

### 2. Redis Streams - Event Streaming

#### Concept: Consumer Groups with XREADGROUP
**What:** Multiple consumers share work from same stream, auto-scaling pattern.

**Why:** Horizontal scaling (add more workers), fault tolerance (if consumer dies, message reassigned).

**How:**
```csharp
// Create consumer group (once)
XGROUP CREATE planning-engine:task-created planning-engine-group 0

// Read messages
XREADGROUP GROUP planning-engine-group consumer-1 
  STREAMS planning-engine:task-created >
  COUNT 10 BLOCK 5000
```

**File Reference:**
```
src/Planning/Services/PlanningEngine.cs:50       # Consumer setup
src/Workers/Services/SubtaskWorker.cs:50         # Worker consumer
src/Infrastructure/Redis/RedisStreamProducer.cs  # Producer
```

**Interview Questions:**
1. Q: Difference between Redis Pub/Sub and Streams?
   A: Pub/Sub: Fire-and-forget, no persistence. Streams: Persistent, replayable, consumer groups

2. Q: What happens if XACK is never called?
   A: Message stays in pending list, eventually reassigned to another consumer (after timeout)

3. Q: How to handle poison messages (always failing)?
   A: Track retry count in payload, move to dead letter queue after N attempts

---

#### Concept: Stream Naming Convention
**What:** Hierarchical naming: `service:event-type`

**Why:** Namespace isolation, clear ownership, easy to monitor.

**How:**
```
planning-engine:task-created      # Planning engine consumes
workers:subtask-created          # Workers consume
notifications:email-queued       # (Future) Notification service
```

**File Reference:**
```
src/Infrastructure/Services/OutboxProcessor.cs:65  # Stream name constants
```

---

### 3. Ollama - Local LLM

#### Concept: Structured JSON Output with Format Mode
**What:** Forces LLM to return valid JSON instead of free-form text.

**Why:** Reliable parsing, no regex hacks, type-safe deserialization.

**How:**
```csharp
var request = new
{
    model = "llama3.2:3b",
    prompt = "...",
    format = "json",  // Forces JSON mode
    stream = false
};
```

**File Reference:**
```
src/Infrastructure/AI/OllamaClient.cs:85  # JSON format configuration
src/Planning/Models/TaskDecompositionResponse.cs  # Response model
```

**Interview Questions:**
1. Q: What if Ollama returns invalid JSON?
   A: Retry with exponential backoff (up to 3 times), log error, move to DLQ

2. Q: How to improve LLM quality without fine-tuning?
   A: Prompt engineering (examples, constraints), temperature tuning, retry with refined prompt

---

#### Concept: Prompt Engineering for Task Decomposition
**What:** Carefully crafted prompts with examples and constraints.

**Why:** Guide LLM to generate high-quality, dependency-aware subtasks.

**How:**
```csharp
You are a research task decomposition expert. Break down this query into subtasks.

CRITICAL RULES:
1. Maximum 5 subtasks
2. No circular dependencies
3. Use specific agent types: DataAgent, ReasoningAgent, FormatterAgent

Example:
Query: "Research Redis Streams"
Response: {
  "subtasks": [
    {"agentType": "DataAgent", "description": "Fetch Redis docs", "dependencies": []},
    {"agentType": "ReasoningAgent", "description": "Analyze", "dependencies": [0]},
    {"agentType": "FormatterAgent", "description": "Create report", "dependencies": [1]}
  ]
}

Now decompose: {query}
```

**File Reference:**
```
src/Infrastructure/AI/OllamaClient.cs:180  # BuildDecompositionPrompt()
```

**Interview Questions:**
1. Q: Why include examples in the prompt?
   A: Few-shot learning improves LLM accuracy (especially for smaller models like 3B params)

2. Q: How to prevent circular dependencies?
   A: Explicit constraint in prompt + post-processing validation (DFS cycle detection)

---

### 4. Serilog - Structured Logging

#### Concept: Structured Logging vs. String Logging
**What:** Logs as key-value pairs instead of plain strings.

**Why:** Searchable, filterable, machine-readable, enables log analytics.

**How:**
```csharp
// ❌ Bad: String logging
_logger.LogInformation($"Task {taskId} completed with status {status}");

// ✅ Good: Structured logging
_logger.LogInformation("Task {TaskId} completed with status {Status}", taskId, status);
```

**File Reference:**
```
src/Api/Program.cs:35         # Serilog configuration
src/Workers/Program.cs:25     # Workers logging setup
```

**Queryable:**
```bash
# Find all failed tasks
grep '"Status":"Failed"' logs/api-20260520.log

# Find task by ID
grep '"TaskId":"123e4567"' logs/api-*.log
```

**Interview Questions:**
1. Q: Why not just use Console.WriteLine()?
   A: No log levels, no context, no filtering, no persistence, not production-ready

2. Q: What is a log sink?
   A: Destination for logs (Console, File, Elasticsearch, Application Insights, etc.)

---

#### Concept: Log Enrichment
**What:** Automatically add context to every log entry.

**Why:** Correlate logs across requests, identify source host, track threads.

**How:**
```csharp
.Enrich.WithMachineName()
.Enrich.WithThreadId()
.Enrich.WithProperty("Application", "AgenticResearchPipeline.Api")
.Enrich.FromLogContext()  // Adds properties from LogContext.PushProperty()
```

**File Reference:**
```
src/Api/Program.cs:40  # Enrichment configuration
```

**Output:**
```json
{
  "Timestamp": "2026-05-20T20:00:01Z",
  "Level": "Information",
  "MessageTemplate": "Task {TaskId} completed",
  "Properties": {
    "TaskId": "123e4567",
    "MachineName": "prod-api-01",
    "ThreadId": 42,
    "Application": "AgenticResearchPipeline.Api"
  }
}
```

---

### 5. OpenTelemetry - Distributed Tracing

#### Concept: Spans and Traces
**What:** 
- **Trace:** End-to-end request flow across services
- **Span:** Single operation within a trace (HTTP call, DB query, etc.)

**Why:** Visualize latency, identify bottlenecks, debug distributed systems.

**How:**
```csharp
using var activity = Telemetry.ActivitySource.StartActivity("Ollama.Generate");
activity?.SetTag("task.id", taskId);
activity?.SetTag("ollama.model", "llama3.2:3b");

try
{
    var result = await CallOllamaAsync();
    activity?.SetStatus(ActivityStatusCode.Ok);
}
catch (Exception ex)
{
    activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
    throw;
}
```

**File Reference:**
```
src/Infrastructure/Observability/Telemetry.cs    # ActivitySource definition
src/Infrastructure/AI/OllamaClient.cs:56         # Manual span creation
src/Api/Program.cs:70                            # OpenTelemetry configuration
```

**Visualization (Jaeger):**
```
Trace: POST /api/Tasks [86s total]
├─ API: TasksController.CreateTask [3ms]
│  └─ DB: INSERT INTO tasks [2ms]
├─ OutboxProcessor.Publish [150ms]
│  └─ Redis: XADD [8ms]
└─ PlanningEngine.Decompose [85s]
   ├─ Ollama: Generate [15s] ← BOTTLENECK!
   └─ SubtaskWorker.Execute [70s]
      ├─ WebScrapeTool [7s]
      ├─ AnalyzeTool [18s] ← BOTTLENECK!
      └─ FormatMarkdownTool [8s]
```

**Interview Questions:**
1. Q: Difference between logging and tracing?
   A: Logging: Event timeline per service. Tracing: Request flow across services with timing

2. Q: What is trace sampling?
   A: Record only X% of traces (reduce overhead). Production: 1-10%, Dev: 100%

3. Q: How does trace context propagate across services?
   A: HTTP headers (traceparent, tracestate) or message metadata

---

### 6. Prometheus - Metrics Collection

#### Concept: Metric Types
**What:** Four types: Counter, Gauge, Histogram, Summary

**Why:** Different use cases require different aggregation strategies.

**Types:**
1. **Counter:** Monotonically increasing (requests, errors)
   ```
   http_requests_total{endpoint="/api/Tasks"} 1542
   ```

2. **Gauge:** Current value that can go up/down (memory, queue depth)
   ```
   redis_stream_length{stream="workers:subtask-created"} 42
   ```

3. **Histogram:** Distribution of values (latency buckets)
   ```
   http_request_duration_seconds_bucket{le="0.1"} 950
   http_request_duration_seconds_bucket{le="0.5"} 1480
   http_request_duration_seconds_bucket{le="1.0"} 1542
   ```

4. **Summary:** Like histogram, but quantiles calculated client-side (p50, p95, p99)

**File Reference:**
```
src/Api/Program.cs:80  # Prometheus exporter configuration
http://localhost:5133/metrics  # Metrics endpoint
```

**Interview Questions:**
1. Q: When to use Histogram vs Summary?
   A: Histogram: Aggregatable across instances, quantiles computed server-side. Summary: More accurate quantiles but not aggregatable

2. Q: How does Prometheus scrape metrics?
   A: Pull model: Prometheus polls /metrics endpoint every 15s (configurable)

---

### 7. Polly - Resilience Patterns

#### Concept: Exponential Backoff with Jitter
**What:** Retry failed operations with increasing delays + randomness.

**Why:** Automatic recovery from transient failures, prevent thundering herd problem.

**How:**
```csharp
var retryPolicy = Policy
    .Handle<RedisConnectionException>()
    .Or<TimeoutException>()
    .WaitAndRetryAsync(
        retryCount: 5,
        sleepDurationProvider: attempt => 
            TimeSpan.FromMilliseconds(500 * Math.Pow(2, attempt)) // Exponential
            + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 100)), // Jitter
        onRetry: (exception, timespan, attempt, context) =>
        {
            _logger.LogWarning("Retry {Attempt} after {Delay}ms", attempt, timespan.TotalMilliseconds);
        }
    );
```

**Retry Schedule:**
```
Attempt 1: Immediate
Attempt 2: 500ms + 0-100ms jitter = ~550ms
Attempt 3: 1000ms + jitter = ~1050ms
Attempt 4: 2000ms + jitter = ~2050ms
Attempt 5: 4000ms + jitter = ~4050ms
Total max: ~7.7s
```

**File Reference:**
```
src/Infrastructure/Resilience/RetryHelper.cs:20  # Retry policy factory
src/Infrastructure/Redis/RedisStreamProducer.cs:45  # Applied to Redis
src/Infrastructure/AI/OllamaClient.cs:60  # Applied to Ollama
```

**Interview Questions:**
1. Q: Why add jitter to retry delays?
   A: Prevents multiple failing clients from retrying simultaneously (thundering herd)

2. Q: What is circuit breaker pattern?
   A: Stop retrying after consecutive failures, give service time to recover (not yet implemented)

3. Q: Which errors should NOT be retried?
   A: Non-transient errors: 400 Bad Request, 401 Unauthorized, business logic errors

---

### 8. Entity Framework Core - ORM

#### Concept: DbContext and Change Tracking
**What:** Tracks entity state (Unchanged, Added, Modified, Deleted) for efficient updates.

**Why:** Generate optimal SQL, enable transaction management, reduce boilerplate.

**How:**
```csharp
// EF tracks this entity
var task = await _context.Tasks.FindAsync(taskId);
task.Status = ResearchTaskStatus.Completed;  // State: Modified
await _context.SaveChangesAsync();  // UPDATE tasks SET status='Completed' WHERE task_id='...'
```

**File Reference:**
```
src/Infrastructure/Persistence/AppDbContext.cs  # DbContext definition
src/Infrastructure/Persistence/TaskRepository.cs  # Repository pattern
```

**Generated SQL:**
```sql
-- EF Core generates:
UPDATE tasks 
SET status = @p0, updated_at = @p1 
WHERE task_id = @p2
```

**Interview Questions:**
1. Q: When to use AsNoTracking()?
   A: Read-only queries (improves performance, reduces memory)

2. Q: What is N+1 query problem?
   A: Loop that queries DB in each iteration. Fix with Include() or projection

---

#### Concept: Repository Pattern
**What:** Abstraction layer between business logic and data access.

**Why:** Testability (mock repositories), swap implementations (PostgreSQL → MongoDB), single responsibility.

**How:**
```csharp
public interface ITaskRepository
{
    Task<ResearchTask> GetByIdAsync(Guid taskId);
    Task<ResearchTask> CreateAsync(ResearchTask task);
    Task UpdateAsync(ResearchTask task);
}

// Implementation
public class TaskRepository : ITaskRepository
{
    private readonly AppDbContext _context;
    // ...
}
```

**File Reference:**
```
src/Core/Interfaces/ITaskRepository.cs  # Interface
src/Infrastructure/Persistence/TaskRepository.cs  # Implementation
src/Api/Program.cs:115  # DI registration
```

---

### 9. Background Services - Hosted Services

#### Concept: IHostedService for Background Processing
**What:** Long-running background tasks in ASP.NET Core.

**Why:** Process work outside request/response cycle (polling, event consumers).

**How:**
```csharp
public class OutboxProcessor : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await ProcessOutboxEventsAsync(stoppingToken);
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }
}
```

**File Reference:**
```
src/Infrastructure/Services/OutboxProcessor.cs  # Outbox polling
src/Planning/Services/PlanningEngine.cs  # Task decomposition consumer
src/Workers/Services/SubtaskWorker.cs  # Subtask execution consumer
src/Api/Program.cs:135  # Registration
```

**Interview Questions:**
1. Q: How to gracefully shutdown background services?
   A: Check CancellationToken, complete in-progress work, timeout after 30s

2. Q: What if background service throws exception?
   A: Default: Crashes host. Configure: BackgroundServiceExceptionBehavior.Ignore

---

### 10. Dead Letter Queue (DLQ)

#### Concept: Handling Permanently Failed Messages
**What:** Separate storage for messages that fail after max retries.

**Why:** Prevent infinite retry loops, preserve failed work for investigation, enable manual recovery.

**How:**
```csharp
if (retryCount >= MaxRetries)
{
    // Move to DLQ
    var dlqEvent = new DeadLetterEvent
    {
        SubtaskId = subtask.SubtaskId,
        TaskId = subtask.TaskId,
        ErrorMessage = ex.Message,
        StackTrace = ex.StackTrace,
        RetryCount = retryCount,
        OriginalPayload = JsonSerializer.Serialize(subtask)
    };
    await _dlqRepository.AddAsync(dlqEvent);
    
    // Mark subtask as Failed
    subtask.Status = SubtaskStatus.Failed;
}
```

**File Reference:**
```
src/Core/Entities/DeadLetterEvent.cs  # DLQ entity
src/Infrastructure/Persistence/DeadLetterRepository.cs  # Repository
src/Workers/Services/SubtaskWorker.cs:180  # DLQ integration
```

**Query DLQ:**
```sql
SELECT task_id, agent_type, error_message, failed_at, retry_count
FROM dead_letter_queue
ORDER BY failed_at DESC
LIMIT 20;
```

**Interview Questions:**
1. Q: How to replay DLQ messages?
   A: Read from DLQ, create new subtask with same payload, delete DLQ record

2. Q: What if DLQ grows too large?
   A: Archive old records (>30 days), alert on high DLQ depth, analyze root causes

---

## 📁 File Reference Guide

### Core Domain Models
```
src/Core/Entities/
├── ResearchTask.cs              # Main task entity (query, status, timestamps)
├── Subtask.cs                   # Subtask entity (agent type, dependencies, result)
├── SubtaskDependency.cs         # Many-to-many dependency relationship
├── OutboxEvent.cs               # Transactional outbox pattern event
└── DeadLetterEvent.cs           # Failed messages after max retries

src/Core/Enums/
├── ResearchTaskStatus.cs        # Pending, Planning, InProgress, Completed, Failed
├── SubtaskStatus.cs             # Pending, InProgress, Completed, Failed
└── AgentType.cs                 # DataAgent, ReasoningAgent, FormatterAgent
```

### Interfaces (Dependency Inversion)
```
src/Core/Interfaces/
├── ITaskRepository.cs           # Task CRUD operations
├── ISubtaskRepository.cs        # Subtask + dependency operations
├── IOutboxRepository.cs         # Outbox event operations
├── IDeadLetterRepository.cs     # DLQ operations
├── IRedisStreamProducer.cs      # Redis Streams publishing
├── IOllamaClient.cs             # LLM task decomposition
├── ITool.cs                     # Tool execution interface
└── IToolFactory.cs              # Tool creation factory
```

### Infrastructure Layer
```
src/Infrastructure/
├── Persistence/
│   ├── AppDbContext.cs          # EF Core DbContext, entity configuration
│   ├── TaskRepository.cs        # Task repository implementation
│   ├── SubtaskRepository.cs     # Subtask + dependency repository
│   ├── OutboxRepository.cs      # Outbox repository
│   └── DeadLetterRepository.cs  # DLQ repository
├── Redis/
│   └── RedisStreamProducer.cs   # XADD, XACK, XREADGROUP operations
├── AI/
│   └── OllamaClient.cs          # HTTP client for Ollama API
├── Services/
│   └── OutboxProcessor.cs       # Background service: Polls outbox table
├── Resilience/
│   └── RetryHelper.cs           # Polly retry policies with exponential backoff
├── Observability/
│   └── Telemetry.cs             # OpenTelemetry ActivitySource and tags
└── Migrations/
    ├── 20240520_InitialCreate.cs
    └── 20240521_AddDeadLetterQueue.cs
```

### API Layer
```
src/Api/
├── Controllers/
│   └── TasksController.cs       # POST /api/Tasks, GET /api/Tasks/{id}
├── Program.cs                   # Startup, DI, Serilog, OpenTelemetry, Prometheus
├── appsettings.json             # Configuration (DB, Redis, Ollama)
└── Api.csproj                   # NuGet packages
```

### Planning Engine
```
src/Planning/
├── Services/
│   └── PlanningEngine.cs        # Redis consumer: Calls Ollama, creates subtasks
├── Models/
│   ├── TaskDecompositionRequest.cs   # Input to Ollama
│   └── TaskDecompositionResponse.cs  # Output from Ollama
├── Program.cs                   # (Not used - runs in API process)
└── Planning.csproj
```

### Workers Service
```
src/Workers/
├── Services/
│   ├── SubtaskWorker.cs         # Redis consumer: Executes tools
│   └── ToolFactory.cs           # Creates tool instances via DI
├── Tools/
│   ├── Data/
│   │   ├── WebScrapeTool.cs     # HTTP web scraping
│   │   ├── ApiCallTool.cs       # REST API calls
│   │   └── FileReadTool.cs      # File I/O (simulated)
│   ├── Reasoning/
│   │   ├── AnalyzeTool.cs       # LLM-based analysis
│   │   ├── SummarizeTool.cs     # Content summarization
│   │   └── CompareTool.cs       # Comparative analysis
│   └── Formatting/
│       ├── FormatMarkdownTool.cs    # Markdown report generation
│       ├── FormatJsonTool.cs        # JSON report generation
│       └── CreateReportTool.cs      # ASCII report generation
├── Program.cs                   # Startup, DI, Serilog, OpenTelemetry
├── appsettings.json             # Configuration
└── Workers.csproj
```

### Docker & Infrastructure
```
docker-compose.yml               # Redis, Qdrant, Jaeger, Redis Commander
```

### Documentation
```
README.md                        # Project overview and setup
EXAMPLES.md                      # 3 real-world usage examples
PRODUCTION_READINESS.md          # Observability & resilience features
SYSTEM_ARCHITECTURE.md           # This file
```

### Logs & Metrics
```
logs/
├── api-20260520.log             # Structured logs (daily rolling)
└── workers-20260520.log

/tmp/
├── api.log                      # Real-time API logs (background process)
└── workers.log                  # Real-time Workers logs

http://localhost:5133/metrics    # Prometheus metrics endpoint
http://localhost:16686           # Jaeger traces UI
```

---

## 🎯 Use Cases

### Use Case 1: Market Research Report

**Business Scenario:** Product manager needs competitive analysis of Redis alternatives

**Input:**
```json
POST /api/Tasks
{
  "query": "Create a competitive analysis comparing Redis, Memcached, and Hazelcast for caching in microservices"
}
```

**System Flow:**
1. **API** creates task (status: Pending)
2. **OutboxProcessor** publishes to `planning-engine:task-created`
3. **PlanningEngine** calls Ollama → decomposes into:
   - DataAgent: Fetch Redis documentation
   - DataAgent: Fetch Memcached documentation
   - DataAgent: Fetch Hazelcast documentation
   - ReasoningAgent: Compare features (depends on 3 DataAgents)
   - FormatterAgent: Create comparison table (depends on ReasoningAgent)
4. **SubtaskWorker** executes tools:
   - WebScrapeTool fetches docs (3x parallel)
   - CompareTool creates comparison matrix
   - FormatMarkdownTool generates final report
5. **Result:** Markdown table with feature comparison

**Output (subtasks.result):**
```markdown
# Competitive Analysis: Redis vs Memcached vs Hazelcast

## Feature Comparison

| Feature          | Redis   | Memcached | Hazelcast |
|------------------|---------|-----------|-----------|
| Data Structures  | ✅ Rich | ❌ Simple | ✅ Rich   |
| Persistence      | ✅ Yes  | ❌ No     | ✅ Yes    |
| Clustering       | ✅ Yes  | ❌ No     | ✅ Yes    |
| Pub/Sub          | ✅ Yes  | ❌ No     | ✅ Yes    |
| Streams          | ✅ Yes  | ❌ No     | ❌ No     |

## Recommendation
For microservices caching with event-driven patterns, **Redis** is the best choice...
```

**Timing:**
- Total: ~60 seconds
- Ollama decomposition: 10s
- Data collection (parallel): 20s
- Analysis: 15s
- Formatting: 5s

---

### Use Case 2: Technical Documentation Summary

**Business Scenario:** Developer needs to quickly understand a new library

**Input:**
```json
POST /api/Tasks
{
  "query": "Summarize the key features and getting started guide for OpenTelemetry .NET SDK"
}
```

**System Flow:**
1. Task created → Outbox → PlanningEngine
2. Ollama decomposes:
   - DataAgent: Fetch OpenTelemetry GitHub README
   - DataAgent: Fetch OpenTelemetry official docs
   - ReasoningAgent: Extract key features
   - ReasoningAgent: Summarize getting started steps
   - FormatterAgent: Create structured summary
3. Workers execute in parallel where possible
4. Final report stored in database

**Output:**
```markdown
# OpenTelemetry .NET SDK Summary

## Key Features
- Distributed tracing with W3C Trace Context
- Metrics collection (Prometheus, OTLP)
- Automatic instrumentation for ASP.NET Core, HttpClient, SQL
- Vendor-neutral exporters (Jaeger, Zipkin, Azure Monitor)

## Getting Started
1. Install: dotnet add package OpenTelemetry.Extensions.Hosting
2. Configure in Program.cs:
   builder.Services.AddOpenTelemetry()
     .WithTracing(...)
     .WithMetrics(...);
3. Add instrumentation libraries
4. Configure exporters

## Best Practices
- Use ActivitySource for custom spans
- Add semantic tags for context
- Sample traces in production (1-10%)
```

---

### Use Case 3: Real-Time Error Investigation

**Business Scenario:** Production bug - need to research error message quickly

**Input:**
```json
POST /api/Tasks
{
  "query": "What causes 'System.Net.Sockets.SocketException: Address already in use' and how to fix it?"
}
```

**System Flow:**
1. Task created → Planning → Decomposition
2. Subtasks:
   - DataAgent: Search Stack Overflow for error
   - DataAgent: Search Microsoft docs for SocketException
   - ReasoningAgent: Analyze root causes
   - ReasoningAgent: Suggest solutions
   - FormatterAgent: Create troubleshooting guide
3. Tools execute with retry (Polly)
4. If tool fails 3x → DLQ

**Output:**
```markdown
# SocketException: Address Already in Use

## Root Causes
1. **Port already bound:** Another process is using the port
2. **TIME_WAIT state:** Previous connection not fully closed
3. **Insufficient permissions:** Non-root user binding to privileged port (<1024)

## Solutions

### Immediate Fix
```bash
# Find process using port
lsof -ti:5000 | xargs kill -9

# Or change port in appsettings.json
"Kestrel": { "Endpoints": { "Http": { "Url": "http://localhost:5001" }}}
```

### Long-Term Fix
- Use SO_REUSEADDR socket option
- Implement graceful shutdown with timeout
- Health check before restart

## Prevention
- Use Docker with automatic port mapping
- Implement startup port availability check
```

**Observability (if failure):**
- Logs show which tool failed
- Trace shows timeout in WebScrapeTool
- After 3 retries → DLQ record created
- Developer queries DLQ, investigates Stack Overflow rate limiting

---

### Use Case 4: Multi-Tenant Scenario (Future)

**Business Scenario:** Multiple teams using same pipeline

**Input:**
```json
POST /api/Tasks
Headers: { "X-Tenant-Id": "team-alpha" }
{
  "query": "Research GraphQL vs REST for mobile apps"
}
```

**System Flow (Enhanced):**
1. Middleware extracts tenant ID
2. Task tagged with tenant_id
3. Redis streams namespaced: `team-alpha:workers:subtask-created`
4. Ollama calls tracked per tenant (rate limiting)
5. Database queries filtered by tenant_id
6. Metrics tagged with tenant dimension

**Benefits:**
- Isolation: Team failures don't affect others
- Quotas: Limit tasks per tenant per day
- Billing: Track resource usage per tenant
- Security: Row-level security in PostgreSQL

**File Changes Required:**
```
src/Core/Entities/ResearchTask.cs:15  # Add TenantId property
src/Api/Middleware/TenantMiddleware.cs  # Extract X-Tenant-Id header
src/Infrastructure/Persistence/AppDbContext.cs  # Global query filter
```

---

## 🧱 Key Design Patterns

### 1. Repository Pattern
**Purpose:** Abstract data access, enable testability

**Implementation:**
```
Interface (Core) → Implementation (Infrastructure) → Registration (API/Workers)
```

**Benefits:**
- Mock repositories in unit tests
- Swap database (PostgreSQL → MongoDB)
- Single Responsibility Principle

---

### 2. Transactional Outbox Pattern
**Purpose:** Reliable message publishing with database consistency

**Flow:**
```
BEGIN TRANSACTION
  INSERT task
  INSERT outbox_event
COMMIT

Background: Poll outbox → Publish to Redis → Mark processed
```

**Guarantees:** At-least-once delivery (idempotency required in consumers)

---

### 3. Event-Driven Architecture
**Purpose:** Loose coupling between services

**Components:**
- **Producers:** API (OutboxProcessor)
- **Message Broker:** Redis Streams
- **Consumers:** PlanningEngine, SubtaskWorker

**Benefits:**
- Horizontal scaling (add more workers)
- Fault tolerance (consumer group reassignment)
- Async processing (non-blocking API)

---

### 4. Dependency Injection (DI)
**Purpose:** Inversion of Control, testability

**Scopes:**
- **Singleton:** OllamaClient, RedisStreamProducer (stateless, reusable)
- **Scoped:** Repositories, DbContext (per request/message)
- **Transient:** Tools (created per execution)

**Registration:**
```csharp
// src/Api/Program.cs:115
builder.Services.AddScoped<ITaskRepository, TaskRepository>();
builder.Services.AddSingleton<IOllamaClient, OllamaClient>();
```

---

### 5. Factory Pattern
**Purpose:** Create objects without specifying exact class

**Implementation:**
```csharp
public class ToolFactory : IToolFactory
{
    private readonly IServiceProvider _serviceProvider;
    
    public ITool CreateTool(string toolName)
    {
        return toolName.ToLower() switch
        {
            "webscrape" => _serviceProvider.GetRequiredService<WebScrapeTool>(),
            "analyze" => _serviceProvider.GetRequiredService<AnalyzeTool>(),
            // ...
        };
    }
}
```

**Benefits:**
- Centralized tool creation
- DI-aware (tools can have dependencies)
- Easy to add new tools

---

### 6. Retry with Exponential Backoff
**Purpose:** Resilience against transient failures

**Pattern:**
```
Attempt 1: Immediate
Attempt 2: 500ms + jitter
Attempt 3: 1000ms + jitter
Attempt 4: 2000ms + jitter
Attempt 5: 4000ms + jitter
```

**Applied To:**
- Redis operations (5 retries)
- Ollama calls (3 retries)

---

### 7. Dead Letter Queue (DLQ)
**Purpose:** Handle permanently failed messages

**Flow:**
```
Execute → Fail → Retry → Fail → Retry → Fail → DLQ
```

**Benefits:**
- Prevent infinite loops
- Preserve error context
- Enable manual investigation

---

### 8. Background Services Pattern
**Purpose:** Long-running tasks in ASP.NET Core

**Types:**
- **Polling:** OutboxProcessor (every 5s)
- **Streaming:** PlanningEngine, SubtaskWorker (XREADGROUP with BLOCK)

**Lifecycle:**
- StartAsync: Initialize
- ExecuteAsync: Main loop (with CancellationToken)
- StopAsync: Cleanup (30s timeout)

---

## 🔧 Troubleshooting Guide

### Issue 1: Task Stuck in "Planning" Status

**Symptoms:**
- Task status never changes from "Planning"
- No subtasks created

**Diagnosis:**
```bash
# Check PlanningEngine logs
tail -f logs/api-*.log | grep PlanningEngine

# Check Ollama availability
curl http://localhost:11434/api/tags

# Check Redis stream
docker exec redis redis-cli XLEN planning-engine:task-created
```

**Common Causes:**
1. **Ollama down:** Start with `ollama serve`
2. **Model not loaded:** `ollama pull llama3.2:3b`
3. **PlanningEngine crashed:** Check logs for exceptions
4. **Redis stream lag:** Consumer group fell behind

**Fix:**
```bash
# Restart Ollama
ollama serve

# Restart API (includes PlanningEngine)
pkill -f "dotnet.*Api" && cd src/Api && dotnet run
```

---

### Issue 2: Subtasks Not Executing

**Symptoms:**
- Subtasks created but status stays "Pending"
- Workers log shows no activity

**Diagnosis:**
```bash
# Check Workers logs
tail -f logs/workers-*.log

# Check Redis stream
docker exec redis redis-cli XLEN workers:subtask-created

# Check database
psql -h localhost -U postgres -d research_pipeline -c "SELECT status, COUNT(*) FROM subtasks GROUP BY status;"
```

**Common Causes:**
1. **Workers not running:** Start with `dotnet run` in src/Workers
2. **Dependency not completed:** Check subtask_dependencies table
3. **Tool execution failure:** Check for exceptions in logs
4. **Redis connection issue:** Check Redis availability

**Fix:**
```bash
# Start Workers
cd src/Workers && dotnet run

# Check dependencies
psql -h localhost -U postgres -d research_pipeline -c \
  "SELECT * FROM subtask_dependencies WHERE depends_on_subtask_id IN (SELECT subtask_id FROM subtasks WHERE status != 'Completed');"
```

---

### Issue 3: High Memory Usage

**Symptoms:**
- API/Workers consuming >2GB RAM
- OutOfMemoryException in logs

**Diagnosis:**
```bash
# Check .NET heap
dotnet-counters monitor --process-id <PID>

# Check Ollama memory
ps aux | grep ollama
```

**Common Causes:**
1. **Ollama model size:** llama3.2:3b uses ~2GB RAM
2. **EF Core tracking too many entities:** Use AsNoTracking()
3. **Large result payloads:** Subtask results stored as TEXT (unlimited)

**Fix:**
```csharp
// Use AsNoTracking for read-only queries
var tasks = await _context.Tasks.AsNoTracking().ToListAsync();

// Limit result size in tools
if (result.Length > 10_000)
{
    result = result.Substring(0, 10_000) + "\n[Truncated...]";
}
```

---

### Issue 4: Prometheus Metrics Not Appearing

**Symptoms:**
- `/metrics` endpoint returns 404 or empty

**Diagnosis:**
```bash
# Check endpoint
curl http://localhost:5133/metrics

# Check logs for OpenTelemetry errors
grep -i "opentelemetry\|prometheus" logs/api-*.log
```

**Common Causes:**
1. **UseOpenTelemetryPrometheusScrapingEndpoint() not called**
2. **Package version mismatch** (beta vs stable)
3. **Metrics not recorded yet** (make requests first)

**Fix:**
```csharp
// src/Api/Program.cs
app.UseOpenTelemetryPrometheusScrapingEndpoint();  // ✅ Correct

// Make test requests to generate metrics
curl -X POST http://localhost:5133/api/Tasks -d '{"query":"test"}' -H "Content-Type: application/json"
curl http://localhost:5133/metrics
```

---

### Issue 5: Jaeger Traces Not Showing

**Symptoms:**
- Jaeger UI shows no services or traces

**Diagnosis:**
```bash
# Check Jaeger is running
curl http://localhost:16686/api/services

# Check OTLP endpoint
curl http://localhost:4317  # Should fail (gRPC, not HTTP)

# Check OpenTelemetry logs
grep -i "jaeger\|otlp" logs/api-*.log
```

**Common Causes:**
1. **Jaeger not running:** `docker-compose up -d jaeger`
2. **OTLP exporter not configured**
3. **No traces generated yet** (make requests first)
4. **Wrong Jaeger endpoint** (use 4317 for OTLP, not 14268)

**Fix:**
```bash
# Start Jaeger
docker-compose up -d jaeger

# Create test trace
curl -X POST http://localhost:5133/api/Tasks -d '{"query":"test"}' -H "Content-Type: application/json"

# Wait 10s, then check Jaeger
open http://localhost:16686
```

---

### Issue 6: Circular Dependency Error

**Symptoms:**
- Ollama returns subtasks but PlanningEngine rejects them
- Log: "Circular dependency detected"

**Diagnosis:**
```bash
# Check logs
grep -i "circular" logs/api-*.log

# Manual check
# Subtask 0 depends on 1, Subtask 1 depends on 0 ❌
```

**Common Causes:**
1. **Prompt not clear about dependencies**
2. **LLM hallucination** (small model like 3B params)
3. **Invalid dependency index** (depends on self)

**Fix:**
```csharp
// src/Infrastructure/AI/OllamaClient.cs:180
// Enhance prompt:
"CRITICAL: Dependencies must form a Directed Acyclic Graph (DAG).
Example INVALID: Subtask 0 depends on 1, Subtask 1 depends on 0.
Example VALID: Subtask 0 has no dependencies, Subtask 1 depends on 0."

// Or use larger model
"Model": "llama3.2:8b"  // Better reasoning, but 4GB RAM required
```

---

### Issue 7: Dead Letter Queue Growing

**Symptoms:**
- `dead_letter_queue` table has many rows
- Tasks failing repeatedly

**Diagnosis:**
```sql
-- Check DLQ
SELECT agent_type, error_message, COUNT(*) 
FROM dead_letter_queue 
GROUP BY agent_type, error_message 
ORDER BY COUNT(*) DESC;
```

**Common Causes:**
1. **Tool failure:** WebScrapeTool hitting rate limits
2. **Ollama timeout:** Model taking too long (>30s)
3. **Network issue:** Redis/PostgreSQL intermittently down

**Fix:**
```bash
# Investigate most common error
psql -h localhost -U postgres -d research_pipeline -c \
  "SELECT * FROM dead_letter_queue ORDER BY failed_at DESC LIMIT 5;"

# If WebScrapeTool rate limit:
# - Add delay between requests
# - Implement caching
# - Use different data source

# If Ollama timeout:
# - Use smaller model (3b → 1b)
# - Increase timeout in HttpClient
# - Check Ollama CPU usage
```

---

## 🎓 Interview Questions by Topic

### PostgreSQL
1. Q: What is the transactional outbox pattern and why use it?
2. Q: Explain ACID properties with an example from this system.
3. Q: How do indexes improve query performance? Trade-offs?
4. Q: What is the N+1 query problem in ORMs?

### Redis Streams
1. Q: Difference between Redis Pub/Sub and Streams?
2. Q: How do consumer groups enable horizontal scaling?
3. Q: What happens if a consumer crashes mid-processing?
4. Q: When would you choose Kafka over Redis Streams?

### Ollama & LLMs
1. Q: How to ensure LLM output is valid JSON?
2. Q: What is prompt engineering? Give an example.
3. Q: Trade-offs between local LLM (Ollama) vs API (OpenAI)?
4. Q: How to prevent circular dependencies in generated tasks?

### Observability
1. Q: Difference between logging, tracing, and metrics?
2. Q: What is structured logging? Benefits?
3. Q: Explain distributed tracing with an example.
4. Q: How do you choose histogram buckets for latency metrics?

### Resilience
1. Q: What is exponential backoff with jitter? Why jitter?
2. Q: Which errors should be retried vs not retried?
3. Q: What is the circuit breaker pattern?
4. Q: How does a dead letter queue prevent infinite retries?

### Architecture
1. Q: What is event-driven architecture? Benefits?
2. Q: Explain repository pattern. Why use it?
3. Q: What is dependency injection? Scopes (Singleton, Scoped, Transient)?
4. Q: How does this system achieve loose coupling?

---

## 📊 System Metrics Summary

| Metric | Value | Notes |
|--------|-------|-------|
| **API Response Time** | <100ms | Task creation only (async processing) |
| **Task Decomposition Time** | 10-20s | Depends on Ollama model size |
| **Subtask Execution Time** | 5-30s | Depends on tool (WebScrape > Analyze > Format) |
| **End-to-End Task Time** | 30-120s | Simple queries: 30s, Complex: 2min |
| **Throughput** | 10-50 tasks/min | Limited by Ollama (sequential processing) |
| **Database Connections** | ~20 | API (10) + Workers (10) connection pools |
| **Redis Memory** | <100MB | Streams auto-trim, no persistence |
| **Ollama Memory** | ~2GB | llama3.2:3b model |
| **API Memory** | ~200MB | Without large result sets |
| **Workers Memory** | ~300MB | Tool execution overhead |

---

## 🚀 Next Steps & Improvements

### Phase 4: Advanced Features (Suggested)

1. **Circuit Breaker Pattern**
   - Stop calling failing services (Ollama, Redis)
   - Give services time to recover
   - File: `src/Infrastructure/Resilience/CircuitBreakerHelper.cs`

2. **Qdrant Vector Store Integration**
   - Store research results as embeddings
   - Semantic search: "Find similar research tasks"
   - File: `src/Infrastructure/VectorStore/QdrantClient.cs`

3. **Custom Metrics**
   - Task success/failure rate
   - Latency percentiles (p50, p95, p99)
   - Tool execution time breakdown
   - File: `src/Infrastructure/Observability/Metrics.cs`

4. **Multi-Tenancy**
   - Tenant middleware
   - Row-level security in PostgreSQL
   - Redis stream namespacing
   - File: `src/Api/Middleware/TenantMiddleware.cs`

5. **Grafana Dashboards**
   - Scrape Prometheus metrics
   - Visualize throughput, latency, errors
   - Alert on anomalies (DLQ depth, high latency)
   - File: `grafana/dashboards/system-overview.json`

6. **Integration Tests**
   - End-to-end task flow
   - Testcontainers for PostgreSQL, Redis
   - File: `tests/Integration/TaskFlowTests.cs`

7. **Rate Limiting**
   - Per-tenant quotas (100 tasks/day)
   - Ollama rate limiting (prevent overload)
   - File: `src/Api/Middleware/RateLimitMiddleware.cs`

8. **Caching Layer**
   - Cache Ollama responses (same query)
   - Cache tool results (WebScrape for 1 hour)
   - File: `src/Infrastructure/Caching/RedisCache.cs`

---

## 📚 References & Learning Resources

### Official Documentation
- [.NET 8 Documentation](https://learn.microsoft.com/en-us/dotnet/)
- [PostgreSQL Documentation](https://www.postgresql.org/docs/)
- [Redis Streams](https://redis.io/docs/data-types/streams/)
- [Ollama Documentation](https://github.com/ollama/ollama/blob/main/docs/api.md)
- [OpenTelemetry .NET](https://opentelemetry.io/docs/instrumentation/net/)
- [Serilog Documentation](https://serilog.net/)
- [Polly Documentation](https://www.pollydocs.org/)

### Design Patterns
- [Transactional Outbox Pattern](https://microservices.io/patterns/data/transactional-outbox.html)
- [Repository Pattern](https://martinfowler.com/eaaCatalog/repository.html)
- [Event-Driven Architecture](https://martinfowler.com/articles/201701-event-driven.html)

### Books
- "Microservices Patterns" by Chris Richardson
- "Building Microservices" by Sam Newman
- "Designing Data-Intensive Applications" by Martin Kleppmann

---

## ✅ Production Readiness Checklist

- [x] Structured logging (Serilog)
- [x] Distributed tracing (OpenTelemetry + Jaeger)
- [x] Metrics collection (Prometheus)
- [x] Health checks (/health endpoint)
- [x] Exponential backoff with retry (Polly)
- [x] Dead letter queue for failed tasks
- [x] Database migrations (EF Core)
- [x] Connection pooling (Npgsql, StackExchange.Redis)
- [x] Graceful shutdown (CancellationToken)
- [x] Dependency injection (Microsoft.Extensions.DI)
- [x] Configuration management (appsettings.json)
- [x] Docker Compose for local development
- [ ] Circuit breaker pattern (Polly)
- [ ] Rate limiting (AspNetCoreRateLimit)
- [ ] Integration tests (xUnit + Testcontainers)
- [ ] Load testing (k6, JMeter)
- [ ] Security hardening (HTTPS, authentication)
- [ ] Monitoring dashboards (Grafana)
- [ ] Alerting rules (Prometheus Alertmanager)
- [ ] Deployment automation (CI/CD)

---

## 🎉 Conclusion

This system demonstrates **production-grade microservices architecture** with:
- ✅ Event-driven design (Redis Streams)
- ✅ Resilience patterns (retry, DLQ)
- ✅ Full observability (logs, traces, metrics)
- ✅ Clean architecture (DI, repository pattern)
- ✅ Scalability (consumer groups, horizontal scaling)

**Perfect for learning:**
- .NET 8 backend development
- Microservices communication patterns
- AI/LLM integration
- Observability best practices
- DevOps & production readiness

**Questions?** Open an issue or contact the team!

---

*Last Updated: May 20, 2026*
*Version: 1.0.0*
*Author: Agentic Research Pipeline Team*
