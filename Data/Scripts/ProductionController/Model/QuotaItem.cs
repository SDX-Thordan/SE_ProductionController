namespace ProductionController.ProductionController.Model
{
    public sealed class QuotaItem
    {
        public readonly long Amount;
        public readonly QuotaMode Mode;
        public readonly string Subtype;
        public readonly string Type;

        public QuotaItem(string type, string subtype, long amount, QuotaMode mode)
        {
            Type = type ?? string.Empty;
            Subtype = subtype ?? string.Empty;
            Amount = amount;
            Mode = mode;
        }

        public string KeyPath => Type + "/" + Subtype;
    }
}