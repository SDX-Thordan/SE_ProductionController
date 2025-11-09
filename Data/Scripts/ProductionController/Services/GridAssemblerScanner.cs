using System;
using System.Collections.Generic;
using Sandbox.Definitions;
using Sandbox.ModAPI;
using ProductionController.ProductionController.Model;
using VRage;
using VRage.Game.ModAPI;

namespace ProductionController.ProductionController.Services
{
    public sealed class GridAssemblerScanner : IAssemblerScanner
    {
        private static readonly StringComparison NameCompare = StringComparison.OrdinalIgnoreCase;

        private readonly Dictionary<string, MyFixedPoint> _queueTotals =
            new Dictionary<string, MyFixedPoint>(ProductionControllerConstants.Capacity.INVENTORY_TOTALS_CAPACITY,
                StringComparer.OrdinalIgnoreCase);

        private readonly List<AssemblerEntry> _snapshot =
            new List<AssemblerEntry>(ProductionControllerConstants.Capacity.ASSEMBLER_POOL_INITIAL * 2);

        private readonly List<IMyAssembler> _tmpAssemblers =
            new List<IMyAssembler>(ProductionControllerConstants.Capacity.ASSEMBLER_POOL_INITIAL * 2);

        private IMyGridTerminalSystem _cachedTerminalSystem;
        private IMyCubeGrid _lastGrid;

        public IReadOnlyList<AssemblerEntry> Snapshot => _snapshot;
        public IReadOnlyDictionary<string, MyFixedPoint> QueueTotals => _queueTotals;

        public void Refresh(IMyCubeGrid grid)
        {
            _snapshot.Clear();
            _tmpAssemblers.Clear();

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

            _cachedTerminalSystem.GetBlocksOfType(_tmpAssemblers);
            for (var i = 0; i < _tmpAssemblers.Count; i++)
            {
                var assembler = _tmpAssemblers[i];
                if (!IsValidAssembler(assembler, grid)) continue;

                var entry = CreateAssemblerEntry(assembler);
                _snapshot.Add(entry);
            }
        }

        public void ScanAssemblerQueues()
        {
            _queueTotals.Clear();

            for (var i = 0; i < _snapshot.Count; i++)
            {
                var entry = _snapshot[i];
                if (entry == null || entry.Assembler == null || entry.Ignored) continue;

                var assembler = entry.Assembler;
                if (assembler.IsQueueEmpty) continue;

                try
                {
                    var queue = assembler.GetQueue();
                    if (queue == null) continue;

                    for (var qi = 0; qi < queue.Count; qi++)
                    {
                        var item = queue[qi];
                        var bp = item.Blueprint as MyBlueprintDefinitionBase;
                        if (bp == null || bp.Results == null || bp.Results.Length == 0) continue;

                        var resultId = bp.Results[0].Id;
                        if (resultId.TypeId.IsNull) continue;

                        var shortType = RemoveMyObjectBuilderPrefix(resultId.TypeId.ToString());
                        var keyPath = shortType + "/" + (resultId.SubtypeName ?? string.Empty);
                        var amount = item.Amount;

                        MyFixedPoint existing;
                        if (_queueTotals.TryGetValue(keyPath, out existing))
                            _queueTotals[keyPath] = existing + amount;
                        else
                            _queueTotals[keyPath] = amount;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Instance.Error($"Failed to scan queue for assembler {entry.Name}", ex);
                }
            }
        }

        private static IMyGridTerminalSystem GetTerminalSystem(IMyCubeGrid grid)
        {
            return MyAPIGateway.TerminalActionsHelper.GetTerminalSystemForGrid(grid);
        }

        private static bool IsValidAssembler(IMyAssembler assembler, IMyCubeGrid grid)
        {
            return assembler != null && assembler.CubeGrid == grid;
        }

        private static AssemblerEntry CreateAssemblerEntry(IMyAssembler assembler)
        {
            var name = GetAssemblerName(assembler);
            var ignored = IsManuallyIgnored(name);
            return new AssemblerEntry(assembler, name, ignored);
        }

        private static string GetAssemblerName(IMyAssembler assembler)
        {
            return assembler.CustomName ?? assembler.DisplayNameText ?? string.Empty;
        }

        private static bool IsManuallyIgnored(string name)
        {
            return name.IndexOf(ProductionControllerConstants.Parsing.MANUAL_IGNORE_TAG, NameCompare) >= 0;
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