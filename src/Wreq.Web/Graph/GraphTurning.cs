namespace Wreq.Web.Graph;

/// <summary>Whether the tree turns, as long as the project is open (REQ-13).</summary>
public sealed class GraphTurning
{
    /// <summary>What the user wants. Null until they have chosen: then the setting of the computer decides, which only the browser knows.</summary>
    public bool? Choice { get; set; }
}
