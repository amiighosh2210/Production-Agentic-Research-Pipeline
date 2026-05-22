# 🏢 Multi-Tenancy Implementation Status

## ❌ Multi-Tenancy is NOT Fully Implemented

**Current Status:** TenantId field exists but **NO isolation is enforced**

---

## 📊 What IS Implemented

### ✅ Database Schema (Partial)

| Feature | Status | Details |
|---------|--------|---------|
| **TenantId Column** | ✅ Exists | `tenant_id UUID NOT NULL` in tasks table |
| **Index on TenantId** | ✅ Created | `idx_tasks_tenant` for performance |
| **TenantId in Entity** | ✅ Defined | `ResearchTask.TenantId` property |
| **API Accepts TenantId** | ✅ Partial | Optional in `CreateTaskRequest` |
| **Default TenantId** | ✅ Set | Falls back to `00000000-0000-0000-0000-000000000001` |

---

## ❌ What is NOT Implemented

| Feature | Status | Impact |
|---------|--------|--------|
| **Row-Level Security (RLS)** | ❌ Not Enabled | All tenants can see all data! |
| **EF Core Query Filters** | ❌ Not Implemented | Queries don't filter by tenant |
| **Tenant Middleware** | ❌ Missing | No tenant extracted from headers |
| **Tenant Context** | ❌ Missing | No way to get current tenant |
| **Repository Filtering** | ❌ Missing | Repositories don't filter by tenant |
| **Redis Stream Isolation** | ❌ Missing | Streams are shared across tenants |

---

## 🔍 Current Implementation Details

### 1. Database Schema

**File:** `src/Core/Entities/ResearchTask.cs`

```csharp
public class ResearchTask
{
    public Guid TaskId { get; set; }
    public Guid TenantId { get; set; }  // ← Field exists but not enforced
    public string Query { get; set; } = string.Empty;
    // ...
}
```

**Migration:**
```sql
-- Table has tenant_id column
CREATE TABLE tasks (
    task_id UUID PRIMARY KEY,
    tenant_id UUID NOT NULL,  -- ← Column exists
    query TEXT NOT NULL,
    status TEXT NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    completed_at TIMESTAMPTZ,
    metadata JSONB
);

-- Index exists for performance
CREATE INDEX idx_tasks_tenant ON tasks(tenant_id);  -- ← Index exists
```

**Current RLS Status:**
```sql
-- Check if RLS is enabled
SELECT tablename, rowsecurity FROM pg_tables WHERE schemaname = 'public';

-- Result: rowsecurity = FALSE for all tables ❌
-- No policies defined
```

---

### 2. API Controller

**File:** `src/Api/Controllers/TasksController.cs:46`

```csharp
[HttpPost]
public async Task<ActionResult<TaskResponse>> CreateTask([FromBody] CreateTaskRequest request)
{
    // Uses default tenant if not provided
    var tenantId = request.TenantId ?? new Guid("00000000-0000-0000-0000-000000000001");
    
    var task = new ResearchTask
    {
        Query = request.Query,
        TenantId = tenantId,  // ← Stored but not used for filtering
        Status = ResearchTaskStatus.Pending
    };
    
    task = await _taskRepository.CreateAsync(task);
    // ...
}
```

**Problems:**
1. ❌ TenantId is optional (can be null)
2. ❌ Falls back to hardcoded default tenant
3. ❌ No validation of tenant ownership
4. ❌ No tenant context from authentication

---

### 3. Repository Queries

**File:** `src/Infrastructure/Persistence/TaskRepository.cs`

```csharp
public async Task<ResearchTask?> GetByIdAsync(Guid taskId)
{
    return await _context.Tasks
        .Include(t => t.Subtasks)
        .FirstOrDefaultAsync(t => t.TaskId == taskId);
        // ❌ Missing: .Where(t => t.TenantId == currentTenantId)
}

public async Task<List<ResearchTask>> GetAllAsync()
{
    return await _context.Tasks
        .Include(t => t.Subtasks)
        .OrderByDescending(t => t.CreatedAt)
        .ToListAsync();
        // ❌ Returns ALL tasks from ALL tenants!
}
```

**Security Issue:** Any user can access any tenant's data by guessing task IDs!

---

## 🔓 Current Security Holes

### Critical Issues:

