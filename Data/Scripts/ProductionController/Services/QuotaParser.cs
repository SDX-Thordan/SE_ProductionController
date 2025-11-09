using System;
using System.Collections.Generic;
using System.Globalization;
using ProductionController.ProductionController.Model;

namespace ProductionController.ProductionController.Services
{
    public sealed class QuotaParser : IQuotaParser
    {
        public QuotaSnapshot Parse(string customData)
        {
            var result = new QuotaSnapshot();
            if (string.IsNullOrEmpty(customData)) return result;

            var lines = SplitLines(customData);
            var inQuota = false;

            for (var i = 0; i < lines.Count; i++)
            {
                var raw = lines[i];
                var line = raw.Trim();
                if (line.Length == 0) continue;

                if (IsSectionHeader(line))
                {
                    inQuota = IsQuotaSection(line);
                    continue;
                }

                if (!inQuota) continue;
                if (IsComment(line)) continue;

                ParseQuotaLine(line, raw, result);
            }

            return result;
        }

        private static bool IsSectionHeader(string line)
        {
            return line.StartsWith("[") && line.EndsWith("]");
        }

        private static bool IsQuotaSection(string line)
        {
            return string.Equals(line, ProductionControllerConstants.Parsing.QUOTA_SECTION_NAME,
                StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsComment(string line)
        {
            return line.StartsWith("#") || line.StartsWith("//") || line.StartsWith(";");
        }

        private static void ParseQuotaLine(string line, string raw, QuotaSnapshot result)
        {
            var eq = line.IndexOf('=');
            if (eq <= 0 || eq == line.Length - 1)
            {
                result.Errors.Add("Invalid entry (no '='): " + raw);
                return;
            }

            var left = line.Substring(0, eq).Trim();
            var right = line.Substring(eq + 1).Trim();

            string type, subtype;
            if (!TryParseKeyPath(left, out type, out subtype))
            {
                result.Errors.Add("Invalid key (Type/Subtype): " + left);
                return;
            }

            long amount;
            QuotaMode mode;
            if (!TryParseAmountAndMode(right, out amount, out mode))
            {
                result.Errors.Add("Invalid number in: " + right);
                return;
            }

            result.Items.Add(new QuotaItem(type, subtype, amount, mode));
        }

        private static bool TryParseKeyPath(string keyPath, out string type, out string subtype)
        {
            type = string.Empty;
            subtype = string.Empty;

            var slash = keyPath.IndexOf('/');
            if (slash <= 0 || slash == keyPath.Length - 1)
                return false;

            type = keyPath.Substring(0, slash).Trim();
            subtype = keyPath.Substring(slash + 1).Trim();

            return type.Length > 0 && subtype.Length > 0;
        }

        private static bool TryParseAmountAndMode(string value, out long amount, out QuotaMode mode)
        {
            amount = 0;
            mode = QuotaMode.Exact;

            var last = value[value.Length - 1];
            var numberPart = value;

            if (last == 'M' || last == 'm')
            {
                mode = QuotaMode.Minimum;
                numberPart = value.Substring(0, value.Length - 1);
            }
            else if (last == 'L' || last == 'l')
            {
                mode = QuotaMode.Limit;
                numberPart = value.Substring(0, value.Length - 1);
            }

            if (!long.TryParse(numberPart.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out amount) ||
                amount < 0)
                return false;

            return true;
        }

        private static List<string> SplitLines(string s)
        {
            var list = new List<string>();
            var start = 0;
            for (var i = 0; i < s.Length; i++)
            {
                var c = s[i];
                if (c == '\r' || c == '\n')
                {
                    list.Add(s.Substring(start, i - start));
                    if (c == '\r' && i + 1 < s.Length && s[i + 1] == '\n') i++;
                    start = i + 1;
                }
            }

            if (start <= s.Length) list.Add(s.Substring(start));
            return list;
        }
    }
}