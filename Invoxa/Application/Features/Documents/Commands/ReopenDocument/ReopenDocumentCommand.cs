using MediatR;

namespace Application.Features.Documents.Commands.ReopenDocument;

public sealed record ReopenDocumentCommand(Guid DocumentId, string Reason) : IRequest;