using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.Common.ObjectBuilders;
using Sandbox.ModAPI;
using ProductionController.ProductionController.Model;
using ProductionController.ProductionController.Services;
using VRage;
using VRage.Game.Components;
using VRage.ModAPI;
using VRage.ObjectBuilders;

namespace ProductionController.ProductionController.Presentation
{
    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_MyProgrammableBlock), false, "ProductionController")]
    public sealed class ProductionControllerLogic
        : MyGameLogicComponent, IProductionControllerActions
    {
        private readonly IAssemblerScanner _assemblers = new GridAssemblerScanner();
        private readonly IBlueprintService _blueprints = BlueprintService.Instance;
        private readonly IInventoryScanner _inventory = new GridInventoryScanner();
        private readonly ILogger _log = Logger.Instance;

        private readonly Dictionary<string, MyFixedPoint> _mergedTotals =
            new Dictionary<string, MyFixedPoint>(ProductionControllerConstants.Capacity
                .INVENTORY_TOTALS_CAPACITY);

        private readonly IQuotaParser _quotaParser = new QuotaParser();
        private readonly IDefinitionResolver _resolver = new DefinitionResolver();
        private readonly IProductionScheduler _scheduler;
        private readonly IBlockStorageService _storage;

        private readonly StringBuilder _stringBuilderBuffer =
            new StringBuilder(ProductionControllerConstants.Capacity.STRING_BUILDER_UI);

        private IMyProgrammableBlock _block;

        private int _frameCounter;

        private bool _infoSubscribed;
        private bool _isDedicatedServer;
        private bool _isServer;
        private string _lastCustomData = string.Empty;
        private int _lastInventoryRefreshFrame;
        private int _lastProductionUpdateFrame;
        private int _lastUIRefreshFrame;

        private long _previousAssemblerHash;
        private long _previousInventoryHash;
        private int _previousQuotaHash;
        private QuotaSnapshot _quota = new QuotaSnapshot();

        public ProductionControllerLogic()
        {
            _scheduler = new ProductionScheduler(_resolver, _blueprints);
            _storage = new BlockStorageService(_log);
        }

        public void ForceStartQuota()
        {
            if (!_isServer) return;

            try
            {
                RefreshInventory();
                _lastInventoryRefreshFrame = _frameCounter;

                int cleared;
                var anyCleared = _scheduler.ClearQueues(_assemblers.Snapshot, out cleared);

                var result = ExecuteProductionSchedule();

                if (anyCleared || result.AnyQueued) _block.RefreshCustomInfo();
            }
            catch (Exception ex)
            {
                _log.Error("ForceStartQuota failed", ex);
            }
        }

        public override void Init(MyObjectBuilder_EntityBase objectBuilder)
        {
            try
            {
                NeedsUpdate = MyEntityUpdateEnum.BEFORE_NEXT_FRAME;
            }
            catch (Exception ex)
            {
                _log.Error("Init failed", ex);
                NeedsUpdate = MyEntityUpdateEnum.NONE;
            }
        }

        public override void UpdateOnceBeforeFrame()
        {
            try
            {
                if (!InitializeBlock()) return;

                EnsureStorageInitialized();
                SubscribeToBlockEvents();
                PerformInitialRefresh();

                NeedsUpdate = MyEntityUpdateEnum.EACH_100TH_FRAME;
                _block.RefreshCustomInfo();
            }
            catch (Exception ex)
            {
                _log.Error("UpdateOnceBeforeFrame failed", ex);
                NeedsUpdate = MyEntityUpdateEnum.NONE;
            }
        }

        public override void Close()
        {
            try
            {
                UnsubscribeFromBlockEvents();
            }
            catch (Exception ex)
            {
                _log.Error("Close failed", ex);
            }
            finally
            {
                base.Close();
            }
        }

        public override void UpdateBeforeSimulation100()
        {
            try
            {
                if (!IsBlockValid()) return;

                _frameCounter += ProductionControllerConstants.Scheduling.UPDATE_INTERVAL_FRAMES;

                var aChanged = RefreshAssemblers();
                var qChanged = RefreshQuotaIfChanged();

                var shouldRefreshInventory = _frameCounter - _lastInventoryRefreshFrame >=
                                             ProductionControllerConstants.Scheduling.INVENTORY_REFRESH_INTERVAL_FRAMES;
                var iChanged = false;
                if (shouldRefreshInventory)
                {
                    iChanged = RefreshInventory();
                    _lastInventoryRefreshFrame = _frameCounter;
                }

                if (_isServer)
                {
                    if (CheckAndProcessForceQuota()) return;

                    var shouldUpdateProduction = _frameCounter - _lastProductionUpdateFrame >=
                                                 ProductionControllerConstants.Scheduling
                                                     .PRODUCTION_UPDATE_INTERVAL_FRAMES;
                    if (shouldUpdateProduction && GetAutomaticProduction())
                    {
                        _lastProductionUpdateFrame = _frameCounter;
                        AutomaticProductionUpdate();
                        _block.RefreshCustomInfo();
                        _lastUIRefreshFrame = _frameCounter;
                        return;
                    }
                }

                if (ShouldRefreshUI(aChanged, iChanged, qChanged))
                {
                    _block.RefreshCustomInfo();
                    _lastUIRefreshFrame = _frameCounter;
                }
            }
            catch (Exception ex)
            {
                _log.Error("UpdateBeforeSimulation100 failed", ex);
            }
        }

        private bool ShouldRefreshUI(bool assemblerChanged, bool inventoryChanged, bool quotaChanged)
        {
            if (assemblerChanged || inventoryChanged || quotaChanged) return true;

            if (!GetAutomaticProduction())
            {
                var timeSinceLastUI = _frameCounter - _lastUIRefreshFrame;
                return timeSinceLastUI >=
                       ProductionControllerConstants.Scheduling.UI_REFRESH_INTERVAL_FRAMES_WHEN_DISABLED;
            }

            return false;
        }

        private bool InitializeBlock()
        {
            _block = Entity as IMyProgrammableBlock;
            if (_block == null || _block.CubeGrid == null || _block.CubeGrid.Physics == null) return false;

            _isServer = MyAPIGateway.Multiplayer == null || MyAPIGateway.Multiplayer.IsServer;
            _isDedicatedServer = MyAPIGateway.Utilities != null && MyAPIGateway.Utilities.IsDedicated;
            return true;
        }

        private bool IsBlockValid()
        {
            return _block != null && _block.CubeGrid != null && _block.CubeGrid.Physics != null;
        }

        private void EnsureStorageInitialized()
        {
            if (!_isServer) return;
            if (_block == null) return;

            try
            {
                if (_block.Storage == null)
                    _block.Storage = new Sandbox.Game.EntityComponents.MyModStorageComponent();

                if (!_block.Storage.ContainsKey(Network.ProductionControllerSession.STORAGE_GUID))
                    _block.Storage.Add(Network.ProductionControllerSession.STORAGE_GUID, "");
            }
            catch (Exception ex)
            {
                _log.Error("EnsureStorageInitialized failed", ex);
            }
        }

        private void SubscribeToBlockEvents()
        {
            if (!_infoSubscribed && _block != null)
            {
                _infoSubscribed = true;
                _block.AppendingCustomInfo += AppendCustomInfo;
                _block.CustomDataChanged += OnCustomDataChanged;
            }
        }

        private void UnsubscribeFromBlockEvents()
        {
            if (_block != null && _infoSubscribed)
            {
                _block.AppendingCustomInfo -= AppendCustomInfo;
                _block.CustomDataChanged -= OnCustomDataChanged;
                _infoSubscribed = false;
            }
        }

        private void PerformInitialRefresh()
        {
            RefreshAssemblers();
            RefreshInventory();
            RefreshQuotaIfChanged();
            _lastInventoryRefreshFrame = 0;
            _lastProductionUpdateFrame = -ProductionControllerConstants.Scheduling.PRODUCTION_UPDATE_INTERVAL_FRAMES;
        }

        private void OnCustomDataChanged(IMyTerminalBlock obj)
        {
            try
            {
                if (RefreshQuotaIfChanged()) _block.RefreshCustomInfo();
            }
            catch (Exception ex)
            {
                _log.Error("OnCustomDataChanged failed", ex);
            }
        }

        private bool RefreshAssemblers()
        {
            _assemblers.Refresh(_block.CubeGrid);
            var list = _assemblers.Snapshot;
            long hash = list.Count;
            for (var i = 0; i < list.Count; i++)
            {
                var e = list[i];
                hash = CombineHash(hash, HashString(e.Name));
                if (e.Ignored) hash ^= ProductionControllerConstants.Hashing.GOLDEN_RATIO_CONSTANT;
            }

            var changed = hash != _previousAssemblerHash;
            _previousAssemblerHash = hash;
            return changed;
        }

        private bool RefreshInventory()
        {
            _inventory.Refresh(_block.CubeGrid);
            var hash = (_inventory.TotalInventories * ProductionControllerConstants.Hashing.INVENTORY_HASH_PRIME_1)
                       ^ (_inventory.TotalStacks * ProductionControllerConstants.Hashing.INVENTORY_HASH_PRIME_2);
            foreach (var kv in _inventory.Totals)
            {
                hash = CombineHash(hash, HashString(kv.Key));
                var approx = (long)((double)kv.Value * 1000.0);
                hash = CombineHash(hash, approx);
            }

            var changed = hash != _previousInventoryHash;
            _previousInventoryHash = hash;
            return changed;
        }

        private bool RefreshQuotaIfChanged()
        {
            var raw = _block.CustomData ?? string.Empty;
            if (string.Equals(raw, _lastCustomData, StringComparison.Ordinal)) return false;

            _lastCustomData = raw;
            _quota = _quotaParser.Parse(raw);
            _previousQuotaHash = HashString(raw);
            return true;
        }

        private IReadOnlyDictionary<string, MyFixedPoint>
            GetMergedInventoryAndQueueTotals()
        {
            _mergedTotals.Clear();

            foreach (var kv in _inventory.Totals) _mergedTotals[kv.Key] = kv.Value;

            _assemblers.ScanAssemblerQueues();
            foreach (var kv in _assemblers.QueueTotals)
            {
                MyFixedPoint existing;
                if (_mergedTotals.TryGetValue(kv.Key, out existing))
                    _mergedTotals[kv.Key] = existing + kv.Value;
                else
                    _mergedTotals[kv.Key] = kv.Value;
            }

            return _mergedTotals;
        }

        private void AppendCustomInfo(IMyTerminalBlock b, StringBuilder sb)
        {
            if (_isDedicatedServer) return;

            sb.AppendLine("=== Production Controller ===");
            AppendAutomaticProductionStatus(sb);
            AppendAssemblerList(sb);
            AppendQuotaList(sb);
            AppendQuotaErrors(sb);
            AppendInventoryStatus(sb);
        }

        private void AppendAutomaticProductionStatus(StringBuilder sb)
        {
            sb.Append("Automatic Production: ").AppendLine(GetAutomaticProduction() ? "On" : "Off").AppendLine();
        }

        private void AppendAssemblerList(StringBuilder sb)
        {
            var list = _assemblers.Snapshot;
            var ignored = CountIgnoredAssemblers(list);

            sb.Append("Assemblers on this grid: ").Append(list.Count);
            if (ignored > 0) sb.Append("  (ignored: ").Append(ignored).Append(')');
            sb.AppendLine();

            if (list.Count == 0)
                sb.AppendLine("- none found");
            else
                for (var i = 0; i < list.Count; i++)
                {
                    var e = list[i];
                    sb.Append("• ").Append(e.Name);
                    if (e.Ignored) sb.Append(" (ignored: !Manual)");
                    sb.AppendLine();
                }
        }

        private int CountIgnoredAssemblers(IReadOnlyList<AssemblerEntry> list)
        {
            var count = 0;
            for (var i = 0; i < list.Count; i++)
                if (list[i].Ignored)
                    count++;
            return count;
        }

        private void AppendQuotaList(StringBuilder sb)
        {
            sb.AppendLine().AppendLine("Quota (priority order):");
            if (_quota.Items.Count == 0)
                sb.AppendLine("- none (add a [Quota] section in Custom Data)");
            else
                for (var i = 0; i < _quota.Items.Count; i++)
                {
                    var q = _quota.Items[i];
                    sb.Append(i + 1).Append(") ").Append(q.KeyPath).Append(" = ").Append(q.Amount);
                    AppendQuotaMode(sb, q.Mode);
                    sb.AppendLine();
                }
        }

        private void AppendQuotaMode(StringBuilder sb, QuotaMode mode)
        {
            if (mode == QuotaMode.Minimum) sb.Append(" M");
            else if (mode == QuotaMode.Limit) sb.Append(" L");
        }

        private void AppendQuotaErrors(StringBuilder sb)
        {
            if (_quota.Errors.Count == 0) return;

            sb.AppendLine().AppendLine("Quota parse issues:");
            for (var i = 0; i < _quota.Errors.Count; i++)
            {
                sb.Append("• ").AppendLine(_quota.Errors[i]);
                if (i >= ProductionControllerConstants.UI.MAX_QUOTA_ERRORS_DISPLAYED)
                {
                    sb.Append("...and more");
                    break;
                }
            }
        }

        private void AppendInventoryStatus(StringBuilder sb)
        {
            sb.AppendLine().AppendLine("Inventory (same grid, quota-related):");
            if (_quota.Items.Count == 0)
                sb.AppendLine("- (no quota items to display)");
            else
                for (var i = 0; i < _quota.Items.Count; i++)
                {
                    var q = _quota.Items[i];
                    MyFixedPoint cur;
                    var has = _inventory.Totals.TryGetValue(q.KeyPath, out cur);
                    sb.Append("• ").Append(q.KeyPath).Append(" : ").Append(has ? cur.ToString() : "0").Append(" / ")
                        .Append(q.Amount);
                    AppendQuotaMode(sb, q.Mode);
                    sb.AppendLine();
                }
        }

        private ProductionScheduleResult ExecuteProductionSchedule()
        {
            if (_block?.CubeGrid == null)
            {
                var emptyList = new List<long>();
                return new ProductionScheduleResult(false, "Block or grid is null", emptyList, emptyList);
            }

            var mergedTotals = GetMergedInventoryAndQueueTotals();

            return _scheduler.DistributeAllWithDisassembly(
                _block.CubeGrid,
                _assemblers.Snapshot,
                _quota,
                mergedTotals
            );
        }

        private bool CheckAndProcessForceQuota()
        {
            if (GetForceQuotaNow())
            {
                ClearForceFlag();
                ForceStartQuota();
                return true;
            }

            return false;
        }

        private bool GetAutomaticProduction()
        {
            try
            {
                return _storage.ReadBooleanValue(_block,
                    ProductionControllerConstants.Storage.KEY_AUTOMATIC_PRODUCTION);
            }
            catch (Exception ex)
            {
                _log.Error("GetAutomaticProduction failed", ex);
                return false;
            }
        }

        private bool GetForceQuotaNow()
        {
            try
            {
                return _storage.ReadBooleanValue(_block, ProductionControllerConstants.Storage.KEY_FORCE_QUOTA_NOW);
            }
            catch (Exception ex)
            {
                _log.Error("GetForceQuotaNow failed", ex);
                return false;
            }
        }

        private void ClearForceFlag()
        {
            try
            {
                _storage.WriteBooleanValue(_block, ProductionControllerConstants.Storage.KEY_FORCE_QUOTA_NOW, false);
            }
            catch (Exception ex)
            {
                _log.Error("ClearForceFlag failed", ex);
            }
        }

        private void AutomaticProductionUpdate()
        {
            try
            {
                var result = ExecuteProductionSchedule();

                if (result.AnyQueued) _block.RefreshCustomInfo();
            }
            catch (Exception ex)
            {
                _log.Error("AutomaticProductionUpdate failed", ex);
            }
        }

        private static int HashString(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            unchecked
            {
                var h = ProductionControllerConstants.Hashing.STRING_HASH_SEED;
                for (var i = 0; i < s.Length; i++)
                    h = h * ProductionControllerConstants.Hashing.STRING_HASH_MULTIPLIER + s[i];
                return h;
            }
        }

        private static long CombineHash(long a, long b)
        {
            unchecked
            {
                return a ^ (b + ProductionControllerConstants.Hashing.GOLDEN_RATIO_CONSTANT
                              + (a << ProductionControllerConstants.Hashing.HASH_LEFT_SHIFT)
                              + (a >> ProductionControllerConstants.Hashing.HASH_RIGHT_SHIFT));
            }
        }
    }
}