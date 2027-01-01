namespace Wreq.Web.History;

/// <summary>A part that is different: what is from <c>Start</c> to <c>End</c> before is from <c>NewStart</c> to <c>NewEnd</c> after.</summary>
public readonly record struct Difference(int Start, int End, int NewStart, int NewEnd);

/// <summary>Finds the fewest lines or words to remove and to add that make one text out of another (E. Myers, 1986).</summary>
public static class Differences
{
    /// <summary>
    /// The effort grows with the square of this number. Two texts with more differences are not versions of the same text any
    /// more for a reader, and are then told apart as a whole.
    /// </summary>
    private const int MaxEdits = 1000;

    /// <summary>In their order. Everything between two of them is the same.</summary>
    public static IReadOnlyList<Difference> Between(ReadOnlySpan<string> before, ReadOnlySpan<string> after)
    {
        // Most of a long text is the same in the next version.
        var start = before.CommonPrefixLength(after);
        var oldPart = before[start..];
        var newPart = after[start..];
        while (oldPart.Length > 0 && newPart.Length > 0 && oldPart[^1] == newPart[^1])
        {
            oldPart = oldPart[..^1];
            newPart = newPart[..^1];
        }

        if (oldPart.Length == 0 && newPart.Length == 0)
        {
            return [];
        }

        var found = oldPart.Length == 0 || newPart.Length == 0 ? null : Find(oldPart, newPart);
        return found is null
            ? [new(start, start + oldPart.Length, start, start + newPart.Length)]
            : [.. found.Select(part => new Difference(part.Start + start, part.End + start, part.NewStart + start, part.NewEnd + start))];
    }

    /// <summary>
    /// Goes on with one more edit at a time, and remembers for each diagonal how far into <paramref name="before"/> that leads.
    /// A diagonal is the distance between the two places. Null when there are too many edits.
    /// </summary>
    private static List<Difference>? Find(ReadOnlySpan<string> before, ReadOnlySpan<string> after)
    {
        const int Middle = MaxEdits + 1;
        var farthest = new int[(2 * Middle) + 1];

        // Without an edit it goes nowhere, because the first two are different.
        var steps = new List<int[]> { new[] { 0 } };
        for (var edits = 1; edits <= MaxEdits; edits++)
        {
            for (var diagonal = -edits; diagonal <= edits; diagonal += 2)
            {
                var place = IsAdded(diagonal, edits, farthest.AsSpan(Middle - edits + 1, (2 * edits) - 1))
                    ? farthest[Middle + diagonal + 1]
                    : farthest[Middle + diagonal - 1] + 1;
                while (place < before.Length && place - diagonal < after.Length && before[place] == after[place - diagonal])
                {
                    place++;
                }

                farthest[Middle + diagonal] = place;
                if (place >= before.Length && place - diagonal >= after.Length)
                {
                    return GoBack(steps, before.Length, after.Length);
                }
            }

            steps.Add(farthest[(Middle - edits)..(Middle + edits + 1)]);
        }

        return null;
    }

    private static List<Difference> GoBack(List<int[]> steps, int place, int newPlace)
    {
        var found = new List<Difference>();
        for (var edits = steps.Count; edits > 0; edits--)
        {
            var diagonal = place - newPlace;
            var isAdded = IsAdded(diagonal, edits, steps[edits - 1]);
            var from = isAdded ? diagonal + 1 : diagonal - 1;
            place = steps[edits - 1][from + edits - 1];
            newPlace = place - from;
            var (end, newEnd) = isAdded ? (place, newPlace + 1) : (place + 1, newPlace);
            if (found.Count > 0 && (found[^1].Start, found[^1].NewStart) == (end, newEnd))
            {
                found[^1] = found[^1] with { Start = place, NewStart = newPlace };
            }
            else
            {
                found.Add(new(place, end, newPlace, newEnd));
            }
        }

        found.Reverse();
        return found;
    }

    /// <summary>Whether the last edit on the way to a diagonal adds something, and does not remove it.</summary>
    /// <param name="before">How far the step before has come. It has one diagonal less on each side.</param>
    private static bool IsAdded(int diagonal, int edits, ReadOnlySpan<int> before) =>
        diagonal == -edits || (diagonal != edits && before[diagonal + edits - 2] < before[diagonal + edits]);
}