1. **No Tenant Isolation**
   ```bash
   # Tenant A creates a task
   curl -X POST http://localhost:5133/api/Tasks \
     -d '{"query": "Secret research", "tenantId": "tenant-a-uuid"}'
   # Returns: taskId = "abc-123"
   
   # Tenant B can access Tenant A's task! ❌
   curl http://localhost:5133/api/Tasks/abc-123
   # Returns: Full task data including "Secret research"
   ```

2. **Shared Redis Streams**
   ```bash
   # All tenants use same Redis stream
   planning-engine:task-created   # ← Shared across tenants ❌
   workers:subtask-created        # ← Shared across tenants ❌
   ```

3. **No Authentication**
   - No middleware to extract tenant from JWT
   - No HTTP header for tenant (e.g., X-Tenant-ID)
   - No validation of tenant ownership

4. **Database RLS Disabled**
   ```sql
   -- Anyone with DB access can see all data
   SELECT * FROM tasks;  -- Returns ALL tenants' data ❌
   ```

---

## ✅ How to Implement Full Multi-Tenancy

### Phase 1: Tenant Context (Required First)

#### Step 1.1: Create Tenant Context Service

**File:** `src/Core/Interfaces/ITenantContext.cs`

```csharp
namespace Core.Interfaces;

public interface ITenantContext
{
    Guid GetTenantId();
    void SetTenantId(Guid tenantId);
}
```

**File:** `src/Infrastructure/Services/TenantContext.cs`

```csharp
using Core.Interfaces;

namespace Infrastructure.Services;

public class TenantContext : ITenantContext
{
    private Guid _tenantId;

    public Guid GetTenantId()
    {
        if (_tenantId == Guid.Empty)
            throw new InvalidOperationException("Tenant context not set");
        return _tenantId;
    }

    public void SetTenantId(Guid tenantId)
    {
        _tenantId = tenantId;
    }
}
```

**Register in DI:**

```csharp
// src/Api/Program.cs
builder.Services.AddScoped<ITenantContext, TenantContext>();
```

---

#### Step 1.2: Create Tenant Middleware

**File:** `src/Api/Middleware/TenantMiddleware.cs`

```csharp
using Core.Interfaces;

namespace Api.Middleware;

public class TenantMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<TenantMiddleware> _logger;

    public TenantMiddleware(RequestDelegate next, ILogger<TenantMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext)
    {
        // Option 1: From HTTP header
        if (context.Request.Headers.TryGetValue("X-Tenant-ID", out var tenantIdHeader))
        {
            if (Guid.TryParse(tenantIdHeader, out var tenantId))
            {
                tenantContext.SetTenantId(tenantId);
                _logger.LogInformation("Tenant context set from header: {TenantId}", tenantId);
            }
            else
            {
                context.Response.StatusCode = 400;
                await context.Response.WriteAsJsonAsync(new { error = "Invalid tenant ID format" });
                return;
            }
        }
        // Option 2: From JWT claim (if using authentication)
        else if (context.User.Identity?.IsAuthenticated == true)
        {
            var tenantClaim = context.User.FindFirst("tenant_id")?.Value;
            if (tenantClaim != null && Guid.TryParse(tenantClaim, out var tenantId))
            {
                tenantContext.SetTenantId(tenantId);
                _logger.LogInformation("Tenant context set from JWT: {TenantId}", tenantId);
            }
            else
            {
                context.Response.StatusCode = 403;
                await context.Response.WriteAsJsonAsync(new { error = "Tenant not found in token" });
                return;
            }
        }
        // Option 3: Default for development (remove in production!)
        else
        {
            var defaultTenant = new Guid("00000000-0000-0000-0000-000000000001");
            tenantContext.SetTenantId(defaultTenant);
            _logger.LogWarning("Using default tenant for unauthenticated request: {TenantId}", defaultTenant);
        }

        await _next(context);
    }
}

// Extension method for easy registration
public static class TenantMiddlewareExtensions
{
    public static IApplicationBuilder UseTenantContext(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<TenantMiddleware>();
    }
}
```

**Register Middleware:**

```csharp
// src/Api/Program.cs (after app is built)
app.UseTenantContext();  // ← Add BEFORE controllers
app.UseAuthorization();
app.MapControllers();
```

---

