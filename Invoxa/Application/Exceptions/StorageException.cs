namespace Application.Exceptions;

public sealed class StorageException(
    string message, 
    Exception? inner = null)
    : Exception(message, inner);