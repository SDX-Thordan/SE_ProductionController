using System;
using Sandbox.ModAPI;

namespace ProductionController.ProductionController.Presentation
{
    public sealed class TerminalChainedDelegate
    {
        private readonly bool _checkOr;
        private readonly Func<IMyTerminalBlock, bool> _custom;
        private readonly Func<IMyTerminalBlock, bool> _original;

        private TerminalChainedDelegate(Func<IMyTerminalBlock, bool> original, Func<IMyTerminalBlock, bool> custom,
            bool checkOr)
        {
            _original = original;
            _custom = custom;
            _checkOr = checkOr;
        }

        public static Func<IMyTerminalBlock, bool> Create(Func<IMyTerminalBlock, bool> original,
            Func<IMyTerminalBlock, bool> custom, bool checkOr = false)
        {
            return new TerminalChainedDelegate(original, custom, checkOr).Result;
        }

        private bool Result(IMyTerminalBlock block)
        {
            if (block == null || block.CubeGrid == null) return false;
            var o = _original == null || _original(block);
            var c = _custom == null || _custom(block);
            return _checkOr ? o || c : o && c;
        }
    }
}