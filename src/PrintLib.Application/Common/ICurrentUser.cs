namespace PrintLib.Application.Common;

public interface ICurrentUser
{
    /// <exception cref="AppException">Nobody is signed in.</exception>
    Guid Id { get; }
}
