namespace Application.Reconciliation;

// A pair of documents a human decided about (confirmed link or forbidden link), upstream first.
public sealed record DocumentPair(Guid UpstreamId, Guid DownstreamId);