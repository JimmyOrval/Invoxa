using Domain.Enums;
using Domain.Exceptions;

namespace Domain.Entities;

public sealed class AppUser
{
    private AppUser() { }

    public AppUser(Guid id, string firebaseUid, string displayName, UserRole role)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Id is required.", nameof(id));
        if (string.IsNullOrWhiteSpace(firebaseUid))
            throw new ArgumentException("Firebase UID is required.", nameof(firebaseUid));
        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Display name is required.", nameof(displayName));
        if (!Enum.IsDefined(role))
            throw new ArgumentException("Unknown role.", nameof(role));

        Id = id;
        FirebaseUid = firebaseUid.Trim();
        DisplayName = displayName.Trim();
        Role = role;
        IsActive = true;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }
    public string FirebaseUid { get; private set; } = null!;
    public string DisplayName { get; private set; } = null!;
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    
    // Returns true if the state changed; false if the user was already inactive (a no-op).
    // The self-guard runs first, before anything is mutated.
    public bool Deactivate(Guid actingUserId)
    {
        if (actingUserId == Id)
            throw new BusinessRuleException("You cannot deactivate your own account.");

        if (!IsActive)
            return false;

        IsActive = false;
        return true;
    }

    public bool Activate()
    {
        if (IsActive)
            return false;

        IsActive = true;
        return true;
    }
}