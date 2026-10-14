namespace Application.Abstractions;

public interface ICurrentUser
{
    // The internal AppUser id of whoever is making this request.
    Guid UserId { get; }
}