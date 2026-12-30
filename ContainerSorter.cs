using System;
using System.Linq;
using Il2CppFishNet;
using Il2CppInterop.Runtime;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Employees;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.Persistence.Datas;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.Storage;
using Il2CppScheduleOne.UI.Items;
using Il2CppScheduleOne.Vehicles;

namespace ContainerSort;

/// <summary>Reads the open container, asks the planner for an arrangement, and writes it back through the game.</summary>
internal static class ContainerSorter
{
    /// <summary>The game's limit for cash in a normal slot (ItemUIManager.EndCashDrag).</summary>
    private const int CashPerSlot = 1000;

    public enum Result { Sorted, AlreadySorted, InUse, NoRoom }

    /// <summary>
    /// Only the host may sort: the host's changes are final and happen in one go. A joined player's changes arrive
    /// later and could overwrite something that moved in the meantime. Only plain storage is offered.
    /// </summary>
    public static bool IsSortable(StorageEntity entity)
    {
        if (entity == null || !InstanceFinder.IsServer) return false;

        // Dead drops, supplier stashes, delivery pallets, quest mailboxes: touching a dead drop restarts the
        // timer that decides when the cartel robs it.
        if (entity.TryCast<WorldStorageEntity>() != null) return false;
        // Beds and lockers, which employees draw their wages from.
        if (entity.GetComponent<EmployeeHome>() != null) return false;

        return entity.GetComponent<PlaceableStorageEntity>() != null
            || entity.GetComponent<SurfaceStorageEntity>() != null
            || entity.GetComponent<LandVehicle>() != null;
    }

    public static Result Sort(StorageEntity entity)
    {
        if (Singleton<ItemUIManager>.InstanceExists && Singleton<ItemUIManager>.Instance.IsCurrentlyDragging) return Result.InUse;
        if (Viewers.AnyoneElseIn(entity)) return Result.InUse;

        // Everything from here on runs within one frame on the main thread, so nothing else can touch the slots.
        var slots = new ItemSlot[entity.ItemSlots.Count];
        for (var i = 0; i < slots.Length; i++) slots[i] = entity.ItemSlots[i];

        var free = slots.Select(s => !s.IsLocked && !s.IsAddLocked && !s.IsRemovalLocked).ToArray();
        var siblings = slots.Where((_, i) => free[i]).Select(s => s.SiblingSet?.Pointer ?? IntPtr.Zero).Distinct().Count();
        if (siblings > 1) return Result.NoRoom; // no container does this today; do not guess what it would mean

        var before = slots.Select((s, i) => free[i] ? s.ItemInstance : null).ToArray();
        var stacks = before.Select(item => item == null ? null : Describe(item)).ToArray();
        var accepted = slots.Select((slot, i) => before
            .Select(item => free[i] && item != null && slot.DoesItemMatchHardFilters(item) && slot.DoesItemMatchPlayerFilters(item))
            .ToArray()).ToArray();
        bool Accepts(int slot, int source) => accepted[slot][source];

        var plan = SortPlanner.Plan(stacks, free, Accepts, (a, b) => before[a].CanStackWith(before[b], false));
        if (plan == null) return Result.NoRoom;
        var problem = SortPlanner.FindProblem(stacks, free, plan, Accepts);
        if (problem != null) throw new InvalidOperationException($"Bad plan, nothing was changed: {problem}.");

        var after = plan.Select(t => t is not { } target ? null
            : target.IsOriginal ? before[target.Source]
            : Copy(before[target.Source], stacks[target.Source], target.Amount)).ToArray();

        var changed = SlotWriter.Apply(before, after,
            (i, item) => slots[i].SetStoredItem(item),
            i => slots[i].ClearStoredInstance(),
            (i, item) => (slots[i].ItemInstance?.Pointer ?? IntPtr.Zero) == (item?.Pointer ?? IntPtr.Zero));
        return changed == 0 ? Result.AlreadySorted : Result.Sorted;
    }

    private static Stack Describe(ItemInstance item)
    {
        // The save data lists everything an item carries. With the amount blanked out, equal data means equal items.
        var data = item.GetItemData();
        data.Quantity = 0;
        var stack = new Stack
        {
            Category = (int)item.Category,
            Name = item.Name ?? "",
            Id = item.ID ?? "",
            Quality = (int?)item.TryCast<QualityItemInstance>()?.Quality ?? 0,
            Packaging = item.TryCast<ProductItemInstance>()?.PackagingID ?? "",
            Amount = item.Quantity,
            Limit = item.StackLimit,
        };

        var cash = item.TryCast<CashInstance>();
        if (cash != null)
        {
            var balance = cash.Balance;
            if (item.Quantity == 1 && balance >= 1f && balance <= CashPerSlot && balance == MathF.Floor(balance))
            {
                stack.Amount = (int)balance;
                stack.Limit = CashPerSlot;
                data.Cast<CashData>().CashBalance = 0f;
            }
            else
            {
                stack.Mergeable = false; // cents or an unusual amount: move it, but never do sums with it
            }
        }

        stack.Data = ClassName(item) + data.GetJson(false);
        return stack;
    }

    private static ItemInstance Copy(ItemInstance original, Stack stack, int amount)
    {
        var cash = original.TryCast<CashInstance>();
        var copy = original.GetCopy(cash != null ? 1 : amount);
        // The game's own copy of cash comes out empty, so the balance has to be set.
        if (cash != null) copy.Cast<CashInstance>().SetBalance(amount);

        var made = Describe(copy);
        if (made.Amount != amount || made.Data != stack.Data || made.Quality != stack.Quality || made.Packaging != stack.Packaging)
            throw new InvalidOperationException($"Could not copy {stack.Id} exactly. Nothing was changed.");
        return copy;
    }

    private static string ClassName(ItemInstance item) =>
        System.Runtime.InteropServices.Marshal.PtrToStringAnsi(IL2CPP.il2cpp_class_get_name(IL2CPP.il2cpp_object_get_class(item.Pointer)));
}
