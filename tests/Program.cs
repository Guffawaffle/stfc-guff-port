using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using SmarterGPT.CommunityMod.Features.BattleLog;

if (args.Length < 1)
{
    Console.Error.WriteLine("usage: DecoderHarness <fixture.jsonl>");
    return 2;
}

var fixturePath = args[0];
JsonObject? captureEvent = null;
JsonObject? analyticsEvent = null;

foreach (var line in File.ReadAllLines(fixturePath))
{
    if (string.IsNullOrWhiteSpace(line)) continue;
    var node = JsonNode.Parse(line) as JsonObject;
    if (node is null) continue;
    var t = node["type"]?.GetValue<string>();
    if (t == "battle.capture")   captureEvent   = node;
    if (t == "battle.analytics") analyticsEvent = node;
}

if (captureEvent is null)
{
    Console.Error.WriteLine("no battle.capture event in fixture");
    return 3;
}

var capture = (JsonObject)captureEvent["capture"]!;
var battleLogObj = (JsonObject)capture["battleLog"]!;
var tokens = (JsonArray)battleLogObj["tokens"]!;
var names = capture["names"];

// Reconstruct a minimal "journal" shape good enough for ParticipantBuilder.
// Real journal lives under capture.journal.data (lossless_integer_strings).
var journal = (JsonObject?)capture["journal"]?["data"] ?? new JsonObject();

Console.WriteLine($"fixture:   {Path.GetFileName(fixturePath)}");
Console.WriteLine($"tokens:    {tokens.Count}");

var entityIndex = ParticipantBuilder.BuildEntityIndex(journal, names);
Console.WriteLine($"participants: {entityIndex.Participants.Count}");
foreach (var p in entityIndex.Participants)
{
    Console.WriteLine($"  side={p.Side,-9} uid={p.Uid,-30} display={p.DisplayName} ships=[{string.Join(",", p.ShipIds)}] components={p.ComponentIds.Count}");
}

var options = new DecodeOptions();
var segments = SegmentDecoder.DecodeSegments(tokens, entityIndex, options);
var analytics = SegmentDecoder.DeriveCombatAnalytics(segments);

Console.WriteLine();
Console.WriteLine($"== C# decoder output ==");
Console.WriteLine($"segments: {segments.Count}");
Console.WriteLine($"rounds:   {analytics.Rounds.Count}");
Console.WriteLine($"attackRows: {analytics.AttackRows.Count}");

double totalHull = 0, totalShield = 0;
int totalCrits = 0;
foreach (var rNode in analytics.AttackRows)
{
    if (rNode is not JsonObject row) continue;
    var dmg = row["damage"] as JsonObject;
    totalHull   += BattleLogJsonHelpers.JsonToDouble(dmg?["hull"])   ?? 0.0;
    totalShield += BattleLogJsonHelpers.JsonToDouble(dmg?["shield"]) ?? 0.0;
    if (row["critical"]?.GetValue<bool>() == true) totalCrits++;
}
Console.WriteLine($"  totalHullDamage:   {totalHull}");
Console.WriteLine($"  totalShieldDamage: {totalShield}");
Console.WriteLine($"  criticalCount:     {totalCrits}");

if (analytics.AttackRows.Count > 0 && analytics.AttackRows[0] is JsonObject first)
{
    var dmg = first["damage"] as JsonObject;
    Console.WriteLine($"  first attack: round={first["round"]} sub={first["subRound"]} attacker={first["attackerShipId"]} target={first["targetShipId"]} crit={first["critical"]} hull={dmg?["hull"]}");
}

if (analyticsEvent is not null)
{
    Console.WriteLine();
    Console.WriteLine($"== C++ analytics ground truth ==");
    var a = (JsonObject)analyticsEvent["analytics"]!;
    var rounds = (JsonArray)a["rounds"]!;
    var ar = (JsonArray)a["attackRows"]!;
    Console.WriteLine($"rounds: {rounds.Count}");
    Console.WriteLine($"attackRows: {ar.Count}");
    double cppHull = 0, cppShield = 0;
    int cppCrit = 0;
    foreach (var rNode in ar)
    {
        if (rNode is not JsonObject row) continue;
        var dmg = row["damage"] as JsonObject;
        cppHull   += BattleLogJsonHelpers.JsonToDouble(dmg?["hull"])   ?? 0.0;
        cppShield += BattleLogJsonHelpers.JsonToDouble(dmg?["shield"]) ?? 0.0;
        if (row["critical"]?.GetValue<bool>() == true) cppCrit++;
    }
    Console.WriteLine($"  totalHullDamage:   {cppHull}");
    Console.WriteLine($"  totalShieldDamage: {cppShield}");
    Console.WriteLine($"  criticalCount:     {cppCrit}");

    Console.WriteLine();
    Console.WriteLine($"== PARITY ==");
    bool hullOk = Math.Abs(totalHull - cppHull) < 0.001;
    bool shldOk = Math.Abs(totalShield - cppShield) < 0.001;
    bool critOk = totalCrits == cppCrit;
    bool rowsOk = analytics.AttackRows.Count == ar.Count;
    bool rdsOk  = analytics.Rounds.Count == rounds.Count;
    Console.WriteLine($"  rounds       {(rdsOk  ? "PASS" : "FAIL")}  cs={analytics.Rounds.Count} cpp={rounds.Count}");
    Console.WriteLine($"  attackRows   {(rowsOk ? "PASS" : "FAIL")}  cs={analytics.AttackRows.Count} cpp={ar.Count}");
    Console.WriteLine($"  hullDamage   {(hullOk ? "PASS" : "FAIL")}  cs={totalHull} cpp={cppHull}");
    Console.WriteLine($"  shieldDamage {(shldOk ? "PASS" : "FAIL")}  cs={totalShield} cpp={cppShield}");
    Console.WriteLine($"  critCount    {(critOk ? "PASS" : "FAIL")}  cs={totalCrits} cpp={cppCrit}");
    return (hullOk && shldOk && critOk && rowsOk && rdsOk) ? 0 : 1;
}

return 0;
