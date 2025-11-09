using System;
using System.Text;
using Sandbox.Game.EntityComponents;
using Sandbox.Game.Localization;
using Sandbox.ModAPI;
using Sandbox.ModAPI.Interfaces.Terminal;
using ProductionController.ProductionController.Model;
using ProductionController.ProductionController.Presentation;
using ProductionController.ProductionController.Services;
using VRage.Game.Components;
using VRage.Utils;

namespace ProductionController.ProductionController.Network
{
    [MySessionComponentDescriptor(MyUpdateOrder.NoUpdate)]
    public class ProductionControllerSession : MySessionComponentBase
    {
        private const string IdPrefix = "ProductionController_";

        public static readonly Guid STORAGE_GUID = new Guid("8B5E2F14-4C9A-4D2E-9E72-1A3B5C7D9F1E");

        private static bool _controlsCreated;
        private readonly ILogger _log = Logger.Instance;
        private readonly IBlockStorageService _storage;
        private bool _initialized;
        private bool _isServer;

        public ProductionControllerSession()
        {
            _storage = new BlockStorageService(Logger.Instance);
        }

        public override void LoadData()
        {
            try
            {
                _isServer = MyAPIGateway.Multiplayer == null || MyAPIGateway.Multiplayer.IsServer;
                MyAPIGateway.Multiplayer.RegisterSecureMessageHandler(ProductionControllerConstants.Network.HANDLER_ID,
                    OnMessageReceived);

                BlueprintService.Instance.EnsureIndexed();

                _initialized = true;
            }
            catch (Exception ex)
            {
                _log.Error("LoadData failed", ex);
            }
        }

        protected override void UnloadData()
        {
            try
            {
                if (_initialized)
                    MyAPIGateway.Multiplayer.UnregisterSecureMessageHandler(
                        ProductionControllerConstants.Network.HANDLER_ID, OnMessageReceived);
            }
            catch (Exception ex)
            {
                _log.Error("UnloadData failed", ex);
            }
        }

        public override void BeforeStart()
        {
            try
            {
                if (!_controlsCreated)
                {
                    _controlsCreated = true;
                    ProductionControllerTerminal.EnsureControlsBuilt();
                    CreateTerminalControls();
                }
            }
            catch (Exception ex)
            {
                _log.Error("BeforeStart failed", ex);
            }
        }

        private void OnMessageReceived(ushort handlerId, byte[] data, ulong senderId, bool fromServer)
        {
            try
            {
                if (data == null || data.Length == 0) return;

                if (data.Length > ProductionControllerConstants.Network.MAX_PACKET_SIZE_BYTES)
                {
                    _log.Error($"Received oversized packet ({data.Length} bytes) from {senderId}, ignoring");
                    return;
                }

                var packet = DeserializePacket(data);
                if (packet == null) return;

                if (_isServer && !fromServer)
                    ProcessClientMessage(packet, senderId);
                else if (!_isServer && fromServer) RefreshBlockUI(packet.EntityId);
            }
            catch (Exception ex)
            {
                _log.Error("OnMessageReceived failed", ex);
            }
        }

        private PacketBlockSettings DeserializePacket(byte[] data)
        {
            try
            {
                return MyAPIGateway.Utilities.SerializeFromBinary<PacketBlockSettings>(data);
            }
            catch (Exception ex)
            {
                _log.Error("DeserializePacket failed", ex);
                return null;
            }
        }

        private void ProcessClientMessage(PacketBlockSettings packet, ulong senderId)
        {
            try
            {
                var block = FindBlock(packet.EntityId);
                if (block == null) return;

                if (!ValidateBlockLogic(block)) return;
                if (!ValidatePermission(block, senderId)) return;

                var storage = GetOrCreateStorage(block);
                if (storage == null) return;

                UpdateAutomaticProduction(block, packet.AutomaticProduction);
                ProcessForceQuotaIfNeeded(block, packet.ForceQuotaNow);

                BroadcastToAllClients(packet);
                block.RefreshCustomInfo();
            }
            catch (Exception ex)
            {
                _log.Error("ProcessClientMessage failed", ex);
            }
        }

