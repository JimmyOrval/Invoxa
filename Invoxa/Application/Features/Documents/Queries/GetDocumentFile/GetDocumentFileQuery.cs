using MediatR;

namespace Application.Features.Documents.Queries.GetDocumentFile;

public sealed record GetDocumentFileQuery(Guid Id) : IRequest<FileDto>;