using Domain.Enums;
using Domain.Exceptions;

namespace Domain.Entities;

// A factual finding about a case (what differs, never why). Humans resolve or dismiss it with a note.
public class Discrepancy
{
    public Guid Id { get; private set; }
    public Guid CaseId { get; private set; }

    public DiscrepancyType Type { get; private set; }
    public LinkType Link { get; private set; }

    // The anchor document (see DiscrepancyFinding) and the other documents the finding is about.
    // Display only: never read by matching. Stored as a Postgres uuid[]; never mutated after construction.
    public Guid DocumentId { get; private set; }
    public Guid[] RelatedDocumentIds { get; private set; }

    // The number the anchor cites, when there is one.
    public string? Reference { get; private set; }

    // Identifies the same facts across recomputes (SHA-256 hex): a decided discrepancy is never re-raised
    // for the same facts, while changed facts produce a new one.
    public string Fingerprint { get; private set; }

    public DiscrepancyStatus Status { get; private set; } = DiscrepancyStatus.Open;
    public string? ResolutionNote { get; private set; }
    public Guid? ResolvedByUserId { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }

    public DateTimeOffset DetectedAt { get; private set; } = DateTimeOffset.UtcNow;

    public Discrepancy(
        Guid id, Guid caseId, DiscrepancyType type, LinkType link,
        Guid documentId, Guid[] relatedDocumentIds, string? reference, string fingerprint)
    {
        if (id == Guid.Empty) throw new ArgumentException("A discrepancy needs an id.", nameof(id));
        if (caseId == Guid.Empty) throw new ArgumentException("A discrepancy belongs to a case.", nameof(caseId));
        if (documentId == Guid.Empty) throw new ArgumentException("A discrepancy is anchored on a document.", nameof(documentId));
        if (string.IsNullOrWhiteSpace(fingerprint))
            throw new ArgumentException("A discrepancy needs a fingerprint.", nameof(fingerprint));

        Id = id;
        CaseId = caseId;
        Type = type;
        Link = link;
        DocumentId = documentId;
        RelatedDocumentIds = relatedDocumentIds.ToArray();
        Reference = reference;
        Fingerprint = fingerprint;
    }

    public void Resolve(string note, Guid userId) => Decide(DiscrepancyStatus.Resolved, note, userId);

    public void Dismiss(string note, Guid userId) => Decide(DiscrepancyStatus.Dismissed, note, userId);
    
    // Reconciliation re-homes a discrepancy when its anchor document ends up in another case.
    public void MoveToCase(Guid caseId)
    {
        if (caseId == Guid.Empty)
            throw new ArgumentException("A discrepancy belongs to a case.", nameof(caseId));

        CaseId = caseId;
    }

    // All guards run before anything changes.
    private void Decide(DiscrepancyStatus outcome, string note, Guid userId)
    {
        if (string.IsNullOrWhiteSpace(note))
            throw new ArgumentException("A decision needs a note.", nameof(note));
        if (userId == Guid.Empty)
            throw new ArgumentException("A decision needs the user who made it.", nameof(userId));
        if (Status != DiscrepancyStatus.Open)
            throw new BusinessRuleException(
                $"Only an Open discrepancy can be decided (current status: {Status}).");

        Status = outcome;
        ResolutionNote = note.Trim();
        ResolvedByUserId = userId;
        ResolvedAt = DateTimeOffset.UtcNow;
    }
}