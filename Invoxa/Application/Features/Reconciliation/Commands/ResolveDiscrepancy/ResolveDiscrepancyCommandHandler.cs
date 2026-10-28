using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using Domain.Enums;
using MediatR;

namespace Application.Features.Reconciliation.Commands.ResolveDiscrepancy;

public sealed class ResolveDiscrepancyCommandHandler(
    IDiscrepancyRepository discrepancies, IAuditLogWriter audit, ICurrentUser currentUser,
    IReconciliationJobScheduler reconciliation)
    : IRequestHandler<ResolveDiscrepancyCommand>
{
    public async Task Handle(ResolveDiscrepancyCommand request, CancellationToken ct)
    {
        var discrepancy = await discrepancies.GetAsync(request.DiscrepancyId, ct)
                          ?? throw new NotFoundException("Discrepancy", request.DiscrepancyId);

        var note = request.Note.Trim();
        discrepancy.Resolve(note, currentUser.UserId);   // only an Open discrepancy can be decided

        audit.Add(new AuditLog(
            currentUser.UserId, AuditAction.DiscrepancyResolved, nameof(Discrepancy), discrepancy.Id,
            fieldName: nameof(Discrepancy.ResolutionNote), oldValue: null, newValue: note));

        // One save: the decision and its audit row commit or fail together.
        await discrepancies.SaveChangesAsync(ct);

        // The open count changed, so the case status may change. Only after the commit; best effort.
        reconciliation.Enqueue();
    }
}