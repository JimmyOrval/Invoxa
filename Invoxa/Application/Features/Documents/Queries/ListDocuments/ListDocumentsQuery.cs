using Application.Common;
using Domain.Enums;
using MediatR;

namespace Application.Features.Documents.Queries.ListDocuments;

public sealed record ListDocumentsQuery(
    DocumentStatus? Status,
    DocumentType? Type,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<DocumentListItemDto>>;