using Sandbox.ModAPI;

namespace ProductionController.ProductionController.Services
{
    public interface IBlockStorageService
    {
        string ReadValue(IMyTerminalBlock block, string key);
        void WriteValue(IMyTerminalBlock block, string key, string value);
        bool ReadBooleanValue(IMyTerminalBlock block, string key, bool defaultValue = false);
        void WriteBooleanValue(IMyTerminalBlock block, string key, bool value);
    }
}