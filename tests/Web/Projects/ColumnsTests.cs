using Wreq.Web.Api;
using Wreq.Web.Projects;

namespace Wreq.Web.Tests.Projects;

public sealed class ColumnsTests
{
    [Theory]
    [InlineData("b>a c>b", "a0 b1 c2")]
    [InlineData("a>b b>c", "a2 b1 c0")]
    [InlineData("c>a c>b b>a", "a0 b1 c2")]
    [InlineData("a>a b>a", "a0 b1 c0")]
    [InlineData("", "a0 b0 c0")]
    // In a circle, the types that are first in the workflow stay on the left.
    [InlineData("a>b b>a c>b", "a0 b1 c2")]
    [InlineData("a>b b>c c>a", "a1 b0 c2")]
    // Unless a link is required.
    [InlineData("a>b! b>a c>b", "a1 b0 c1")]
    [InlineData("a>b! b>c! c>a", "a2 b1 c0")]
    public void A_type_is_as_far_from_the_start_as_its_longest_way(string links, string columns)
    {
        var workflow = SmallProject.WorkflowOf(
            [SmallProject.Type("a", "A"), SmallProject.Type("b", "B"), SmallProject.Type("c", "C")],
            [.. links.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(link => new LinkType(link, link[..1], link[2..3], SuspectOnChange: true, Required: link.EndsWith('!')))]);

        Assert.Equal(columns, string.Join(' ', Columns.Of(workflow).Select(type => type.Key + type.Value)));
    }
}
