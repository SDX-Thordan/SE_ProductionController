using VRage.Game;

namespace ProductionController.ProductionController.Services
{
    public interface IDefinitionResolver
    {
        bool TryResolve(string keyPath, out MyDefinitionId id);
    }
}