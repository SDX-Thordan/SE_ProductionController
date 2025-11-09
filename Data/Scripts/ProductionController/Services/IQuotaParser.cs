using ProductionController.ProductionController.Model;

namespace ProductionController.ProductionController.Services
{
    public interface IQuotaParser
    {
        QuotaSnapshot Parse(string customData);
    }
}