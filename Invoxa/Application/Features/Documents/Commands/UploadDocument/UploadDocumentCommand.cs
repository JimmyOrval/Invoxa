using Domain.Enums;
using MediatR;

namespace Application.Features.Documents.Commands.UploadDocument;

public sealed record UploadDocumentCommand(
    Stream Content,
    string FileName,
    string ContentType,
    long Length,
    DocumentType Type) : IRequest<UploadDocumentResult>;

public sealed record UploadDocumentResult(Guid DocumentId);