using System;
using System.Collections.Generic;
using Sandbox.Definitions;
using Sandbox.ModAPI.Ingame;
using ProductionController.ProductionController.Model;
using VRage;
using VRage.Game;
using VRage.Game.ModAPI;
using IMyAssembler = Sandbox.ModAPI.IMyAssembler;
using IMyFunctionalBlock = Sandbox.ModAPI.IMyFunctionalBlock;

namespace ProductionController.ProductionController.Services
{
    public sealed class ProductionScheduler : IProductionScheduler
    {
        private readonly List<IMyAssembler> _asmAssembly =
            new List<IMyAssembler>(ProductionControllerConstants.Capacity.ASSEMBLER_POOL_INITIAL);

        private readonly List<IMyAssembler> _asmDisassembly =
            new List<IMyAssembler>(ProductionControllerConstants.Capacity.ASSEMBLER_POOL_INITIAL);

        private readonly IBlueprintService _blueprints;

        private readonly List<MyBlueprintDefinitionBase> _eligibleBp =
            new List<MyBlueprintDefinitionBase>(ProductionControllerConstants.Capacity.ASSEMBLER_POOL_INITIAL * 2);

        private readonly List<int> _eligibleIdx =
            new List<int>(ProductionControllerConstants.Capacity.ASSEMBLER_POOL_INITIAL * 2);

        private readonly ILogger _log = Logger.Instance;

        private readonly List<List<QueueItem>> _perAsmAssembly =
            new List<List<QueueItem>>(ProductionControllerConstants.Capacity.ASSEMBLER_POOL_INITIAL);

        private readonly List<List<QueueItem>> _perAsmDisassembly =
            new List<List<QueueItem>>(ProductionControllerConstants.Capacity.ASSEMBLER_POOL_INITIAL);

        private readonly IDefinitionResolver _resolver;

        private readonly List<IMyAssembler> _usable =
            new List<IMyAssembler>(ProductionControllerConstants.Capacity.ASSEMBLER_POOL_INITIAL * 2);

        private readonly List<WorkItem> _workItems =
            new List<WorkItem>(ProductionControllerConstants.Capacity.ASSEMBLER_POOL_INITIAL * 8);

        public ProductionScheduler(IDefinitionResolver resolver, IBlueprintService blueprints)
        {
            _resolver = resolver;
            _blueprints = blueprints;
        }

        public bool TryQueueOne(IMyCubeGrid grid,
            IReadOnlyList<AssemblerEntry> assemblers,
            QuotaSnapshot quota,
            IReadOnlyDictionary<string, MyFixedPoint> totals,
            out string message)
        {
            message = "No action.";
            if (!HasValidQuota(quota))
            {
                message = "No quota.";
                return false;
            }

            var chosen = FirstUsableAssembler(assemblers);
            if (chosen == null)
            {
                message = "No available assembler.";
                return false;
            }

            var target = FindFirstUnsatisfied(quota, totals);
            if (target == null)
            {
                message = "All quotas satisfied or only limits defined.";
                return false;
            }

            MyDefinitionId resultId;
            if (!_resolver.TryResolve(target.KeyPath, out resultId))
            {
                message = "Unknown item: " + target.KeyPath;
                return false;
            }

            var bp = _blueprints.ResolveFirstAssemblyBlueprint(resultId, chosen);
            if (bp == null)
            {
                message = "No usable blueprint for " + target.KeyPath;
                return false;
            }

            EnsureMode(chosen, MyAssemblerMode.Assembly);
            chosen.InsertQueueItem(0, bp, 1);
            message = $"Queued 1 x {target.KeyPath} on {chosen.CustomName}";
            return true;
        }

        public bool ClearQueues(IReadOnlyList<AssemblerEntry> assemblers, out int clearedCount)
        {
            clearedCount = 0;
            if (assemblers == null || assemblers.Count == 0) return false;

            for (var i = 0; i < assemblers.Count; i++)
            {
                var entry = assemblers[i];
                var a = entry?.Assembler;
                if (!IsAssemblerUsable(entry)) continue;

                if (!a.IsQueueEmpty)
                    if (TryClearQueue(a))
                        clearedCount++;
            }

            return clearedCount > 0;
        }

