using MediatR;

namespace Application.Features.Documents.Queries.GetDocument;

public sealed record GetDocumentQuery(Guid Id)
    : IRequest<DocumentDetailDto>;