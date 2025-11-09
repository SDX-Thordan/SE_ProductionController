using System.Collections.Generic;
using VRage;
using VRage.Game.ModAPI;

namespace ProductionController.ProductionController.Services
{
    public interface IInventoryScanner
    {
        IReadOnlyDictionary<string, MyFixedPoint> Totals { get; }
        int TotalStacks { get; }
        int TotalInventories { get; }
        void Refresh(IMyCubeGrid grid);
    }
}