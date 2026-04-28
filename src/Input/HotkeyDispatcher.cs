using System;
using System.Collections.Generic;
using System.Diagnostics;
using SmarterGPT.CommunityMod.Config;
using SmarterGPT.CommunityMod.Features.Diagnostics;

namespace SmarterGPT.CommunityMod.Input;

/// <summary>
/// Trigger mode for a hotkey action. Mirrors the C++ <c>InputMode</c>
/// enum used by the dispatch table.
/// </summary>
public enum TriggerMode
{
    /// <summary>Fires on the frame the key transitions to held (one-shot).</summary>
    Down,
    /// <summary>Fires every frame the key is currently held.</summary>
    Held,
}

/// <summary>
/// What an action handler tells the dispatcher to do next.
/// </summary>
public enum DispatchDecision
{
    /// <summary>Action handled the input — skip the original game method.</summary>
    HandledStop,
    /// <summary>Action ran but the original game method should still execute.</summary>
    HandledAllowOriginal,
    /// <summary>Action did not apply (e.g. precondition failed); keep checking other actions.</summary>
    NotApplicable,
}

/// <summary>
/// A registered action: TOML key, trigger mode, handler. Bindings are
/// resolved lazily from <see cref="ConfigState"/> so config reloads
/// (future feature) can re-bind without restarting the dispatcher.
///
/// <para>
/// Double-tap is a core dispatcher mechanic. When <see cref="OnDoubleTap"/>
/// is non-null, the dispatcher tracks per-<i>specific-keycode</i> tap
/// times: pressing the SAME physical key twice within the window routes
/// the second press to <see cref="OnDoubleTap"/> instead of <see cref="Handler"/>.
/// Pressing two different keys bound to the same action does NOT count as a
/// double-tap. The window override is in milliseconds; null falls back to
/// the global <c>[control] select_timer</c> config value.
/// </para>
/// </summary>
public sealed record HotkeyAction(
    string TomlKey,
    TriggerMode Mode,
    Func<DispatchDecision> Handler,
    Func<DispatchDecision>? OnDoubleTap = null,
    int? DoubleTapWindowMsOverride = null);

/// <summary>
/// Owns the hotkey action table and per-frame matching loop.
/// Constructed once by <see cref="HotkeyHooksFeature"/>.
/// </summary>
public sealed class HotkeyDispatcher
{
    private readonly record struct BindingOwner(string TomlKey, string Source);

    private readonly ILogger _log;
    private readonly ConfigState _config;
    private readonly Dictionary<string, IReadOnlyList<KeyBinding>> _bindings = new();
    private readonly List<HotkeyAction> _actions = new();

    /// <summary>
    /// Per-physical-key last-tap state. Keyed by raw <c>KeyCode</c> int so
    /// double-tap is strictly key-specific (pressing 1 then 2 never counts
    /// as a double-tap, even if both keys map to actions with double-tap
    /// handlers).
    /// </summary>
    private readonly Dictionary<int, (long timestampTicks, HotkeyAction action)> _lastTapByKey = new();

    private static readonly long s_ticksPerMs = Stopwatch.Frequency / 1000;

    public HotkeyDispatcher(ILogger log, ConfigState config)
    {
        _log = log;
        _config = config;
    }

    /// <summary>Registers an action. Re-registering the same TOML key replaces it.</summary>
    public void Register(HotkeyAction action) => _actions.Add(action);

    /// <summary>
    /// Reads <c>[shortcuts]</c> from the config and parses every
    /// registered action's binding string. Logs a warning for actions
    /// whose TOML key is missing or unparseable.
    /// </summary>
    public void RebindAll()
    {
        _bindings.Clear();
        var collisions = new Dictionary<(int KeyCode, ModifierMask Modifiers), List<BindingOwner>>();
        var seen = 0;
        foreach (var action in _actions)
        {
            var raw = _config.Get<string>("shortcuts", action.TomlKey, fallback: string.Empty);
            var parsed = KeyMappingParser.Parse(raw);
            if (parsed.Count == 0)
            {
                _log.Warn($"[hotkeyhooks] Shortcut '[shortcuts] {action.TomlKey}' is empty or unparseable (raw='{raw}').");
                continue;
            }
            _bindings[action.TomlKey] = parsed;
            CollectCollisions(collisions, action.TomlKey, parsed);
            seen++;
        }

        LogBindingCollisions(collisions);
        _log.Info($"[hotkeyhooks] Bound {seen} of {_actions.Count} hotkey actions.");
    }

