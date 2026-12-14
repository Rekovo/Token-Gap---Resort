#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using SQLite;
using UnityEngine;

// Run with -batchmode -executeMethod PostWaveProgressionValidation.Run.
// Every database path is under a unique temporary directory, never the regular save.
public static class PostWaveProgressionValidation
{
    public static void Run()
    {
        string folder = Path.Combine(Path.GetTempPath(), "ResortPostWaveValidation", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            FreshAndTransitions(Path.Combine(folder, "fresh.db"));
            ReputationThresholds(Path.Combine(folder, "reputation.db"));
            AtomicSuggestedUpgrade(Path.Combine(folder, "atomic-upgrade.db"));
            LegacyMigration(Path.Combine(folder, "legacy.db"));
            HistoricalCompletionMigration(Path.Combine(folder, "historical-final.db"));
            PendingCompletionMigration(Path.Combine(folder, "pending-final"));
            AreaAndCheckpoint(Path.Combine(folder, "area.db"), Path.Combine(folder, "checkpoint.db"));
            PurchasedAreaSkipsOffer(Path.Combine(folder, "owned.db"));
            UnaffordableAreaCanWait(Path.Combine(folder, "unaffordable.db"));
            LaterAndBungalows(Path.Combine(folder, "later.db"));
            FinalWave(Path.Combine(folder, "final.db"));
            Debug.Log("POST_WAVE_VALIDATION_PASS: fresh, v4/v5 migration, S4/S5/S9 restoration, atomic S5 purchase, rewards, Reputation thresholds, S9 purchase/Later, Wave 8 terminal acknowledgement");
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    private static void FreshAndTransitions(string path)
    {
        using (var db = new ResortDatabase(path))
        {
            db.CreateNewPlayer("fresh");
            Expect(db.GetCurrencyAmount("fresh", ResortDatabase.ReputationCurrency) == 0, "fresh Reputation starts at zero");
            Expect(db.GetNextPlayableWaveNumber("fresh") == 1, "fresh player starts at Wave 1");
            Expect(db.GetPostWaveProgress("fresh").Step == PostWaveStep.None, "fresh player has no flow");
            Expect(db.RecordWaveCompletionOnce("fresh", Result(1, "fresh-1"), 10), "first reward committed");
            Expect(db.GetCurrencyAmount("fresh", "COINS") == 150, "coins awarded once");
            Expect(db.GetCurrencyAmount("fresh", "ENERGY") == 2, "energy awarded once");
            Expect(db.GetResortValue("fresh") == 10, "resort value awarded once");
            Expect(!db.RecordWaveCompletionOnce("fresh", Result(1, "fresh-1"), 10), "same token is idempotent");
            ExpectThrows(() => db.RecordWaveCompletionOnce("fresh", Result(1, "fresh-again"), 10),
                "new token cannot reward Wave 1 again");
            Expect(db.GetCurrencyAmount("fresh", "COINS") == 150, "duplicate did not award coins");
            Expect(db.GetCurrencyAmount("fresh", ResortDatabase.ReputationCurrency) == 100,
                "Reputation awarded exactly once");
            Expect(db.GetNextPlayableWaveNumber("fresh") == 0, "pending results gate Wave 2");
            Expect(!db.ResolveAreaUnlock("fresh", 1, "fresh-1"), "out-of-order area transition rejected");
            Expect(!db.AcknowledgeWaveResults("fresh", 1, "wrong"), "wrong token rejected");
        }

        using (var db = new ResortDatabase(path))
        {
            Expect(db.GetPostWaveProgress("fresh").Step == PostWaveStep.ResultsPending, "results restored");
            Expect(db.GetCompletedWaveResult("fresh", "fresh-1")?.Reputation == 100,
                "saved Reputation reward restored");
            Expect(db.AcknowledgeWaveResults("fresh", 1, "fresh-1"), "results acknowledged");
            Expect(!db.AcknowledgeWaveResults("fresh", 1, "fresh-1"), "duplicate acknowledgement rejected");
            Expect(db.AdvancePastUpgradeSuggestion("fresh", 1, "fresh-1"), "upgrade step advanced");
            Expect(db.GetPostWaveProgress("fresh").Step == PostWaveStep.FlowCompleted, "flow completed");
            Expect(db.GetNextPlayableWaveNumber("fresh") == 2, "Wave 2 available after flow");
        }
    }

    private static void ReputationThresholds(string path)
    {
        const string player = "reputation";
        const string currency = ResortDatabase.ReputationCurrency;
        using (var db = new ResortDatabase(path))
        {
            db.CreateNewPlayer(player, startingCoins: 5000);
            Expect(db.GetAreaReputationThreshold("POOL") == 300, "Pool threshold configured");
            Expect(db.GetAreaReputationThreshold("BUNGALOWS") == 600, "Bungalows threshold configured");
            db.AddCurrency(player, currency, 299, "TEST");
            Expect(!db.TryUnlockBuilding(player, "POOL", 1000), "Pool locked below threshold");
            db.AddCurrency(player, currency, 1, "TEST");
            Expect(db.IsAreaEligible(player, "POOL"), "Pool eligible at exact threshold");
            Expect(!db.IsAreaEligible(player, "BUNGALOWS"), "Bungalows still locked");
            Expect(db.GetHighestWaveCompleted(player) == 0, "eligibility does not depend on wave number");
            Expect(db.TryUnlockBuilding(player, "POOL", 1000), "Pool purchased at threshold");
            Expect(db.GetCurrencyAmount(player, currency) == 300, "Pool purchase preserves Reputation");
            db.AddCurrency(player, currency, 301, "TEST");
            Expect(db.IsAreaEligible(player, "BUNGALOWS"), "Bungalows eligible above threshold");
            Expect(db.TryUnlockBuilding(player, "BUNGALOWS", 1500), "Bungalows purchased");
            Expect(db.GetCurrencyAmount(player, "COINS") == 2500, "area purchases charge only Coins");
            Expect(!db.TrySpendCurrency(player, currency, 1, "TEST"), "Reputation spending rejected");
        }

        using (var db = new ResortDatabase(path))
            Expect(db.GetCurrencyAmount(player, currency) == 601, "Reputation persists after both purchases");
    }

    private static void AtomicSuggestedUpgrade(string path)
    {
        using (var db = new ResortDatabase(path))
        {
            db.CreateNewPlayer("atomic");
            Expect(db.RecordWaveCompletionOnce("atomic", Result(1, "atomic-1")), "Wave 1 committed");
            Expect(db.AcknowledgeWaveResults("atomic", 1, "atomic-1"), "S5 reached");
            Expect(!db.TryUpgradeBuilding("atomic", "RECEPTION", 100, expectedLevel: 1,
                postWaveCompletionToken: "wrong"), "wrong S5 token rejects purchase");
            Expect(db.GetCurrencyAmount("atomic", "COINS") == 150,
                "rejected suggested purchase did not spend Coins");
            Expect(db.TryUpgradeBuilding("atomic", "RECEPTION", 100, expectedLevel: 1,
                postWaveCompletionToken: "atomic-1"), "suggested upgrade and step committed together");
        }
        using (var db = new ResortDatabase(path))
        {
            Expect(db.GetBuildingState("atomic", "RECEPTION").level == 2,
                "suggested upgrade persisted across reload");
            Expect(db.GetPostWaveProgress("atomic").Step == PostWaveStep.FlowCompleted,
                "S5 completion persisted with purchase");
            Expect(db.GetCurrencyAmount("atomic", "COINS") == 50,
                "suggested upgrade charged once");
            Expect(!db.TryUpgradeBuilding("atomic", "RECEPTION", 100, expectedLevel: 1,
                postWaveCompletionToken: "atomic-1"), "repeated suggested purchase rejected");
            Expect(db.GetCurrencyAmount("atomic", "COINS") == 50,
                "repeated suggested purchase did not charge again");
        }
    }

    private static void LegacyMigration(string path)
    {
        // Build a real v4 schema with two historical rows for Wave 3. Migration must
        // neither remove them nor reject the save when adding the new unique index.
        var field = typeof(ResortDatabase).GetField("Migrations", BindingFlags.NonPublic | BindingFlags.Static);
        var migrations = (string[][])field.GetValue(null);
        using (var raw = new SQLiteConnection(path))
        {
            for (int version = 0; version < 4; version++)
                foreach (string sql in migrations[version]) raw.Execute(sql);
            raw.Execute("PRAGMA user_version = 4");
            raw.Execute("INSERT INTO PLAYER (player_id, created_at, highest_wave_completed) VALUES ('legacy', 1, 3)");
            raw.Execute("INSERT INTO CURRENCY_BALANCE VALUES ('legacy', 'COINS', 777)");
            raw.Execute("INSERT INTO CURRENCY_BALANCE VALUES ('legacy', 'ENERGY', 4)");
            raw.Execute(@"INSERT INTO BUILDING_STATE
                (player_id, building_key, need_key, is_unlocked, level, workers_assigned, worker_slots)
                SELECT 'legacy', building_key, need_key, CASE WHEN unlock_wave = 1 THEN 1 ELSE 0 END,
                    1, initial_workers, worker_slots FROM BUILDING_DEFINITION");
            raw.Execute("INSERT INTO WAVE_RUN (player_id, wave_number, status, started_at, completed_at, completion_token) VALUES ('legacy', 3, 'COMPLETE', 1, 2, 'old-3a')");
            raw.Execute("INSERT INTO WAVE_RUN (player_id, wave_number, status, started_at, completed_at, completion_token) VALUES ('legacy', 3, 'COMPLETE', 3, 4, 'old-3b')");
        }
        using (var db = new ResortDatabase(path))
        {
            Expect(db.GetSchemaVersion() == 7, "v4 save migrated to v7");
            Expect(db.GetPostWaveProgress("legacy").Step == PostWaveStep.FlowCompleted,
                "legacy flow treated as completed");
            Expect(db.GetNextPlayableWaveNumber("legacy") == 4, "legacy next wave retained");
            Expect(db.GetCurrencyAmount("legacy", "COINS") == 777, "legacy coins retained");
            Expect(db.GetCurrencyAmount("legacy", "ENERGY") == 4, "legacy energy retained");
            Expect(db.GetCurrencyAmount("legacy", ResortDatabase.ReputationCurrency) == 300,
                "legacy completed waves credited as Reputation");
            Expect(db.GetBuildingState("legacy", "RECEPTION").workers_assigned == 1,
                "legacy Workers retained");
            Expect(!db.IsPrototypeCompletionAcknowledged("legacy"), "nonterminal save has no acknowledgement");
        }
        using (var raw = new SQLiteConnection(path))
            Expect(raw.ExecuteScalar<int>("SELECT COUNT(*) FROM WAVE_RUN WHERE player_id = 'legacy' AND wave_number = 3") == 2,
                "historical duplicate results retained");
    }

    private static void HistoricalCompletionMigration(string path)
    {
        BuildV5Wave8(path, PostWaveStep.FlowCompleted);
        using (var db = new ResortDatabase(path))
        {
            Expect(db.GetSchemaVersion() == 7, "v5 terminal save migrated to v7");
            Expect(db.IsPrototypeCompletionAcknowledged("oldfinal"),
                "historical completed Wave 8 does not reopen completion");
            Expect(db.GetPostWaveProgress("oldfinal").Step == PostWaveStep.FlowCompleted,
                "historical terminal flow unchanged");
            Expect(db.GetNextPlayableWaveNumber("oldfinal") == 0, "historical save has no Wave 9");
        }
    }

    private static void PendingCompletionMigration(string pathPrefix)
    {
        foreach (PostWaveStep step in new[] { PostWaveStep.ResultsPending,
            PostWaveStep.UpgradeSuggestionPending })
        {
            string path = pathPrefix + "-" + (int)step + ".db";
            BuildV5Wave8(path, step);
            using (var db = new ResortDatabase(path))
            {
                Expect(db.GetPostWaveProgress("oldfinal").Step == step,
                    "v5 pending S4/S5 step restored");
                Expect(!db.IsPrototypeCompletionAcknowledged("oldfinal"),
                    "pending post-wave save does not acknowledge completion");
                Expect(!db.AcknowledgePrototypeCompletion("oldfinal"),
                    "terminal acknowledgement rejected before post-wave flow completes");
            }
        }
    }

    private static void BuildV5Wave8(string path, PostWaveStep step)
    {
        var field = typeof(ResortDatabase).GetField("Migrations", BindingFlags.NonPublic | BindingFlags.Static);
        var migrations = (string[][])field.GetValue(null);
        using (var raw = new SQLiteConnection(path))
        {
            for (int version = 0; version < 5; version++)
                foreach (string sql in migrations[version]) raw.Execute(sql);
            raw.Execute("PRAGMA user_version = 5");
            raw.Execute("INSERT INTO PLAYER (player_id, created_at, highest_wave_completed) VALUES ('oldfinal', 1, 8)");
            raw.Execute("INSERT INTO CURRENCY_BALANCE VALUES ('oldfinal', 'COINS', 777)");
            raw.Execute("INSERT INTO CURRENCY_BALANCE VALUES ('oldfinal', 'ENERGY', 4)");
            raw.Execute(@"INSERT INTO BUILDING_STATE
                (player_id, building_key, need_key, is_unlocked, level, workers_assigned, worker_slots)
                SELECT 'oldfinal', building_key, need_key, CASE WHEN unlock_wave = 1 THEN 1 ELSE 0 END,
                    1, initial_workers, worker_slots FROM BUILDING_DEFINITION");
            raw.Execute(@"INSERT INTO WAVE_RUN
                (player_id, wave_number, status, started_at, completed_at, completion_token, progression_reward)
                VALUES ('oldfinal', 8, 'COMPLETE', 1, 2, 'old-final-8', 1)");
            raw.Execute("INSERT INTO POST_WAVE_PROGRESS VALUES ('oldfinal', 8, 'old-final-8', ?)", (int)step);
        }
    }

    private static void AreaAndCheckpoint(string path, string checkpoint)
    {
        FundedTestSave(path, "area", 3);
        using (var db = new ResortDatabase(path))
        {
            Expect(db.GetNextPlayableWaveNumber("area") == 3, "QA preset starts at Wave 3");
            Expect(db.MoveWorker("area", "RECEPTION", "BEACH_BAR"), "Worker reassignment saved");
            Expect(db.TryUpgradeBuilding("area", "RECEPTION", 100, expectedLevel: 1), "building upgraded");
            Expect(db.RecordWaveCompletionOnce("area", Result(3, "area-3")), "Wave 3 committed");
            Expect(db.AcknowledgeWaveResults("area", 3, "area-3"), "Wave 3 results acknowledged");
            Expect(db.AdvancePastUpgradeSuggestion("area", 3, "area-3"), "Pool offer reached");
            Expect(db.GetPostWaveProgress("area").Step == PostWaveStep.AreaUnlockPending,
                "area step saved");
        }
        using (var db = new ResortDatabase(path))
        {
            Expect(db.GetPostWaveProgress("area").Step == PostWaveStep.AreaUnlockPending,
                "area step restored");
            Expect(db.GetNextPlayableWaveNumber("area") == 0, "Wave 4 gated while S9 is pending");
            Expect(db.IsAreaEligible("area", "POOL"), "Pool eligible after Wave 3");
            Expect(db.TryUnlockBuilding("area", "POOL", 1000), "Pool purchased");
            int coinsAfterPurchase = db.GetCurrencyAmount("area", "COINS");
            Expect(!db.TryUnlockBuilding("area", "POOL", 1000), "duplicate Pool purchase rejected");
            Expect(db.GetCurrencyAmount("area", "COINS") == coinsAfterPurchase,
                "duplicate Pool purchase did not charge Coins");
            Expect(db.GetBuildingState("area", "POOL").workers_assigned == 1,
                "duplicate Pool purchase did not grant another Worker");
            Expect(db.GetPostWaveProgress("area").Step == PostWaveStep.AreaUnlockPending,
                "purchase alone does not skip the saved S9 transition");
            Expect(db.ResolveAreaUnlock("area", 3, "area-3"), "area step resolved");
            Expect(!db.ResolveAreaUnlock("area", 3, "area-3"), "duplicate resolution rejected");
        }
        using (var raw = new SQLiteConnection(path)) raw.Backup(checkpoint);
        using (var db = new ResortDatabase(checkpoint))
        {
            Expect(db.GetPostWaveProgress("area").Step == PostWaveStep.FlowCompleted,
                "QA checkpoint retained flow");
            Expect(db.GetNextPlayableWaveNumber("area") == 4, "checkpoint retained next wave");
            Expect(db.GetBuildingState("area", "RECEPTION").level == 2, "checkpoint retained level");
            Expect(db.GetBuildingState("area", "RECEPTION").workers_assigned == 0,
                "checkpoint retained Worker assignment");
            Expect(db.GetBuildingState("area", "BEACH_BAR").workers_assigned == 1,
                "checkpoint retained moved Worker");
            Expect(db.GetBuildingState("area", "POOL").is_unlocked == 1,
                "checkpoint retained area purchase");
            Expect(db.GetCurrencyAmount("area", "COINS") == 13950,
                "checkpoint retained spending and reward");
        }
    }

    private static void PurchasedAreaSkipsOffer(string path)
    {
        FundedTestSave(path, "owned", 3);
        using (var db = new ResortDatabase(path))
        {
            Expect(db.RecordWaveCompletionOnce("owned", Result(3, "owned-3")), "Wave 3 committed");
            Expect(db.TryUnlockBuilding("owned", "POOL", 1000), "Pool bought before offer transition");
            Expect(db.AcknowledgeWaveResults("owned", 3, "owned-3"), "results acknowledged");
            Expect(db.AdvancePastUpgradeSuggestion("owned", 3, "owned-3"), "upgrade step advanced");
            Expect(db.GetPostWaveProgress("owned").Step == PostWaveStep.FlowCompleted,
                "purchased Pool skips S9");
            Expect(db.GetNextPlayableWaveNumber("owned") == 4, "Wave 4 available after skip");
        }
    }

    private static void UnaffordableAreaCanWait(string path)
    {
        using (var db = new ResortDatabase(path))
        {
            db.CreateNewPlayer("poor", startingCoins: 0);
            db.AddCurrency("poor", ResortDatabase.ReputationCurrency, 200, "TEST_PROGRESS_PRESET");
        }
        using (var raw = new SQLiteConnection(path))
            raw.Execute("UPDATE PLAYER SET highest_wave_completed = 2 WHERE player_id = 'poor'");
        using (var db = new ResortDatabase(path))
        {
            Expect(db.RecordWaveCompletionOnce("poor", Result(3, "poor-3")), "Wave 3 committed");
            Expect(db.AcknowledgeWaveResults("poor", 3, "poor-3"), "results acknowledged");
            Expect(db.AdvancePastUpgradeSuggestion("poor", 3, "poor-3"), "Pool step reached");
            int coins = db.GetCurrencyAmount("poor", "COINS");
            Expect(!db.TryUnlockBuilding("poor", "POOL", 1000), "unaffordable purchase rejected");
            Expect(db.ResolveAreaUnlock("poor", 3, "poor-3"), "Later resolves S9 without a purchase");
            Expect(db.GetCurrencyAmount("poor", "COINS") == coins, "Later did not spend Coins");
            Expect(db.IsAreaEligible("poor", "POOL"), "Pool remains eligible after Later");
            Expect(db.GetNextPlayableWaveNumber("poor") == 4, "next wave available after Later");
        }
    }

    private static void FinalWave(string path)
    {
        FundedTestSave(path, "final", 8);
        using (var db = new ResortDatabase(path))
        {
            Expect(!db.IsPrototypeCompletionAcknowledged("final"), "new Wave 8 save is unacknowledged");
            Expect(db.GetNextPlayableWaveNumber("final") == 8, "QA preset starts at Wave 8");
            Expect(db.RecordWaveCompletionOnce("final", Result(8, "final-8")), "Wave 8 committed");
            Expect(!db.RecordWaveCompletionOnce("final", Result(8, "final-8")),
                "duplicate Wave 8 token does not award again");
            ExpectThrows(() => db.RecordWaveCompletionOnce("final", Result(8, "final-again")),
                "different token cannot reward Wave 8 again");
            Expect(db.GetCurrencyAmount("final", "COINS") == 15050, "Wave 8 Coins awarded once");
            Expect(db.GetCurrencyAmount("final", "ENERGY") == 2, "Wave 8 Energy awarded once");
            Expect(db.GetNextPlayableWaveNumber("final") == 0, "Wave 9 gated while results pending");
            Expect(!db.AcknowledgePrototypeCompletion("final"),
                "completion cannot be acknowledged before post-wave flow");
        }
        using (var db = new ResortDatabase(path))
        {
            Expect(db.GetPostWaveProgress("final").Step == PostWaveStep.ResultsPending,
                "Wave 8 S4 restored");
            Expect(db.AcknowledgeWaveResults("final", 8, "final-8"), "Wave 8 results acknowledged");
        }
        using (var db = new ResortDatabase(path))
        {
            Expect(db.GetPostWaveProgress("final").Step == PostWaveStep.UpgradeSuggestionPending,
                "Wave 8 S5 restored");
            Expect(db.AdvancePastUpgradeSuggestion("final", 8, "final-8"),
                "Wave 8 upgrade suggestion resolved");
            Expect(db.GetPostWaveProgress("final").Step == PostWaveStep.FlowCompleted,
                "Wave 8 terminal flow completed without S9");
        }
        using (var db = new ResortDatabase(path))
        {
            Expect(!db.IsPrototypeCompletionAcknowledged("final"),
                "unacknowledged completion survives reload");
            Expect(db.AcknowledgePrototypeCompletion("final"), "terminal completion acknowledged");
            Expect(!db.AcknowledgePrototypeCompletion("final"), "duplicate acknowledgement rejected");
            Expect(db.GetNextPlayableWaveNumber("final") == 0, "Wave 9 never playable");
            ExpectThrows(() => db.RecordWaveCompletionOnce("final", Result(9, "final-9")),
                "Wave 9 completion rejected");
            Expect(db.GetCurrencyAmount("final", "COINS") == 15050,
                "completion acknowledgement gives no Coins");
            Expect(db.GetCurrencyAmount("final", "ENERGY") == 2,
                "completion acknowledgement gives no Energy");
        }
        using (var db = new ResortDatabase(path))
        {
            Expect(db.IsPrototypeCompletionAcknowledged("final"),
                "acknowledged completion stays dismissed after reload");
            Expect(db.GetPostWaveProgress("final").Step == PostWaveStep.FlowCompleted,
                "terminal state persists");
        }
    }

    private static void LaterAndBungalows(string path)
    {
        FundedTestSave(path, "later", 6);
        using (var db = new ResortDatabase(path))
        {
            Expect(db.RecordWaveCompletionOnce("later", Result(6, "later-6")), "Wave 6 committed");
            Expect(db.AcknowledgeWaveResults("later", 6, "later-6"), "Wave 6 results acknowledged");
            Expect(db.AdvancePastUpgradeSuggestion("later", 6, "later-6"), "Bungalows offer reached");
            Expect(db.IsAreaEligible("later", "POOL"), "postponed Pool remains eligible");
            Expect(db.IsAreaEligible("later", "BUNGALOWS"), "new Bungalows offer is eligible");
            Expect(db.GetPostWaveProgress("later").Step == PostWaveStep.AreaUnlockPending,
                "Bungalows step saved");
        }
        using (var db = new ResortDatabase(path))
        {
            Expect(db.GetPostWaveProgress("later").Step == PostWaveStep.AreaUnlockPending,
                "incomplete area step restored");
            Expect(db.ResolveAreaUnlock("later", 6, "later-6"),
                "S9 Later resolves pending step");
            Expect(db.GetNextPlayableWaveNumber("later") == 7, "Wave 7 available after Later");
            Expect(db.IsAreaEligible("later", "BUNGALOWS"),
                "postponed Bungalows remain available after reload");
            Expect(db.GetBuildingState("later", "BUNGALOWS").is_unlocked == 0,
                "Later did not purchase Bungalows");
        }
    }

    private static WaveCompletionResult Result(int wave, string token) => new WaveCompletionResult(
        wave, token, 0.8f, 4, 50, 2, 3, 3, 12, 1, 2,
        new List<WaveNeedPerformance> { new WaveNeedPerformance(ResortNeed.Rooms, 3, 3, 0.8f, 0f) });

    private static void FundedTestSave(string path, string playerId, int nextWave)
    {
        using (var db = new ResortDatabase(path))
        {
            db.CreateNewPlayer(playerId, startingCoins: 15000);
            db.AddCurrency(playerId, ResortDatabase.ReputationCurrency, (nextWave - 1) * 100, "TEST_PROGRESS_PRESET");
        }
        using (var raw = new SQLiteConnection(path))
            raw.Execute("UPDATE PLAYER SET highest_wave_completed = ? WHERE player_id = ?", nextWave - 1, playerId);
    }

    private static void Expect(bool condition, string message)
    {
        if (!condition) throw new Exception("POST_WAVE_VALIDATION_FAIL: " + message);
    }

    private static void ExpectThrows(Action action, string message)
    {
        try { action(); }
        catch (InvalidOperationException) { return; }
        throw new Exception("POST_WAVE_VALIDATION_FAIL: " + message);
    }
}
#endif
