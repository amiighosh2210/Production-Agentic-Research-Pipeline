# Implementation Phases - Agentic Research Pipeline

## Project Configuration
- **LLM**: Ollama (local, free)
- **Scale**: Learning/Development environment
- **Tools**: All agent tools (web scraping, APIs, file processing)
- **Deployment**: Local only
- **Multi-tenancy**: Local demonstration of tenant isolation
- **Budget**: Zero-cost learning project

---

## Phase 1: Foundation (Current Phase)
**Goal**: Set up core infrastructure and basic API

### Tasks
- [x] Create .NET 8 solution structure
- [ ] Configure PostgreSQL schema (tasks, subtasks, DAG, outbox)
- [ ] Implement basic Web API with POST /tasks endpoint
- [ ] Set up Redis Streams connection
- [ ] Create domain models (Task, Subtask, DAG)
- [ ] Implement core interfaces (ITaskRepository, IRedisStreamProducer)
- [ ] Add health check endpoint
- [ ] Set up Docker Compose for local services

### Deliverables
1. Working .NET 8 Web API project
2. PostgreSQL database with complete schema
3. Redis connection configured
4. Basic task creation endpoint returning 202 + task_id
5. Domain models and repository interfaces
6. Docker Compose file (PostgreSQL + Redis + Qdrant)

### Success Criteria
- Can POST /tasks and get 202 response with task_id
- Task persisted in PostgreSQL with PENDING status
- Outbox event created in same transaction
- Health endpoint returns 200 with service status

---

## Phase 2: Planning Engine
**Goal**: Integrate Ollama and implement task decomposition

### Tasks
- [ ] Install and configure Ollama locally
- [ ] Create LLM client wrapper for Ollama API
- [ ] Implement prompt templates for task decomposition
- [ ] Build DAG builder from LLM JSON output
- [ ] Implement cycle detection (DFS algorithm)
- [ ] Create planning service orchestrator
- [ ] Implement outbox relay pattern
- [ ] Add validation for subtask types (DataAgent/ReasoningAgent/FormatterAgent)

### Deliverables
1. Ollama integration service
2. Task decomposition engine
3. DAG validator with cycle detection
4. Planning service that writes to DB + outbox
5. Outbox relay background service
6. Unit tests for DAG validation

### Success Criteria
- Research query → LLM → valid DAG of subtasks
- No cycles in generated DAGs
- Subtasks stored with dependencies in PostgreSQL
- Outbox relay dispatches to Redis Streams
- Planning completes in <5 seconds

---

## Phase 3: Worker Infrastructure
**Goal**: Build specialized agent workers

### Tasks
- [ ] Create base BackgroundService worker template
- [ ] Implement Redis Streams consumer (XREADGROUP)
- [ ] Build DataAgent worker with tools:
  - Web scraping (HtmlAgilityPack)
  - HTTP API calls
  - File reading/parsing
- [ ] Build ReasoningAgent worker:
  - Ollama integration for analysis
  - Context aggregation
  - Inference generation
- [ ] Build FormatterAgent worker:
  - PDF generation (QuestPDF)
  - Markdown formatting
  - Result structuring
- [ ] Implement SETNX distributed locking
- [ ] Add XACK after successful processing
- [ ] Result persistence to PostgreSQL

### Deliverables
1. Three specialized worker services
2. Tool execution framework for DataAgent
3. LLM reasoning loop for ReasoningAgent
4. PDF generation for FormatterAgent
5. Distributed lock implementation
6. Worker graceful shutdown handling

### Success Criteria
- Workers consume from typed Redis Streams
- DataAgent can scrape web pages and call APIs
- ReasoningAgent uses Ollama for analysis
- FormatterAgent generates PDF reports
- SETNX prevents duplicate processing
- Workers respect cancellation tokens

---

## Phase 4: Dependency Resolution
**Goal**: Enable parallel execution with dependency management

