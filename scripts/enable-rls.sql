-- =====================================================
-- Enable Row-Level Security (RLS) for Multi-Tenancy
-- =====================================================
-- This script enables PostgreSQL Row-Level Security on all tenant-scoped tables
-- and creates policies to enforce tenant isolation at the database level.

-- Enable RLS on tasks table
ALTER TABLE tasks ENABLE ROW LEVEL SECURITY;

-- Create policy: Users can only access their tenant's tasks
CREATE POLICY tenant_isolation_policy ON tasks
    FOR ALL
    USING (tenant_id = current_setting('app.current_tenant_id', true)::uuid);

-- Enable RLS on subtasks table
ALTER TABLE subtasks ENABLE ROW LEVEL SECURITY;

-- Create policy: Users can only access subtasks belonging to their tenant's tasks
CREATE POLICY tenant_isolation_policy ON subtasks
    FOR ALL
    USING (
        task_id IN (
            SELECT task_id 
            FROM tasks 
            WHERE tenant_id = current_setting('app.current_tenant_id', true)::uuid
        )
    );

-- Enable RLS on subtask_dependencies table
ALTER TABLE subtask_dependencies ENABLE ROW LEVEL SECURITY;

-- Create policy: Users can only access dependencies for their tenant's subtasks
CREATE POLICY tenant_isolation_policy ON subtask_dependencies
    FOR ALL
    USING (
        subtask_id IN (
            SELECT s.subtask_id 
            FROM subtasks s
            JOIN tasks t ON s.task_id = t.task_id
            WHERE t.tenant_id = current_setting('app.current_tenant_id', true)::uuid
        )
    );

-- Enable RLS on outbox_events table
ALTER TABLE outbox_events ENABLE ROW LEVEL SECURITY;

-- Create policy: Users can only access outbox events for their tenant's tasks
CREATE POLICY tenant_isolation_policy ON outbox_events
    FOR ALL
    USING (
        aggregate_id IN (
            SELECT task_id 
            FROM tasks 
            WHERE tenant_id = current_setting('app.current_tenant_id', true)::uuid
        )
    );

-- Enable RLS on dead_letter_queue table
ALTER TABLE dead_letter_queue ENABLE ROW LEVEL SECURITY;

-- Create policy: Users can only access dead letter events for their tenant
CREATE POLICY tenant_isolation_policy ON dead_letter_queue
    FOR ALL
    USING (
        task_id IN (
            SELECT task_id 
            FROM tasks 
            WHERE tenant_id = current_setting('app.current_tenant_id', true)::uuid
        )
    );

-- =====================================================
-- Verification Queries
-- =====================================================

-- Check RLS is enabled on all tables
SELECT 
    schemaname,
    tablename,
    CASE WHEN rowsecurity THEN 'ENABLED' ELSE 'DISABLED' END as rls_status
FROM pg_tables 
WHERE schemaname = 'public' 
    AND tablename IN ('tasks', 'subtasks', 'subtask_dependencies', 'outbox_events', 'dead_letter_queue')
ORDER BY tablename;

-- List all RLS policies
SELECT 
    schemaname,
    tablename,
    policyname,
    permissive,
    roles,
    cmd,
    qual
FROM pg_policies 
WHERE schemaname = 'public'
ORDER BY tablename, policyname;

-- =====================================================
-- Testing RLS
-- =====================================================

-- Test isolation (run these commands to verify RLS works):

-- 1. Set tenant context for Tenant A
-- SET app.current_tenant_id = 'aaaaaaaa-0000-0000-0000-000000000001';
-- SELECT COUNT(*) FROM tasks;  -- Should only see Tenant A's tasks

-- 2. Set tenant context for Tenant B
-- SET app.current_tenant_id = 'bbbbbbbb-0000-0000-0000-000000000001';
-- SELECT COUNT(*) FROM tasks;  -- Should only see Tenant B's tasks

-- 3. Try to access without setting tenant (should fail or return 0 rows)
-- RESET app.current_tenant_id;
-- SELECT COUNT(*) FROM tasks;  -- Should return 0 or error

-- =====================================================
-- Disable RLS (for emergencies or maintenance)
-- =====================================================

-- To temporarily disable RLS (USE WITH CAUTION!):
-- ALTER TABLE tasks DISABLE ROW LEVEL SECURITY;
-- ALTER TABLE subtasks DISABLE ROW LEVEL SECURITY;
-- ALTER TABLE subtask_dependencies DISABLE ROW LEVEL SECURITY;
-- ALTER TABLE outbox_events DISABLE ROW LEVEL SECURITY;
-- ALTER TABLE dead_letter_queue DISABLE ROW LEVEL SECURITY;

-- =====================================================
-- Drop RLS Policies (if you need to recreate them)
-- =====================================================

-- DROP POLICY IF EXISTS tenant_isolation_policy ON tasks;
-- DROP POLICY IF EXISTS tenant_isolation_policy ON subtasks;
-- DROP POLICY IF EXISTS tenant_isolation_policy ON subtask_dependencies;
-- DROP POLICY IF EXISTS tenant_isolation_policy ON outbox_events;
-- DROP POLICY IF EXISTS tenant_isolation_policy ON dead_letter_queue;
