using Microsoft.AspNetCore.Authorization;

namespace ManagedCode.Orleans.Identity.Core.Attributes;

/// <summary>
/// Requires an authorized caller for grain calls, including on a grain interface.
/// Supports the same <see cref="AuthorizeAttribute.Roles"/> and <see cref="AuthorizeAttribute.Policy"/> settings
/// as <see cref="AuthorizeAttribute"/>; method-level authorization adds further requirements, and a method-level
/// <see cref="AllowAnonymousAttribute"/> remains a public override.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface | AttributeTargets.Method,
    AllowMultiple = true, Inherited = true)]
public class GrainAuthorizeAttribute : AuthorizeAttribute
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GrainAuthorizeAttribute"/> class.
    /// </summary>
    public GrainAuthorizeAttribute()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="GrainAuthorizeAttribute"/> class with the specified policy.
    /// </summary>
    /// <param name="policy">The name of the policy to require for authorization.</param>
    public GrainAuthorizeAttribute(string policy) : base(policy)
    {
    }
}
