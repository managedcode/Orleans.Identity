using ManagedCode.Orleans.Identity.Core.Attributes;
using ManagedCode.Orleans.Identity.Tests.Constants;
using Microsoft.AspNetCore.Authorization;

namespace ManagedCode.Orleans.Identity.Tests.Cluster.Grains;

[GrainAuthorize]
public interface IInterfaceAuthorizeGrain : IGrainWithGuidKey
{
    Task<string> ReadDefault();
    IAsyncEnumerable<string> StreamDefault();

    [Authorize(Roles = TestRoles.MODERATOR)]
    Task<string> ReadModerator();

    [AllowAnonymous]
    Task<string> ReadPublic();

    [AllowAnonymous]
    Task<int> Calls();
}

[GrainAuthorize(Roles = TestRoles.ADMIN)]
public interface IInterfaceRoleAuthorizeGrain : IGrainWithGuidKey
{
    Task<string> Read();

    [AllowAnonymous]
    Task<int> Calls();
}

public interface IClassAuthorizeGrain : IGrainWithGuidKey
{
    Task<string> Read();

    [GrainAuthorize(Roles = TestRoles.MODERATOR)]
    Task<string> ReadModerator();

    [AllowAnonymous]
    Task<int> Calls();
}

public sealed class InterfaceAuthorizeGrain : Grain, IInterfaceAuthorizeGrain
{
    private int calls;

    public Task<string> ReadDefault() => Count("default");

    public async IAsyncEnumerable<string> StreamDefault()
    {
        calls++;
        yield return "default";
        await Task.Yield();
    }

    public Task<string> ReadModerator() => Count("moderator");

    public Task<string> ReadPublic() => Count("public");

    public Task<int> Calls() => Task.FromResult(calls);

    private Task<string> Count(string value)
    {
        calls++;
        return Task.FromResult(value);
    }
}

public sealed class InterfaceRoleAuthorizeGrain : Grain, IInterfaceRoleAuthorizeGrain
{
    private int calls;

    public Task<string> Read()
    {
        calls++;
        return Task.FromResult("admin");
    }

    public Task<int> Calls() => Task.FromResult(calls);
}

[GrainAuthorize(Roles = TestRoles.ADMIN)]
public sealed class ClassAuthorizeGrain : Grain, IClassAuthorizeGrain
{
    private int calls;

    public Task<string> Read() => Count("admin");

    public Task<string> ReadModerator() => Count("admin-moderator");

    public Task<int> Calls() => Task.FromResult(calls);

    private Task<string> Count(string value)
    {
        calls++;
        return Task.FromResult(value);
    }
}
