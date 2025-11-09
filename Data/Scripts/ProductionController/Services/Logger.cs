using System;
using VRage.Utils;

namespace ProductionController.ProductionController.Services
{
    public sealed class Logger : ILogger
    {
        public static readonly Logger Instance = new Logger();

        private Logger()
        {
        }

        public void Info(string message)
        {
            MyLog.Default.WriteLine("[ProductionController][INFO] " + message);
        }

        public void Warn(string message)
        {
            MyLog.Default.WriteLine("[ProductionController][WARN] " + message);
        }

        public void Error(string message, Exception ex = null)
        {
            MyLog.Default.WriteLine("[ProductionController][ERROR] " + message);
            if (ex != null) MyLog.Default.WriteLine(ex.ToString());
        }
    }
}