### Phase 2: EF Core Query Filters (Application-Level Isolation)

#### Step 2.1: Add Global Query Filter

**File:** `src/Infrastructure/Persistence/AppDbContext.cs`

```csharp
public class AppDbContext : DbContext
{
    private readonly ITenantContext _tenantContext;

    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        ITenantContext tenantContext) : base(options)
    {
        _tenantContext = tenantContext;
    }

    public DbSet<ResearchTask> Tasks { get; set; }
    public DbSet<Subtask> Subtasks { get; set; }
    // ...

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Global query filter for multi-tenancy
        modelBuilder.Entity<ResearchTask>()
            .HasQueryFilter(t => t.TenantId == _tenantContext.GetTenantId());

        // Note: Subtasks inherit tenant from parent task via foreign key
        // But you can add explicit filter if needed:
        // modelBuilder.Entity<Subtask>()
        //     .HasQueryFilter(s => s.Task.TenantId == _tenantContext.GetTenantId());

        // ... rest of configuration
    }
}
```

**Result:** All queries automatically filtered by tenant!

```csharp
// This query now automatically filters by current tenant
var task = await _context.Tasks.FirstOrDefaultAsync(t => t.TaskId == taskId);

// Generated SQL:
// SELECT * FROM tasks WHERE task_id = @taskId AND tenant_id = @currentTenantId
```

---

#### Step 2.2: Update Controller to Use Tenant Context

**File:** `src/Api/Controllers/TasksController.cs`

```csharp
public class TasksController : ControllerBase
{
    private readonly ITaskRepository _taskRepository;
    private readonly ITenantContext _tenantContext;  // ← Add this

    public TasksController(
        ITaskRepository taskRepository,
        ITenantContext tenantContext,  // ← Inject
        // ... other dependencies
    )
    {
        _taskRepository = taskRepository;
        _tenantContext = tenantContext;
    }

    [HttpPost]
    public async Task<ActionResult<TaskResponse>> CreateTask([FromBody] CreateTaskRequest request)
    {
        // Get tenant from context (set by middleware)
        var tenantId = _tenantContext.GetTenantId();

        // Ignore tenantId from request body (security!)
        // if (request.TenantId.HasValue && request.TenantId.Value != tenantId)
        // {
        //     return Forbidden("Cannot create task for different tenant");
        // }

        var task = new ResearchTask
        {
            Query = request.Query,
            TenantId = tenantId,  // ← From context, not request!
            Status = ResearchTaskStatus.Pending
        };

        task = await _taskRepository.CreateAsync(task);
        // ...
    }

    [HttpGet("{taskId}")]
    public async Task<ActionResult<TaskStatusResponse>> GetTask(Guid taskId)
    {
        // Query filter automatically applies tenant filter
        var task = await _taskRepository.GetByIdAsync(taskId);
        
        if (task == null)
        {
            // Either doesn't exist OR belongs to different tenant
            return NotFound(new { error = "Task not found", taskId });
        }

        // Task is guaranteed to belong to current tenant!
        // ...
    }
}
```

---

### Phase 3: PostgreSQL Row-Level Security (Database-Level Isolation)

#### Step 3.1: Enable RLS on Tables

**File:** `scripts/enable-rls.sql`

```sql
-- Enable RLS on tasks table
ALTER TABLE tasks ENABLE ROW LEVEL SECURITY;
ALTER TABLE subtasks ENABLE ROW LEVEL SECURITY;
ALTER TABLE outbox_events ENABLE ROW LEVEL SECURITY;
ALTER TABLE dead_letter_queue ENABLE ROW LEVEL SECURITY;

-- Create policy: Users can only see their tenant's data
CREATE POLICY tenant_isolation_policy ON tasks
    FOR ALL
    USING (tenant_id = current_setting('app.current_tenant_id')::uuid);

CREATE POLICY tenant_isolation_policy ON subtasks
    FOR ALL
    USING (
        task_id IN (
            SELECT task_id FROM tasks 
            WHERE tenant_id = current_setting('app.current_tenant_id')::uuid
        )
    );

-- Similar policies for other tables
CREATE POLICY tenant_isolation_policy ON outbox_events
    FOR ALL
    USING (
        aggregate_id IN (
            SELECT task_id FROM tasks 
            WHERE tenant_id = current_setting('app.current_tenant_id')::uuid
        )
    );
```

