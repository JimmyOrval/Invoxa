using Domain.Enums;
using MediatR;

namespace Application.Features.Reconciliation.Commands.ExplainDiscrepancy;

// Language is nullable on the wire so an omitted value fails validation in our error shape.
public sealed record ExplainDiscrepancyCommand(Guid DiscrepancyId, ExplanationLanguage? Language)
    : IRequest<ExplanationDto>;