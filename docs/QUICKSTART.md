# Quick Start Guide

## Prerequisites Check

Before starting, ensure you have:
- [ ] .NET 8 SDK installed (`dotnet --version`)
- [ ] Docker Desktop running
- [ ] 8GB RAM available for Docker
- [ ] Git (optional, for version control)

## Step-by-Step Setup (10 minutes)

### 1. Verify Project Structure (1 min)
```bash
cd /Users/amiteshkumar/Desktop/presonal_work/python-projects/agentic-research-pipeline

# Check solution builds
dotnet build
# Expected: "Build succeeded. 0 Warning(s), 0 Error(s)"
```

### 2. Start Infrastructure Services (3 min)
```bash
cd deployment/docker
docker-compose up -d

# Wait for services to be healthy
docker-compose ps
# All services should show "healthy" or "Up"
```

### 3. Verify Services are Running (2 min)
```bash
# PostgreSQL
docker exec research-pipeline-postgres pg_isready -U postgres
# Expected: "postgres:5432 - accepting connections"

# Redis
docker exec research-pipeline-redis redis-cli ping
# Expected: "PONG"

# Qdrant
curl http://localhost:6333/health
# Expected: {"title":"qdrant - vector search engine"...}
```

### 4. Initialize Database (1 min)
```bash
# The schema is automatically loaded via docker-compose
# Verify tables exist:
docker exec -it research-pipeline-postgres psql -U postgres -d research_pipeline -c "\dt"

# Expected output:
#              List of relations
#  Schema |         Name           | Type  |  Owner
# --------+------------------------+-------+----------
#  public | outbox_events          | table | postgres
#  public | subtask_dependencies   | table | postgres
#  public | subtasks               | table | postgres
#  public | tasks                  | table | postgres
```

### 5. Access GUI Tools (Optional)
- **pgAdmin** (PostgreSQL): http://localhost:5050
  - Email: `admin@research-pipeline.local`
  - Password: `admin`
  - Add server: `postgres:5432`, user: `postgres`, password: `postgres`

- **Redis Commander**: http://localhost:8081
  - Automatically connected to Redis

- **Jaeger** (Tracing): http://localhost:16686
  - Will show traces once API is running

### 6. Current Phase 1 Status
The project is **70% complete** in Phase 1. Here's what works:

✅ **Working**:
- Solution builds successfully
- Domain models defined
- PostgreSQL schema created
- Docker services running
- Documentation complete

⏳ **In Progress** (Next ~5 hours):
- Infrastructure layer (repositories)
- API controllers
- EF Core migrations
- Integration tests

## What You Can Do Now

### 1. Explore the Database Schema
```bash
# Connect to PostgreSQL
docker exec -it research-pipeline-postgres psql -U postgres -d research_pipeline

# View tasks table
\d tasks

# View subtasks table
\d subtasks

# View dependencies
\d subtask_dependencies

# View helper functions
\df

# Exit
\q
```

### 2. Explore Redis
```bash
# Connect to Redis
docker exec -it research-pipeline-redis redis-cli

# Check if streams exist (none yet until workers run)
XINFO STREAMS

# Exit
exit
```

### 3. Review the Code
```bash
# Domain models
ls src/Core/Entities/

# Interfaces
ls src/Core/Interfaces/

# Enums
ls src/Core/Enums/
```

### 4. Read Documentation
- **Implementation Roadmap**: `docs/phases.md`
- **Technical Deep Dive**: `docs/features-notes-qa.md`
- **Phase 1 Summary**: `docs/PHASE1-SUMMARY.md`

## Next Steps to Complete Phase 1

### Task 1: Implement Infrastructure Layer (~2 hours)

Create these files in `src/Infrastructure/`:

1. **Persistence/AppDbContext.cs**
```csharp
using Microsoft.EntityFrameworkCore;
using Core.Entities;

public class AppDbContext : DbContext
{
    public DbSet<ResearchTask> Tasks { get; set; }
    public DbSet<Subtask> Subtasks { get; set; }
    public DbSet<SubtaskDependency> SubtaskDependencies { get; set; }
    public DbSet<OutboxEvent> OutboxEvents { get; set; }
    
    // Configure relationships and constraints
}
```

