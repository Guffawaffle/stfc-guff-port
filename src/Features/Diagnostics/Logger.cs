using System.Globalization;
using System.Text;
using BepInExLogger = BepInEx.Logging.ManualLogSource;
using BepInExLogLevel = BepInEx.Logging.LogLevel;

namespace SmarterGPT.CommunityMod.Features.Diagnostics;

/// <summary>
/// File + BepInEx dual-sink logger. Writes <c>community_patch.log</c> in the
/// game folder using the same line format as the C++ mod's spdlog output:
/// <c>[YYYY-MM-DD HH:MM:SS.fff] [default] [level] message</c>. Audit ID D1,
/// runtime gap RV103.
///
/// <para>
/// Filtering: every message is written to BepInEx (which already filters
/// per its own console log-level config). The file sink filters according
/// to <see cref="MinimumLevel"/>. The audit's CTRL-SHIFT-F7..F12 hotkeys
/// (LogLevelHandler, Phase D.8) will mutate <see cref="MinimumLevel"/>
/// at runtime once wired up.
/// </para>
/// </summary>
public sealed class Logger : ILogger, IDisposable
{
    private readonly BepInExLogger _bepinex;
    private readonly StreamWriter? _file;
    private readonly object _lock = new();
    private bool _disposed;

    public LogLevel MinimumLevel { get; set; } = LogLevel.Info;

    public Logger(BepInExLogger bepinex, string filePath)
    {
        _bepinex = bepinex;

        try
        {
            // Truncate on every plugin load so the user sees only the
            // current session's events, matching the existing mod.
            var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read);
            _file = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
            {
                AutoFlush = true,
            };
        }
        catch (Exception ex)
        {
            _file = null;
            _bepinex.LogWarning($"Could not open log file '{filePath}': {ex.Message}");
        }
    }

    public void Trace(string message) => Write(LogLevel.Trace, message, null);
    public void Debug(string message) => Write(LogLevel.Debug, message, null);
    public void Info(string message) => Write(LogLevel.Info, message, null);
    public void Warn(string message) => Write(LogLevel.Warn, message, null);
    public void Error(string message, Exception? ex = null) => Write(LogLevel.Error, message, ex);

    private void Write(LogLevel level, string message, Exception? ex)
    {
        // BepInEx mirror — always sent so users running with the BepInEx
        // console open still see everything.
        _bepinex.Log(MapToBepInEx(level), ex is null ? message : $"{message}\n{ex}");

        if (level < MinimumLevel || _file is null) return;

        var ts = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
        var line = $"[{ts}] [default] [{LevelTag(level)}] {message}";

        lock (_lock)
        {
            try
            {
                _file.WriteLine(line);
                if (ex is not null) _file.WriteLine(ex.ToString());
            }
            catch
            {
                // If the file sink fails after open we silently degrade —
                // BepInEx still has the message.
            }
        }
    }

    private static string LevelTag(LogLevel l) => l switch
    {
        LogLevel.Trace => "trace",
        LogLevel.Debug => "debug",
        LogLevel.Info => "info",
        LogLevel.Warn => "warning",
        LogLevel.Error => "error",
        _ => "info",
    };

    private static BepInExLogLevel MapToBepInEx(LogLevel l) => l switch
    {
        LogLevel.Trace => BepInExLogLevel.Debug,
        LogLevel.Debug => BepInExLogLevel.Debug,
        LogLevel.Info => BepInExLogLevel.Info,
        LogLevel.Warn => BepInExLogLevel.Warning,
        LogLevel.Error => BepInExLogLevel.Error,
        _ => BepInExLogLevel.Info,
    };

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        lock (_lock)
        {
            _file?.Flush();
            _file?.Dispose();
        }
    }
}
