using ElectronicLibrary.Application.Interfaces;
using ElectronicLibrary.Application.Models;
using Google.Apis.Auth;
using Microsoft.Extensions.Logging;

namespace ElectronicLibrary.Infrastructure.Services;

public class GoogleIdTokenValidator(AuthOptions options, ILogger<GoogleIdTokenValidator> logger) : IGoogleIdTokenValidator
{
    public const string Provider = "Google";

    public async Task<ExternalUserInfo?> ValidateAsync(string idToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idToken))
            return null;

        if (string.IsNullOrWhiteSpace(options.GoogleClientId))
            throw new InvalidOperationException("Auth:GoogleClientId is not configured.");

        GoogleJsonWebSignature.Payload payload;
        try
        {
            // Checks the signature against Google's published keys, the issuer, the expiry, and that the token was
            // issued for our client id (a token minted for another app must not sign anyone in here).
            payload = await GoogleJsonWebSignature.ValidateAsync(idToken, new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = [options.GoogleClientId]
            });
        }
        catch (InvalidJwtException ex)
        {
            logger.LogInformation("Rejected Google ID token: {Reason}", ex.Message);
            return null;
        }

        // Accounts are matched by email the first time, so an unverified one could take over someone else's.
        if (!payload.EmailVerified || string.IsNullOrWhiteSpace(payload.Email))
            return null;

        return new ExternalUserInfo(Provider, payload.Subject, payload.Email, payload.GivenName, payload.FamilyName);
    }
}
