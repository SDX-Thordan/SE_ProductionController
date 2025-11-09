using System;
using System.Text;
using Sandbox.ModAPI;
using ProductionController.ProductionController.Model;
using ProductionController.ProductionController.Network;

namespace ProductionController.ProductionController.Services
{
    public class BlockStorageService : IBlockStorageService
    {
        private readonly ILogger _log;

        private readonly StringBuilder _stringBuilderBuffer =
            new StringBuilder(ProductionControllerConstants.Capacity.STRING_BUILDER_STORAGE);

        public BlockStorageService(ILogger log)
        {
            _log = log;
        }

        public string ReadValue(IMyTerminalBlock block, string key)
        {
            try
            {
                if (block?.Storage == null) return string.Empty;
                if (!block.Storage.ContainsKey(ProductionControllerSession.STORAGE_GUID)) return string.Empty;

                var data = block.Storage[ProductionControllerSession.STORAGE_GUID];
                if (string.IsNullOrEmpty(data)) return string.Empty;

                var startIndex = 0;
                while (startIndex < data.Length)
                {
                    var semicolonIndex = data.IndexOf(';', startIndex);
                    var endIndex = semicolonIndex == -1 ? data.Length : semicolonIndex;

                    var equalsIndex = data.IndexOf('=', startIndex);
                    if (equalsIndex != -1 && equalsIndex < endIndex)
                    {
                        var keyLength = equalsIndex - startIndex;
                        if (keyLength == key.Length)
                        {
                            var matches = true;
                            for (var i = 0; i < keyLength; i++)
                                if (data[startIndex + i] != key[i])
                                {
                                    matches = false;
                                    break;
                                }

                            if (matches) return data.Substring(equalsIndex + 1, endIndex - equalsIndex - 1);
                        }
                    }

                    startIndex = endIndex + 1;
                }

                return string.Empty;
            }
            catch (Exception ex)
            {
                _log.Error($"ReadValue failed for key '{key}'", ex);
                return string.Empty;
            }
        }

        public void WriteValue(IMyTerminalBlock block, string key, string value)
        {
            try
            {
                if (block?.Storage == null) return;

                if (!block.Storage.ContainsKey(ProductionControllerSession.STORAGE_GUID))
                    block.Storage.Add(ProductionControllerSession.STORAGE_GUID, "");

                var data = block.Storage[ProductionControllerSession.STORAGE_GUID];
                _stringBuilderBuffer.Clear();

                var keyFound = false;
                var first = true;

                if (!string.IsNullOrEmpty(data))
                {
                    var startIndex = 0;
                    while (startIndex < data.Length)
                    {
                        var semicolonIndex = data.IndexOf(';', startIndex);
                        var endIndex = semicolonIndex == -1 ? data.Length : semicolonIndex;

                        var equalsIndex = data.IndexOf('=', startIndex);
                        if (equalsIndex != -1 && equalsIndex < endIndex)
                        {
                            var currentKey = data.Substring(startIndex, equalsIndex - startIndex);
                            var currentValue = data.Substring(equalsIndex + 1, endIndex - equalsIndex - 1);

                            if (!first) _stringBuilderBuffer.Append(';');
                            first = false;

                            if (currentKey == key)
                            {
                                _stringBuilderBuffer.Append(key).Append('=').Append(value);
                                keyFound = true;
                            }
                            else
                            {
                                _stringBuilderBuffer.Append(currentKey).Append('=').Append(currentValue);
                            }
                        }

                        startIndex = endIndex + 1;
                    }
                }

                if (!keyFound)
                {
                    if (!first) _stringBuilderBuffer.Append(';');
                    _stringBuilderBuffer.Append(key).Append('=').Append(value);
                }

                block.Storage[ProductionControllerSession.STORAGE_GUID] = _stringBuilderBuffer.ToString();
            }
            catch (Exception ex)
            {
                _log.Error($"WriteValue failed for key '{key}'", ex);
            }
        }

        public bool ReadBooleanValue(IMyTerminalBlock block, string key, bool defaultValue = false)
        {
            try
            {
                var value = ReadValue(block, key);
                bool result;
                if (bool.TryParse(value, out result)) return result;
                return defaultValue;
            }
            catch (Exception ex)
            {
                _log.Error($"ReadBooleanValue failed for key '{key}'", ex);
                return defaultValue;
            }
        }

        public void WriteBooleanValue(IMyTerminalBlock block, string key, bool value)
        {
            try
            {
                WriteValue(block, key, value.ToString());
            }
            catch (Exception ex)
            {
                _log.Error($"WriteBooleanValue failed for key '{key}'", ex);
            }
        }
    }
}