namespace ElectronicLibrary.Api.Models;

public class GoogleLoginRequest
{
    // The ID token (JWT) Google Identity Services hands the SPA after the user signs in with Google.
    public string IdToken { get; set; } = string.Empty;
}
