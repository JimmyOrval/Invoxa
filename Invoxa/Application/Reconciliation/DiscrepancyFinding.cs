using Domain.Enums;

namespace Application.Reconciliation;

// A factual finding, no text (React i18n maps the codes; "Explain this" in 3.6 describes it on demand).
// DocumentId is the anchor: the finding belongs to the case that contains it.
//   AmountMismatch / DateAnomaly -> anchor = downstream document, related = [upstream]
//   DuplicateReference           -> competing claim: anchor = the claimed upstream, related = the claimants
//                                   ambiguous reference: anchor = the citing document, related = the candidates
//   MissingLink                  -> anchor = the downstream document with no upstream, related = []
// Reference is the number the anchor cites (null when nothing was cited).
// Fingerprint identifies the same facts across recomputes (D5), including the compared values.
public sealed record DiscrepancyFinding(
    DiscrepancyType Type,
    LinkType Link,
    Guid DocumentId,
    IReadOnlyList<Guid> RelatedDocumentIds,
    string? Reference,
    string Fingerprint);