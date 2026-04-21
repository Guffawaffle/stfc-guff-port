namespace StfcGuffPort.Features.Diagnostics;

/// <summary>
/// Logging abstraction. Phase B will route through the BepInEx logger and
/// add a file sink writing <c>community_patch.log</c> in the game folder
/// (matches the old mod's filename — see audit D1 / RV103).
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
/// Phase A skeleton — writes nowhere. Replace with a BepInEx-backed
/// implementation in Phase B.
/// </summary>
public sealed class NoopLogger : ILogger
{
    public void Trace(string message) { }
    public void Debug(string message) { }
    public void Info(string message)  { }
    public void Warn(string message)  { }
    public void Error(string message, Exception? ex = null) { }
}
