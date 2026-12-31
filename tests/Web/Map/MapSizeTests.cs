using Wreq.Web.Map;

namespace Wreq.Web.Tests.Map;

public sealed class MapSizeTests
{
    private readonly MapSize _size = new();

    // AC-10
    [Fact]
    public void The_size_is_between_40_and_160_percent()
    {
        Assert.Equal([80, 60, 40, 40], Sizes(_size.MakeSmaller, 4));
        Assert.Equal((false, true), (_size.CanBeSmaller, _size.CanBeLarger));

        Assert.Equal([60, 80, 100, 120, 140, 160, 160], Sizes(_size.MakeLarger, 7));
        Assert.Equal((true, false), (_size.CanBeSmaller, _size.CanBeLarger));

        IEnumerable<int> Sizes(Action change, int times)
        {
            var sizes = new List<int>();
            for (var time = 0; time < times; time++)
            {
                change();
                sizes.Add(_size.Percent);
            }

            return sizes;
        }
    }
}
