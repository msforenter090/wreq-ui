using System.Globalization;
using Wreq.Web.Api;

namespace Wreq.Web.Editing;

/// <summary>
/// What the user has typed into the form of a new or an existing item, as text. Nothing is checked here: the API does that, and
/// the form shows what it says.
/// </summary>
public sealed class ItemDraft
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Guid>> _links = new(StringComparer.Ordinal);
    private readonly HashSet<string> _conflicts = new(StringComparer.Ordinal);
    private readonly string _startPath;

    private ItemDraft(ItemType type, string path) => (Type, Path, _startPath) = (type, path, path);

    public ItemType Type { get; private set; }

    public string Path { get; set; }

    /// <summary>The stored item the changes are based on. Null for a new item.</summary>
    public Item? StoredItem { get; private set; }

    /// <summary>True when the item was changed elsewhere while this was being written, and the user has not decided yet what stays.</summary>
    public bool IsConflict { get; private set; }

    /// <summary>True when the path was changed both here and elsewhere.</summary>
    public bool IsPathConflict { get; private set; }

    /// <summary>The fields that were changed both here and elsewhere, to something different.</summary>
    public IReadOnlySet<string> Conflicts => _conflicts;

    /// <summary>For a new item that was started from another one: the link between them.</summary>
    public (LinkType Type, Guid Target)? StartedFrom { get; private init; }

    /// <summary>The text of a field; empty when it has no value.</summary>
    public string this[string field]
    {
        get => _values.GetValueOrDefault(field, "");
        set => _values[field] = value ?? "";
    }

    public static ItemDraft Edit(ItemType type, Item item)
    {
        ArgumentNullException.ThrowIfNull(item);

        var draft = new ItemDraft(type, item.Path);
        draft.Load(item);
        return draft;
    }

    public static ItemDraft New(ItemType type, string path) => new(type, path);

    /// <summary>A new item with a link to an existing one.</summary>
    public static ItemDraft NewLinked(ItemType type, string path, LinkType link, Guid target)
    {
        ArgumentNullException.ThrowIfNull(link);

        var draft = new ItemDraft(type, path) { StartedFrom = (link, target) };
        draft.AddLink(link.Name, target);
        return draft;
    }

    /// <summary>True when closing the form would lose something.</summary>
    public bool IsChanged => Path.Trim() != StoredPath || Type.Fields.Any(Differs) || LinksChanged;

    /// <summary>The path before the user changed it.</summary>
    public string StoredPath => StoredItem?.Path ?? _startPath;

    /// <summary>The text of a field before the user changed it.</summary>
    public string Stored(ItemField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return StoredItem?.Text(field.Name) ?? "";
    }

    /// <summary>True when the user's text is not the stored one. Blank text counts as no value, as in the API.</summary>
    public bool Differs(ItemField field)
    {
        var (mine, stored) = (this[field.Name], Stored(field));
        return mine != stored && !(string.IsNullOrWhiteSpace(mine) && string.IsNullOrWhiteSpace(stored));
    }

    /// <summary>The items a new item will link to with this link type.</summary>
    public IReadOnlyList<Guid> Links(string linkType) => _links.GetValueOrDefault(linkType) ?? [];

    public void AddLink(string linkType, Guid target)
    {
        if (!_links.TryGetValue(linkType, out var targets))
        {
            _links.Add(linkType, targets = []);
        }

        if (!targets.Contains(target))
        {
            targets.Add(target);
        }
    }

    public void RemoveLink(string linkType, Guid target) => _links.GetValueOrDefault(linkType)?.Remove(target);

    /// <summary>Another type for a new item. Text in fields that both types have is kept; links are not, because they belong to a type.</summary>
    public void ChangeType(ItemType type)
    {
        ArgumentNullException.ThrowIfNull(type);

        Type = type;
        _links.Clear();
        foreach (var field in type.Fields.Where(f => f.Type == "enum" && !f.Values.Contains(this[f.Name])))
        {
            _values.Remove(field.Name);
        }
    }

    /// <summary>Takes over the stored item, and drops what was typed.</summary>
    public void Load(Item stored)
    {
        ArgumentNullException.ThrowIfNull(stored);

        (StoredItem, Path, IsConflict, IsPathConflict) = (stored, stored.Path, false, false);
        _conflicts.Clear();
        _values.Clear();
        foreach (var field in Type.Fields)
        {
            this[field.Name] = Stored(field);
        }
    }

    /// <summary>
    /// The item has changed elsewhere: bases the changes on its new state. What the user did not touch takes over the stored text,
    /// so that saving replaces only what the user did change.
    /// </summary>
    public void Rebase(Item stored)
    {
        ArgumentNullException.ThrowIfNull(stored);

        var before = Type.Fields.Select(f => (Field: f, Stored: Stored(f), Touched: Differs(f))).ToList();
        var (pathBefore, pathTouched) = (StoredPath, Path.Trim() != StoredPath);
        (StoredItem, IsConflict) = (stored, true);

        foreach (var (field, old, touched) in before)
        {
            if (!touched)
            {
                this[field.Name] = Stored(field);
            }
            else if (Stored(field) != old)
            {
                _conflicts.Add(field.Name);
            }
        }

        _conflicts.RemoveWhere(name => !Type.Fields.Any(f => f.Name == name && Differs(f)));
        Path = pathTouched ? Path : stored.Path;
        IsPathConflict = Path.Trim() != stored.Path && (IsPathConflict || pathBefore != stored.Path);
    }

    public NewItem ToNewItem() => new(
        Type.Name, Path.Trim(), Fields(),
        _links.Where(l => l.Value.Count > 0).ToDictionary(l => l.Key, l => (IReadOnlyList<Guid>)[.. l.Value], StringComparer.Ordinal));

    public ItemChange ToChange() => new(StoredItem!.Revision, Path.Trim(), Fields());

    private bool LinksChanged => !_links.SelectMany(l => l.Value.Select(target => (l.Key, target)))
        .SequenceEqual(StartedFrom is { } start ? [(start.Type.Name, start.Target)] : []);

    // Numbers are sent as numbers. Text that is not a whole number is sent as it is, so that the API says what is wrong with it.
    private Dictionary<string, object> Fields() => Type.Fields
        .Where(f => !string.IsNullOrWhiteSpace(this[f.Name]))
        .ToDictionary(
            f => f.Name,
            f => f.Type == "integer" && long.TryParse(this[f.Name].Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
                ? (object)number
                : this[f.Name],
            StringComparer.Ordinal);
}
