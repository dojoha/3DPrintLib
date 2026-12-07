using PrintLib.Application.Common;
using PrintLib.Application.Users;

namespace PrintLib.UnitTests;

public class UserAdminServiceTests
{
    private readonly AuthFixture _fixture = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task AdminCannotDemoteOrLockThemselves(bool isAdmin, bool isDisabled)
    {
        _fixture.Id = _fixture.Users.Add("admin@example.org", isAdmin: true).Id;
        _fixture.Users.Add("other@example.org", isAdmin: true);

        var update = () => _fixture.Admin.UpdateAsync(_fixture.Id, new UpdateUserRequest(isAdmin, isDisabled), Ct);

        (await update.Should().ThrowAsync<AppException>()).Which.Kind.Should().Be(ErrorKind.Conflict);
    }

    [Fact]
    public async Task LastActiveAdminCannotBeDeleted()
    {
        var admin = _fixture.Users.Add("admin@example.org", isAdmin: true);

        var delete = () => _fixture.Admin.DeleteAsync(admin.Id, Ct);

        (await delete.Should().ThrowAsync<AppException>()).Which.Kind.Should().Be(ErrorKind.Conflict);
    }

    [Fact]
    public async Task DeletingAnOrdinaryUserWorks()
    {
        _fixture.Id = _fixture.Users.Add("admin@example.org", isAdmin: true).Id;
        var user = _fixture.Users.Add("user@example.org");

        await _fixture.Admin.DeleteAsync(user.Id, Ct);

        (await _fixture.Users.FindByIdAsync(user.Id, Ct)).Should().BeNull();
    }
}
