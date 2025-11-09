using Sandbox.Definitions;
using Sandbox.ModAPI;
using VRage.Game;

namespace ProductionController.ProductionController.Services
{
    public interface IBlueprintService
    {
        MyBlueprintDefinitionBase ResolveFirstAssemblyBlueprint(MyDefinitionId resultId, IMyAssembler assembler);
        void EnsureIndexed();
    }
}