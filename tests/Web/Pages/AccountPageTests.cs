using Bunit;
using NSubstitute;
using Wreq.Web.Api;
using Wreq.Web.Components.Pages;

namespace Wreq.Web.Tests.Pages;

public sealed class AccountPageTests : PageTest
{
    private static readonly DateTime _created = new(2027, 1, 1, 23, 30, 0, DateTimeKind.Utc);
    private static readonly AgentToken _laptop = new(Guid.NewGuid(), "Laptop", _created, null, _created.AddDays(90));

    public AccountPageTests()
    {
        Account.GetAsync(Arg.Any<CancellationToken>()).Returns(new Account(Guid.NewGuid(), "Ana", "ana@example.org"));
        Listed();
    }

    [Fact]
    public void It_shows_the_user_and_the_tokens_in_local_time()
    {
        Listed(_laptop, _laptop with { Id = Guid.NewGuid(), LastUsedAtUtc = _created.AddHours(1) });

        var page = Render<AccountPage>();

        Assert.Equal(["Ana", "ana@example.org"], page.FindAll("dd").Select(entry => entry.TextContent));
        Assert.Equal(
            ["Laptop", "2027-01-02 00:30", "Never", "2027-04-02 00:30", "Withdraw", "Laptop", "2027-01-02 00:30", "2027-01-02 01:30", "2027-04-02 00:30", "Withdraw"],
            page.FindAll("tbody td").Select(cell => cell.TextContent.Trim()));
        Assert.Equal("2027-01-01T23:30:00.0000000Z", page.Find("time").GetAttribute("datetime"));
    }

    // AC-70
    [Fact]
    public async Task A_new_token_is_shown_once()
    {
        Account.CreateTokenAsync("Laptop", 90, Arg.Any<CancellationToken>()).Returns(new NewAgentToken("Laptop", _created.AddDays(90), "wreq_secret"));

        var page = Render<AccountPage>();
        Click(page, "New token");
        Type(page, "Name", "Laptop");
        Listed(_laptop);
        await page.Find("dialog form").SubmitAsync();

        Assert.Equal(
            ["wreq_secret", "claude mcp add --transport http wreq http://localhost:5080/mcp --header \"Authorization: Bearer wreq_secret\""],
            page.FindAll("dialog code").Select(code => code.TextContent));
        Click(page, "I have copied it");
        Assert.DoesNotContain("wreq_secret", page.Markup);
        Assert.Equal("Laptop", page.Find("tbody td").TextContent);
        await Account.Received(1).CreateTokenAsync("Laptop", 90, Arg.Any<CancellationToken>());
    }

    // The API would take 90 days instead, and nobody would notice.
    [Theory]
    [InlineData("")]
    [InlineData("1.5")]
    [InlineData("99999999999")]
    public async Task A_number_of_days_that_is_none_is_not_sent(string days)
    {
        var page = Render<AccountPage>();
        Click(page, "New token");
        Type(page, "Name", "Laptop");
        Type(page, "Number of days it can be used", days);
        await page.Find("dialog form").SubmitAsync();

        Assert.Contains("A whole number.", NoteAt(page, "Number of days it can be used"));
        await Account.DidNotReceiveWithAnyArgs().CreateTokenAsync(default!, default, default);
    }

    [Fact]
    public void The_form_for_a_token_starts_empty_each_time()
    {
        var page = Render<AccountPage>();
        Click(page, "New token");
        Type(page, "Name", "Laptop");
        Type(page, "Number of days it can be used", "7");
        Click(page, "Cancel");
        Click(page, "New token");

        Assert.Equal(("", "90"), (Field(page, "Name").GetAttribute("value"), Field(page, "Number of days it can be used").GetAttribute("value")));
    }

    // AC-71
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Withdrawing_a_token_asks_first(bool isStillThere)
    {
        Listed(_laptop);
        Account.WithdrawTokenAsync(_laptop.Id, Arg.Any<CancellationToken>())
            .Returns(isStillThere ? ApiResult.Success : new ApiError(ApiErrorKind.NotFound, "You have no such token."));

        var page = Render<AccountPage>();
        Click(page, "Withdraw Laptop");
        Click(page, "Keep it");
        Click(page, "Withdraw Laptop");
        await Account.DidNotReceiveWithAnyArgs().WithdrawTokenAsync(default, default);
        Listed();
        await page.Find("dialog form").SubmitAsync();

        await Account.Received(1).WithdrawTokenAsync(_laptop.Id, Arg.Any<CancellationToken>());
        Assert.Empty(page.FindAll("dialog"));
        Assert.Contains("There are no tokens yet.", page.Markup);
    }

    // AC-69
    [Fact]
    public async Task A_changed_password_is_confirmed_and_forgotten()
    {
        Account.ChangePasswordAsync("old", "new", Arg.Any<CancellationToken>()).Returns(ApiResult.Success);

        var page = Render<AccountPage>();
        Type(page, "Current password", "old");
        Type(page, "New password", "new");
        Type(page, "New password again", "new");
        await page.Find("form").SubmitAsync();

        await Account.Received(1).ChangePasswordAsync("old", "new", Arg.Any<CancellationToken>());
        Assert.Contains("The password was changed.", page.Find("[role=status]").TextContent);
        Assert.All(page.FindAll("input[type=password]"), field => Assert.Equal("", field.GetAttribute("value")));
    }

    [Fact]
    public async Task A_password_that_was_typed_in_two_ways_is_not_sent()
    {
        var page = Render<AccountPage>();
        Type(page, "Current password", "old");
        Type(page, "New password", "new");
        Type(page, "New password again", "now");
        await page.Find("form").SubmitAsync();

        Assert.Contains("not the same", NoteAt(page, "New password again"));
        await Account.DidNotReceiveWithAnyArgs().ChangePasswordAsync(default!, default!, default);
    }

    private void Listed(params AgentToken[] tokens) =>
        Account.ListTokensAsync(Arg.Any<CancellationToken>()).Returns(ApiResult.Of<IReadOnlyList<AgentToken>>(tokens));
}
