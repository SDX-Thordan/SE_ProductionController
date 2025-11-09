using System.Collections.Generic;
using ProductionController.ProductionController.Model;
using VRage;
using VRage.Game.ModAPI;

namespace ProductionController.ProductionController.Services
{
    public interface IAssemblerScanner
    {
        IReadOnlyList<AssemblerEntry> Snapshot { get; }
        IReadOnlyDictionary<string, MyFixedPoint> QueueTotals { get; }
        void Refresh(IMyCubeGrid grid);
        void ScanAssemblerQueues();
    }
}