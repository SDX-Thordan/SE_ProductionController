using Sandbox.ModAPI;

namespace ProductionController.ProductionController.Model
{
    public sealed class AssemblerEntry
    {
        public readonly IMyAssembler Assembler;
        public readonly bool Ignored;
        public readonly string Name;

        public AssemblerEntry(IMyAssembler assembler, string name, bool ignored)
        {
            Assembler = assembler;
            Name = name ?? string.Empty;
            Ignored = ignored;
        }
    }
}