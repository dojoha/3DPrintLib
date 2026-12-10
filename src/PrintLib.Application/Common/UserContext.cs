namespace PrintLib.Application.Common;

/// <summary>
/// The user a background job works for. Without a web request there is no signed-in user;
/// the worker sets the owner of the job here, once per scope.
/// </summary>
public sealed class UserContext
{
    public Guid? Id { get; set; }
}
