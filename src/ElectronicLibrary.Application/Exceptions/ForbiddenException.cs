namespace ElectronicLibrary.Application.Exceptions;

// The user may see the resource but not do this to it. ExceptionHandlingMiddleware answers with 403.
public class ForbiddenException(string message) : Exception(message);
