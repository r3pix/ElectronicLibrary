namespace ElectronicLibrary.Application.Models;

// A user as an external identity provider vouched for them. Subject is the provider's stable user id; the email can
// change on the provider's side, so accounts are linked by Subject and matched by email only the first time.
public record ExternalUserInfo(string Provider, string Subject, string Email, string? FirstName, string? LastName);
