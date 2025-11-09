using System;
using System.Collections.Generic;
using Sandbox.ModAPI;
using ProductionController.ProductionController.Model;
using VRage;
using VRage.Game.ModAPI.Ingame;
using IMyCubeGrid = VRage.Game.ModAPI.IMyCubeGrid;
using IMyInventory = VRage.Game.ModAPI.IMyInventory;

namespace ProductionController.ProductionController.Services
{
    public sealed class GridInventoryScanner : IInventoryScanner
    {
        private readonly List<IMyTerminalBlock> _tmpBlocks =
            new List<IMyTerminalBlock>(ProductionControllerConstants.Capacity.INVENTORY_SCANNER_BLOCKS);

        private readonly List<MyInventoryItem> _tmpItems =
            new List<MyInventoryItem>(ProductionControllerConstants.Capacity.INVENTORY_SCANNER_ITEMS);

        private readonly Dictionary<string, MyFixedPoint> _totals =
            new Dictionary<string, MyFixedPoint>(ProductionControllerConstants.Capacity.INVENTORY_TOTALS_CAPACITY,
                StringComparer.OrdinalIgnoreCase);

        private IMyGridTerminalSystem _cachedTerminalSystem;
        private IMyCubeGrid _lastGrid;

        public IReadOnlyDictionary<string, MyFixedPoint> Totals => _totals;
        public int TotalStacks { get; private set; }
        public int TotalInventories { get; private set; }

        public void Refresh(IMyCubeGrid grid)
        {
            ResetCounters();

            if (grid == null)
            {
                _cachedTerminalSystem = null;
                _lastGrid = null;
                return;
            }

            if (_lastGrid != grid || _cachedTerminalSystem == null)
            {
                _lastGrid = grid;
                _cachedTerminalSystem = GetTerminalSystem(grid);
            }

            if (_cachedTerminalSystem == null) return;

            _tmpBlocks.Clear();
            _cachedTerminalSystem.GetBlocks(_tmpBlocks);

            for (var bi = 0; bi < _tmpBlocks.Count; bi++)
            {
                var block = _tmpBlocks[bi];
                if (!IsValidBlock(block, grid)) continue;

                ScanBlockInventories(block);
            }
        }

        private void ResetCounters()
        {
            _totals.Clear();
            TotalStacks = 0;
            TotalInventories = 0;
        }

        private static IMyGridTerminalSystem GetTerminalSystem(IMyCubeGrid grid)
        {
            return MyAPIGateway.TerminalActionsHelper.GetTerminalSystemForGrid(grid);
        }

        private static bool IsValidBlock(IMyTerminalBlock block, IMyCubeGrid grid)
        {
            return block != null && block.CubeGrid == grid && block.HasInventory;
        }

        private void ScanBlockInventories(IMyTerminalBlock block)
        {
            var invCount = block.InventoryCount;
            for (var ii = 0; ii < invCount; ii++)
            {
                var inventory = block.GetInventory(ii);
                if (inventory == null) continue;

                TotalInventories++;
                ScanInventory(inventory);
            }
        }

        private void ScanInventory(IMyInventory inventory)
        {
            _tmpItems.Clear();
            inventory.GetItems(_tmpItems);

            for (var si = 0; si < _tmpItems.Count; si++)
            {
                var item = _tmpItems[si];
                TotalStacks++;

                var type = item.Type;
                var shortType = RemoveMyObjectBuilderPrefix(type.TypeId);
                var keyPath = shortType + "/" + (type.SubtypeId ?? string.Empty);

                MyFixedPoint existing;
                if (_totals.TryGetValue(keyPath, out existing))
                    _totals[keyPath] = existing + item.Amount;
                else
                    _totals[keyPath] = item.Amount;
            }
        }

        private static string RemoveMyObjectBuilderPrefix(string typeId)
        {
            if (string.IsNullOrEmpty(typeId)) return string.Empty;
            var prefix = ProductionControllerConstants.Parsing.OBJECT_BUILDER_PREFIX;
            return typeId.StartsWith(prefix, StringComparison.Ordinal)
                ? typeId.Substring(prefix.Length)
                : typeId;
        }
    }
}