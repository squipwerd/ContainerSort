using System;
using System.Collections.Generic;
using System.Linq;

namespace ContainerSort;

/// <summary>One stack as the planner sees it. Holds no game types, so all of this file runs offline.</summary>
public sealed class Stack
{
    public int Category;
    public string Name = "";
    public string Id = "";
    public int Quality;
    public string Packaging = "";

    /// <summary>Everything else the item carries (water level, colour...). Stacks that differ here never combine.</summary>
    public string Data = "";

    /// <summary>Item count, or whole dollars for cash.</summary>
    public int Amount;

    /// <summary>The most that fits in one slot, in the same unit as <see cref="Amount"/>.</summary>
    public int Limit;

    public bool Mergeable = true;
}

/// <summary>What one free slot should hold afterwards: the original stack from <see cref="Source"/>, or a new stack like it.</summary>
public readonly record struct Target(int Source, int Amount, bool IsOriginal);

public static class SortPlanner
{
    /// <summary>
    /// Works out the sorted arrangement without changing anything.
    /// </summary>
    /// <param name="stacks">Current contents by slot; null for an empty slot. Locked slots must be null and not free.</param>
    /// <param name="free">Slots that may be read from and written to.</param>
    /// <param name="accepts">accepts(slot, source): may the stack now in slot "source" be put in "slot"?</param>
    /// <param name="canStack">Would the game itself combine the stacks in these two slots?</param>
    /// <returns>Target per slot (null = empty or untouched), or null if no valid arrangement exists.</returns>
    public static Target?[] Plan(Stack[] stacks, bool[] free, Func<int, int, bool> accepts, Func<int, int, bool> canStack)
    {
        var groups = Enumerable.Range(0, stacks.Length).Where(i => stacks[i] != null)
            .GroupBy(i => Key(stacks[i])).Select(g => g.ToArray()).ToList();
        groups.Sort((a, b) => Compare(stacks[a[0]], stacks[b[0]]));

        // The wanted stacks, in order.
        var wanted = new List<(int[] Group, int Amount)>();
        foreach (var group in groups)
            wanted.AddRange(Amounts(group, stacks, canStack).Select(amount => (group, amount)));

        var fits = wanted.Select(w => Enumerable.Range(0, stacks.Length)
            .Select(slot => free[slot] && w.Group.All(source => accepts(slot, source))).ToArray()).ToArray();
        var placed = Place(fits, wanted, stacks.Length);
        if (placed == null) return null;

        // Reuse the original item wherever a stack only moves; build a new one only where the amount changes.
        var plan = new Target?[stacks.Length];
        var used = new bool[stacks.Length];
        for (var slot = 0; slot < placed.Length; slot++)
        {
            if (placed[slot] < 0) continue;
            var (group, amount) = wanted[placed[slot]];
            if (!group.Contains(slot) || stacks[slot].Amount != amount) continue;
            plan[slot] = new Target(slot, amount, true);
            used[slot] = true;
        }
        for (var slot = 0; slot < placed.Length; slot++)
        {
            if (placed[slot] < 0 || plan[slot] != null) continue;
            var (group, amount) = wanted[placed[slot]];
            var source = Array.FindIndex(group, s => !used[s] && stacks[s].Amount == amount);
            if (source >= 0) used[group[source]] = true;
            plan[slot] = source >= 0 ? new Target(group[source], amount, true) : new Target(group[0], amount, false);
        }
        return plan;
    }

