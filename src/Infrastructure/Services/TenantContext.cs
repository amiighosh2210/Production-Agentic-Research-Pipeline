using Core.Interfaces;

namespace Infrastructure.Services;

/// <summary>
/// Scoped service that holds the current tenant context for the request.
/// Registered as Scoped to ensure one instance per HTTP request.
/// </summary>
public class TenantContext : ITenantContext
{
    private Guid _tenantId;
    private bool _isSet;

    public Guid GetTenantId()
    {
        if (!_isSet)
        {
            throw new InvalidOperationException(
                "Tenant context has not been set. Ensure TenantMiddleware is registered in the pipeline.");
        }

        return _tenantId;
    }

    public void SetTenantId(Guid tenantId)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("Tenant ID cannot be empty.", nameof(tenantId));
        }

        _tenantId = tenantId;
        _isSet = true;
    }

    public bool HasTenantId()
    {
        return _isSet;
    }
}
