using System.Diagnostics;

namespace WKRando;

public partial class Plugin
{
    // only runs in debug builds, release builds strip the calls out
    [Conditional("DEBUG")]
    internal static void Trace(string message) => Logger.LogInfo(message);
}
