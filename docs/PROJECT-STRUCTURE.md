# Project Structure - Agentic Research Pipeline

```
agentic-research-pipeline/
│
├── 📄 AgenticResearchPipeline.sln          # .NET Solution file
├── 📘 README.md                             # Project overview & quick start
│
├── 📁 src/                                  # Source code
│   ├── 📁 Api/                              # REST API Layer
│   │   ├── Api.csproj
│   │   ├── Program.cs                       # ⚠️ TODO: Configure DI, middleware
│   │   ├── Controllers/                     # ⚠️ TODO: TasksController
│   │   ├── DTOs/                            # ⚠️ TODO: Request/Response models
│   │   └── Middleware/                      # ⚠️ TODO: Auth, tenant context
│   │
│   ├── 📁 Core/                             # Domain Layer ✅ COMPLETE
│   │   ├── Core.csproj
│   │   ├── Entities/
│   │   │   ├── ResearchTask.cs              # ✅ Main task entity
│   │   │   ├── Subtask.cs                   # ✅ Subtask entity
│   │   │   ├── SubtaskDependency.cs         # ✅ DAG edges
│   │   │   └── OutboxEvent.cs               # ✅ Outbox pattern
│   │   ├── Enums/
│   │   │   ├── AgentType.cs                 # ✅ DataAgent/Reasoning/Formatter
│   │   │   ├── ResearchTaskStatus.cs        # ✅ Pending/Running/Completed/Failed
│   │   │   └── SubtaskStatus.cs             # ✅ Task statuses
│   │   ├── Interfaces/
│   │   │   ├── ITaskRepository.cs           # ✅ Task data access
│   │   │   ├── ISubtaskRepository.cs        # ✅ Subtask data access
│   │   │   ├── IOutboxRepository.cs         # ✅ Outbox data access
│   │   │   └── IRedisStreamProducer.cs      # ✅ Redis integration
│   │   └── ValueObjects/
│   │       └── StreamNames.cs               # ✅ Redis stream constants
│   │
│   ├── 📁 Infrastructure/                   # Data Access Layer
│   │   ├── Infrastructure.csproj
│   │   ├── Persistence/                     # ⚠️ TODO: EF Core implementation
│   │   │   ├── AppDbContext.cs              # ⚠️ TODO: DbContext
│   │   │   ├── TaskRepository.cs            # ⚠️ TODO: Task CRUD
│   │   │   ├── SubtaskRepository.cs         # ⚠️ TODO: Subtask CRUD
│   │   │   └── OutboxRepository.cs          # ⚠️ TODO: Outbox CRUD
│   │   ├── Redis/                           # ⚠️ TODO: Redis implementation
│   │   │   └── RedisStreamProducer.cs       # ⚠️ TODO: XADD operations
│   │   └── VectorStore/                     # 🔮 PHASE 7: Qdrant
│   │
│   ├── 📁 Planning/                         # 🔮 PHASE 2: Planning Engine
│   │   ├── Planning.csproj
│   │   ├── LLM/
│   │   │   └── OllamaClient.cs              # 🔮 Ollama API integration
│   │   ├── GraphBuilder/
│   │   │   ├── TaskDecomposer.cs            # 🔮 LLM → DAG
│   │   │   └── CycleDetector.cs             # 🔮 DFS validation
│   │   └── Validators/
│   │
│   ├── 📁 Workers/                          # 🔮 PHASE 3: Worker Services
│   │   ├── Workers.csproj
│   │   ├── DataAgent/
│   │   │   ├── DataAgentWorker.cs           # 🔮 Web scraping, APIs
│   │   │   └── Tools/                       # 🔮 Web scraper, API caller
│   │   ├── ReasoningAgent/
│   │   │   ├── ReasoningAgentWorker.cs      # 🔮 LLM analysis
│   │   │   └── AnalysisEngine.cs            # 🔮 Context + inference
│   │   └── FormatterAgent/
│   │       ├── FormatterAgentWorker.cs      # 🔮 PDF generation
│   │       └── PdfGenerator.cs              # 🔮 QuestPDF
│   │
│   └── 📁 DependencyResolver/               # 🔮 PHASE 4: Event-driven resolver
│       ├── DependencyResolver.csproj
│       ├── Handlers/
│       │   └── SubtaskCompletedHandler.cs   # 🔮 MediatR handler
│       └── Events/
│           └── SubtaskCompletedEvent.cs     # 🔮 Domain event
│
├── 📁 tests/                                # 🔮 PHASE 8: Testing
│   ├── UnitTests/
│   ├── IntegrationTests/
│   └── LoadTests/
│
├── 📁 deployment/                           # Deployment Configuration
│   └── docker/
│       └── docker-compose.yml               # ✅ PostgreSQL, Redis, Qdrant, Jaeger
│
├── 📁 docs/                                 # Documentation ✅ COMPLETE
│   ├── phases.md                            # ✅ 9-phase roadmap
│   ├── features-notes-qa.md                 # ✅ Technical deep dive
│   ├── PHASE1-SUMMARY.md                    # ✅ Current progress
│   └── QUICKSTART.md                        # ✅ Setup guide
│
└── 📁 scripts/                              # Database Scripts
    └── setup-db.sql                         # ✅ PostgreSQL schema


Legend:
✅ COMPLETE     - Implementation done
⚠️ TODO         - Phase 1 remaining tasks
🔮 PHASE X      - Future phase implementation
```