### Tasks
- [ ] Implement SubtaskCompleted event with MediatR
- [ ] Create dependency resolver handler
- [ ] Build DAG traversal logic (check all dependencies completed)
- [ ] Implement dispatcher for newly unblocked subtasks
- [ ] Add Synthesis Agent for final aggregation
- [ ] Create result aggregation logic
- [ ] Implement final report generation
- [ ] Add task status updates (RUNNING → COMPLETED)

### Deliverables
1. Event-driven dependency resolver
2. DAG traversal engine
3. Synthesis Agent implementation
4. Result aggregation service
5. Final report generation
6. Integration tests for parallel execution

### Success Criteria
- Subtasks execute in parallel when dependencies allow
- Synthesis Agent triggers only after all subtasks complete
- Final report aggregates all subtask results
- 10-subtask DAG completes in <90 seconds
- No deadlocks or race conditions

---

## Phase 5: Fault Tolerance
**Goal**: Make system resilient to failures

### Tasks
- [ ] Build Watchdog BackgroundService
- [ ] Implement XPENDING scanning for stuck messages
- [ ] Create requeue logic for timed-out subtasks
- [ ] Implement retry mechanism with exponential backoff
- [ ] Build Dead Letter Queue (DLQ)
- [ ] Add failure reason logging
- [ ] Implement circuit breaker for external APIs
- [ ] Create manual retry endpoint for DLQ items
- [ ] Add health checks for worker pools

### Deliverables
1. Watchdog service (scans every minute)
2. Automatic requeue for tasks >5min in RUNNING
3. DLQ after 3 failed attempts
4. Retry logic with backoff
5. Circuit breaker for tool calls
6. Admin API for DLQ management

### Success Criteria
- Crashed worker tasks automatically requeued
- 3 retries before moving to DLQ
- Watchdog detects and recovers stuck tasks
- Circuit breaker prevents cascade failures
- 99%+ task success rate in failure scenarios

---

## Phase 6: Observability
**Goal**: Add comprehensive monitoring and tracing

### Tasks
- [ ] Configure OpenTelemetry SDK
- [ ] Add distributed tracing with Activity API
- [ ] Implement task_id propagation across all services
- [ ] Create custom metrics:
  - Time to first token (TTFT)
  - Token counts per LLM call
  - Task success rate
  - Worker queue depth
- [ ] Add structured logging with Serilog
- [ ] Create log correlation with trace IDs
- [ ] Set up Jaeger for trace visualization
- [ ] Build Prometheus metrics exporter
- [ ] Create Grafana dashboards

### Deliverables
1. OpenTelemetry instrumentation
2. Distributed traces with spans per subtask
3. Custom metrics collection
4. Serilog structured logging
5. Jaeger integration
6. Grafana dashboard templates

### Success Criteria
- Can trace complete request flow from API → workers → completion
- TTFT and token metrics available per LLM call
- Logs correlated with trace IDs
- Grafana shows real-time queue depth and success rate
- Performance bottlenecks easily identifiable

---

## Phase 7: Vector Store & Advanced Features
**Goal**: Add semantic search and multi-tenancy

### Tasks
- [ ] Set up Qdrant collection with tenant namespaces
- [ ] Create embedding service (Ollama embeddings)
- [ ] Implement document chunking strategy
- [ ] Build vector upsert on DataAgent completion
- [ ] Add semantic search tool for ReasoningAgent
- [ ] Implement tenant isolation in database (tenant_id column)
- [ ] Add tenant context to all queries
- [ ] Create tenant management API
- [ ] Build context retrieval for ReasoningAgent
- [ ] Add citation tracking in reports

### Deliverables
1. Qdrant integration with tenant isolation
2. Embedding generation service
3. Semantic search tool for agents
4. Multi-tenant database schema
5. Tenant management endpoints
6. Citation-backed research reports

### Success Criteria
- Each tenant has isolated Qdrant namespace
- ReasoningAgent retrieves relevant context from vectors
- Database queries respect tenant boundaries
- Reports include source citations
- Semantic search returns relevant chunks

---

## Phase 8: Testing & Optimization
**Goal**: Ensure production-grade quality

### Tasks
- [ ] Write unit tests (>80% coverage):
  - Domain models
  - DAG validation
  - Dependency resolver
