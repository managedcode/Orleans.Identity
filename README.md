<img alt="managed code Identity" src="https://raw.githubusercontent.com/managedcode/Orleans.Identity/main/logo.png" width="300px" />

# Orleans.Identity

[![CI](https://github.com/managedcode/Orleans.Identity/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/managedcode/Orleans.Identity/actions/workflows/ci.yml)
[![Release](https://github.com/managedcode/Orleans.Identity/actions/workflows/release.yml/badge.svg?branch=main)](https://github.com/managedcode/Orleans.Identity/actions/workflows/release.yml)
[![CodeQL](https://github.com/managedcode/Orleans.Identity/actions/workflows/codeql-analysis.yml/badge.svg?branch=main)](https://github.com/managedcode/Orleans.Identity/actions/workflows/codeql-analysis.yml)
[![NuGet](https://img.shields.io/nuget/v/ManagedCode.Orleans.Identity.Server.svg?style=flat-square&logo=nuget)](https://www.nuget.org/packages/ManagedCode.Orleans.Identity.Server)
[![Downloads](https://img.shields.io/nuget/dt/ManagedCode.Orleans.Identity.Server.svg?style=flat-square&logo=nuget)](https://www.nuget.org/packages/ManagedCode.Orleans.Identity.Server)
[![License](https://img.shields.io/github/license/managedcode/Orleans.Identity.svg?style=flat-square)](LICENSE)

Orleans.Identity expands ASP.NET Core authentication and authorization into Orleans grains. It forwards the `ClaimsPrincipal`
created by ASP.NET Identity (JWT, cookies, etc.) to grains, validates `[Authorize]` attributes inside the cluster, and exposes
helpers that make the current user available inside grain code.

The repository ships three NuGet packages. Package links open the latest stable release on NuGet; badges update automatically.

| Package | Latest version | Downloads | Purpose |
| --- | --- | --- | --- |
| [ManagedCode.Orleans.Identity.Server](https://www.nuget.org/packages/ManagedCode.Orleans.Identity.Server) | [![NuGet](https://img.shields.io/nuget/v/ManagedCode.Orleans.Identity.Server.svg?style=flat-square&logo=nuget)](https://www.nuget.org/packages/ManagedCode.Orleans.Identity.Server) | [![Downloads](https://img.shields.io/nuget/dt/ManagedCode.Orleans.Identity.Server.svg?style=flat-square&logo=nuget)](https://www.nuget.org/packages/ManagedCode.Orleans.Identity.Server) | Registers an Orleans incoming grain call filter that enforces ASP.NET Core authorization attributes in the silo. |
| [ManagedCode.Orleans.Identity.Client](https://www.nuget.org/packages/ManagedCode.Orleans.Identity.Client) | [![NuGet](https://img.shields.io/nuget/v/ManagedCode.Orleans.Identity.Client.svg?style=flat-square&logo=nuget)](https://www.nuget.org/packages/ManagedCode.Orleans.Identity.Client) | [![Downloads](https://img.shields.io/nuget/dt/ManagedCode.Orleans.Identity.Client.svg?style=flat-square&logo=nuget)](https://www.nuget.org/packages/ManagedCode.Orleans.Identity.Client) | Adds MVC and SignalR filters that copy the authenticated `ClaimsPrincipal` into Orleans `RequestContext` before grains are invoked. |
| [ManagedCode.Orleans.Identity.Core](https://www.nuget.org/packages/ManagedCode.Orleans.Identity.Core) | [![NuGet](https://img.shields.io/nuget/v/ManagedCode.Orleans.Identity.Core.svg?style=flat-square&logo=nuget)](https://www.nuget.org/packages/ManagedCode.Orleans.Identity.Core) | [![Downloads](https://img.shields.io/nuget/dt/ManagedCode.Orleans.Identity.Core.svg?style=flat-square&logo=nuget)](https://www.nuget.org/packages/ManagedCode.Orleans.Identity.Core) | Shared helpers (claim surrogates, extensions, constants). |

## Key capabilities

- **Authorization parity with ASP.NET Core** – Grains honor `[Authorize]`, `[AllowAnonymous]`, and role restrictions declared on
grains or grain interfaces. A call without an authenticated user throws `UnauthorizedAccessException` (401). An
authenticated user that fails a role or policy check gets `ForbiddenAccessException` from ManagedCode.Communication (403),
which derives from `UnauthorizedAccessException`. Both are thrown before grain logic runs.
- **Automatic claim propagation** – HTTP controllers and SignalR hubs copy the authenticated user into Orleans `RequestContext`
so that the grain filter can evaluate claims and roles consistently.
- **Grain-side helpers** – Call `this.GetCurrentUser()` inside a grain to access the caller’s `ClaimsPrincipal` without repeating
boilerplate request-context lookups.
- **SignalR and REST coverage** – Integration tests verify JWT, cookie, and SignalR scenarios end-to-end with role checks and
anonymous access rules.

## Getting started

### 1. Configure the Orleans silo

```csharp
var host = Host.CreateDefaultBuilder(args)
    .UseOrleans(siloBuilder =>
    {
        siloBuilder
            .UseLocalhostClustering()
            .AddOrleansIdentity(); // registers the authorization grain filter
    })
    .Build();

await host.RunAsync();
```

The extension registers `GrainAuthorizationIncomingFilter`, which inspects grain metadata and enforces ASP.NET authorization
attributes inside the silo. Policies used by grain attributes must be registered in the silo because the check runs in the
Orleans server process, not in the ASP.NET Core frontend process.

```csharp
siloBuilder.AddOrleansIdentity(options =>
{
    options.AddPolicy("RequireAdminDepartment", policy =>
    {
        policy.RequireClaim("department", "administration");
    });
});
```

### Streaming grain methods

`IAsyncEnumerable<T>` methods use the same interface, implementation, class, role, and policy checks as ordinary grain calls. Orleans transports these calls through its enumeration extension; the filter resolves the original method and arguments before starting it. Custom policies receive an `IIncomingGrainCallContext` for that original operation, including the target grain and method metadata.

The initiating principal must remain unchanged while the opening policy runs. Active continuations and disposals recheck authorization against that principal and source identity. The comparison preserves the order of identities and their claims. Authority is kept on the target activation, bounded to 128 pending enumerations, and released on completion or disposal. New enumerations prune entries that have been idle for three configured response-timeout intervals, measured using the silo's registered `TimeProvider`. Orleans runs and disposes the iterators. Anonymous streams still require an explicit `[AllowAnonymous]` override when their grain is protected.

Method-level access attributes override interface/class anonymous defaults. Use `[GrainAllowAnonymous]` from `ManagedCode.Orleans.Identity.Core.Attributes` to put an anonymous default on an interface; the ASP.NET Core `[AllowAnonymous]` attribute supports only classes and methods. An explicit `[Authorize]` on either the interface method or its implementation enforces the collected authorization requirements even when the interface or class is anonymous. A method-level `[AllowAnonymous]` remains a public override. Methods without any authorization attributes retain their existing behavior.

### 2. Configure the ASP.NET Core host

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddSignalR();

// Add authentication (JWT, cookies, etc.)
builder.Services.AddAuthentication(/* your schemes */);

// Forward ClaimsPrincipal values to Orleans
builder.Services.AddOrleansIdentity();

builder.Services.AddOrleansClient(client =>
{
    client.UseLocalhostClustering();
});

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<ChatHub>("/chat");

app.Run();
```

The filters installed by `AddOrleansIdentity` forward the authenticated principal through MVC action and result execution,
SignalR hub callbacks, and reads from `IAsyncEnumerable<T>` and `ChannelReader<T>` streams returned by hub methods.

### 3. Enforce authorization in grains

```csharp
public interface IUserGrain : IGrainWithGuidKey
{
    Task<string> GetProfileAsync();

    [Authorize(Roles = "Admin")]
    Task<string> GetAdminPanelAsync();
}

[Authorize]
public class UserGrain : Grain, IUserGrain
{
    public Task<string> GetProfileAsync()
    {
        var user = this.GetCurrentUser();
        return Task.FromResult($"Hello, {user.Identity?.Name ?? "anonymous"}!");
    }

    public Task<string> GetAdminPanelAsync()
    {
        return Task.FromResult("Admin only data");
    }
}
```

When the grain call arrives, the filter validates the caller’s authentication state and roles before executing grain logic, and
the grain extension retrieves the caller’s claims for business logic.

For grain operations that require authentication, use
`OrleansIdentityContext.RequireAuthenticatedPrincipal()` or
`OrleansIdentityContext.RequireAuthenticatedUserId()` from the Core package.
These read the propagated Orleans request context. The user ID must come from
the authenticated primary identity. Product-specific roles and resource
authorization remain the application's responsibility.

To declare authorization once for every method of a grain interface, use `[GrainAuthorize]` from
`ManagedCode.Orleans.Identity.Core.Attributes`; the ASP.NET Core `[Authorize]` attribute supports only classes and methods.
`[GrainAuthorize]` derives from `AuthorizeAttribute`, so `Roles` and `Policy` work as usual. Method-level `[Authorize]`
requirements are combined with it (all must pass), and a method-level `[AllowAnonymous]` stays a public override.

```csharp
[GrainAuthorize]
public interface IOrderGrain : IGrainWithGuidKey
{
    Task<Order> GetAsync();                 // any authenticated caller

    [Authorize(Roles = "Admin")]
    Task CancelAsync();                     // authenticated and Admin

    [AllowAnonymous]
    Task<string> GetStatusAsync();          // anonymous allowed
}
```

`[Authorize(Policy = "...")]` is supported through ASP.NET Core authorization services registered in the silo.
Grain authorization rejects authentication schemes declared on attributes or policies because grain calls run outside the
HTTP authentication scheme selector.

## Testing

Run the integration suite to exercise the ASP.NET + Orleans pipeline:

```bash
dotnet restore ManagedCode.Orleans.Identity.sln
dotnet build ManagedCode.Orleans.Identity.sln --configuration Release --no-restore
dotnet test ManagedCode.Orleans.Identity.sln --configuration Release --no-build -p:CollectCoverage=true -p:CoverletOutput=coverage/ -p:CoverletOutputFormat=opencover -p:Threshold=85 -p:ThresholdType=line -p:ThresholdStat=total
```

The tests spin up an Orleans test cluster and an ASP.NET Core host to validate JWT, cookie, and SignalR flows, including role
checks and anonymous endpoints.

## License

MIT License