---

#### Step 3.2: Set Tenant Context in PostgreSQL Connection

**File:** `src/Infrastructure/Persistence/AppDbContext.cs`

```csharp
public class AppDbContext : DbContext
{
    private readonly ITenantContext _tenantContext;

    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        ITenantContext tenantContext) : base(options)
    {
        _tenantContext = tenantContext;
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        // Set PostgreSQL session variable before any query
        var tenantId = _tenantContext.GetTenantId();
        await Database.ExecuteSqlRawAsync(
            $"SET LOCAL app.current_tenant_id = '{tenantId}'",
            cancellationToken
        );

        return await base.SaveChangesAsync(cancellationToken);
    }

    // Also override for synchronous SaveChanges
    public override int SaveChanges()
    {
        var tenantId = _tenantContext.GetTenantId();
        Database.ExecuteSqlRaw($"SET LOCAL app.current_tenant_id = '{tenantId}'");
        return base.SaveChanges();
    }
}
```

**Alternative: Set at connection level**

```csharp
// In connection string or before each query
using var connection = new NpgsqlConnection(connectionString);
await connection.OpenAsync();
using var cmd = new NpgsqlCommand($"SET app.current_tenant_id = '{tenantId}'", connection);
await cmd.ExecuteNonQueryAsync();
```

---

### Phase 4: Redis Stream Isolation

#### Step 4.1: Namespace Redis Streams by Tenant

**File:** `src/Core/ValueObjects/StreamNames.cs`

```csharp
namespace Core.ValueObjects;

public static class StreamNames
{
    public static string TaskCreated(Guid tenantId) 
        => $"tenant:{tenantId}:planning-engine:task-created";
    
    public static string SubtaskCreated(Guid tenantId) 
        => $"tenant:{tenantId}:workers:subtask-created";
}
```

**Usage:**

```csharp
// In OutboxProcessor
var streamName = StreamNames.TaskCreated(task.TenantId);
await _redisProducer.PublishAsync(streamName, eventData);

// In PlanningEngine
var streamName = StreamNames.TaskCreated(_tenantContext.GetTenantId());
var entries = await redis.StreamReadGroupAsync(
    streamName,
    consumerGroup,
    consumer,
    // ...
);
```

---

## 🧪 Testing Multi-Tenancy

### Test 1: Tenant Isolation

```bash
# Tenant A creates task
curl -X POST http://localhost:5133/api/Tasks \
  -H "X-Tenant-ID: aaaaaaaa-0000-0000-0000-000000000001" \
  -H "Content-Type: application/json" \
  -d '{"query": "Tenant A secret"}'
# Returns: taskId = "abc-123"

# Tenant B tries to access Tenant A's task
curl http://localhost:5133/api/Tasks/abc-123 \
  -H "X-Tenant-ID: bbbbbbbb-0000-0000-0000-000000000001"
# Expected: 404 Not Found (✅ Isolated)

# Tenant A can access their own task
curl http://localhost:5133/api/Tasks/abc-123 \
  -H "X-Tenant-ID: aaaaaaaa-0000-0000-0000-000000000001"
# Expected: 200 OK with task data (✅ Works)
```

---

### Test 2: Database RLS

```sql
-- Connect as user with tenant context
SET app.current_tenant_id = 'aaaaaaaa-0000-0000-0000-000000000001';

-- Query only returns Tenant A's tasks
SELECT * FROM tasks;
-- Result: Only tasks where tenant_id = 'aaaaaaaa...'

-- Try to access Tenant B's task directly
SELECT * FROM tasks WHERE task_id = 'bbb-task-id';
-- Result: 0 rows (✅ RLS blocked it)
```

---

### Test 3: List All Tasks

```bash
# Tenant A lists tasks
curl http://localhost:5133/api/Tasks \
  -H "X-Tenant-ID: aaaaaaaa-0000-0000-0000-000000000001"
# Expected: Only Tenant A's tasks

# Tenant B lists tasks
curl http://localhost:5133/api/Tasks \
  -H "X-Tenant-ID: bbbbbbbb-0000-0000-0000-000000000001"
# Expected: Only Tenant B's tasks (not Tenant A's)
```

---

## 📊 Implementation Checklist

