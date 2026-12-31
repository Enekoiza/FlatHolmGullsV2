namespace Application.Common.Exceptions;

public sealed class AccountBannedException(string message) : Exception(message);