        private IMyTerminalBlock FindBlock(long entityId)
        {
            var entity = MyAPIGateway.Entities.GetEntityById(entityId);
            return entity as IMyTerminalBlock;
        }

        private bool ValidateBlockLogic(IMyTerminalBlock block)
        {
            var logic = block.GameLogic?.GetAs<ProductionControllerLogic>();
            if (logic == null)
            {
                _log.Error($"Block {block.EntityId} does not have ProductionControllerLogic");
                return false;
            }

            return true;
        }

        private bool ValidatePermission(IMyTerminalBlock block, ulong senderId)
        {
            if (!HasPermission(block, senderId))
            {
                _log.Error($"Permission denied for player {senderId} on block {block.EntityId}");
                return false;
            }

            return true;
        }

        private void UpdateAutomaticProduction(IMyTerminalBlock block, bool automaticProduction)
        {
            _storage.WriteBooleanValue(block, ProductionControllerConstants.Storage.KEY_AUTOMATIC_PRODUCTION,
                automaticProduction);
        }

        private void ProcessForceQuotaIfNeeded(IMyTerminalBlock block, bool forceQuotaNow)
        {
            if (!forceQuotaNow) return;

            if (ShouldDebounceForceQuota(block))
            {
                _log.Error($"Force Quota debounced for block {block.EntityId}");
                return;
            }

            _storage.WriteBooleanValue(block, ProductionControllerConstants.Storage.KEY_FORCE_QUOTA_NOW, true);
            UpdateLastForceFrame(block);
        }

        private bool ShouldDebounceForceQuota(IMyTerminalBlock block)
        {
            var currentFrame = MyAPIGateway.Session.GameplayFrameCounter;
            var lastForceFrame = GetLastForceFrame(block);

            var currentTickWindow = currentFrame / 100;
            var lastTickWindow = lastForceFrame / 100;

            return currentTickWindow <= lastTickWindow;
        }

        private long GetLastForceFrame(IMyTerminalBlock block)
        {
            var lastForceFrameStr =
                _storage.ReadValue(block, ProductionControllerConstants.Storage.KEY_LAST_FORCE_FRAME);
            long lastForceFrame = 0;
            long.TryParse(lastForceFrameStr, out lastForceFrame);
            return lastForceFrame;
        }

        private void UpdateLastForceFrame(IMyTerminalBlock block)
        {
            var currentFrame = MyAPIGateway.Session.GameplayFrameCounter;
            _storage.WriteValue(block, ProductionControllerConstants.Storage.KEY_LAST_FORCE_FRAME,
                currentFrame.ToString());
        }

        private void RefreshBlockUI(long entityId)
        {
            try
            {
                var block = FindBlock(entityId);
                if (block == null) return;

                var logic = block.GameLogic?.GetAs<ProductionControllerLogic>();
                if (logic == null) return;

                block.RefreshCustomInfo();
            }
            catch (Exception ex)
            {
                _log.Error("RefreshBlockUI failed", ex);
            }
        }

        private bool HasPermission(IMyTerminalBlock block, ulong playerId)
        {
            try
            {
                var playerIdentityId = MyAPIGateway.Players.TryGetIdentityId(playerId);
                if (playerIdentityId == 0) return true;

                if (IsBlockOwner(block, playerIdentityId)) return true;
                if (IsInSameFaction(block, playerIdentityId)) return true;

                return false;
            }
            catch (Exception ex)
            {
                _log.Error("HasPermission failed", ex);
                return false;
            }
        }

        private bool IsBlockOwner(IMyTerminalBlock block, long playerIdentityId)
        {
            return block.OwnerId == playerIdentityId;
        }