### Phase 1: Tenant Context ⏳
- [ ] Create `ITenantContext` interface
- [ ] Implement `TenantContext` service
- [ ] Create `TenantMiddleware`
- [ ] Register in DI (scoped)
- [ ] Add middleware to pipeline
- [ ] Update controllers to use tenant context
- [ ] Remove `TenantId` from request body (security)

### Phase 2: EF Core Query Filters ⏳
- [ ] Update `AppDbContext` constructor to inject `ITenantContext`
- [ ] Add `HasQueryFilter` for `ResearchTask`
- [ ] Add `HasQueryFilter` for related entities (if needed)
- [ ] Test queries are filtered
- [ ] Handle exceptions when tenant not set

### Phase 3: PostgreSQL RLS ⏳
- [ ] Create `enable-rls.sql` script
- [ ] Enable RLS on all tenant-scoped tables
- [ ] Create policies for each table
- [ ] Update `AppDbContext` to set session variable
- [ ] Test RLS at database level
- [ ] Document RLS policies

### Phase 4: Redis Stream Isolation ⏳
- [ ] Update `StreamNames` to include tenant
- [ ] Update `OutboxProcessor` to use tenant-scoped streams
- [ ] Update `PlanningEngine` consumer groups
- [ ] Update `SubtaskWorker` consumer groups
- [ ] Test stream isolation

### Phase 5: Authentication (Optional) ⏳
- [ ] Add JWT authentication
- [ ] Include `tenant_id` in JWT claims
- [ ] Extract tenant from JWT in middleware
- [ ] Validate tenant permissions
- [ ] Add API key authentication (alternative)

---

## 🎯 Current Status Summary

| Component | Tenant Support | Status | Notes |
|-----------|---------------|--------|-------|
| **Database Schema** | ✅ Ready | Column exists | `tenant_id UUID NOT NULL` |
| **Index** | ✅ Created | Performance ready | `idx_tasks_tenant` |
| **Entity Model** | ✅ Ready | Property exists | `TenantId` in `ResearchTask` |
| **API Endpoint** | ⚠️ Partial | Accepts but doesn't enforce | Falls back to default |
| **Tenant Context** | ❌ Missing | Not implemented | No way to get current tenant |
| **Middleware** | ❌ Missing | Not implemented | No header/JWT extraction |
| **Query Filters** | ❌ Missing | Not implemented | All queries return all tenants |
| **RLS** | ❌ Disabled | Not enabled | No database-level isolation |
| **Redis Isolation** | ❌ Shared | Not implemented | Streams shared across tenants |
| **Authentication** | ❌ Missing | No auth | Anyone can access anything |

---

## 🚨 Security Risk Assessment

**Current Risk Level:** 🔴 **HIGH - Not Production Ready for Multi-Tenant Use**

### Critical Issues:
1. ❌ **No tenant isolation** - All tenants can see each other's data
2. ❌ **No authentication** - No way to identify which tenant is making request
3. ❌ **No authorization** - No validation of tenant ownership
4. ❌ **Shared Redis streams** - Tasks could be processed by wrong tenant's workers
5. ❌ **RLS disabled** - Database admin can see all tenants' data

### Safe for:
- ✅ Single-tenant deployment (one customer per instance)
- ✅ Development/learning environment
- ✅ Demo with fake data

### NOT safe for:
- ❌ Multi-tenant SaaS (multiple customers sharing one instance)
- ❌ Production with sensitive data
- ❌ Compliance requirements (GDPR, HIPAA, etc.)

---

## 📚 Related Files

- `src/Core/Entities/ResearchTask.cs:8` - TenantId property
- `src/Api/Controllers/TasksController.cs:46` - Default tenant assignment
- `src/Infrastructure/Persistence/AppDbContext.cs` - Where query filter should be added
- `docs/features-notes-qa.md` - Contains multi-tenancy notes

---

## 🔑 Key Takeaways

1. **TenantId field exists** but is **NOT enforced**
2. **No tenant isolation** - all data is shared
3. **Easy to implement** - infrastructure is ready, just needs code
4. **Follow phases 1-4** to implement full multi-tenancy
5. **Not production-ready** for multi-tenant SaaS yet

---

*Last Updated: May 23, 2026*  
*Status: ⚠️ Partial Implementation - Not Production Ready for Multi-Tenant*
