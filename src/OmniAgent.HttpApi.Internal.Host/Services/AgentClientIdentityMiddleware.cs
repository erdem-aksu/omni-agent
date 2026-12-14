using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using OmniAgent.Agents;
using Volo.Abp.Clients;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Services;

public class AgentClientIdentityMiddleware : IMiddleware, ITransientDependency
{
    private readonly ICurrentClient _currentClient;
    private readonly AgentClientTokenResolver _agentClientTokenResolver;

    public AgentClientIdentityMiddleware(
        ICurrentClient currentClient,
        AgentClientTokenResolver agentClientTokenResolver)
    {
        _currentClient = currentClient;
        _agentClientTokenResolver = agentClientTokenResolver;
    }

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        if (_currentClient.IsAuthenticated
            && _currentClient.Id == AgentClientConsts.ClientId
            && context.Request.Headers.TryGetValue(AgentClientConsts.HeaderName, out var token)
            && await _agentClientTokenResolver.FindByTokenAsync(token.ToString()) is { } agent)
        {
            context.User.AddIdentity(new ClaimsIdentity([new Claim(AgentClientConsts.ClaimType, agent.Id.ToString())]));
        }

        await next(context);
    }
}