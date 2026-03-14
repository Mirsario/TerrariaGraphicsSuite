using log4net;

namespace TerrariaGraphicsSuite.Core.Logging;

internal static class ModLogging
{
    private static ILog? logger;

    public static ILog Logger => logger ??= GraphicsMod.Instance.Logger;

    public static void Info(object message)
        => Logger.Info(message);

    public static void Debug(object message)
        => Logger.Debug(message);

    public static void Warn(object message)
        => Logger.Warn(message);

    public static void Error(object message)
        => Logger.Error(message);
}
