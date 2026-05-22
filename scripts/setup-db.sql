-- Agentic Research Pipeline Database Schema
-- PostgreSQL 16

-- Enable UUID extension
CREATE EXTENSION IF NOT EXISTS "uuid-ossp";

-- Tasks table
CREATE TABLE IF NOT EXISTS tasks (
    task_id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    tenant_id UUID NOT NULL,
    query TEXT NOT NULL,
    status VARCHAR(20) NOT NULL CHECK (status IN ('Pending', 'Running', 'Completed', 'Failed')),
    created_at TIMESTAMPTZ DEFAULT NOW(),
    completed_at TIMESTAMPTZ,
    metadata JSONB,
    CONSTRAINT tasks_status_check CHECK (status IN ('Pending', 'Running', 'Completed', 'Failed'))
);

CREATE INDEX idx_tasks_tenant ON tasks(tenant_id);
CREATE INDEX idx_tasks_status ON tasks(status);
CREATE INDEX idx_tasks_created_at ON tasks(created_at DESC);

-- Subtasks table
CREATE TABLE IF NOT EXISTS subtasks (
    subtask_id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    task_id UUID NOT NULL REFERENCES tasks(task_id) ON DELETE CASCADE,
    agent_type VARCHAR(50) NOT NULL CHECK (agent_type IN ('DataAgent', 'ReasoningAgent', 'FormatterAgent')),
    status VARCHAR(20) NOT NULL CHECK (status IN ('Pending', 'Running', 'Completed', 'Failed')),
    description TEXT,
    tools JSONB, -- Array of tool names needed
    result JSONB, -- Output from agent
    retry_count INT DEFAULT 0,
    created_at TIMESTAMPTZ DEFAULT NOW(),
    started_at TIMESTAMPTZ,
    completed_at TIMESTAMPTZ,
    error_message TEXT,
    CONSTRAINT subtasks_agent_type_check CHECK (agent_type IN ('DataAgent', 'ReasoningAgent', 'FormatterAgent')),
    CONSTRAINT subtasks_status_check CHECK (status IN ('Pending', 'Running', 'Completed', 'Failed'))
);

CREATE INDEX idx_subtasks_task ON subtasks(task_id);
CREATE INDEX idx_subtasks_status ON subtasks(status);
CREATE INDEX idx_subtasks_agent_type ON subtasks(agent_type);
CREATE INDEX idx_subtasks_started_at ON subtasks(started_at) WHERE started_at IS NOT NULL;

-- Subtask dependencies (DAG adjacency list)
CREATE TABLE IF NOT EXISTS subtask_dependencies (
    subtask_id UUID NOT NULL REFERENCES subtasks(subtask_id) ON DELETE CASCADE,
    depends_on_subtask_id UUID NOT NULL REFERENCES subtasks(subtask_id) ON DELETE CASCADE,
    PRIMARY KEY (subtask_id, depends_on_subtask_id),
    CONSTRAINT no_self_dependency CHECK (subtask_id != depends_on_subtask_id)
);

CREATE INDEX idx_deps_subtask ON subtask_dependencies(subtask_id);
CREATE INDEX idx_deps_depends_on ON subtask_dependencies(depends_on_subtask_id);

-- Outbox events table (Transactional Outbox Pattern)
CREATE TABLE IF NOT EXISTS outbox_events (
    event_id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    event_type VARCHAR(100) NOT NULL,
    aggregate_id UUID NOT NULL, -- task_id or subtask_id
    payload JSONB NOT NULL,
    created_at TIMESTAMPTZ DEFAULT NOW(),
    processed_at TIMESTAMPTZ,
    processed BOOLEAN DEFAULT FALSE
);

CREATE INDEX idx_outbox_processed ON outbox_events(processed, created_at);
CREATE INDEX idx_outbox_created_at ON outbox_events(created_at DESC);

-- Function to check if all dependencies are completed
CREATE OR REPLACE FUNCTION check_dependencies_completed(p_subtask_id UUID)
RETURNS BOOLEAN AS $$
DECLARE
    incomplete_count INT;
BEGIN
    SELECT COUNT(*)
    INTO incomplete_count
    FROM subtask_dependencies sd
    JOIN subtasks s ON s.subtask_id = sd.depends_on_subtask_id
    WHERE sd.subtask_id = p_subtask_id
      AND s.status != 'Completed';
    
    RETURN incomplete_count = 0;
END;
$$ LANGUAGE plpgsql;

-- Function to get unblocked subtasks (all dependencies completed)
CREATE OR REPLACE FUNCTION get_unblocked_subtasks(p_task_id UUID)
RETURNS TABLE(subtask_id UUID, agent_type VARCHAR, description TEXT) AS $$
BEGIN
    RETURN QUERY
    SELECT s.subtask_id, s.agent_type, s.description
    FROM subtasks s
    WHERE s.task_id = p_task_id
      AND s.status = 'Pending'
      AND check_dependencies_completed(s.subtask_id) = TRUE;
END;
$$ LANGUAGE plpgsql;

-- Insert default tenant for local development
INSERT INTO tasks (task_id, tenant_id, query, status)
VALUES 
    (uuid_generate_v4(), '00000000-0000-0000-0000-000000000001', 'Sample research query', 'Completed')
ON CONFLICT DO NOTHING;

-- Comments for documentation
COMMENT ON TABLE tasks IS 'Main research tasks submitted by users';
COMMENT ON TABLE subtasks IS 'Decomposed subtasks forming a DAG for parallel execution';
COMMENT ON TABLE subtask_dependencies IS 'DAG edges representing subtask dependencies';
COMMENT ON TABLE outbox_events IS 'Outbox pattern for reliable message delivery to Redis';

COMMENT ON COLUMN tasks.metadata IS 'Flexible JSON field for additional task configuration';
COMMENT ON COLUMN subtasks.tools IS 'JSON array of tool names required for DataAgent execution';
COMMENT ON COLUMN subtasks.result IS 'JSON result produced by agent execution';
COMMENT ON COLUMN subtasks.retry_count IS 'Number of retry attempts (max 3 before DLQ)';

-- Row-level security (Multi-tenancy) - Placeholder for Phase 7
-- ALTER TABLE tasks ENABLE ROW LEVEL SECURITY;
-- CREATE POLICY tenant_isolation ON tasks
--     USING (tenant_id = current_setting('app.current_tenant')::UUID);

COMMENT ON FUNCTION check_dependencies_completed IS 'Returns TRUE if all dependencies for a subtask are completed';
COMMENT ON FUNCTION get_unblocked_subtasks IS 'Returns pending subtasks with all dependencies completed';

-- Grant permissions
GRANT ALL PRIVILEGES ON ALL TABLES IN SCHEMA public TO postgres;
GRANT ALL PRIVILEGES ON ALL SEQUENCES IN SCHEMA public TO postgres;
GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA public TO postgres;

-- Create indexes for query optimization
CREATE INDEX CONCURRENTLY IF NOT EXISTS idx_subtasks_task_status ON subtasks(task_id, status);
CREATE INDEX CONCURRENTLY IF NOT EXISTS idx_outbox_unprocessed ON outbox_events(processed, created_at) WHERE processed = FALSE;

-- Analyze tables for query planner
ANALYZE tasks;
ANALYZE subtasks;
ANALYZE subtask_dependencies;
ANALYZE outbox_events;

-- Success message
DO $$
BEGIN
    RAISE NOTICE 'Database schema created successfully!';
    RAISE NOTICE 'Default tenant ID: 00000000-0000-0000-0000-000000000001';
END $$;