        private bool IsInSameFaction(IMyTerminalBlock block, long playerIdentityId)
        {
            var blockFaction = MyAPIGateway.Session.Factions.TryGetPlayerFaction(block.OwnerId);
            var playerFaction = MyAPIGateway.Session.Factions.TryGetPlayerFaction(playerIdentityId);

            return blockFaction != null && playerFaction != null && blockFaction.FactionId == playerFaction.FactionId;
        }

        private MyModStorageComponentBase GetOrCreateStorage(IMyTerminalBlock block)
        {
            try
            {
                if (block.Storage == null) block.Storage = new MyModStorageComponent();

                if (!block.Storage.ContainsKey(STORAGE_GUID)) block.Storage.Add(STORAGE_GUID, "");

                return block.Storage;
            }
            catch (Exception ex)
            {
                _log.Error("GetOrCreateStorage failed", ex);
                return null;
            }
        }

        private void BroadcastToAllClients(PacketBlockSettings packet)
        {
            try
            {
                var data = MyAPIGateway.Utilities.SerializeToBinary(packet);
                MyAPIGateway.Multiplayer.SendMessageToOthers(ProductionControllerConstants.Network.HANDLER_ID, data);
            }
            catch (Exception ex)
            {
                _log.Error("BroadcastToAllClients failed", ex);
            }
        }

        public static void SendToServer(PacketBlockSettings packet)
        {
            try
            {
                var data = MyAPIGateway.Utilities.SerializeToBinary(packet);
                MyAPIGateway.Multiplayer.SendMessageToServer(ProductionControllerConstants.Network.HANDLER_ID, data);
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("SendToServer failed", ex);
            }
        }

        private void CreateTerminalControls()
        {
            try
            {
                Func<IMyTerminalBlock, bool> isOur = b => b?.GameLogic?.GetAs<ProductionControllerLogic>() != null;

                CreateSeparator(isOur);
                CreateAutomaticProductionToggle(isOur);
                CreateForceQuotaButton(isOur);
                CreateToggleAction(isOur);
                CreateForceAction(isOur);
                CreateAutomaticProductionProperty();
            }
            catch (Exception ex)
            {
                _log.Error("CreateTerminalControls failed", ex);
            }
        }

        private void CreateSeparator(Func<IMyTerminalBlock, bool> isOur)
        {
            var sep = MyAPIGateway.TerminalControls
                .CreateControl<IMyTerminalControlSeparator, IMyProgrammableBlock>("");
            sep.SupportsMultipleBlocks = false;
            sep.Visible = isOur;
            MyAPIGateway.TerminalControls.AddControl<IMyProgrammableBlock>(sep);
        }

        private void CreateAutomaticProductionToggle(Func<IMyTerminalBlock, bool> isOur)
        {
            var autoToggle =
                MyAPIGateway.TerminalControls.CreateControl<IMyTerminalControlOnOffSwitch, IMyProgrammableBlock>(
                    IdPrefix + "AutomaticProduction");
            autoToggle.Title = MyStringId.GetOrCompute("Automatic Production");
            autoToggle.Tooltip =
                MyStringId.GetOrCompute(
                    "Enable/disable automatic quota management. When enabled, assemblers automatically queue production based on quotas every 100 ticks.");
            autoToggle.SupportsMultipleBlocks = false;
            autoToggle.Visible = isOur;
            autoToggle.OnText = MySpaceTexts.SwitchText_On;
            autoToggle.OffText = MySpaceTexts.SwitchText_Off;
            autoToggle.Getter = GetAutomaticProduction;
            autoToggle.Setter = SetAutomaticProduction;
            MyAPIGateway.TerminalControls.AddControl<IMyProgrammableBlock>(autoToggle);
        }

        private void CreateForceQuotaButton(Func<IMyTerminalBlock, bool> isOur)
        {
            var forceButton =
                MyAPIGateway.TerminalControls.CreateControl<IMyTerminalControlButton, IMyProgrammableBlock>(
                    IdPrefix + "ForceQuotaNow");
            forceButton.Title = MyStringId.GetOrCompute("Force Quota Now");
            forceButton.Tooltip =
                MyStringId.GetOrCompute(
                    "Immediately clear all assembler queues and requeue production based on current quotas. Debounced to prevent spam.");
            forceButton.SupportsMultipleBlocks = false;
            forceButton.Visible = isOur;
            forceButton.Action = TriggerForceQuota;
            MyAPIGateway.TerminalControls.AddControl<IMyProgrammableBlock>(forceButton);
        }