        public ProductionScheduleResult DistributeAllWithDisassembly(IMyCubeGrid grid,
            IReadOnlyList<AssemblerEntry> assemblers,
            QuotaSnapshot quota,
            IReadOnlyDictionary<string, MyFixedPoint> totals)
        {
            var assemblyIds = new List<long>(ProductionControllerConstants.Capacity.ASSEMBLER_POOL_INITIAL);
            var disassemblyIds = new List<long>(ProductionControllerConstants.Capacity.ASSEMBLER_POOL_INITIAL);

            if (!ValidateDistributionInputs(grid, assemblers, quota))
                return new ProductionScheduleResult(false, "No assemblers or quota.", assemblyIds, disassemblyIds);

            var usable = _usable;
            CollectUsableAssemblers(assemblers, usable);
            if (usable.Count == 0)
                return new ProductionScheduleResult(false, "No available assemblers.", assemblyIds, disassemblyIds);

            long totalAssemble, totalDisassemble;
            var workItems = _workItems;
            ComputeWorkItemsFromQuota(quota, totals, workItems, out totalAssemble, out totalDisassemble);

            if (totalAssemble == 0 && totalDisassemble == 0)
                return new ProductionScheduleResult(false, "Nothing to queue (quotas already met).", assemblyIds,
                    disassemblyIds);

            var disCount = DecideDisassemblyCount(usable.Count, totalAssemble, totalDisassemble);

            SplitAssemblersIntoAssemblyAndDisassemblyPools(usable, disCount, _asmAssembly, _asmDisassembly);

            PreparePerAssemblerBuffers(_asmAssembly.Count, _perAsmAssembly);
            PreparePerAssemblerBuffers(_asmDisassembly.Count, _perAsmDisassembly);

            long queuedAmount = 0;
            DistributeWorkItems(workItems, _asmAssembly, _perAsmAssembly,
                _asmDisassembly, _perAsmDisassembly,
                ref queuedAmount);

            if (queuedAmount == 0)
                return new ProductionScheduleResult(false, "No eligible blueprints to queue.", assemblyIds,
                    disassemblyIds);

            int touchedAsm, touchedDis;
            ApplyModeAndCollectIds(_asmAssembly, MyAssemblerMode.Assembly, assemblyIds,
                out touchedAsm);
            var disMode = disCount > 0
                ? MyAssemblerMode.Disassembly
                : MyAssemblerMode.Assembly;
            ApplyModeAndCollectIds(_asmDisassembly, disMode, disassemblyIds, out touchedDis);

            var queuedEntries = 0;
            ApplyQueuesFrontInsertReverseOrder(_asmAssembly, _perAsmAssembly, ref queuedEntries);
            ApplyQueuesFrontInsertReverseOrder(_asmDisassembly, _perAsmDisassembly, ref queuedEntries);

            var message =
                $"Queued {queuedAmount} items across {touchedAsm} assembly / {touchedDis} disassembly assemblers ({queuedEntries} queue entries).";
            return new ProductionScheduleResult(true, message, assemblyIds, disassemblyIds);
        }

        private bool TryClearQueue(IMyAssembler assembler)
        {
            try
            {
                assembler.ClearQueue();
                return true;
            }
            catch (Exception ex)
            {
                _log.Error($"ClearQueue failed for {assembler.CustomName}, trying fallback", ex);
                return TryClearQueueManually(assembler);
            }
        }

        private bool TryClearQueueManually(IMyAssembler assembler)
        {
            try
            {
                var q = assembler.GetQueue();
                for (var qi = q.Count - 1; qi >= 0; qi--) assembler.RemoveQueueItem(qi, q[qi].Amount);
                return true;
            }
            catch (Exception fallbackEx)
            {
                _log.Error($"Fallback queue clear also failed for {assembler.CustomName}", fallbackEx);
                return false;
            }
        }

        private static bool ValidateDistributionInputs(IMyCubeGrid grid,
            IReadOnlyList<AssemblerEntry> assemblers, QuotaSnapshot quota)
        {
            return grid != null && assemblers != null && assemblers.Count > 0 && HasValidQuota(quota);
        }

