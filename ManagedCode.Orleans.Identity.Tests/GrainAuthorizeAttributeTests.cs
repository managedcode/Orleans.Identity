using System.Net;
using System.Security.Claims;
using ManagedCode.Communication;
using ManagedCode.Communication.Helpers;
using ManagedCode.Orleans.Identity.Core.Constants;
using ManagedCode.Orleans.Identity.Tests.Cluster;
using ManagedCode.Orleans.Identity.Tests.Cluster.Grains;
using ManagedCode.Orleans.Identity.Tests.Constants;
using Orleans.Runtime;
using Shouldly;
using Xunit;

namespace ManagedCode.Orleans.Identity.Tests;

[Collection(nameof(TestClusterApplication))]
public sealed class GrainAuthorizeAttributeTests(TestClusterApplication app)
{
    private const string TestAuthenticationType = "Test";
    private const string TestUserName = "grain-authorize-user";

    [Fact]
    public async Task InterfaceGrainAuthorize_RefusesAnonymousAndAdmitsAuthenticatedCaller()
    {
        var grain = app.Cluster.Client.GetGrain<IInterfaceAuthorizeGrain>(Guid.NewGuid());
        try
        {
            SetUser();
            var exception = await Should.ThrowAsync<UnauthorizedAccessException>(() => grain.ReadDefault());
            HttpStatusCodeHelper.GetStatusCodeForException(exception).ShouldBe(HttpStatusCode.Unauthorized);
            await Should.ThrowAsync<UnauthorizedAccessException>(() => ReadFirstAsync(grain.StreamDefault()));
            (await grain.Calls()).ShouldBe(0);

            SetUser(TestRoles.USER);
            (await grain.ReadDefault()).ShouldBe("default");
            (await ReadFirstAsync(grain.StreamDefault())).ShouldBe("default");
            (await grain.Calls()).ShouldBe(2);
        }
        finally
        {
            RequestContext.Clear();
        }
    }

    [Fact]
    public async Task InterfaceGrainAuthorize_WithMethodRole_AdmitsOnlyThatRole()
    {
        var grain = app.Cluster.Client.GetGrain<IInterfaceAuthorizeGrain>(Guid.NewGuid());
        try
        {
            SetUser();
            await Should.ThrowAsync<UnauthorizedAccessException>(() => grain.ReadModerator());

            SetUser(TestRoles.USER);
            var exception = await Should.ThrowAsync<ForbiddenAccessException>(() => grain.ReadModerator());
            HttpStatusCodeHelper.GetStatusCodeForException(exception).ShouldBe(HttpStatusCode.Forbidden);
            (await grain.Calls()).ShouldBe(0);

            SetUser(TestRoles.MODERATOR);
            (await grain.ReadModerator()).ShouldBe("moderator");
            (await grain.Calls()).ShouldBe(1);
        }
        finally
        {
            RequestContext.Clear();
        }
    }

    [Fact]
    public async Task InterfaceGrainAuthorizeWithRole_AdmitsRoleAndRefusesOthers()
    {
        var grain = app.Cluster.Client.GetGrain<IInterfaceRoleAuthorizeGrain>(Guid.NewGuid());
        try
        {
            SetUser();
            await Should.ThrowAsync<UnauthorizedAccessException>(() => grain.Read());

            SetUser(TestRoles.USER);
            await Should.ThrowAsync<ForbiddenAccessException>(() => grain.Read());
            (await grain.Calls()).ShouldBe(0);

            SetUser(TestRoles.ADMIN);
            (await grain.Read()).ShouldBe("admin");
            (await grain.Calls()).ShouldBe(1);
        }
        finally
        {
            RequestContext.Clear();
        }
    }

    [Fact]
    public async Task InterfaceGrainAuthorize_MethodAllowAnonymous_AdmitsAnonymousCaller()
    {
        var grain = app.Cluster.Client.GetGrain<IInterfaceAuthorizeGrain>(Guid.NewGuid());
        try
        {
            SetUser();
            (await grain.ReadPublic()).ShouldBe("public");
            (await grain.Calls()).ShouldBe(1);
        }
        finally
        {
            RequestContext.Clear();
        }
    }

    [Fact]
    public async Task ClassAndMethodGrainAuthorize_RequireEveryDeclaredRole()
    {
        var grain = app.Cluster.Client.GetGrain<IClassAuthorizeGrain>(Guid.NewGuid());
        try
        {
            SetUser();
            await Should.ThrowAsync<UnauthorizedAccessException>(() => grain.Read());

            SetUser(TestRoles.MODERATOR);
            await Should.ThrowAsync<ForbiddenAccessException>(() => grain.Read());
            await Should.ThrowAsync<ForbiddenAccessException>(() => grain.ReadModerator());

            SetUser(TestRoles.ADMIN);
            (await grain.Read()).ShouldBe("admin");
            await Should.ThrowAsync<ForbiddenAccessException>(() => grain.ReadModerator());
            (await grain.Calls()).ShouldBe(1);

            SetUser(TestRoles.ADMIN, TestRoles.MODERATOR);
            (await grain.ReadModerator()).ShouldBe("admin-moderator");
            (await grain.Calls()).ShouldBe(2);
        }
        finally
        {
            RequestContext.Clear();
        }
    }

    private static async Task<string> ReadFirstAsync(IAsyncEnumerable<string> values)
    {
        await foreach (var value in values)
        {
            return value;
        }

        throw new InvalidOperationException("The stream did not return an item.");
    }

    private static void SetUser(params string[] roles)
    {
        RequestContext.Clear();
        if (roles.Length == 0)
        {
            return;
        }

        List<Claim> claims = [new(ClaimTypes.Name, TestUserName), new(ClaimTypes.NameIdentifier, TestUserName)];
        claims.AddRange(roles.Select(static role => new Claim(ClaimTypes.Role, role)));
        RequestContext.Set(OrleansIdentityConstants.USER_CLAIMS,
            new ClaimsPrincipal(new ClaimsIdentity(claims, TestAuthenticationType)));
    }
}