- [ ] Create integration tests:
  - API → Database flow
  - Worker → Redis → Database flow
  - End-to-end task completion
- [ ] Build load tests with k6:
  - 100 concurrent tasks
  - DAG complexity variations
  - Failure injection
- [ ] Performance profiling with dotnet-trace
- [ ] Optimize PostgreSQL queries (indexes, EXPLAIN ANALYZE)
- [ ] Tune Redis consumer group settings
- [ ] Optimize Ollama parameters (context window, temperature)
- [ ] Memory profiling and leak detection

### Deliverables
1. Comprehensive test suite (unit + integration)
2. Load testing scenarios with k6
3. Performance optimization report
4. Database indexing strategy
5. Tuned configuration parameters
6. Memory and CPU profiling results

### Success Criteria
- 80%+ code coverage
- All integration tests pass
- System handles 100 concurrent tasks
- <90 second end-to-end for 10-subtask DAG
- No memory leaks after 1000 tasks
- PostgreSQL queries optimized with indexes

---

## Phase 9: Documentation & Production Readiness
**Goal**: Complete documentation and deployment automation

### Tasks
- [ ] Write comprehensive README
- [ ] Create API documentation (OpenAPI/Swagger)
- [ ] Document architecture decisions (ADR format)
- [ ] Create runbook for operations
- [ ] Write troubleshooting guide
- [ ] Build Docker images for all services
- [ ] Create Docker Compose for production
- [ ] Add environment-based configuration
- [ ] Implement secrets management
- [ ] Create deployment scripts
- [ ] Add monitoring alerts configuration
- [ ] Write backup/restore procedures

### Deliverables
1. Complete project README
2. OpenAPI specification
3. Architecture decision records
4. Operations runbook
5. Dockerized services
6. Production Docker Compose
7. Configuration management
8. Deployment automation

### Success Criteria
- New developer can set up project in <30 minutes
- All API endpoints documented with examples
- Runbook covers common failure scenarios
- Docker Compose brings up entire stack
- Configuration externalized for environments
- Deployment fully automated

---

## Timeline Summary

| Phase | Duration | Complexity | Dependencies |
|-------|----------|------------|--------------|
| Phase 1 | 3-4 days | Medium | None |
| Phase 2 | 4-5 days | High | Phase 1 |
| Phase 3 | 5-6 days | High | Phase 1, 2 |
| Phase 4 | 4-5 days | High | Phase 3 |
| Phase 5 | 3-4 days | Medium | Phase 4 |
| Phase 6 | 3-4 days | Medium | Phase 4 |
| Phase 7 | 4-5 days | Medium | Phase 3 |
| Phase 8 | 5-6 days | High | All |
| Phase 9 | 3-4 days | Low | All |

**Total Estimated Time**: 34-43 days (6-8 weeks)

---

## Learning Objectives by Phase

### Phase 1
- .NET 8 minimal APIs
- PostgreSQL schema design
- Transactional outbox pattern
- Docker Compose orchestration

### Phase 2
- Ollama API integration
- LLM prompt engineering
- Graph algorithms (cycle detection)
- Event sourcing patterns

### Phase 3
- .NET BackgroundService
- Redis Streams consumer groups
- Distributed systems (SETNX locks)
- Tool-calling patterns for agents

### Phase 4
- Event-driven architecture (MediatR)
- DAG traversal and dependency resolution
- Parallel task orchestration
- Result aggregation strategies

### Phase 5
- Fault tolerance patterns
- Circuit breaker implementation
- Dead letter queues
- Watchdog patterns

### Phase 6
- OpenTelemetry instrumentation
- Distributed tracing
- Metrics and observability
- Performance monitoring

### Phase 7
- Vector databases (Qdrant)
- Semantic search with embeddings
- Multi-tenancy patterns
- Context retrieval for RAG

### Phase 8
- Test-driven development
- Load testing strategies
- Performance optimization
- Profiling and diagnostics

### Phase 9
- Technical documentation
- DevOps practices
- Container orchestration
- Production deployment