    /// <summary>
    /// One-frame dispatch pass. Returns the first non-<see cref="DispatchDecision.NotApplicable"/>
    /// result produced by the action table, or <see cref="DispatchDecision.NotApplicable"/>
    /// when no binding matched.
    ///
    /// <para>
    /// Per the project semantics for <c>[control] allow_key_fallthrough</c>,
    /// a key that is bound in the TOML and handled is ALWAYS intercepted —
    /// fallthrough only applies to keys that didn't match any binding,
    /// and is enforced by the caller (see
    /// <see cref="HotkeyRouter.RouteFrame"/>), not here. Per-action
    /// <see cref="DispatchDecision.HandledAllowOriginal"/> is still
    /// honored for state-only toggles that intentionally want both
    /// the toggle AND the original frame to run.
    /// </para>
    /// </summary>
    public DispatchDecision Dispatch()
    {
        // Resolved once per dispatch frame; cheap to re-read but avoids
        // multiple config lookups per action.
        var defaultDoubleTapMs = (int)_config.Get<long>("control", "select_timer", fallback: 500L);

        foreach (var action in _actions)
        {
            if (!_bindings.TryGetValue(action.TomlKey, out var bindings))
                continue;

            if (!TryGetTriggeredKey(bindings, action.Mode, out var triggeredKeyCode)) continue;

            // Double-tap routing: only on Down events (Held would fire
            // every frame and never be "two distinct taps"). The match
            // must be on the SAME physical key as the previous tap and
            // on the same action.
            Func<DispatchDecision> handler = action.Handler;
            if (action.OnDoubleTap is not null && action.Mode == TriggerMode.Down)
            {
                var windowMs = action.DoubleTapWindowMsOverride ?? defaultDoubleTapMs;
                var nowTicks = Stopwatch.GetTimestamp();
                if (_lastTapByKey.TryGetValue(triggeredKeyCode, out var prev)
                    && ReferenceEquals(prev.action, action)
                    && (nowTicks - prev.timestampTicks) < (long)windowMs * s_ticksPerMs)
                {
                    handler = action.OnDoubleTap;
                    // Consume the pair so a third tap starts a fresh
                    // sequence (otherwise a slow triple-tap would fire
                    // double-tap twice).
                    _lastTapByKey.Remove(triggeredKeyCode);
                }
                else
                {
                    _lastTapByKey[triggeredKeyCode] = (nowTicks, action);
                }
            }

            DispatchDecision decision;
            try
            {
                decision = handler();
            }
            catch (Exception ex)
            {
                _log.Error($"[hotkeyhooks] Handler '{action.TomlKey}' threw; treating as NotApplicable.", ex);
                continue;
            }

            switch (decision)
            {
                case DispatchDecision.HandledStop: return DispatchDecision.HandledStop;
                case DispatchDecision.HandledAllowOriginal: return DispatchDecision.HandledAllowOriginal;
                case DispatchDecision.NotApplicable: continue;
            }
        }
        return DispatchDecision.NotApplicable;
    }

    private static bool TryGetTriggeredKey(IReadOnlyList<KeyBinding> bindings, TriggerMode mode, out int keyCode)
    {
        foreach (var b in bindings)
        {
            var primary = mode == TriggerMode.Down
                ? InputProbe.IsDown(b.KeyCode)
                : InputProbe.IsHeld(b.KeyCode);

            if (primary && InputProbe.ModifiersMatch(b))
            {
                keyCode = b.KeyCode;
                return true;
            }
        }
        keyCode = 0;
        return false;
    }

    private static void CollectCollisions(
        Dictionary<(int KeyCode, ModifierMask Modifiers), List<BindingOwner>> collisions,
        string tomlKey,
        IReadOnlyList<KeyBinding> bindings)
    {
        foreach (var binding in bindings)
        {
            var key = (binding.KeyCode, binding.Modifiers);
            if (!collisions.TryGetValue(key, out var owners))
            {
                owners = new List<BindingOwner>();
                collisions[key] = owners;
            }

            owners.Add(new BindingOwner(tomlKey, binding.Source));
        }
    }

    private void LogBindingCollisions(Dictionary<(int KeyCode, ModifierMask Modifiers), List<BindingOwner>> collisions)
    {
        foreach (var entry in collisions)
        {
            var owners = DistinctOwners(entry.Value);
            if (owners.Count < 2)
                continue;

            var shadowed = new List<string>(owners.Count - 1);
            for (int i = 1; i < owners.Count; i++)
            {
                shadowed.Add(DescribeOwner(owners[i]));
            }

            _log.Warn(
                $"[hotkeyhooks] Binding collision on key={entry.Key.KeyCode}, modifiers={entry.Key.Modifiers}. " +
                $"First registered action wins: {DescribeOwner(owners[0])}; shadowed: {string.Join(", ", shadowed)}.");
        }
    }

    private static List<BindingOwner> DistinctOwners(List<BindingOwner> owners)
    {
        var distinct = new List<BindingOwner>(owners.Count);
        foreach (var owner in owners)
        {
            var seen = false;
            foreach (var existing in distinct)
            {
                if (existing.TomlKey == owner.TomlKey)
                {
                    seen = true;
                    break;
                }
            }

            if (!seen)
            {
                distinct.Add(owner);
            }
        }

        return distinct;
    }

    private static string DescribeOwner(BindingOwner owner) => $"[shortcuts] {owner.TomlKey} ('{owner.Source}')";
}
