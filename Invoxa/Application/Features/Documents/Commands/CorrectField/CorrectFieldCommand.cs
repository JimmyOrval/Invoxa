using Domain.Enums;
using MediatR;

namespace Application.Features.Documents.Commands.CorrectField;

// NewValue null/blank clears the field. ConfirmLargeChange is the explicit second step the UI
// sends after the API answered CONFIRMATION_REQUIRED. ExpectedVersion is the document version the
// reviewer's screen was based on; nullable on the wire so a missing value reaches the validator.
public sealed record CorrectFieldCommand(
    Guid DocumentId, CorrectableField Field, string? NewValue, bool ConfirmLargeChange,
    uint? ExpectedVersion) : IRequest;