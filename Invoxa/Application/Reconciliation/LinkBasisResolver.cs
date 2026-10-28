using Application.Common;

namespace Application.Reconciliation;

// How strong is the evidence for a stored link? Derived at read time, never stored.
public static class LinkBasisResolver
{
    public static LinkBasis Resolve(bool confirmedByHuman, string? downstreamReference) =>
        confirmedByHuman ? LinkBasis.Manual
        : IdentityKeys.Normalize(downstreamReference) is not null ? LinkBasis.Reference
        : LinkBasis.Fallback;
}