    /// <summary>Checks a plan from scratch, sharing no logic with <see cref="Plan"/>. Returns what is wrong, or null.</summary>
    public static string FindProblem(Stack[] stacks, bool[] free, Target?[] plan, Func<int, int, bool> accepts)
    {
        var totals = new Dictionary<object, long>();
        for (var slot = 0; slot < stacks.Length; slot++)
        {
            if (stacks[slot] == null) continue;
            if (!free[slot]) return $"slot {slot} is locked but was read";
            totals[Key(stacks[slot])] = totals.GetValueOrDefault(Key(stacks[slot])) + stacks[slot].Amount;
        }
        var originals = new HashSet<int>();
        for (var slot = 0; slot < plan.Length; slot++)
        {
            if (plan[slot] is not { } target) continue;
            var source = stacks[target.Source];
            if (!free[slot]) return $"slot {slot} is locked";
            if (!accepts(slot, target.Source)) return $"slot {slot} does not accept {source.Id}";
            if (target.IsOriginal && !originals.Add(target.Source)) return $"slot {target.Source} is used twice";
            if (target.IsOriginal && source.Amount != target.Amount) return $"slot {target.Source} changed amount";
            if (!target.IsOriginal && !source.Mergeable) return $"{source.Id} may not be combined";
            if (!target.IsOriginal && (target.Amount < 1 || target.Amount > source.Limit)) return $"{source.Id} has a bad amount";
            totals[Key(source)] -= target.Amount;
        }
        return totals.Values.Any(left => left != 0) ? "totals do not match" : null;
    }

    private static object Key(Stack s) => (s.Category, s.Name, s.Id, s.Quality, s.Packaging, s.Data);

    private static int Compare(Stack a, Stack b)
    {
        var c = a.Category.CompareTo(b.Category);
        if (c == 0) c = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        if (c == 0) c = string.CompareOrdinal(a.Name, b.Name);
        if (c == 0) c = string.CompareOrdinal(a.Id, b.Id);
        if (c == 0) c = b.Quality.CompareTo(a.Quality); // best first
        if (c == 0) c = string.CompareOrdinal(a.Packaging, b.Packaging);
        return c != 0 ? c : string.CompareOrdinal(a.Data, b.Data);
    }

    /// <summary>Stack sizes for one group: full stacks and then the rest, or unchanged if it may not be combined.</summary>
    private static IEnumerable<int> Amounts(int[] group, Stack[] stacks, Func<int, int, bool> canStack)
    {
        var limit = group.Min(i => stacks[i].Limit);
        var combine = group.All(i => stacks[i].Mergeable && stacks[i].Amount >= 1 && stacks[i].Amount <= limit)
            && group.All(a => group.All(b => a == b || canStack(a, b)));
        if (!combine) return group.Select(i => stacks[i].Amount).OrderByDescending(x => x);

        var total = group.Sum(i => stacks[i].Amount);
        var amounts = Enumerable.Repeat(limit, total / limit).ToList();
        if (total % limit > 0) amounts.Add(total % limit);
        return amounts;
    }

    /// <summary>
    /// Gives each slot, first to last, the earliest wanted stack it accepts that still leaves room for all the others.
    /// The result depends only on the stacks and the filters, not on where things were, so sorting twice changes nothing.
    /// </summary>
    private static int[] Place(bool[][] fits, List<(int[] Group, int Amount)> wanted, int slots)
    {
        var left = Enumerable.Range(0, wanted.Count).ToList();
        if (!CanPlaceAll(fits, left, 0, slots)) return null;

        var placed = Enumerable.Repeat(-1, slots).ToArray();
        for (var slot = 0; slot < slots && left.Count > 0; slot++)
        {
            foreach (var stack in left)
            {
                if (!fits[stack][slot]) continue;
                var others = left.Where(s => s != stack).ToList();
                if (!CanPlaceAll(fits, others, slot + 1, slots)) continue;
                placed[slot] = stack;
                left = others;
                break;
            }
        }
        return left.Count == 0 ? placed : null;
    }

    /// <summary>Bipartite matching: can every one of these stacks get its own slot, from firstSlot on?</summary>
    private static bool CanPlaceAll(bool[][] fits, List<int> stacks, int firstSlot, int slots)
    {
        var holder = Enumerable.Repeat(-1, slots).ToArray();
        return stacks.All(stack => TryPlace(stack, new bool[slots]));

        bool TryPlace(int stack, bool[] tried)
        {
            for (var slot = firstSlot; slot < slots; slot++)
            {
                if (!fits[stack][slot] || tried[slot]) continue;
                tried[slot] = true;
                if (holder[slot] >= 0 && !TryPlace(holder[slot], tried)) continue;
                holder[slot] = stack;
                return true;
            }
            return false;
        }
    }
}
