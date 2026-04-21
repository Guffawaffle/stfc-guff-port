using BepInEx;
using BepInEx.Unity.IL2CPP;
using StfcGuffPort.Config;
using StfcGuffPort.Core;
using StfcGuffPort.Features.Diagnostics;

namespace StfcGuffPort.Bootstrap;

public static class PluginMetadata
{
    public const string PluginGuid    = "com.guffawaffle.stfc-guff-port";
    public const string PluginName    = "STFC Guff Port";
    public const string PluginVersion = "0.1.0";

    public const string ConfigFileName  = "community_patch_settings.toml";
    public const string LogFileName     = "community_patch.log";
    public const string RuntimeVarsName = "community_patch_runtime.vars";
}

/// <summary>
/// BepInEx 6 IL2CPP plugin entry point. Phase B exit criterion (see
/// <c>docs/plan/rough-roadmap.md</c>): plugin loads, TOML round-trips into
/// <c>community_patch_runtime.vars</c>, log file is written, no game-side
/// patches yet.
/// </summary>
[BepInPlugin(PluginMetadata.PluginGuid, PluginMetadata.PluginName, PluginMetadata.PluginVersion)]
public sealed class Plugin : BasePlugin
{
    private Logger?           _log;
    private ConfigState?      _config;
    private FeatureRegistry?  _features;
    private PatchRegistry?    _patches;

    /// <summary>
    /// Folder the game is running from. The C++ mod writes log/vars/battles
    /// alongside <c>prime.exe</c> and existing user tooling expects the
    /// same location (RV103, RV104, Q32).
    /// </summary>
    private static string GameFolder => Paths.GameRootPath;

    public override void Load()
    {
        var logPath  = Path.Combine(GameFolder, PluginMetadata.LogFileName);
        var tomlPath = Path.Combine(GameFolder, PluginMetadata.ConfigFileName);
        var varsPath = Path.Combine(GameFolder, PluginMetadata.RuntimeVarsName);

        _log = new Logger(Log, logPath);

        _log.Info($"Initializing {PluginMetadata.PluginName} ({PluginMetadata.PluginVersion})");
        _log.Info("");
        _log.Info("Using standard names");
        _log.Info($"  Log: {PluginMetadata.LogFileName}");
        _log.Info($"  Cfg: {PluginMetadata.ConfigFileName}");
        _log.Info($"  Var: {PluginMetadata.RuntimeVarsName}");
        _log.Info("");
        _log.Info("=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=");
        _log.Info("");
        _log.Info("Loading Configuration...");
        _log.Info("");

        try
        {
            var (state, warnings) = TomlConfigLoader.Load(tomlPath);
            _config = state;
            foreach (var w in warnings) _log.Warn(w);

            try
            {
                _log.Info($"Creating {PluginMetadata.RuntimeVarsName} (resolved configuration)");
                RuntimeVarsWriter.Write(varsPath, state);
            }
            catch (Exception ex)
            {
                _log.Error($"Could not write {PluginMetadata.RuntimeVarsName}", ex);
            }
        }
        catch (Exception ex)
        {
            _log.Error("Configuration load failed; running with empty defaults.", ex);
            _config = new ConfigState();
            Defaults.ApplyTo(_config);
        }

        _log.Info("");
        _log.Info("=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=-=");
        _log.Info("");

        _patches  = new PatchRegistry();
        _features = new FeatureRegistry();

        // Phase B: no real features registered yet. Phase C will add the
        // first one (transition_time, audit U8) end-to-end.
        if (_features.All.Count == 0)
        {
            _log.Info("No features installed yet (Phase B).");
        }
        else
        {
            _log.Info("Initializing code hooks:");
            var installed = _features.InstallAll(_config!, _patches, _log);
            _log.Info($"Installed {installed} of {_features.All.Count} features.");
        }
    }

    public override bool Unload()
    {
        try
        {
            _features?.UninstallAll(_log ?? (ILogger)new NoopLogger());
        }
        catch
        {
            // best effort
        }
        _log?.Dispose();
        return base.Unload();
    }
}
