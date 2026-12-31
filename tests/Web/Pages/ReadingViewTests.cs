using Bunit;
using Microsoft.AspNetCore.Components.Routing;

namespace Wreq.Web.Tests.Pages;

public sealed class ReadingViewTests : PageTest
{
    private static readonly Guid _adr1 = SmallProject.IdOf("ADR-1");
    private static readonly Guid _req1 = SmallProject.IdOf("REQ-1");

    private readonly SmallProject _project = new SmallProject()
        .With("~/docs", "ADR-1").With("~/map", "REQ-1", "AC-1")
        .Set("ADR-1", "context", "Before.\n\n# Tables\n\n| A |\n|---|\n| 1 |\n\n## Large ones\n\n# Colors\n\nLight and **dark**")
        .Set("REQ-1", "kind", "functional").Set("REQ-1", "text", "What\n\n## Rules").Set("REQ-1", "rationale", "Why\n\n## Rules")
        .Link("verifies", "AC-1", "REQ-1");

    // AC-52
    [Fact]
    public void A_text_takes_the_place_of_the_map_until_it_is_closed()
    {
        var page = Open($"?item={_adr1}");

        Follow(page, "Read", ".details");

        Assert.Equal($"/projects/SHOP/read?item={_adr1}", Address);
        Assert.Empty(page.FindAll(".map, .tabs [aria-current]"));
        Assert.Equal("Title of ADR-1", page.Find("article h2").TextContent);
        JSInterop.VerifyFocusAsyncInvoke();
        Assert.Equal("dark", page.Find("article strong").TextContent);
        Assert.Equal("Status: draft ▾", Text(page.Find(".details .state")));
        Assert.Empty(page.FindAll(".details .text, .details dt"));
        Assert.DoesNotContain("Read", Texts(page, ".details a"));
        Assert.Empty(page.FindAll("[aria-label='Close the details']"));

        Follow(page, "Close", ".bar");

        Assert.Equal($"/projects/SHOP?item={_adr1}", Address);
        Assert.Equal("ADR-1", page.Find(".map [aria-pressed=true] code").TextContent);
    }

    [Fact]
    public void Closing_leads_back_to_the_list_as_it_was()
    {
        var page = Open($"/items?type=decision&q=title&item={_adr1}");
        Follow(page, "Read", ".details");
        Assert.Equal($"/projects/SHOP/read?type=decision&q=title&item={_adr1}", Address);

        Follow(page, "Close", ".bar");

        Assert.Equal($"/projects/SHOP/items?type=decision&q=title&item={_adr1}", Address);
    }

    // AC-53
    [Fact]
    public void The_headings_are_listed_and_lead_to_their_part()
    {
        var page = Open($"/read?item={_adr1}");

        // The only text of an item is not named.
        Assert.Equal(["Tables", "Large ones", "Colors"], Texts(page, ".contents a"));
        Assert.Equal(["--level: 0", "--level: 1", "--level: 0"], page.FindAll(".contents li").Select(li => li.GetAttribute("style")));
        Assert.Equal(["Tables", "Colors"], Texts(page, "article h3"));
        Assert.Equal($"/projects/SHOP/read?item={_adr1}#part-colors", page.FindAll(".contents a")[2].GetAttribute("href"));
        Assert.Equal("Colors", page.Find("#part-colors").TextContent);
        Assert.Empty(JSInterop.Invocations["wreq.showPart"]);

        page.FindAll(".contents a")[2].Click();
        Assert.Equal("part-colors", Assert.Single(Assert.Single(JSInterop.Invocations["wreq.showPart"]).Arguments));

        // The back button
        Go($"/projects/SHOP/read?item={_adr1}#part-tables");
        Assert.Equal("part-tables", JSInterop.Invocations["wreq.showPart"][1].Arguments.Single());
    }

    // AC-53: the address can be a bookmark. The browser has looked for the part before the text was there.
    [Fact]
    public void A_part_in_the_address_is_shown()
    {
        Open($"/read?item={_adr1}#part-gr%C3%B6%C3%9Fe");

        Assert.Equal("part-größe", Assert.Single(Assert.Single(JSInterop.Invocations["wreq.showPart"]).Arguments));
    }

    [Fact]
    public void Several_texts_of_an_item_have_their_names()
    {
        var page = Open($"/read?item={_req1}");

        Assert.Equal(["Text", "Rules", "Rationale", "Rules"], Texts(page, ".contents a"));
        Assert.Equal(["part-text", "part-rules", "part-rationale", "part-rules-2"], page.FindAll("article [id]").Select(heading => heading.Id));
        Assert.Equal(["Text", "Rationale"], Texts(page, "article h3"));
        Assert.Equal(["Rules", "Rules"], Texts(page, "article h4"));

        // The other fields and the links stay beside it.
        Assert.Equal(["Kind"], Texts(page, ".details dt"));
        Assert.Equal(["functional"], Texts(page, ".details dd"));
        Assert.Equal(["Verifies this"], Texts(page, ".details h3"));
    }

    [Fact]
    public void A_link_in_the_details_leads_to_the_text_of_the_other_item()
    {
        var page = Open($"/read?item={_req1}#part-rules");

        Follow(page, "AC-1 Title of AC-1", ".details");

        Assert.Equal($"/projects/SHOP/read?item={SmallProject.IdOf("AC-1")}", Address);
        Assert.Equal("This item has no text to read.", page.Find(".reading p").TextContent);
        Assert.Equal("Title of AC-1", page.Find(".details h2").TextContent);
        Assert.Empty(page.FindAll("article, .contents"));
    }

    [Fact]
    public async Task Who_searches_while_reading_sees_what_was_found_in_the_view_before()
    {
        var page = Open($"/items?item={_adr1}");
        Follow(page, "Read", ".details");

        await SearchAsync(page, "ac-1");

        Assert.Equal($"/projects/SHOP/items?q=ac-1&item={_adr1}", Address);
        Assert.Equal(["AC-1"], Texts(page, "tbody code"));
    }

    [Theory]
    [InlineData("/read", "No item is selected.")]
    [InlineData("/read?item=nothing", "No item is selected.")]
    public void Without_an_item_there_is_nothing_to_read(string address, string words)
    {
        var page = Open(address);

        Assert.Equal(words, page.Find(".reading p").TextContent);
        Assert.Equal("/projects/SHOP" + address[5..], page.Find(".bar a.button").GetAttribute("href"));
    }

    private IRenderedComponent<Router> Open(string address) => OpenProject(_project, "/projects/SHOP" + address);
}
