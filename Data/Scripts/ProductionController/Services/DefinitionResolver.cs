using VRage.Game;
using VRage.ObjectBuilders;

namespace ProductionController.ProductionController.Services
{
    public sealed class DefinitionResolver : IDefinitionResolver
    {
        public bool TryResolve(string keyPath, out MyDefinitionId id)
        {
            id = default(MyDefinitionId);
            if (string.IsNullOrEmpty(keyPath)) return false;

            var slash = keyPath.IndexOf('/');
            if (slash <= 0 || slash == keyPath.Length - 1) return false;

            var type = keyPath.Substring(0, slash).Trim();
            var subtype = keyPath.Substring(slash + 1).Trim();
            if (type.Length == 0 || subtype.Length == 0) return false;

            var fullType = "MyObjectBuilder_" + type;
            MyObjectBuilderType typeId;
            if (!MyObjectBuilderType.TryParse(fullType, out typeId)) return false;

            id = new MyDefinitionId(typeId, subtype);
            return true;
        }
    }
}