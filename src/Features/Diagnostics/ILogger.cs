namespace SmarterGPT.CommunityMod.Features.Diagnostics;

/// <summary>
/// Severity ordering matches spdlog's: lower = more verbose. The audit's
/// CTRL-SHIFT-F7..F12 hotkeys (Phase D.8) cycle the active threshold across
/// these levels.
/// </summary>
public enum LogLevel
{
    Trace = 0,
    Debug = 1,
    Info  = 2,
    Warn  = 3,
    Error = 4,
    Off   = 5,
}

/// <summary>
/// Logging abstraction. The Phase B implementation
/// (<see cref="Logger"/>) routes through the BepInEx logger and writes a
/// file sink to <c>community_patch.log</c> in the game folder (matches the
/// old mod's filename — see audit D1 / RV103).
/// </summary>
public interface ILogger
{
    void Trace(string message);
    void Debug(string message);
    void Info(string message);
    void Warn(string message);
    void Error(string message, Exception? ex = null);
}

/// <summary>
/// No-op sink. Useful for unit tests and as an early-bootstrap fallback
/// before <see cref="Logger"/> is constructed.
/// </summary>
public sealed class NoopLogger : ILogger
{
    public void Trace(string message) { }
    public void Debug(string message) { }
    public void Info(string message)  { }
    public void Warn(string message)  { }
    public void Error(string message, Exception? ex = null) { }
}
