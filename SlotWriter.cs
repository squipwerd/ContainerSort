using System;
using System.Linq;

namespace ContainerSort;

/// <summary>Moves the slots from one arrangement to another, and puts everything back if any step fails.</summary>
public static class SlotWriter
{
    /// <param name="before">What each slot holds now (null = empty).</param>
    /// <param name="after">What each slot should hold.</param>
    /// <param name="store">Puts an item in a slot, replacing what is there.</param>
    /// <param name="clear">Empties a slot.</param>
    /// <param name="holds">Does the slot now hold exactly this item (or nothing, for null)?</param>
    /// <returns>How many slots changed.</returns>
    public static int Apply<T>(T[] before, T[] after, Action<int, T> store, Action<int> clear, Func<int, T, bool> holds)
        where T : class
    {
        var changed = Enumerable.Range(0, before.Length).Where(i => !ReferenceEquals(before[i], after[i])).ToArray();
        try
        {
            Write(after);
        }
        catch (Exception e)
        {
            try { Write(before); }
            catch (Exception undo) { throw new AggregateException("Sorting failed, and so did undoing it.", e, undo); }
            throw new InvalidOperationException("Sorting failed. Everything was put back.", e);
        }
        return changed.Length;

        void Write(T[] items)
        {
            // Fill before emptying, so the container never looks empty to the game partway through.
            foreach (var i in changed) if (items[i] != null) store(i, items[i]);
            foreach (var i in changed) if (items[i] == null) clear(i);
            foreach (var i in changed)
                if (!holds(i, items[i])) throw new InvalidOperationException($"Slot {i} did not take its item.");
        }
    }
}
