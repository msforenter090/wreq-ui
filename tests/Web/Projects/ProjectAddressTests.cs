using Wreq.Web.Api;
using Wreq.Web.Projects;

namespace Wreq.Web.Tests.Projects;

public sealed class ProjectAddressTests
{
    // AC-40, and the example in REQ-29
    [Fact]
    public void The_address_holds_everything_that_is_shown()
    {
        var address = new ProjectAddress("WREQUI")
        {
            View = ProjectView.Items,
            Path = "~/functional",
            Type = "requirement",
            Search = "map & list",
            Unlinked = true,
            Item = "x",
        };

        Assert.Equal("/projects/WREQUI/items?path=~/functional&type=requirement&unlinked=true&q=map%20%26%20list&item=x", address.ToString());
        Assert.Equal("/projects/WREQUI/read?item=x", new ProjectAddress("WREQUI") { View = ProjectView.Read, Item = "x" }.ToString());
        Assert.Equal("/projects/a%2Fb", new ProjectAddress("a/b") { Search = "", Type = "" }.ToString());
    }

    [Theory]
    [InlineData(null, ProjectView.Map)]
    [InlineData("items", ProjectView.Items)]
    [InlineData("Read", ProjectView.Read)]
    [InlineData("history", ProjectView.History)]
    [InlineData("review", ProjectView.Review)]
    [InlineData("map", null)]
    public void The_view_is_read_from_the_address(string? part, ProjectView? view) => Assert.Equal(view, ProjectAddress.ReadView(part));

    // AC-51, AC-57
    [Fact]
    public void Versions_are_only_in_the_address_of_the_history()
    {
        var address = new ProjectAddress("SHOP") { View = ProjectView.History, Item = "x", FromVersion = 1, ToVersion = 3 };

        Assert.Equal("/projects/SHOP/history?item=x&from=1&to=3", address.ToString());
        Assert.Equal("/projects/SHOP/history?item=x&version=2", (address with { FromVersion = null, ToVersion = null, Version = 2 }).ToString());
        Assert.Equal("/projects/SHOP/items?item=x", (address with { View = ProjectView.Items, Version = 2 }).ToString());
        Assert.Equal($"/projects/SHOP/history?item={Guid.Empty}", (address with { Version = 2 }).To(Guid.Empty).ToString());
    }

    // REQ-35
    [Fact]
    public void The_link_is_only_in_the_address_of_the_review()
    {
        var link = new Link(Guid.NewGuid(), "verifies", new(Guid.NewGuid(), 1), new(Guid.NewGuid(), 2), true, 1);
        var address = new ProjectAddress("SHOP") { View = ProjectView.History, Search = "x", Version = 2 }.ToReviewOf(link);

        Assert.Equal($"/projects/SHOP/review?q=x&item={link.From.Id}&link={link.Id}", address.ToString());
        Assert.Equal($"/projects/SHOP/review?q=x&item={link.To.Id}&link={link.Id}", address.To(link.To.Id).ToString());
        Assert.Equal($"/projects/SHOP?q=x&item={link.From.Id}", (address with { View = ProjectView.Map }).ToString());
        Assert.Null((address with { Link = "nothing" }).LinkId);
    }

    [Theory]
    [InlineData("12", 12)]
    [InlineData("0", null)]
    [InlineData("-1", null)]
    [InlineData("1.5", null)]
    [InlineData("99999999999", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void A_version_is_a_number_from_1_on(string? text, int? version) => Assert.Equal(version, ProjectAddress.ReadVersion(text));

    // REQ-23
    [Theory]
    [InlineData("/projects/a%2Fb/items?q=pay&item=x", true)]
    [InlineData("/projects/a%2Fb?item=x", true)]
    [InlineData("/projects/a%2Fb?item=y", false)]
    [InlineData("/projects/a%2Fb/items", false)]
    [InlineData("/projects/a%2Fbc?item=x", false)]
    [InlineData("/account?item=x", false)]
    public void Another_address_can_select_the_same_item(string address, bool isSame) =>
        Assert.Equal(isSame, new ProjectAddress("a/b") { Item = "x", Path = "~/a" }.HasSameItem(new Uri("http://localhost" + address)));

    [Fact]
    public void No_item_is_the_same_as_no_item() =>
        Assert.True(new ProjectAddress("SHOP").HasSameItem(new Uri("http://localhost/projects/SHOP/graph?path=~")));

    [Fact]
    public void Anything_can_be_in_the_place_of_the_item()
    {
        Assert.Null(new ProjectAddress("SHOP") { Item = "nothing" }.ItemId);
        Assert.Equal(SmallProject.IdOf("REQ-1"), new ProjectAddress("SHOP") { Item = SmallProject.IdOf("REQ-1").ToString() }.ItemId);
    }
}
