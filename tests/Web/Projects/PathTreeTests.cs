using Wreq.Web.Projects;

namespace Wreq.Web.Tests.Projects;

public sealed class PathTreeTests
{
    [Fact]
    public void Each_path_and_those_above_it_have_the_number_of_items_within()
    {
        var content = new SmallProject().With("~/b", "REQ-1").With("~/a/x/y", "REQ-2", "AC-1").With("~/a-1", "REQ-3").With("~/a", "REQ-4").With("~", "REQ-5").Read();

        Assert.Equal(["~ 6", "~/a 3", "~/a/x 2", "~/a/x/y 2", "~/a-1 1", "~/b 1"], Lines(PathTree.Of(content)));
        Assert.Equal("a", PathTree.Of(content).Below[0].Name);
    }

    [Fact]
    public void An_empty_project_has_only_the_root() => Assert.Equal(["~ 0"], Lines(PathTree.Of(new SmallProject().Read())));

    private static IEnumerable<string> Lines(PathTree path) => [$"{path.Path} {path.Count}", .. path.Below.SelectMany(Lines)];
}
