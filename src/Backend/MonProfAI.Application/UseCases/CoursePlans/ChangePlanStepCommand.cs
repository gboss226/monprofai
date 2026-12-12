using MediatR;
using MonProfAI.Application.Interfaces;

namespace MonProfAI.Application.UseCases.CoursePlans;

public enum StudentPlanAction
{
    /// <summary>The student skips a step (« je connais déjà »).</summary>
    Skip,
    /// <summary>The student goes back to a step done or skipped earlier.</summary>
    GoTo,
}

/// <summary>
/// The student changes his plan from the page. Null when the course or its plan is not his (404); a change the rules
/// refuse throws <see cref="PlanRuleException"/> (409). The page then tells Paul, who adapts.
/// </summary>
public sealed record ChangePlanStepCommand(Guid UserId, Guid ConversationId, string StepKey, StudentPlanAction Action)
    : IRequest<CoursePlanDto?>;

public class ChangePlanStepCommandHandler : IRequestHandler<ChangePlanStepCommand, CoursePlanDto?>
{
    private readonly ICoursePlanRepository _plans;

    public ChangePlanStepCommandHandler(ICoursePlanRepository plans)
    {
        _plans = plans;
    }

    public async Task<CoursePlanDto?> Handle(ChangePlanStepCommand request, CancellationToken cancellationToken)
    {
        // Filtered by user: someone else's course has no plan here.
        var plan = await _plans.GetCurrentAsync(request.ConversationId, request.UserId, cancellationToken);
        if (plan is null)
            return null;

        var now = DateTime.UtcNow;
        if (request.Action == StudentPlanAction.Skip)
            CoursePlanRules.Skip(plan, request.StepKey, "Sautée par l'élève", now);
        else
            CoursePlanRules.GoTo(plan, request.StepKey, now);
        await _plans.SaveAsync(cancellationToken);
        return CoursePlanRules.ToDto(plan);
    }
}
