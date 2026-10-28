using Application.Abstractions;
using Application.Exceptions;
using Domain.Entities;
using Domain.Enums;
using MediatR;

namespace Application.Features.Reconciliation.Commands.DismissDiscrepancy;

public sealed class DismissDiscrepancyCommandHandler(
    IDiscrepancyRepository discrepancies, IAuditLogWriter audit, ICurrentUser currentUser,
    IReconciliationJobScheduler reconciliation)
    : IRequestHandler<DismissDiscrepancyCommand>
{
    public async Task Handle(DismissDiscrepancyCommand request, CancellationToken ct)
    {
        var discrepancy = await discrepancies.GetAsync(request.DiscrepancyId, ct)
                          ?? throw new NotFoundException("Discrepancy", request.DiscrepancyId);

        var note = request.Note.Trim();
        discrepancy.Dismiss(note, currentUser.UserId);   // only an Open discrepancy can be decided

        audit.Add(new AuditLog(
            currentUser.UserId, AuditAction.DiscrepancyDismissed, nameof(Discrepancy), discrepancy.Id,
            fieldName: nameof(Discrepancy.ResolutionNote), oldValue: null, newValue: note));

        await discrepancies.SaveChangesAsync(ct);

        reconciliation.Enqueue();
    }
}