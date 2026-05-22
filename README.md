# Agentic Research Pipeline

Production-grade distributed system for AI-powered research task orchestration using DAG-based parallel execution.

## Quick Start

```bash
# 1. Start infrastructure services
cd deployment/docker
docker-compose up -d

# 2. Build and run the API
dotnet build
dotnet run --project src/Api

# 3. Test the API
curl -X POST http://localhost:5000/api/tasks \
  -H "Content-Type: application/json" \
  -d '{"query": "Research latest AI trends in 2024"}'
```

## Architecture Overview

### System Flow
1. User submits research query via REST API
2. Planning Engine (Ollama LLM) decomposes into DAG of subtasks
3. Subtasks dispatched to typed Redis Streams
4. Specialized workers (DataAgent, ReasoningAgent, FormatterAgent) execute in parallel
5. Dependency Resolver unblocks downstream tasks as dependencies complete
6. Synthesis Agent aggregates final research report

### Technology Stack
- **.NET Core 8**: Web API + Background Workers
- **PostgreSQL**: ACID transactions, task state, DAG storage
- **Redis Streams**: Message queue with consumer groups
- **Ollama**: Local LLM inference (llama3.1:8b)
- **Qdrant**: Vector database for semantic search
- **OpenTelemetry**: Distributed tracing
- **Docker**: Local development environment

## Project Structure

```
agentic-research-pipeline/
├── src/
│   ├── Api/                    # REST API endpoints
│   ├── Core/                   # Domain models, interfaces
│   ├── Infrastructure/         # PostgreSQL, Redis, Qdrant
│   ├── Planning/               # LLM-based task decomposition
│   ├── Workers/                # BackgroundService workers
│   ├── DependencyResolver/     # Event-driven DAG resolver
│   └── Watchdog/               # Fault tolerance service
├── tests/
│   ├── UnitTests/
│   ├── IntegrationTests/
│   └── LoadTests/
├── deployment/
│   └── docker/
│       └── docker-compose.yml
├── docs/
│   ├── phases.md               # Implementation roadmap
│   └── features-notes-qa.md    # Technical details & Q&A
└── scripts/
    └── setup-db.sql            # PostgreSQL schema
```

## Phase 1 Progress ✅

- [x] .NET 8 solution structure created
- [x] Domain models (Task, Subtask, DAG, Outbox)
- [x] Core interfaces (ITaskRepository, IRedisStreamProducer)
- [x] Enums (AgentType, TaskStatus, SubtaskStatus)
- [x] Value objects (StreamNames)
- [ ] PostgreSQL DbContext and repositories
- [ ] Redis Streams producer implementation
- [ ] Basic API with POST /tasks endpoint
- [ ] Docker Compose for local services
- [ ] Database migrations

## Development

### Prerequisites
- .NET 8 SDK
- Docker Desktop
- Ollama (for LLM inference)
- PostgreSQL client (optional)

### Build & Test
```bash
# Build solution
dotnet build

# Run tests
dotnet test

# Run API locally
dotnet run --project src/Api

# Watch for changes
dotnet watch --project src/Api
```

### Database Setup
```bash
# Apply migrations
dotnet ef database update --project src/Api

# Add new migration
dotnet ef migrations add MigrationName --project src/Infrastructure --startup-project src/Api
```

### Install Ollama
```bash
# macOS
brew install ollama

# Start service
ollama serve

# Pull model
ollama pull llama3.1:8b
ollama pull nomic-embed-text
```

## Configuration

### appsettings.json
```json
{
  "ConnectionStrings": {
    "PostgreSQL": "Host=localhost;Database=research_pipeline;Username=postgres;Password=postgres",
    "Redis": "localhost:6379"
  },
  "Ollama": {
    "BaseUrl": "http://localhost:11434",
    "Model": "llama3.1:8b"
  },
  "Qdrant": {
    "BaseUrl": "http://localhost:6333"
  }
}
```

## API Endpoints

### POST /api/tasks
Create new research task
```bash
curl -X POST http://localhost:5000/api/tasks \
  -H "Content-Type: application/json" \
  -d '{
    "query": "Research quantum computing breakthroughs in 2024",
    "tenantId": "00000000-0000-0000-0000-000000000001"
  }'
```

Response:
```json
{
  "taskId": "abc-123-def-456",
  "status": "Pending",
  "message": "Task created successfully"
}
```

### GET /api/tasks/{taskId}
Get task status and progress
```bash
curl http://localhost:5000/api/tasks/abc-123-def-456
```

Response:
```json
{
  "taskId": "abc-123-def-456",
  "status": "Running",
  "progress": {
    "total": 5,
    "completed": 2,
    "failed": 0
  },
  "subtasks": [...]
}
```

## Key Features

### 1. Transactional Outbox Pattern
Ensures zero task loss via single PostgreSQL transaction:
- Write task + outbox event atomically
- Relay service polls outbox → dispatches to Redis
- Idempotent and crash-safe

### 2. Exactly-Once Execution
Distributed SETNX locks prevent duplicate processing:
```csharp
var lockKey = $"lock:subtask:{subtaskId}";
var acquired = await redis.StringSetAsync(lockKey, workerId, TimeSpan.FromMinutes(5), When.NotExists);
```

### 3. Event-Driven Dependency Resolution
MediatR-based reactive pattern:
- SubtaskCompleted event published
- Resolver checks DAG dependencies
- Unblocked subtasks dispatched immediately
- No polling overhead

### 4. Multi-Tenancy
Row-level security with tenant isolation:
- `tenant_id` in all tables
- PostgreSQL RLS policies
- Qdrant namespace per tenant

## Monitoring & Observability

### Health Checks
```bash
curl http://localhost:5000/health
```

### OpenTelemetry Tracing
Jaeger UI: http://localhost:16686

### Metrics
- Task success rate
- Average completion time
- Worker queue depth
- LLM token usage

## Troubleshooting

### Worker not consuming messages
```bash
# Check Redis stream
redis-cli XINFO STREAM stream:dataagent

# Check consumer group
redis-cli XINFO GROUPS stream:dataagent
```

### Database connection issues
```bash
# Test PostgreSQL connection
psql -h localhost -U postgres -d research_pipeline
```

### Ollama not responding
```bash
# Check Ollama status
curl http://localhost:11434/api/tags

# Restart Ollama
ollama serve
```

## Learning Objectives

This project demonstrates:
- Event-driven architecture
- Distributed systems patterns (outbox, SETNX locks)
- Graph algorithms (DAG, cycle detection)
- LLM agent orchestration
- Fault tolerance (watchdog, DLQ, retries)
- Production-grade observability

## Next Steps

See [docs/phases.md](docs/phases.md) for detailed implementation roadmap.

Current phase: **Phase 1 - Foundation**
Next phase: **Phase 2 - Planning Engine**

## Documentation

- [Implementation Phases](docs/phases.md)
- [Features & Technical Notes](docs/features-notes-qa.md)
- [Architecture Decisions](docs/features-notes-qa.md#architecture-decisions)
- [Q&A](docs/features-notes-qa.md#questions--answers)

## License

MIT License - Built for learning purposes
