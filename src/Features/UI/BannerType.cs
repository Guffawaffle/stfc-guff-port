namespace SmarterGPT.CommunityMod.Features.UI;

/// <summary>
/// Toast/banner state vocabulary the game emits, mirrored from the
/// reference mod's <c>notification_service.cc</c> switch on
/// <c>Toast::State</c>. Used by:
///
/// <list type="bullet">
///   <item><c>disabled_banner_types</c> — drop these silently before the
///   in-game queue.</item>
///   <item><c>notify_banner_types</c> — forward these to OS native
///   notifications (Windows toast / future macOS).</item>
/// </list>
///
/// <para>
/// Names match the reference enum cases verbatim. Numeric values are
/// intentionally <b>not</b> assigned: the live game's enum may renumber
/// between updates and we look up the integer value via reflection on the
/// IL2CPP-side <c>Toast.State</c> enum at runtime (audit RV4).
/// </para>
/// </summary>
public enum BannerType
{
    Victory,
    Defeat,
    PartialVictory,
    StationVictory,
    StationDefeat,
    StationBattle,
    IncomingAttack,
    IncomingAttackFaction,
    FleetBattle,
    ArmadaBattleWon,
    ArmadaBattleLost,
    ArmadaCreated,
    ArmadaCanceled,
    ArmadaIncomingAttack,
    AssaultVictory,
    AssaultDefeat,
    Tournament,
    ChainedEventScored,
    Achievement,
    ChallengeComplete,
    ChallengeFailed,
    TakeoverVictory,
    TakeoverDefeat,
    TreasuryProgress,
    TreasuryFull,
    WarchestProgress,
    WarchestFull,
    FactionLevelUp,
    FactionLevelDown,
    FactionDiscovered,
    FactionWarning,
    DiplomacyUpdated,
    StrikeHit,
    StrikeDefeat,
    SurgeWarmUpEnded,
    SurgeHostileGroupDefeated,
    SurgeTimeLeft,
    ArenaTimeLeft,
    FleetPresetApplied,
    Standard,
    JoinedTakeover,
    CompetitorJoinedTakeover,
    AbandonedTerritory,
    FleetArrivedInSystem,
    FleetStartedMining,
    FleetNodeDepleted,
    FleetDocked,
    FleetRepairComplete,
}