2. **Persistence/TaskRepository.cs**
3. **Persistence/SubtaskRepository.cs**
4. **Persistence/OutboxRepository.cs**
5. **Redis/RedisStreamProducer.cs**

### Task 2: Implement API Layer (~1 hour)

Create these files in `src/Api/`:

1. **Controllers/TasksController.cs** - POST /api/tasks endpoint
2. **DTOs/CreateTaskRequest.cs** - Input validation
3. **DTOs/TaskResponse.cs** - Response model
4. **Program.cs updates** - Dependency injection configuration

### Task 3: Database Migrations (~30 min)
```bash
# Add migration
dotnet ef migrations add InitialCreate --project src/Infrastructure --startup-project src/Api

# Apply migration
dotnet ef database update --project src/Api
```

### Task 4: Test the API (~1 hour)
```bash
# Run API
dotnet run --project src/Api

# Test endpoint
curl -X POST http://localhost:5000/api/tasks \
  -H "Content-Type: application/json" \
  -d '{"query": "Research AI trends 2024", "tenantId": "00000000-0000-0000-0000-000000000001"}'
```

## Troubleshooting

### Docker services won't start
```bash
# Check Docker is running
docker ps

# Restart Docker Desktop
# Try again: docker-compose up -d
```

### PostgreSQL connection refused
```bash
# Check if port 5432 is already in use
lsof -i :5432

# If another PostgreSQL is running, stop it or change port in docker-compose.yml
```

### Build errors
```bash
# Clean and rebuild
dotnet clean
dotnet restore
dotnet build
```

### NuGet package issues
```bash
# Clear package cache
dotnet nuget locals all --clear

# Restore again
dotnet restore
```

## Learning Path

### Phase 1 - Foundation (Current)
**Goal**: Working API that accepts tasks and persists to database

**Time**: 8-10 hours total (70% done)

**Skills**: .NET Web API, Entity Framework Core, PostgreSQL, Docker

### Phase 2 - Planning Engine (Next)
**Goal**: LLM decomposes queries into DAG of subtasks

**Time**: 10-12 hours

**Skills**: Ollama integration, LLM prompting, Graph algorithms

### Phase 3 - Workers (After Phase 2)
**Goal**: Background services execute subtasks in parallel

**Time**: 12-15 hours

**Skills**: BackgroundService, Redis Streams, Distributed locks

## Resources

### Official Documentation
- .NET 8: https://learn.microsoft.com/en-us/dotnet/
- Entity Framework Core: https://learn.microsoft.com/en-us/ef/core/
- Redis: https://redis.io/docs/
- PostgreSQL: https://www.postgresql.org/docs/

### Tools
- **DBeaver**: Free PostgreSQL GUI (alternative to pgAdmin)
- **Postman**: API testing (alternative to curl)
- **Visual Studio Code**: Recommended IDE with C# extension

### Community
- .NET Discord: https://aka.ms/dotnet-discord
- r/dotnet: https://reddit.com/r/dotnet

## Success Checklist

After completing Phase 1, you should be able to:
- [ ] Start all Docker services without errors
- [ ] Build the solution successfully
- [ ] Apply EF Core migrations to PostgreSQL
- [ ] POST a task to the API and get 202 response
- [ ] Query PostgreSQL and see the task record
- [ ] See outbox event created in same transaction
- [ ] Access Swagger UI at http://localhost:5000/swagger

## Getting Help

If you're stuck:
1. Check `docs/features-notes-qa.md` for common issues
2. Review `docs/PHASE1-SUMMARY.md` for what's completed
3. Verify Docker services with `docker-compose ps`
4. Check application logs: `dotnet run --project src/Api` output
5. Examine database state with pgAdmin

---

**Current Status**: Foundation 70% complete
**Next Session**: Implement repositories and API (5 hours)
**Ready to Code**: ✅ Yes! Infrastructure is ready.
