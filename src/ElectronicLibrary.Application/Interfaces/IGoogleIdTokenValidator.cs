using ElectronicLibrary.Application.Models;

namespace ElectronicLibrary.Application.Interfaces;

public interface IGoogleIdTokenValidator
{
    // The user the Google ID token was issued to, or null when the token is invalid, expired, issued for another
    // client, or carries an unverified email.
    Task<ExternalUserInfo?> ValidateAsync(string idToken, CancellationToken ct = default);
}
