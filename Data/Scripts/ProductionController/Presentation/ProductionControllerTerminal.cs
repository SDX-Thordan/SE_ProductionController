using System.Collections.Generic;
using Sandbox.ModAPI;
using Sandbox.ModAPI.Interfaces.Terminal;

namespace ProductionController.ProductionController.Presentation
{
    public static class ProductionControllerTerminal
    {
        private static bool _built;

        public static void EnsureControlsBuilt()
        {
            if (_built) return;
            _built = true;

            HideVanillaControls();
            HideVanillaActions();
        }

        private static bool IsOur(IMyTerminalBlock b)
        {
            return b != null && b.GameLogic != null && b.GameLogic.GetAs<ProductionControllerLogic>() != null;
        }

        private static bool HideWhenOur(IMyTerminalBlock b)
        {
            return !IsOur(b);
        }

        private static void HideVanillaControls()
        {
            List<IMyTerminalControl> controls;
            MyAPIGateway.TerminalControls.GetControls<IMyProgrammableBlock>(out controls);

            for (var i = 0; i < controls.Count; i++)
            {
                var c = controls[i];
                if (c == null) continue;
                if (c.Id == "OnOff" || c.Id == "CustomData") continue;
                c.Visible = TerminalChainedDelegate.Create(c.Visible, HideWhenOur);
            }
        }

        private static void HideVanillaActions()
        {
            List<IMyTerminalAction> actions;
            MyAPIGateway.TerminalControls.GetActions<IMyProgrammableBlock>(out actions);

            for (var i = 0; i < actions.Count; i++)
            {
                var a = actions[i];
                if (a == null) continue;
                if (a.Id != null && a.Id.StartsWith("OnOff")) continue;
                a.Enabled = TerminalChainedDelegate.Create(a.Enabled, HideWhenOur);
            }
        }
    }
}