        private static bool HasValidQuota(QuotaSnapshot quota)
        {
            return quota != null && quota.Items != null && quota.Items.Count > 0;
        }

        private static bool IsAssemblerUsable(AssemblerEntry entry)
        {
            if (entry == null || entry.Ignored || entry.Assembler == null) return false;
            var f = entry.Assembler as IMyFunctionalBlock;
            return f == null || (f.IsFunctional && f.Enabled);
        }

        private static void EnsureMode(IMyAssembler assembler, MyAssemblerMode mode)
        {
            if (assembler.Mode != mode) assembler.Mode = mode;
        }

        private static QuotaItem FindFirstUnsatisfied(QuotaSnapshot quota,
            IReadOnlyDictionary<string, MyFixedPoint> totals)
        {
            for (var i = 0; i < quota.Items.Count; i++)
            {
                var q = quota.Items[i];
                if (q.Mode == QuotaMode.Limit) continue;

                MyFixedPoint fp;
                var have = totals != null && totals.TryGetValue(q.KeyPath, out fp) ? (long)fp : 0L;
                if (have < q.Amount) return q;
            }

            return null;
        }

        private void CollectUsableAssemblers(IReadOnlyList<AssemblerEntry> source, List<IMyAssembler> dest)
        {
            dest.Clear();
            for (var i = 0; i < source.Count; i++)
            {
                var e = source[i];
                if (!IsAssemblerUsable(e)) continue;
                dest.Add(e.Assembler);
            }
        }

        private void ComputeWorkItemsFromQuota(QuotaSnapshot quota,
            IReadOnlyDictionary<string, MyFixedPoint> totals,
            List<WorkItem> work,
            out long totalAssemble,
            out long totalDisassemble)
        {
            work.Clear();
            totalAssemble = 0;
            totalDisassemble = 0;

            for (var i = 0; i < quota.Items.Count; i++)
            {
                var q = quota.Items[i];

                MyFixedPoint haveFp;
                var have = (long)(totals != null && totals.TryGetValue(q.KeyPath, out haveFp) ? haveFp : 0);
                var diff = q.Amount - have;

                if (ShouldAssemble(diff, q.Mode))
                {
                    work.Add(new WorkItem { ResultKey = q.KeyPath, ResultAmount = diff, Mode = WorkMode.Assemble });
                    totalAssemble += diff;
                }
                else if (ShouldDisassemble(diff, q.Mode))
                {
                    var excess = -diff;
                    work.Add(new WorkItem
                        { ResultKey = q.KeyPath, ResultAmount = excess, Mode = WorkMode.Disassemble });
                    totalDisassemble += excess;
                }
            }
        }

        private static bool ShouldAssemble(long diff, QuotaMode mode)
        {
            return diff > 0 && mode != QuotaMode.Limit;
        }

        private static bool ShouldDisassemble(long diff, QuotaMode mode)
        {
            return diff < 0 && (mode == QuotaMode.Exact || mode == QuotaMode.Limit);
        }

        private static int DecideDisassemblyCount(int usableCount, long totalAsm, long totalDis)
        {
            if (usableCount <= 1 || totalDis <= 0) return 0;
            var fraction = totalDis / (double)(totalAsm + totalDis);
            var raw = (int)Math.Ceiling(fraction * usableCount);
            var cap = usableCount / 2;
            return Math.Min(cap, Math.Max(1, raw));
        }

        private static void SplitAssemblersIntoAssemblyAndDisassemblyPools(List<IMyAssembler> usable,
            int disCount,
            List<IMyAssembler> asmPool,
            List<IMyAssembler> disPool)
        {
            asmPool.Clear();
            disPool.Clear();

            var n = usable.Count;
            var startDis = Math.Max(0, n - disCount);
            for (var i = 0; i < n; i++)
            {
                var a = usable[i];
                if (i >= startDis) disPool.Add(a);
                else asmPool.Add(a);
            }
        }

