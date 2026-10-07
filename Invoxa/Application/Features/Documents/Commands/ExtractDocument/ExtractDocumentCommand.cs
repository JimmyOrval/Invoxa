using MediatR;

namespace Application.Features.Documents.Commands.ExtractDocument;

public sealed record ExtractDocumentCommand(Guid DocumentId, bool IsFinalAttempt) : IRequest;