namespace PrintLib.Application.Users;

public sealed record UserAccount(Guid Id, string Email, bool IsAdmin, bool IsDisabled, string SecurityStamp);
