using System;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Storage;
using Il2CppScheduleOne.UI;
using MelonLoader;

[assembly: MelonInfo(typeof(ContainerSort.Core), ModInfo.Name, ModInfo.Version, ModInfo.Author)]
[assembly: MelonGame("TVGS", "Schedule I")]
[assembly: HarmonyDontPatchAll] // patched below, so a failure turns the mod off instead of going unnoticed

namespace ContainerSort;

/// <summary>
/// Adds a Sort button to the storage menu. The button is shown by watching the menu, and items move only through
/// the calls the game uses when a player swaps two items, so friends see the result without having the mod.
/// </summary>
public sealed class Core : MelonMod
{
    private static Core _instance;

    private MelonPreferences_Entry<bool> _enabled;
    private SortButton _button;
    private StorageEntity _opened;
    private bool _sortable;
    private bool _failed;

    public override void OnInitializeMelon()
    {
        _instance = this;
        // Saved to UserData/MelonPreferences.cfg in the r2modman profile.
        var settings = MelonPreferences.CreateCategory(ModInfo.Name);
        _enabled = settings.CreateEntry("Enabled", true, description: "Show a Sort button in storage containers.");
        try
        {
            HarmonyInstance.PatchAll(typeof(Viewers));
            LoggerInstance.Msg(_enabled.Value ? "Loaded." : "Loaded, but disabled in settings.");
        }
        catch (Exception e)
        {
            TurnOff(e);
        }
    }

    public override void OnSceneWasLoaded(int buildIndex, string sceneName) => Viewers.Forget();

    public override void OnUpdate()
    {
        if (_failed) return;
        try
        {
            var menu = Singleton<StorageMenu>.InstanceExists ? Singleton<StorageMenu>.Instance : null;
            if (menu == null) return;
            if (_button == null || !_button.IsFor(menu))
            {
                if (menu.Container.gameObject.activeInHierarchy) return; // build it once the menu is closed
                _button = new SortButton(menu, OnClick);
                LoggerInstance.Msg("Added the Sort button.");
            }

            var entity = menu.IsOpen ? menu.OpenedStorageEntity : null;
            if (entity?.Pointer != _opened?.Pointer)
            {
                _opened = entity;
                _sortable = entity != null && ContainerSorter.IsSortable(entity);
            }
            _button.Update(_enabled.Value && _sortable);
        }
        catch (Exception e)
        {
            TurnOff(e);
        }
    }

    private void OnClick()
    {
        if (_failed || !_sortable || _opened == null) return;
        try
        {
            var result = ContainerSorter.Sort(_opened);
            LoggerInstance.Msg($"{_opened.StorageEntityName}: {result}");
            if (result == ContainerSorter.Result.InUse) _button.Say("IN USE");
            if (result == ContainerSorter.Result.NoRoom) _button.Say("CAN'T SORT");
        }
        catch (Exception e)
        {
            TurnOff(e);
        }
    }

    /// <summary>Stops for good instead of failing again, for example after a game update.</summary>
    internal static void TurnOff(Exception e)
    {
        if (_instance._failed) return;
        _instance._failed = true;
        _instance.LoggerInstance.Error("Turned off until the next launch because of an error:", e);
        try { _instance._button?.Update(false); }
        catch { /* the menu is already gone */ }
    }
}
