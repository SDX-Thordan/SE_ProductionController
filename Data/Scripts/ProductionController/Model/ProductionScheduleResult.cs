using System.Collections.Generic;

namespace ProductionController.ProductionController.Model
{
    public sealed class ProductionScheduleResult
    {
        public readonly bool AnyQueued;
        public readonly List<long> AssemblyIds;
        public readonly List<long> DisassemblyIds;
        public readonly string Message;

        public ProductionScheduleResult(bool anyQueued, string message,
            List<long> assemblyIds,
            List<long> disassemblyIds)
        {
            AnyQueued = anyQueued;
            Message = message;
            AssemblyIds = assemblyIds;
            DisassemblyIds = disassemblyIds;
        }
    }
}