        private void CreateToggleAction(Func<IMyTerminalBlock, bool> isOur)
        {
            var toggleAction =
                MyAPIGateway.TerminalControls.CreateAction<IMyProgrammableBlock>(IdPrefix +
                    "ToggleAutomaticProduction");
            toggleAction.Name = new StringBuilder("Toggle Automatic Production");
            toggleAction.ValidForGroups = false;
            toggleAction.Icon = @"Textures\GUI\Icons\Actions\Toggle.dds";
            toggleAction.Enabled = isOur;
            toggleAction.Action = b => SetAutomaticProduction(b, !GetAutomaticProduction(b));
            toggleAction.Writer = (b, sb) => sb.Append(GetAutomaticProduction(b) ? "On" : "Off");
            MyAPIGateway.TerminalControls.AddAction<IMyProgrammableBlock>(toggleAction);
        }

        private void CreateForceAction(Func<IMyTerminalBlock, bool> isOur)
        {
            var forceAction =
                MyAPIGateway.TerminalControls.CreateAction<IMyProgrammableBlock>(IdPrefix + "ForceQuotaNow");
            forceAction.Name = new StringBuilder("Force Quota Now");
            forceAction.ValidForGroups = false;
            forceAction.Icon = @"Textures\GUI\Icons\Actions\CharacterToggle.dds";
            forceAction.Enabled = isOur;
            forceAction.Action = TriggerForceQuota;
            forceAction.Writer = (b, sb) => sb.Append("Run");
            MyAPIGateway.TerminalControls.AddAction<IMyProgrammableBlock>(forceAction);
        }

        private void CreateAutomaticProductionProperty()
        {
            var prop =
                MyAPIGateway.TerminalControls.CreateProperty<bool, IMyProgrammableBlock>(IdPrefix +
                    "AutomaticProduction");
            prop.Getter = GetAutomaticProduction;
            prop.Setter = SetAutomaticProduction;
            MyAPIGateway.TerminalControls.AddControl<IMyProgrammableBlock>(prop);
        }

        private bool GetAutomaticProduction(IMyTerminalBlock block)
        {
            try
            {
                return _storage.ReadBooleanValue(block, ProductionControllerConstants.Storage.KEY_AUTOMATIC_PRODUCTION);
            }
            catch (Exception ex)
            {
                _log.Error("GetAutomaticProduction failed", ex);
                return false;
            }
        }

        private void SetAutomaticProduction(IMyTerminalBlock block, bool value)
        {
            try
            {
                if (block == null) return;

                var packet = new PacketBlockSettings(block.EntityId, value, false);

                if (_isServer)
                    ProcessServerSideToggle(block, value);
                else
                    SendToServer(packet);
            }
            catch (Exception ex)
            {
                _log.Error("SetAutomaticProduction failed", ex);
            }
        }

        private void ProcessServerSideToggle(IMyTerminalBlock block, bool value)
        {
            GetOrCreateStorage(block);
            _storage.WriteBooleanValue(block, ProductionControllerConstants.Storage.KEY_AUTOMATIC_PRODUCTION, value);
            block.RefreshCustomInfo();
        }

        private void TriggerForceQuota(IMyTerminalBlock block)
        {
            try
            {
                if (block == null) return;

                var autoProduction = GetAutomaticProduction(block);
                var packet = new PacketBlockSettings(block.EntityId, autoProduction, true);

                if (_isServer)
                    ProcessClientMessage(packet, MyAPIGateway.Multiplayer.MyId);
                else
                    SendToServer(packet);
            }
            catch (Exception ex)
            {
                _log.Error("TriggerForceQuota failed", ex);
            }
        }
    }
}