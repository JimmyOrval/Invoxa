using Domain.Enums;
using Domain.Exceptions;

namespace Domain.Entities;

// A factual finding about a case (what differs, never why). Humans resolve or dismiss it with a note.
public class Discrepancy
{
    public Guid Id { get; private set; }
    
    // Null = dormant: a decided discrepancy whose anchor document was reopened. It keeps its decision
    // and goes back to a case when the anchor is verified again. An Open discrepancy always has a case.
    public Guid? CaseId { get; private set; }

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

    // AI-generated wording of the facts (what differs, never why), cached so it is paid once
    // Tied to this row, and a row is the identity of one set of facts (fingerprint), so it can never go stale
    public const int MaxExplanationLength = 2000;
    public string? ExplanationText { get; private set; }
    public ExplanationLanguage? ExplanationLanguage { get; private set; }
    public DateTimeOffset? ExplainedAt { get; private set; }

    public Discrepancy(
        Guid id, Guid? caseId, DiscrepancyType type, LinkType link,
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
        RelatedDocumentIds = [.. relatedDocumentIds];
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
    
    // Reconciliation detaches a human decision when its anchor leaves reconciliation, instead of deleting it.
    public void Detach()
    {
        if (Status == DiscrepancyStatus.Open)
            throw new BusinessRuleException("An Open discrepancy cannot be detached from its case.");

        CaseId = null;
    }

    // Touches only the explanation columns: it never changes the status or a human decision.
    public void RecordExplanation(string text, ExplanationLanguage language)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("An explanation needs text.", nameof(text));
        if (text.Length > MaxExplanationLength)
            throw new ArgumentException("The explanation is too long.", nameof(text));

        ExplanationText = text;
        ExplanationLanguage = language;
        ExplainedAt = DateTimeOffset.UtcNow;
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