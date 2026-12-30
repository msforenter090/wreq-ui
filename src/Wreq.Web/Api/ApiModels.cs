using System.Text.Json;

namespace Wreq.Web.Api;

// What the UI reads from the API and sends to it. The UI only knows the API, not the backend's own types; keys it does not use are left out.
public sealed record Project(string Key, string Name, WorkflowReference Workflow, DateTime CreatedAtUtc);

public sealed record WorkflowReference(string Name, int Version);

/// <param name="Workflow">The version the project keeps from then on. Null when none was chosen; the API then says it is missing.</param>
public sealed record NewProject(string Key, string Name, WorkflowReference? Workflow);

public sealed record ProjectWorkflow(string Name, int Version, WorkflowDefinition Definition);

public sealed record WorkflowDefinition(IReadOnlyList<ItemType> ItemTypes, IReadOnlyList<LinkType> LinkTypes);

public sealed record ItemType(
    string Name,
    string Prefix,
    string Kind,
    IReadOnlyList<ItemField> Fields,
    IReadOnlyList<string> Statuses,
    string InitialStatus);

/// <param name="Type"><c>string</c>, <c>markdown</c>, <c>enum</c> or <c>integer</c>.</param>
/// <param name="Values">The choices of an enum; empty for other types.</param>
public sealed record ItemField(string Name, string Type, bool Required, IReadOnlyList<string> Values, long? Min, long? Max);

public sealed record LinkType(string Name, string From, string To, bool Required, bool SuspectOnChange);

/// <param name="Path">Starts with <c>~</c>, e.g. <c>~/requirements/functional</c>.</param>
/// <param name="Revision">Goes up with every change. A change must say which revision it is based on.</param>
/// <param name="Fields">Strings and whole numbers; fields without a value are missing.</param>
public sealed record Item(
    Guid Id,
    string Type,
    string Path,
    int Version,
    int Revision,
    string Status,
    IReadOnlyDictionary<string, JsonElement> Fields,
    DateTime UpdatedAtUtc)
{
    /// <summary>Every item type declares a title since workflow schema version 2; older ones may not.</summary>
    public string Title => Text("title") ?? $"Untitled {Type}";

    public string? Text(string field) => Fields.TryGetValue(field, out var value) ? value.ToString() : null;
}

/// <summary>One of an item's versions, without its fields.</summary>
/// <param name="Status">The status it has now, or had when the next version was made.</param>
public sealed record VersionSummary(int Version, string Status, DateTime CreatedAtUtc, User CreatedBy);

/// <param name="Fields">Strings and whole numbers; fields without a value are missing.</param>
public sealed record ItemVersion(int Version, string Status, IReadOnlyDictionary<string, JsonElement> Fields)
{
    public string? Text(string field) => Fields.TryGetValue(field, out var value) ? value.ToString() : null;
}

public sealed record LinkEnd(Guid Id, string Type, int Version);

/// <param name="ReviewedVersion">The version of the target the link was last checked against.</param>
public sealed record Link(Guid Id, string Type, LinkEnd From, LinkEnd To, bool Suspect, int ReviewedVersion);

/// <param name="Fields">Strings and whole numbers by field name; empty fields are left out.</param>
/// <param name="Links">The items the new one links to, by link type.</param>
public sealed record NewItem(
    string Type,
    string Path,
    IReadOnlyDictionary<string, object> Fields,
    IReadOnlyDictionary<string, IReadOnlyList<Guid>> Links);

/// <param name="Revision">The revision the change is based on.</param>
/// <param name="Fields">All fields of the item: the API clears those left out.</param>
public sealed record ItemChange(int Revision, string Path, IReadOnlyDictionary<string, object> Fields);

public sealed record StatusChange(int Revision, string Status);

public sealed record NewLink(string Type, Guid From, Guid To);

/// <param name="Version">The version of the link's target the user has seen.</param>
public sealed record LinkReview(int Version);

public sealed record User(Guid Id, string Name);

/// <param name="Token">Goes along with every request. Never sent to the browser other than in the encrypted cookie.</param>
public sealed record SignIn(string Token, User User);

public sealed record PasswordChange(string CurrentPassword, string NewPassword);

/// <summary>A token for an AI agent, without the token itself.</summary>
public sealed record AgentToken(Guid Id, string Name, DateTime CreatedAtUtc, DateTime? LastUsedAtUtc, DateTime ExpiresAtUtc);

/// <param name="Days">Null to leave it to the API.</param>
public sealed record NewToken(string Name, int? Days);

/// <param name="Token">The API gives it only this once.</param>
public sealed record NewAgentToken(string Name, string Token);
