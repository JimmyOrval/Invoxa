using Application.Abstractions;
using Application.Exceptions;
using Application.Reconciliation;
using MediatR;

namespace Application.Features.Reconciliation.Queries.GetCandidates;

public sealed class GetCandidatesQueryHandler(IReconciliationRepository repository)
    : IRequestHandler<GetCandidatesQuery, CandidatesDto>
{
    public async Task<CandidatesDto> Handle(GetCandidatesQuery request, CancellationToken ct)
    {
        var snapshot = await repository.LoadAsync(ct);

        // Only Verified/Closed documents take part in reconciliation; anything else has no candidates to show.
        if (snapshot.Documents.All(d => d.Id != request.DocumentId))
            throw new NotFoundException("Verified document", request.DocumentId);

        var candidates = CandidateFinder.Find(request.DocumentId, snapshot);

        return new CandidatesDto(
            [.. candidates.Upstream.Select(ToDto)],
            [.. candidates.Downstream.Select(ToDto)]);
    }

    private static CandidateDto ToDto(LinkCandidate c) => new(
        c.Document.Id, c.Document.Type, c.Document.VendorName, c.Document.DocumentNumber,
        c.Document.IssueDate, c.Document.TotalAmount, c.Document.Currency,
        c.SameVendor, c.AmountMatches, c.DaysAfterUpstream, c.LinkedElsewhere);
}