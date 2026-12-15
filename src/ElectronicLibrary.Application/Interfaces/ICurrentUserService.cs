namespace ElectronicLibrary.Application.Interfaces;

public interface ICurrentUserService
{
    string? Email { get; }

    // The AspNetUsers id. A guest has a random id here that matches no account.
    string? UserId { get; }
    bool IsAdmin { get; }
    bool IsGuest { get; }
}
