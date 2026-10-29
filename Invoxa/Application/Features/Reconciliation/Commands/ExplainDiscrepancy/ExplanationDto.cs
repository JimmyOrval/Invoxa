using Domain.Enums;

namespace Application.Features.Reconciliation.Commands.ExplainDiscrepancy;

public sealed record ExplanationDto(string Text, ExplanationLanguage Language, DateTimeOffset ExplainedAt);