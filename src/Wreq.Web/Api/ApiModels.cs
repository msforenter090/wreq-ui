using System.Text.Json;

namespace Wreq.Web.Api;

// What the UI reads from the API. The UI only knows the API, not the backend's own types; keys it does not use are left out.
public sealed record Project(string Key, string Name, WorkflowReference Workflow, DateTime CreatedAtUtc);

public sealed record WorkflowReference(string Name, int Version);

public sealed record ProjectWorkflow(string Name, int Version, WorkflowDefinition Definition);

public sealed record WorkflowDefinition(IReadOnlyList<ItemType> ItemTypes, IReadOnlyList<LinkType> LinkTypes);

public sealed record ItemType(string Name, string Prefix, string Kind, IReadOnlyList<ItemField> Fields);

/// <param name="Type"><c>string</c>, <c>markdown</c>, <c>enum</c> or <c>integer</c>.</param>
public sealed record ItemField(string Name, string Type);

public sealed record LinkType(string Name, string From, string To, bool Required);

/// <param name="Path">Starts with <c>~</c>, e.g. <c>~/requirements/functional</c>.</param>
/// <param name="Fields">Strings and whole numbers; fields without a value are missing.</param>
public sealed record Item(
    Guid Id,
    string Type,
    string Path,
    int Version,
    string Status,
    IReadOnlyDictionary<string, JsonElement> Fields,
    DateTime UpdatedAtUtc)
{
    /// <summary>Every item type declares a title since workflow schema version 2; older ones may not.</summary>
    public string Title => Text("title") ?? $"Untitled {Type}";

    public string? Text(string field) => Fields.TryGetValue(field, out var value) ? value.ToString() : null;
}

public sealed record LinkEnd(Guid Id, string Type, int Version);

/// <param name="ReviewedVersion">The version of the target the link was last checked against.</param>
public sealed record Link(Guid Id, string Type, LinkEnd From, LinkEnd To, bool Suspect, int ReviewedVersion);
