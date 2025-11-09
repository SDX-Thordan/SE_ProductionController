using ProtoBuf;

namespace ProductionController.ProductionController.Network
{
    [ProtoContract]
    public class PacketBlockSettings
    {
        [ProtoMember(2)] public bool AutomaticProduction;

        [ProtoMember(1)] public long EntityId;

        [ProtoMember(3)] public bool ForceQuotaNow;

        public PacketBlockSettings()
        {
        }

        public PacketBlockSettings(long entityId, bool automaticProduction, bool forceQuotaNow)
        {
            EntityId = entityId;
            AutomaticProduction = automaticProduction;
            ForceQuotaNow = forceQuotaNow;
        }
    }
}