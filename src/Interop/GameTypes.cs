namespace SmarterGPT.CommunityMod.Interop;

/// <summary>
/// Single source of truth for IL2CPP type and method lookups. Every feature
/// that needs to touch a game type goes through this class so that, when
/// the game updates, drift is fixed in one place.
///
/// Phase A skeleton. Phase C populates real lookups against
/// Il2CppInterop-generated wrappers.
///
/// See docs/architecture/rewrite-architecture-decision.md
/// "How runtime patch targeting is isolated".
/// </summary>
public static class GameTypes
{
    // Phase C will add typed wrappers for at minimum:
    //
    //   - NavigationZoom (zoom presets, default zoom)
    //   - NavigationPan  (pan momentum + falloff)
    //   - ScreenManager  (UI scale, Update hook for hotkeys)
    //   - TransitionManager (transition timing)
    //   - ToastObserver  (banner suppression)
    //   - FleetBarViewController (fleet arrival notifications)
    //   - ChatManager / ChatPreviewController (chat tab toggling)
    //   - ~25 *ViewController types backing the show_* hotkeys
    //
    // The corresponding type list is already enumerated in the existing
    // C++ mod's `mods/src/prime/*.h` headers; treat that list as the
    // initial mapping table.
}
