using System.Collections.Generic;

namespace ProductionController.ProductionController.Model
{
    public sealed class QuotaSnapshot
    {
        public readonly List<string> Errors =
            new List<string>(ProductionControllerConstants.Capacity.QUOTA_ERRORS_INITIAL);

        public readonly List<QuotaItem> Items =
            new List<QuotaItem>(ProductionControllerConstants.Capacity.QUOTA_ITEMS_INITIAL);
    }
}