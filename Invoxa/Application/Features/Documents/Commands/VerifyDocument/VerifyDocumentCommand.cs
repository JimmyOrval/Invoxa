using MediatR;

namespace Application.Features.Documents.Commands.VerifyDocument;

public sealed record VerifyDocumentCommand(Guid DocumentId, uint? ExpectedVersion) : IRequest;