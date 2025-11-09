using System.Collections.Generic;
using ProductionController.ProductionController.Model;
using VRage;
using VRage.Game.ModAPI;

namespace ProductionController.ProductionController.Services
{
    public interface IProductionScheduler
    {
        bool TryQueueOne(IMyCubeGrid grid,
            IReadOnlyList<AssemblerEntry> assemblers,
            QuotaSnapshot quota,
            IReadOnlyDictionary<string, MyFixedPoint> totals,
            out string message);

        bool ClearQueues(IReadOnlyList<AssemblerEntry> assemblers, out int clearedCount);

        ProductionScheduleResult DistributeAllWithDisassembly(IMyCubeGrid grid,
            IReadOnlyList<AssemblerEntry> assemblers,
            QuotaSnapshot quota,
            IReadOnlyDictionary<string, MyFixedPoint> totals);
    }
}