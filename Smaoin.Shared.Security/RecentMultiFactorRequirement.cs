using Microsoft.AspNetCore.Authorization;

namespace Smaoin.Shared.Security;

/// <summary>
/// The second factor was proved no more than <see cref="Lifetime"/> ago (<see cref="MultiFactorSession.ProvedAtClaim"/>).
/// Added by <see cref="MultiFactorSession.RequireRecentMultiFactor"/>; judged by the handler that
/// <see cref="MultiFactorSession.AddSmaoinMultiFactorProofLifetime"/> registers.
/// </summary>
public sealed class RecentMultiFactorRequirement : IAuthorizationRequirement
{
    /// <summary>How long one proof lasts. Must be positive.</summary>
    public TimeSpan Lifetime { get; }

    /// <summary>A requirement for a proof made no more than <paramref name="lifetime"/> ago.</summary>
    public RecentMultiFactorRequirement(TimeSpan lifetime)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lifetime, TimeSpan.Zero);
        Lifetime = lifetime;
    }
}

/// <summary>Judges <see cref="RecentMultiFactorRequirement"/> against the clock.</summary>
internal sealed class RecentMultiFactorHandler(TimeProvider clock) : AuthorizationHandler<RecentMultiFactorRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, RecentMultiFactorRequirement requirement)
    {
        if (MultiFactorSession.ProvedWithin(context.User, requirement.Lifetime, clock.GetUtcNow()))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