        private static void PreparePerAssemblerBuffers(int count, List<List<QueueItem>> buckets)
        {
            buckets.Clear();
            for (var i = 0; i < count; i++)
                buckets.Add(new List<QueueItem>(ProductionControllerConstants.Capacity.ASSEMBLER_POOL_INITIAL));
        }

        private void DistributeWorkItems(List<WorkItem> work,
            List<IMyAssembler> asmPool, List<List<QueueItem>> asmBuckets,
            List<IMyAssembler> disPool, List<List<QueueItem>> disBuckets,
            ref long queuedAmount)
        {
            for (var i = 0; i < work.Count; i++)
            {
                var w = work[i];

                MyDefinitionId resultId;
                if (!_resolver.TryResolve(w.ResultKey, out resultId))
                    continue;

                if (w.Mode == WorkMode.Assemble)
                    DistributeAmountAcrossEligibleAssemblers(resultId, w.ResultAmount, asmPool, asmBuckets,
                        ref queuedAmount);
                else
                    DistributeAmountAcrossEligibleAssemblers(resultId, w.ResultAmount, disPool, disBuckets,
                        ref queuedAmount);
            }
        }

        private void DistributeAmountAcrossEligibleAssemblers(MyDefinitionId resultId,
            long amount,
            List<IMyAssembler> pool,
            List<List<QueueItem>> buckets,
            ref long queuedAmount)
        {
            if (amount <= 0 || pool.Count == 0) return;

            var eligibleIdx = _eligibleIdx;
            var eligibleBp = _eligibleBp;
            FindEligibleAssemblersFor(pool, resultId, eligibleIdx, eligibleBp);
            if (eligibleIdx.Count == 0) return;

            var baseAmt = amount / eligibleIdx.Count;
            var rem = amount % eligibleIdx.Count;

            for (var k = 0; k < eligibleIdx.Count; k++)
            {
                var assign = baseAmt + (k < rem ? 1 : 0);
                if (assign <= 0) continue;

                var idx = eligibleIdx[k];
                buckets[idx].Add(new QueueItem { Blueprint = eligibleBp[k], Amount = assign });
                queuedAmount += assign;
            }
        }

        private void FindEligibleAssemblersFor(List<IMyAssembler> pool,
            MyDefinitionId resultId,
            List<int> outIdx,
            List<MyBlueprintDefinitionBase> outBp)
        {
            outIdx.Clear();
            outBp.Clear();

            for (var i = 0; i < pool.Count; i++)
            {
                var a = pool[i];
                var bp = _blueprints.ResolveFirstAssemblyBlueprint(resultId, a);
                if (bp != null)
                {
                    outIdx.Add(i);
                    outBp.Add(bp);
                }
            }
        }

        private static void ApplyModeAndCollectIds(List<IMyAssembler> pool,
            MyAssemblerMode mode,
            List<long> outIds,
            out int touched)
        {
            touched = 0;
            for (var i = 0; i < pool.Count; i++)
            {
                var a = pool[i];
                if (a.Mode != mode) a.Mode = mode;
                outIds.Add(a.EntityId);
                touched++;
            }
        }

        private static void ApplyQueuesFrontInsertReverseOrder(List<IMyAssembler> pool,
            List<List<QueueItem>> buckets,
            ref int queuedEntries)
        {
            for (var i = 0; i < pool.Count; i++)
            {
                var a = pool[i];
                var items = buckets[i];
                for (var j = items.Count - 1; j >= 0; j--)
                {
                    var q = items[j];
                    a.InsertQueueItem(0, q.Blueprint, (int)q.Amount);
                    queuedEntries++;
                }
            }
        }

        private static IMyAssembler FirstUsableAssembler(IReadOnlyList<AssemblerEntry> list)
        {
            for (var i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (!IsAssemblerUsable(e)) continue;
                return e.Assembler;
            }

            return null;
        }

        private struct QueueItem
        {
            public MyBlueprintDefinitionBase Blueprint;
            public long Amount;
        }

        private enum WorkMode
        {
            Assemble,
            Disassemble
        }

        private struct WorkItem
        {
            public string ResultKey;
            public long ResultAmount;
            public WorkMode Mode;
        }
    }
}