using Microsoft.AspNetCore.Identity;

namespace PrintLib.Infrastructure.Identity;

public sealed class AppUser : IdentityUser<Guid>
{
    public bool IsDisabled { get; set; }
}
