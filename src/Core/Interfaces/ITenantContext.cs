namespace Core.Interfaces;

/// <summary>
/// Provides access to the current tenant context for multi-tenancy support.
/// </summary>
public interface ITenantContext
{
    /// <summary>
    /// Gets the current tenant ID.
    /// </summary>
    /// <returns>The tenant ID for the current request context.</returns>
    /// <exception cref="InvalidOperationException">Thrown when tenant context is not set.</exception>
    Guid GetTenantId();

    /// <summary>
    /// Sets the tenant ID for the current request context.
    /// </summary>
    /// <param name="tenantId">The tenant ID to set.</param>
    void SetTenantId(Guid tenantId);

    /// <summary>
    /// Checks if tenant context has been set.
    /// </summary>
    bool HasTenantId();
}
