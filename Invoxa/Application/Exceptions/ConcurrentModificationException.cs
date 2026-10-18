namespace Application.Exceptions;

// The row changed between loading it and saving it. Translated from EF's
// DbUpdateConcurrencyException in the repository so Presentation never sees EF.
public sealed class ConcurrentModificationException(Exception inner)
    : Exception("The document was changed by someone else. Reload it and try again.", inner);