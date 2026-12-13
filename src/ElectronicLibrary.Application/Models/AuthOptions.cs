namespace ElectronicLibrary.Application.Models;

public class AuthOptions
{
    // OAuth client id of the "Web application" client in Google Cloud. Not a secret: it is also in the SPA.
    public string GoogleClientId { get; set; } = string.Empty;

    // Emails that get the Admin role whenever they sign in. Used to bootstrap the first admin; roles can also be
    // changed in the database or on the admin page.
    public string[] AdminEmails { get; set; } = [];

    // Lets visitors browse the library (list, previews, downloads) without a Google account: the login page offers
    // "browse as a guest", which gets a guest token from POST /api/auth/guest. Admin work still needs signing in.
    public bool AllowGuests { get; set; } = true;
}