## Statistics

### Code Files
- **C# Files**: 13 (Core domain complete)
- **Project Files**: 6 (.csproj)
- **Solution Files**: 1 (.sln)
- **Config Files**: 1 (docker-compose.yml)
- **SQL Scripts**: 1 (setup-db.sql)
- **Documentation**: 5 markdown files

### Lines of Code (Approximate)
- **Domain Models**: ~150 LOC
- **Interfaces**: ~80 LOC
- **Enums**: ~30 LOC
- **SQL Schema**: ~200 LOC
- **Documentation**: ~15,000 words
- **Total**: ~460 LOC (excluding docs)

### NuGet Packages
- **Infrastructure**: 3 packages (EF Core, Redis, Dapper)
- **API**: 2 packages (EF Design, Swagger)
- **DependencyResolver**: 1 package (MediatR)
- **Total**: 6 direct dependencies

### Docker Services
- PostgreSQL 16 (production database)
- Redis 7 (message queue)
- Qdrant (vector store)
- Jaeger (distributed tracing)
- pgAdmin (PostgreSQL GUI)
- Redis Commander (Redis GUI)
- **Total**: 6 services

## Phase 1 Completion Status

### ✅ Completed (70%)
1. Solution structure with 6 projects
2. Domain models (4 entities)
3. Core interfaces (4 repositories)
4. Enums and value objects
5. PostgreSQL schema with functions
6. Docker Compose configuration
7. Comprehensive documentation

### ⚠️ Remaining (30%)
1. Infrastructure layer implementation
   - AppDbContext (EF Core)
   - Repository implementations (3 files)
   - RedisStreamProducer
   
2. API layer implementation
   - TasksController
   - DTOs (2 files)
   - Program.cs configuration
   
3. Database migrations
   - EF Core migration creation
   - Migration application
   
4. Integration testing
   - API endpoint testing
   - Database verification

### 🔮 Future Phases (Phases 2-9)
- Phase 2: Planning Engine (Ollama integration)
- Phase 3: Worker Infrastructure (BackgroundService)
- Phase 4: Dependency Resolution (MediatR events)
- Phase 5: Fault Tolerance (Watchdog, DLQ)
- Phase 6: Observability (OpenTelemetry)
- Phase 7: Vector Store & Multi-tenancy
- Phase 8: Testing & Optimization
- Phase 9: Documentation & Production Readiness

## Key Directories Explained

### `/src/Core` - The Brain
Contains pure domain logic with ZERO dependencies on infrastructure.
Think of it as the "business rules" that never change regardless of database or framework.

### `/src/Infrastructure` - The Hands
Implements interfaces defined in Core. Talks to PostgreSQL, Redis, Qdrant.
Can be swapped out without changing Core.

### `/src/Api` - The Face
REST API that users interact with. Orchestrates Core and Infrastructure.
Returns HTTP responses, validates input, handles auth.

### `/src/Planning` - The Strategist
Takes user query → asks LLM → builds DAG of subtasks.
Pure algorithmic code (LLM prompting, graph validation).

### `/src/Workers` - The Workforce
Background services that execute subtasks. Run 24/7 consuming from Redis.
Each worker type (Data/Reasoning/Formatter) has specialized skills.

### `/src/DependencyResolver` - The Coordinator
Listens to "task completed" events → checks DAG → unblocks dependent tasks.
Event-driven, no polling, lightning fast.

## Next Session Plan (5 hours)

### Hour 1: Infrastructure (Repositories)
- Create AppDbContext with EF Core
- Implement TaskRepository
- Implement SubtaskRepository
- Implement OutboxRepository

### Hour 2: Infrastructure (Redis)
- Create RedisStreamProducer
- Test XADD operations
- Verify connection pooling

### Hour 3: API Layer
- Create TasksController
- Create DTOs
- Configure dependency injection
- Add health check endpoint

### Hour 4: Database & Testing
- Create EF Core migration
- Apply to PostgreSQL
- Test API with curl/Postman
- Verify data in database

### Hour 5: Polish & Documentation
- Fix any bugs
- Add XML comments
- Update README with new endpoints
- Commit to Git (optional)

## Commands Cheat Sheet

```bash
# Build
dotnet build

# Run API
dotnet run --project src/Api

# Run with hot reload
dotnet watch --project src/Api

# Start Docker services
cd deployment/docker && docker-compose up -d

# View logs
docker-compose logs -f

# Database migration
dotnet ef migrations add InitialCreate --project src/Infrastructure --startup-project src/Api
dotnet ef database update --project src/Api

# Test API
curl -X POST http://localhost:5000/api/tasks -H "Content-Type: application/json" -d '{"query":"Test"}'
```

---

**Status**: Phase 1 Foundation - 70% Complete
**Ready for**: Infrastructure implementation
**Build Status**: ✅ Success (0 warnings, 0 errors)
