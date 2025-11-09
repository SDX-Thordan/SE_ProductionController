using System.Collections.Generic;
using Sandbox.Definitions;
using Sandbox.ModAPI;
using VRage.Game;

namespace ProductionController.ProductionController.Services
{
    public sealed class BlueprintService : IBlueprintService
    {
        private static BlueprintService _instance;

        private readonly Dictionary<MyDefinitionId, List<MyBlueprintDefinitionBase>> _byResult =
            new Dictionary<MyDefinitionId, List<MyBlueprintDefinitionBase>>(128);

        private bool _indexed;

        public static BlueprintService Instance
        {
            get
            {
                if (_instance == null)
                    _instance = new BlueprintService();
                return _instance;
            }
        }

        public MyBlueprintDefinitionBase ResolveFirstAssemblyBlueprint(MyDefinitionId resultId, IMyAssembler assembler)
        {
            EnsureIndexed();
            List<MyBlueprintDefinitionBase> list;
            if (!_byResult.TryGetValue(resultId, out list) || list == null || list.Count == 0 || assembler == null)
                return null;

            for (var i = 0; i < list.Count; i++)
            {
                var bp = list[i];
                if (assembler.CanUseBlueprint(bp))
                    return bp;
            }

            return null;
        }

        public void EnsureIndexed()
        {
            if (_indexed) return;
            _indexed = true;

            foreach (var bp in MyDefinitionManager.Static.GetBlueprintDefinitions())
            {
                var results = bp.Results;
                for (var r = 0; r < results.Length; r++)
                {
                    List<MyBlueprintDefinitionBase> list;
                    var id = results[r].Id;
                    if (!_byResult.TryGetValue(id, out list))
                    {
                        list = new List<MyBlueprintDefinitionBase>(2);
                        _byResult[id] = list;
                    }

                    if (list.Count == 0 || !ReferenceEquals(list[list.Count - 1], bp))
                        list.Add(bp);
                }
            }

            foreach (var kv in _byResult)
            {
                var list = kv.Value;
                if (list != null && list.Count > 1)
                    list.Sort((x, y) => x.BaseProductionTimeInSeconds.CompareTo(y.BaseProductionTimeInSeconds));
            }
        }
    }
}