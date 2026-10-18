using MediatR;

namespace Application.Features.Documents.Commands.RejectDocument;

public sealed record RejectDocumentCommand(Guid DocumentId, string Reason) : IRequest;