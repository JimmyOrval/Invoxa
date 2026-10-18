using MediatR;

namespace Application.Features.Documents.Commands.RetryExtraction;

public sealed record RetryExtractionCommand(Guid DocumentId) : IRequest;