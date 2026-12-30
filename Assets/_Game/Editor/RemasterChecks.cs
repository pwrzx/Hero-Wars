using System;
using System.Linq;
using TowerTrials;
using UnityEditor;
using UnityEngine;

public static class RemasterChecks
{
    [MenuItem("Tower Trials/Verify Surge and Crowns")]
    public static void Verify()
    {
        int checks = 0;
        void Check(bool valid, string reason)
        {
            if (!valid) throw new Exception(reason);
            checks++;
        }
        var campaign = AssetDatabase.LoadAssetAtPath<CampaignConfig>("Assets/_Game/Data/StarterCampaign.asset");
        var profile = new HeroProfile { bestCrowns = null, gems = 0 };
        var catalog = HeroCenterCatalog.Load();
        profile.Repair(catalog);
        Check(profile.TotalCrowns == 0, "Old profiles start with no crowns");
        for (int stage = 0; stage < campaign.stages.Length; stage++)
        {
            StageDefinition definition = campaign.stages[stage];
            var run = new StageRun(definition, stage == 0 ? 12 : definition.MinimumStartingPower);
            Check(profile.ClaimCrowns(stage, 5) == 0, "Cannot claim an uncleared keep");
            while (!run.Complete)
            {
                int tower = run.TowerIndex;
                var goal = run.Contract(stage, tower);
                bool surge = run.TowerKills + 1 == goal.turn;
                int room = surge ? goal.room : Enumerable.Range(0, 3).First(i => i != goal.room && !run.IsDefeated(tower, i));
                Check(run.CanStrike(room, surge), $"Legal crown route in keep {stage + 1} tower {tower + 1}");
                Check(!surge || run.CanFinishAfterSurge(room), "Crown path has a winning continuation");
                long expected = run.Power + definition.towers[tower].enemies[room];
                run.Attack(tower, room, surge);
                Check(run.Power == expected, "Surge never adds permanent power");
                var save = JsonUtility.FromJson<RunSave>(JsonUtility.ToJson(run.Save(stage)));
                Check(StageRun.TryRestore(definition, save, out var copy) && copy.Power == run.Power &&
                    copy.SurgeReady == run.SurgeReady && copy.CrownCount(stage) == run.CrownCount(stage), "Checkpoint retains exact strike order");
                run = copy;
            }
            Check(run.CrownCount(stage) == 5, "Five crowns are achievable");
            profile.ClaimStageReward(stage);
            int before = profile.gems;
            Check(profile.ClaimCrowns(stage, 3) == 3 && profile.ClaimCrowns(stage, 3) == 0 &&
                profile.ClaimCrowns(stage, 1) == 0 && profile.ClaimCrowns(stage, 5) == 2 &&
                profile.gems == before + 5, "Only improvements grant gems");
            profile = JsonUtility.FromJson<HeroProfile>(JsonUtility.ToJson(profile));
            profile.Repair(catalog);
        }
        Check(profile.TotalCrowns == 120, "All 120 crowns persist");
        var first = campaign.stages[0];
        var live = new StageRun(first);
        Check(!live.CanStrike(1, false) && live.CanStrike(1, true), "Surge opens a second route");
        live.Attack(0, 1, true);
        Check(live.Attack(0, 0, true) == AttackOutcome.Invalid && live.Power == 25, "Surge cannot be reused");
        Check(live.Attack(0, 2) == AttackOutcome.Lost && live.TryReviveWithPowerBoost(), "Defeat after Surge");
        var checkpoint = live.Save(0);
        Check(StageRun.TryRestore(first, checkpoint, out var revived) && !revived.SurgeReady && revived.Power == 30,
            "Revival cannot refill Surge");
        live.Attack(0, 0);
        var invalid = live.Save(0);
        invalid.hits[1] = -1;
        Check(!StageRun.TryRestore(first, invalid, out _), "Reject a second Surge in history");
        invalid.hits[0] = int.MinValue;
        Check(!StageRun.TryRestore(first, invalid, out _), "Reject malformed signed hits");
        var normal = new StageRun(first);
        normal.Attack(0, 0);
        var old = normal.Save(0);
        old.version = 4; old.hits = null;
        Check(StageRun.TryRestore(first, old, out var migrated) && migrated.Power == 19 && migrated.SurgeReady &&
            migrated.Save(0).roomOrder.SequenceEqual(old.roomOrder), "Version four migrates without rerolling");
        var loot = new HeroProfile { gems = 100000 };
        loot.Repair(catalog);
        var legendary = catalog.chests.Single(chest => chest.rarity == ItemRarity.Legendary);
        int count = catalog.equipment.Count(item => !item.starter && item.rarity == ItemRarity.Legendary);
        for (int n = 0; n <= count; n++)
            Check(loot.TryOpenChest(catalog, legendary, new System.Random(3), out _, out bool duplicate, out _) &&
                duplicate == (n == count), "Guaranteed missing loot until a tier is complete");
        Debug.Log($"PASS: {checks} Surge, save, crown and loot checks across 24 keeps.");
    }
}
