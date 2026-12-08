using StayDesk.Domain.Common;

namespace StayDesk.Domain.Guests;

public class Guest
{
    private Guest()
    {
        // Used by EF Core.
    }

    public Guest(string firstName, string lastName, string email, string? phone)
    {
        if (string.IsNullOrWhiteSpace(firstName) || string.IsNullOrWhiteSpace(lastName) || string.IsNullOrWhiteSpace(email))
        {
            throw new DomainException(ErrorCodes.InvalidGuest, "A guest needs a first name, a last name and an email.");
        }

        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        Email = NormalizeEmail(email);
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
    }

    public int Id { get; private set; }

    public string FirstName { get; private set; } = null!;

    public string LastName { get; private set; } = null!;

    public string Email { get; private set; } = null!;

    public string? Phone { get; private set; }

    public string FullName => $"{FirstName} {LastName}";

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
