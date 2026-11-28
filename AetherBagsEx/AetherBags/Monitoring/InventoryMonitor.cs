using System;
using System.Collections.Generic;
using System.Linq;
using AetherBags.Addons;
using AetherBags.Configuration;
using AetherBags.Inventory.Context;
using AetherBags.Inventory.Scanning;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Inventory.InventoryEventArgTypes;
using Dalamud.Game.NativeWrapper;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Text.ReadOnly;
using AtkValueType = FFXIVClientStructs.FFXIV.Component.GUI.AtkValueType;

namespace AetherBags.Monitoring;

public static unsafe class DragDropState
{
    /// <summary>
    /// Returns true if the game's drag-drop manager is currently dragging.
    /// </summary>
    public static bool IsDragging => AtkStage.Instance()->DragDropManager.IsDragging;
}

public class InventoryMonitor : IDisposable
{

    public InventoryMonitor()
    {
        var bags = new[] { "Inventory", "InventoryLarge", "InventoryExpansion" };
        var saddle = new[] { "InventoryBuddy" };
        var retainer = new[] { "InventoryRetainer", "InventoryRetainerLarge" };
        var armoury = new[] { "ArmouryBoard" };
        var companyChest = new[] { "FreeCompanyChest" };

        Services.AddonLifecycle.RegisterListener(AddonEvent.PostSetup, saddle, OnPostSetup);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PostSetup, retainer, OnPostSetup);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PostSetup, armoury, OnPostSetup);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PostSetup, companyChest, OnPostSetup);

        Services.AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, saddle, OnPreFinalize);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, retainer, OnPreFinalize);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, armoury, OnPreFinalize);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, companyChest, OnPreFinalize);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, bags, OnInventoryPreFinalize);

        // PreRefresh Handlers
        Services.AddonLifecycle.RegisterListener(AddonEvent.PreRefresh, bags, InventoryPreRefreshHandler);

        // PostRequestedUpdate
        Services.AddonLifecycle.RegisterListener(AddonEvent.PostRequestedUpdate, "Inventory", OnInventoryUpdate);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PostRequestedUpdate, "InventoryBuddy", OnSaddleBagUpdate);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PostRequestedUpdate, retainer, OnRetainerInventoryUpdate);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PostRequestedUpdate, "ArmouryBoard", OnArmouryUpdate);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PostRequestedUpdate, "FreeCompanyChest", OnCompanyChestUpdate);

        // The board is only set up once; later "open part X" requests arrive as a
        // plain Show, so hiding and part syncing have to happen there too.
        Services.AddonLifecycle.RegisterListener(AddonEvent.PostShow, armoury, OnArmouryShow);

        // Dalamud raw event for raw inventory changes (scans once per frame)
        Services.GameInventory.InventoryChangedRaw += OnInventoryChangedRaw;

        Services.Logger.Verbose("InventoryLifecycles initialized");
    }

    private void OnPreFinalize(AddonEvent type, AddonArgs args)
    {
        CloseInventories(args.AddonName);
    }

    private void OnPostSetup(AddonEvent type, AddonArgs args)
    {
        OpenInventories(args.AddonName);
    }

    private void OnInventoryPreFinalize(AddonEvent type, AddonArgs args)
    {
        System.AddonInventoryWindow.Close();
    }

    private unsafe void OpenInventories(string name)
    {
        GeneralSettings config = System.Config.General;
        bool vanillaBypassActive = System.AetherBagsAPI?.API.IsVanillaInventoryBypassActive ?? false;

        if (name.Contains("Retainer") && config.OpenRetainerWithGameInventory && !vanillaBypassActive)
        {
            System.AddonRetainerWindow.Open();
            if (config.HideGameRetainer)
            {
                string[] retainerAddons = [
                    "InventoryRetainer",
                    "InventoryRetainerLarge",
                    "RetainerGrid",
                    "RetainerGrid0",
                    "RetainerGrid1",
                    "RetainerGrid2",
                    "RetainerGrid3",
                    "RetainerGrid4",
                    "RetainerGrid5",
                    "RetainerGridCrystal",
                    "RetainerCrystalGrid"
                ];

                foreach (var addonName in retainerAddons)
                {
                    var addon = RaptureAtkUnitManager.Instance()->GetAddonByName(addonName);
                    if (addon != null)
                    {
                        addon->IsVisible = false;
                    }
                }
            }
        }

        if (name.Contains("InventoryBuddy") && config.OpenSaddleBagsWithGameInventory && !vanillaBypassActive)
        {
            System.AddonSaddleBagWindow.Open();
            if (config.HideGameSaddleBags)
            {
                var addon = RaptureAtkUnitManager.Instance()->GetAddonByName("InventoryBuddy");
                if (addon != null)
                {
                    addon->IsVisible = false;
                }
            }
        }

        if (name.Contains("ArmouryBoard") && config.OpenArmouryWithGameInventory && !vanillaBypassActive)
        {
            System.AddonArmouryWindow.Open();
            if (config.HideGameArmoury)
            {
                var addon = RaptureAtkUnitManager.Instance()->GetAddonByName("ArmouryBoard");
                if (addon != null)
                {
                    addon->IsVisible = false;
                }
            }
        }

        if (name.Contains("FreeCompanyChest") && config.OpenCompanyChestWithGameInventory && !vanillaBypassActive)
        {
            System.AddonCompanyChestWindow.Open();
            if (config.HideGameCompanyChest)
            {
                var addon = RaptureAtkUnitManager.Instance()->GetAddonByName("FreeCompanyChest");
                if (addon != null)
                {
                    addon->IsVisible = false;
                }
            }
        }
    }

    private void CloseInventories(string name)
    {
        if (name.Contains("Retainer")) System.AddonRetainerWindow.Close();
        if (name.Contains("InventoryBuddy")) System.AddonSaddleBagWindow.Close();
        if (name.Contains("ArmouryBoard")) System.AddonArmouryWindow.Close();
        if (name.Contains("FreeCompanyChest")) System.AddonCompanyChestWindow.Close();
    }

    private static bool IsInUnsafeState()
    {
        if (!Services.ClientState.IsLoggedIn)
            return true;

        return Services.Condition.Any(ConditionFlag.BetweenAreas, ConditionFlag.BetweenAreas51);
    }

    /*
    values[0] = OpenType
    values[1] = OpenTitleId
    values[2] = tab index
    values[3] = InventoryAddonId | (OpenerAddonId << 16)
    values[4] = focus
    values[5] = title
    values[6] = upper title
    values[7] = can use Saddlebags (Agent InventoryBuddy IsActivatable)
    */

    private static readonly HashSet<InventoryType> RefreshTriggerContainers = BuildRefreshTriggerContainers();

    private static HashSet<InventoryType> BuildRefreshTriggerContainers()
    {
        var set = new HashSet<InventoryType>(InventoryScanner.StandardInventories)
        {
            InventoryType.SaddleBag1,
            InventoryType.SaddleBag2,
            InventoryType.PremiumSaddleBag1,
            InventoryType.PremiumSaddleBag2,
            InventoryType.RetainerPage1,
            InventoryType.RetainerPage2,
            InventoryType.RetainerPage3,
            InventoryType.RetainerPage4,
            InventoryType.RetainerPage5,
            InventoryType.RetainerPage6,
            InventoryType.RetainerPage7,
            InventoryType.RetainerCrystals,
            InventoryType.RetainerEquippedItems,
            InventoryType.FreeCompanyPage1,
            InventoryType.FreeCompanyPage2,
            InventoryType.FreeCompanyPage3,
            InventoryType.FreeCompanyPage4,
            InventoryType.FreeCompanyPage5,
        };
        return set;
    }

    private void OnInventoryChangedRaw(IReadOnlyCollection<InventoryEventArgs> events)
    {
        bool needsRefresh = false;
        foreach (var inventoryEventArgs in events)
        {
            if (RefreshTriggerContainers.Contains((InventoryType)inventoryEventArgs.Item.ContainerType))
            {
                needsRefresh = true;
                break;
            }
        }

        if (needsRefresh)
        {
            Services.Framework.RunOnTick(() =>
            {
                if (IsInUnsafeState() || DragDropState.IsDragging) return;

                System.LootedItemsTracker.FlushPendingChanges();
                System.AddonInventoryWindow?.RefreshFromLifecycle();
                System.AddonSaddleBagWindow?.RefreshFromLifecycle();
                System.AddonRetainerWindow?.RefreshFromLifecycle();
                System.AddonArmouryWindow?.RefreshFromLifecycle();
                System.AddonCompanyChestWindow?.RefreshFromLifecycle();
            });
        }
    }

    private unsafe void InventoryPreRefreshHandler(AddonEvent type, AddonArgs args)
    {
        if (args is not AddonRefreshArgs refreshArgs)
            return;

        if (IsInUnsafeState())
            return;

        GeneralSettings config = System.Config.General;
        bool vanillaBypassActive = System.AetherBagsAPI?.API.IsVanillaInventoryBypassActive ?? false;

        Services.Logger.DebugOnly("PreRefresh event for Inventory detected");

        AtkValuePtr[] atkValues = refreshArgs.AtkValueEnumerable.ToArray();

        if (atkValues.Length < 7) return;

        AtkValue* value5 = (AtkValue*)atkValues[5].Address;
        AtkValue* value6 = (AtkValue*)atkValues[6].Address;

        if (value5->Type != AtkValueType.ManagedString || value6->Type != AtkValueType.ManagedString)
            return;

        ReadOnlySeString title = value5->String.AsReadOnlySeString();
        ReadOnlySeString upperTitle = value6->String.AsReadOnlySeString();

        System.AddonInventoryWindow.SetNotification(new InventoryNotificationInfo(title, upperTitle));

        if (config.HideGameInventory && !vanillaBypassActive)
        {
            refreshArgs.AtkValueCount = 0;
        }

        if (config.OpenWithGameInventory && !vanillaBypassActive)
        {
            AtkValue* value1 = (AtkValue*)atkValues[1].Address;
            int openTitleId = value1->Int;

            if (openTitleId == 0)
            {
                System.AddonInventoryWindow.Toggle();
            }
            else
            {
                System.AddonInventoryWindow.Open();
            }
        }
    }

    private void OnInventoryUpdate(AddonEvent type, AddonArgs args)
    {
        if (IsInUnsafeState())
            return;

        if (DragDropState.IsDragging)
            return;

        System.LootedItemsTracker.FlushPendingChanges();
        System.AddonInventoryWindow?.RefreshFromLifecycle();
    }

    private void OnSaddleBagUpdate(AddonEvent type, AddonArgs args)
    {
        if (IsInUnsafeState())
            return;

        if (DragDropState.IsDragging)
            return;

        System.LootedItemsTracker.FlushPendingChanges();
        System.AddonSaddleBagWindow?.RefreshFromLifecycle();
    }

    private void OnRetainerInventoryUpdate(AddonEvent type, AddonArgs args)
    {
        if (IsInUnsafeState())
            return;

        if (DragDropState.IsDragging)
            return;

        System.LootedItemsTracker.FlushPendingChanges();
        System.AddonRetainerWindow?.RefreshFromLifecycle();
    }

    private unsafe void OnArmouryShow(AddonEvent type, AddonArgs args)
    {
        var unitManager = RaptureAtkUnitManager.Instance();
        if (unitManager == null) return;

        var armouryWindow = System.AddonArmouryWindow;
        if (armouryWindow is null) return;

        GeneralSettings config = System.Config.General;
        bool vanillaBypassActive = System.AetherBagsAPI?.API.IsVanillaInventoryBypassActive ?? false;
        if (vanillaBypassActive) return;

        if (config.OpenArmouryWithGameInventory)
        {
            // Read the requested part before hiding: once the vanilla board is
            // hidden the game may tear it down, and a deferred read comes back empty.
            armouryWindow.SyncPartFromGame();

            armouryWindow.Open();

            Services.Framework.RunOnTick(armouryWindow.SyncPartFromGame);
        }

        if (config.HideGameArmoury)
        {
            var addon = unitManager->GetAddonByName("ArmouryBoard");
            if (addon != null)
            {
                addon->IsVisible = false;
            }
        }
    }

    private unsafe void OnArmouryUpdate(AddonEvent type, AddonArgs args)
    {
        if (IsInUnsafeState())
            return;

        if (System.Config.General.HideGameArmoury)
        {
            var unitManager = RaptureAtkUnitManager.Instance();
            var armouryAddon = unitManager != null ? unitManager->GetAddonByName("ArmouryBoard") : null;
            if (armouryAddon != null)
            {
                armouryAddon->IsVisible = false;
            }
        }

        if (DragDropState.IsDragging)
            return;

        System.LootedItemsTracker.FlushPendingChanges();
        System.AddonArmouryWindow?.RefreshFromLifecycle();
    }

    private unsafe void OnCompanyChestUpdate(AddonEvent type, AddonArgs args)
    {
        if (IsInUnsafeState())
            return;

        GeneralSettings config = System.Config.General;
        bool vanillaBypassActive = System.AetherBagsAPI?.API.IsVanillaInventoryBypassActive ?? false;
        // Only hide the vanilla chest while our replacement window is open. Once it
        // starts closing, a deferred restore+close has been queued; hiding again here
        // would leave the vanilla addon invisible but logically open and block input.
        if (config.OpenCompanyChestWithGameInventory && config.HideGameCompanyChest && !vanillaBypassActive
            && System.AddonCompanyChestWindow.IsOpen
            && !AddonCompanyChestWindow.VanillaClosePending)
        {
            var unitManager = RaptureAtkUnitManager.Instance();
            var chestAddon = unitManager != null ? unitManager->GetAddonByName("FreeCompanyChest") : null;
            if (chestAddon != null)
            {
                chestAddon->IsVisible = false;
            }
        }

        if (DragDropState.IsDragging)
            return;

        System.LootedItemsTracker.FlushPendingChanges();
        System.AddonCompanyChestWindow?.RefreshFromLifecycle();
    }

    public void Dispose()
    {
        Services.GameInventory.InventoryChangedRaw -= OnInventoryChangedRaw;
        Services.AddonLifecycle.UnregisterListener(OnPostSetup, OnPreFinalize, OnInventoryUpdate, OnSaddleBagUpdate, OnRetainerInventoryUpdate, OnArmouryUpdate, OnArmouryShow, OnCompanyChestUpdate, OnInventoryPreFinalize, InventoryPreRefreshHandler);
    }
}