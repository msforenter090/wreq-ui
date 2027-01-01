using System.Globalization;
using Wreq.Web.Api;

namespace Wreq.Web.Editing;

/// <summary>An item as it is in a form: what the user has typed, and what is stored.</summary>
public sealed class ItemDraft
{
    // Also what was typed for another type of a new item. When the user chooses that type again, it is still there.
    private readonly Dictionary<string, string> _texts = [];
    private readonly List<(string Type, Guid Target)> _links = [];
    private readonly Dictionary<string, string> _storedInstead = [];
    private readonly string _firstPath;
    private readonly (string Type, Guid Target)[] _firstLinks;

    private ItemDraft(ItemType type, string path, Item? stored, params (string Type, Guid Target)[] links)
    {
        Type = type;
        Path = _firstPath = path;
        Stored = stored;
        _firstLinks = links;
        _links.AddRange(links);
    }

    /// <summary>The item that the changes are based on. Null for a new one.</summary>
    public Item? Stored { get; private set; }

    /// <summary>Only the type of a new item can be changed.</summary>
    public ItemType Type { get; set; }

    public string Path { get; set; }

    /// <summary>The fields of an approved item stay as they are, but it can still be moved.</summary>
    public bool IsOnlyPath { get; private init; }

    /// <summary>Where the item was moved to elsewhere, when the user has moved it too.</summary>
    public string? StoredPathInstead { get; private set; }

    /// <summary>Something would be lost without saving. Choosing a type is nothing that was typed.</summary>
    public bool IsChanged =>
        Path != (Stored?.Path ?? _firstPath)
        || _texts.Any(text => text.Value != StoredText(text.Key))
        || !_links.SequenceEqual(_firstLinks);

    /// <summary>What is typed in a field, also when it is no valid value.</summary>
    public string this[string field]
    {
        get => _texts.GetValueOrDefault(field) ?? StoredText(field);
        set => _texts[field] = value;
    }

    public static ItemDraft New(ItemType type, string path) => new(type, path, null);

    /// <summary>A new item that links to another one from the beginning (REQ-24).</summary>
    public static ItemDraft New(ItemType type, string path, LinkType link, Guid target) => new(type, path, null, (link.Name, target));

    public static ItemDraft Of(Item item, ItemType type) =>
        new(type, item.Path, item) { IsOnlyPath = item.Status == ItemStatus.Approved };

    /// <summary>What was changed elsewhere, when the user has changed the same field. Null when there is nothing to decide.</summary>
    public string? StoredInstead(string field) => _storedInstead.GetValueOrDefault(field);

    /// <summary>
    /// Goes on from a newer state of the item. Fields that were changed only here keep what was typed, and those that were
    /// changed only elsewhere get what is stored. The user has to look at the others (REQ-22).
    /// </summary>
    public void GoOnFrom(Item newer)
    {
        foreach (var field in Type.Fields.Select(field => field.Name))
        {
            var (text, instead) = Compare(StoredText(field), this[field], newer.TextOf(field) ?? "", StoredInstead(field));
            _texts[field] = text;
            if (instead is null)
            {
                _storedInstead.Remove(field);
            }
            else
            {
                _storedInstead[field] = instead;
            }
        }

        (Path, StoredPathInstead) = Compare(Stored!.Path, Path, newer.Path, StoredPathInstead);
        Stored = newer;
    }

    /// <summary>Drops everything that was typed for an item that is stored already.</summary>
    public void StartAgain()
    {
        _texts.Clear();
        _storedInstead.Clear();
        (Path, StoredPathInstead) = (Stored!.Path, null);
    }

    /// <summary>
    /// The values for the API. What is no whole number goes there as it was typed, because the API says what is wrong with it
    /// (REQ-20).
    /// </summary>
    public IReadOnlyDictionary<string, object> Values() => Type.Fields
        .Where(field => !string.IsNullOrWhiteSpace(this[field.Name]))
        .ToDictionary(field => field.Name, field => field.IsWholeNumber && long.TryParse(
            this[field.Name], NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : (object)this[field.Name]);

    /// <summary>The items that a new one will link to, in the order in which they were chosen.</summary>
    public IReadOnlyList<Guid> LinksOf(LinkType type) => [.. _links.Where(link => link.Type == type.Name).Select(link => link.Target)];

    public void Add(LinkType type, Guid target) => _links.Add((type.Name, target));

    public void Remove(LinkType type, Guid target) => _links.Remove((type.Name, target));

    /// <summary>The links for the API. Those that were chosen for another type of the item do not fit this one.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<Guid>> Links(Workflow workflow) => workflow.LinkTypes
        .Where(link => link.From == Type.Name && LinksOf(link).Count > 0)
        .ToDictionary(link => link.Name, LinksOf);

    /// <summary>
    /// Why the API would not store this any more, because somebody has changed the status while it was edited here. Null when it
    /// can be saved.
    /// </summary>
    public string? Obstacle => Stored?.Status switch
    {
        ItemStatus.Obsolete => "This item is obsolete now, so what you have typed cannot be saved any more. You can still copy it.",
        ItemStatus.InReview => NoDraft,
        ItemStatus.Approved when !IsOnlyPath => NoDraft,
        _ => null,
    };

    private string NoDraft =>
        $"This item is {Stored!.Status} now, so what you have typed can only be saved when it is a draft again. You can still copy it.";

    // What the user was shown stays shown until it is saved, also when the item was changed once more in another field.
    private static (string Text, string? Instead) Compare(string before, string typed, string stored, string? shown) =>
        typed == before || typed == stored ? (stored, null)
        : stored == before ? (typed, shown)
        : (typed, stored);

    private string StoredText(string field) => Stored?.TextOf(field) ?? "";
}
