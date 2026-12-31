namespace Wreq.Web.Map;

/// <summary>How large the map is drawn (REQ-7).</summary>
public sealed class MapSize
{
    private const int Smallest = 40;
    private const int Largest = 160;
    private const int Step = 20;

    public int Percent { get; private set; } = 100;

    public bool CanBeSmaller => Percent > Smallest;

    public bool CanBeLarger => Percent < Largest;

    public void MakeSmaller() => Percent = Math.Max(Smallest, Percent - Step);

    public void MakeLarger() => Percent = Math.Min(Largest, Percent + Step);
}
