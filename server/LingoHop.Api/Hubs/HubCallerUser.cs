using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;

namespace LingoHop.Api.Hubs;

/// <summary>
/// The caller of the hub method running in this scope. <see cref="IHttpContextAccessor"/> is not
/// reliable inside hubs (with long polling the request it points at is long gone), so
/// <see cref="Authentication.HttpCurrentTelegramUser"/> looks here first. Set by <see cref="HubCallerUserFilter"/>.
/// </summary>
internal sealed class HubCallerUser
{
    public ClaimsPrincipal? Principal { get; set; }
}

/// <summary>Puts the hub caller into the invocation's scope before any hub code runs.</summary>
internal sealed class HubCallerUserFilter : IHubFilter
{
    public ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext invocationContext,
        Func<HubInvocationContext, ValueTask<object?>> next)
    {
        invocationContext.ServiceProvider.GetRequiredService<HubCallerUser>().Principal =
            invocationContext.Context.User;
        return next(invocationContext);
    }

    public Task OnConnectedAsync(HubLifetimeContext context, Func<HubLifetimeContext, Task> next)
    {
        context.ServiceProvider.GetRequiredService<HubCallerUser>().Principal = context.Context.User;
        return next(context);
    }
}
