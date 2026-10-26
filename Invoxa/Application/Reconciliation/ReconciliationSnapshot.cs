namespace Application.Reconciliation;

// Everything the use case needs, as plain data. Loaded by the repository, consumed by the pure functions.
public sealed record ReconciliationSnapshot(
    IReadOnlyList<ReconciliationDocument> Documents,
    IReadOnlyList<DocumentPair> Confirmed,
    IReadOnlyList<DocumentPair> Forbidden,
    IReadOnlyList<StoredCase> Cases,
    IReadOnlyList<StoredDiscrepancy> Discrepancies);