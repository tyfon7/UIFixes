using System;
using System.Reflection;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT.InventoryLogic;
using EFT.InventoryLogic.Operations;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using SPTushonka.Reflection.Patching;
using AbstractOperation = EFT.InventoryLogic.Operations.AbstractOperation;

namespace UIFixes;

// Lets items grow up and to the left when there's no room to grow down and to the right
public static class ItemResizePatches
{
    public static ModulePatch[] Enable()
    {
        ModulePatch[] patches = [
            new MoveToResizePatch(),
        ];

        foreach (var patch in patches)
        {
            patch.Enable();
        }

        return patches;
    }

    public class MoveToResizePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.Resize));
        }

        [PatchPostfix]
        public static void Postfix(Item item, IntVec2 oldSize, IntVec2 newSize, bool simulate, ref OperationResult<IContainerResizeResult> __result)
        {
            if (__result.Succeeded)
            {
                return;
            }

            var address = item.CurrentAddress?.TryCast<GridItemAddress>();
            if (address == null)
            {
                return;
            }

            Grid grid = address.Grid;
            LocationInGrid oldLocation = grid.GetItemLocation(item);
            if (oldLocation == null)
            {
                return;
            }

            if (oldLocation.r == ItemRotation.Vertical)
            {
                oldSize = new IntVec2(oldSize.Y, oldSize.X);
                newSize = new IntVec2(newSize.Y, newSize.X);
            }

            // Lift the item out while looking, so it doesn't block itself
            grid.SetLayout(oldSize, oldLocation, false, false);
            LocationInGrid newLocation = FindLocation(grid, oldLocation, oldSize, newSize);

            if (simulate || newLocation == null)
            {
                grid.SetLayout(oldSize, oldLocation, true, false);
            }
            else
            {
                SetLocation(item, grid, newLocation, grid.CreateItemAddress(newLocation));
                grid.SetLayout(newSize, newLocation, true, false);
                grid.FillSpaceBuffer();
            }

            if (newLocation != null)
            {
                var result = new MovedResizeResult(item, address, oldLocation, oldSize);
                __result = new OperationResult<IContainerResizeResult>(result);
            }
        }

        // Closest spot up and/or left, moving no further than the item grew
        private static LocationInGrid FindLocation(Grid grid, LocationInGrid location, IntVec2 oldSize, IntVec2 newSize)
        {
            int minX = Math.Max(0, location.x - Math.Max(0, newSize.X - oldSize.X));
            int minY = Math.Max(0, location.y - Math.Max(0, newSize.Y - oldSize.Y));

            for (int x = location.x; x >= minX; x--)
            {
                for (int y = location.y; y >= minY; y--)
                {
                    if (x + newSize.X > grid.GridWidth || y + newSize.Y > grid.GridHeight)
                    {
                        continue;
                    }

                    LocationInGrid newLocation = new(x, y, location.r);
                    if (grid.CheckLayout(newSize, newLocation))
                    {
                        return newLocation;
                    }
                }
            }

            return null;
        }
    }

    private static void SetLocation(Item item, Grid grid, LocationInGrid location, ItemAddress address)
    {
        grid.ItemCollection.Items[item] = location;
        item.CurrentAddress = address;
    }

    // Custom operation result to combine the move/resize
    public class MovedResizeResult : Il2CppSystem.Object, IContainerResizeResult
    {
        private readonly Item _item;
        private readonly GridItemAddress _oldAddress;
        private readonly LocationInGrid _oldLocation;
        private readonly IntVec2 _oldSize;

        public MovedResizeResult(IntPtr pointer) : base(pointer) { }

        public MovedResizeResult(Item item, GridItemAddress oldAddress, LocationInGrid oldLocation, IntVec2 oldSize) : base(ClassInjector.DerivedConstructorPointer<MovedResizeResult>())
        {
            ClassInjector.DerivedConstructorBody(this);

            _item = item;
            _oldAddress = oldAddress;
            _oldLocation = oldLocation;
            _oldSize = oldSize;
        }

        // Apparently, when the game tests moving items to slots, instead of just not doing a resize operation, it does one where this returns false. Baffling.
        public bool IsRealResize => true;

        public bool CanExecute(ItemController itemController) => true;

        // The item is already back to its old size by now, it just needs to go back to its old spot
        public void RollBack()
        {
            Grid grid = _oldAddress.Grid;

            grid.SetLayout(_oldSize, grid.GetItemLocation(_item), false, false);
            SetLocation(_item, grid, _oldLocation, _oldAddress);
            grid.SetLayout(_oldSize, _oldLocation, true, false);
            grid.FillSpaceBuffer();
        }

        public void RaiseEvents(IItemOwner controller, CommandStatus status)
        {
            if (status != CommandStatus.Succeed)
            {
                return;
            }

            var backendController = controller?.TryCast<BackEndInventoryController>();
            if (backendController == null)
            {
                return;
            }

            var owner = AbstractOperation.ConvertOwner(_oldAddress.GetOwner(), backendController._mainProfileId);
            MoveOperation.MoveCommand command = new()
            {
                Item = _item.Id,
                To = AbstractOperation.FromItemAddress(_item.CurrentAddress),
                FromOwner = owner,
                ToOwner = owner
            };

            // Already moved locally, so nothing to execute. It may have moved again by the time the queue gets here
            Action<Callback> execute = callback =>
            {
                Grid grid = _oldAddress.Grid;
                if (!grid.Contains(_item))
                {
                    callback.Fail("Item is no longer in the grid");
                    return;
                }

                command.To = AbstractOperation.FromItemAddress(_item.CurrentAddress);
                callback.Succeed();
            };

            backendController._backendSession.SendOperationQueued(command, execute, null);
        }
    }
}
