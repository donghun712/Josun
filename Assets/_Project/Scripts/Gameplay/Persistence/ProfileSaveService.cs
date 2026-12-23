using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Joseon.Gameplay.Run;
using UnityEngine;

namespace Joseon.Gameplay.Persistence
{
    public readonly struct ProfileSaveRecord
    {
        public ProfileSaveRecord(ProfileSaveData profile, int currencyReward, CollectibleRewardEntry[] collectibleRewards)
        {
            Profile = profile;
            CurrencyReward = currencyReward;
            CollectibleRewards = collectibleRewards;
            CollectibleAwardIndex = -1;
            foreach (var entry in collectibleRewards)
                if (entry.IsNew) { CollectibleAwardIndex = entry.Index; break; }
        }

        public ProfileSaveData Profile { get; }
        public int CurrencyReward { get; }
        public int CollectibleAwardIndex { get; }
        public CollectibleRewardEntry[] CollectibleRewards { get; }
    }

    public sealed class ProfileSaveService
    {
        public const string DefaultFileName = "profile-v1.json";

        private readonly string savePath;
        private readonly CollectibleRewardRules rewardRules;
        private readonly Func<float> randomValue;

        public ProfileSaveService(string savePath, CollectibleRewardRules rules = null, Func<float> random = null)
        {
            if (string.IsNullOrWhiteSpace(savePath)) throw new ArgumentException("Save path is required.", nameof(savePath));
            this.savePath = savePath;
            rewardRules = rules ?? CollectibleRewardRules.Active;
            rewardRules.Validate();
            randomValue = random ?? (() => UnityEngine.Random.value);
        }

        public string SavePath => savePath;
        public string CorruptBackupPath => savePath + ".corrupt";

        public static ProfileSaveService CreateDefault() =>
            new ProfileSaveService(DefaultSavePath);

        public static string DefaultSavePath
        {
            get
            {
#if JOSEON_RELEASE_DIAGNOSTICS
                if (Joseon.Gameplay.Prototype.EntryRoundTripProbe.DenseRelease)
                    return Path.Combine(Joseon.Gameplay.Prototype.EntryRoundTripProbe.DirectoryPath, "profile.json");
#endif
#if DEVELOPMENT_BUILD || UNITY_EDITOR
                if (Joseon.Gameplay.Prototype.CampaignQaSession.Active)
                    return Joseon.Gameplay.Prototype.CampaignQaSession.SavePath;
#endif
                if (Joseon.Gameplay.Prototype.QualityStressSession.Active)
                    return Joseon.Gameplay.Prototype.QualityStressSession.IsolatedSavePath;
#if UNITY_EDITOR
                if (!string.IsNullOrEmpty(EditorTestSavePath)) return EditorTestSavePath;
                if (CommandLineTestRun) return IsolatedEditorProfile;
#endif
                return Path.Combine(ProfileDirectory, Joseon.Gameplay.Prototype.PrototypeLaunchOptions.NavalTest ? "profile-naval-test-v1.json" : DefaultFileName);
            }
        }

        private static string ProfileDirectory
        {
            get
            {
                var folder = Application.persistentDataPath;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                // Keep the original Windows profile directory across changes to the display name.
                var company = Directory.GetParent(folder);
                if (company != null) folder = Path.Combine(company.FullName, "josun");
#endif
                return folder;
            }
        }
#if UNITY_EDITOR
        // A missing fixture override must never redirect command-line tests to a player's save.
        static readonly bool CommandLineTestRun = Array.Exists(Environment.GetCommandLineArgs(),
            value => string.Equals(value, "-runTests", StringComparison.OrdinalIgnoreCase));
        static readonly string IsolatedEditorProfile = Path.Combine(Path.GetTempPath(), "JoseonAutomatedQA",
            Guid.NewGuid().ToString("N"), DefaultFileName);
        public static string EditorTestSavePath { get; set; }
#endif

        public ProfileSaveData Load()
        {
            CompleteWeaponWrites(true);
            if (!File.Exists(savePath))
            {
                var fresh = new ProfileSaveData();
                // Opt-in development launcher has its own file, never edits the normal player's profile.
                if (Joseon.Gameplay.Prototype.PrototypeLaunchOptions.NavalTest && Path.GetFileName(savePath) == "profile-naval-test-v1.json")
                { for (var i = 2; i < 21; i++) fresh.RecordStageClear(i); fresh.SelectStage(21); }
                fresh.Normalize();
                return fresh;
            }

            try
            {
                var json = File.ReadAllText(savePath, Encoding.UTF8);
                var profile = JsonUtility.FromJson<ProfileSaveData>(json);
                if (profile == null || !profile.Normalize()) throw new InvalidDataException("Unsupported or empty profile data.");
                return profile;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                                              exception is ArgumentException || exception is InvalidDataException)
            {
                PreserveCorruptFile();
                var fresh = new ProfileSaveData(); fresh.Normalize(); return fresh;
            }
        }

        public ProfileSaveRecord RecordRun(RunResult result, int bonusCurrency = 0, float luckMultiplier = 1f,
            bool chapterBossStage = false, string representativeId = null, int stageIndex = 0)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (bonusCurrency < 0) throw new ArgumentOutOfRangeException(nameof(bonusCurrency));
            var profile = Load();
            var reward = checked(CalculateCurrencyReward(result) + bonusCurrency);
            profile.RecordRun(result, reward);
            var entries = new List<CollectibleRewardEntry>(4);
            if (result.IsClear)
            {
                profile.RecordStageClear(stageIndex);
                var count = rewardRules.RollClearCount(luckMultiplier, randomValue());
                for (var i = 0; i < count; i++)
                    entries.Add(ApplyCollectible(profile, rewardRules.RollIndexForChapter(randomValue(), TemporaryStageCatalog.Chapter(stageIndex), profile), CollectibleRewardSource.StageClear));
                if (chapterBossStage)
                {
                    if (!NationalTreasureCatalog.TryGetIndex(representativeId, out var index))
                        throw new InvalidDataException("Chapter boss representative collectible is missing.");
                    // Do not let the chapter-one fixed reward bypass special-treasure rarity.
                    if (NationalTreasureCatalog.Get(index).IsSpecial)
                        index = rewardRules.RollIndexForChapter(randomValue(), TemporaryStageCatalog.Chapter(stageIndex), profile);
                    entries.Add(ApplyCollectible(profile, index, CollectibleRewardSource.ChapterBoss));
                }
            }
            foreach (var entry in entries) reward = checked(reward + entry.Currency);
            Save(profile);
            return new ProfileSaveRecord(profile, reward, entries.ToArray());
        }

        public CollectibleSaveRecord AwardFieldCollectible(int index)
        {
            if (index < 0 || index >= NationalTreasureCatalog.Count) throw new ArgumentOutOfRangeException(nameof(index));
            var profile = Load();
            var entry = ApplyCollectible(profile, index, CollectibleRewardSource.Field);
            Save(profile);
            return new CollectibleSaveRecord(profile, entry);
        }

        public ProfileSaveData RecordWeaponAcquisition(string id, string runId)
        {
            var profile = Load();
            if (profile.RecordWeaponAcquisition(id, runId)) Save(profile);
            return profile;
        }

        // Explicit grants remain available to migrations/tools, separately from the five-run rule.
        public bool AwardWeaponCollectible(string id)
        {
            var profile = Load();
            if (!profile.TryAwardWeaponCollectible(id)) return false;
            Save(profile); return true;
        }

        private CollectibleRewardEntry ApplyCollectible(ProfileSaveData profile, int index, CollectibleRewardSource source)
        {
            var isNew = profile.TryAwardCollectible(index);
            var currency = isNew ? 0 : rewardRules.duplicateCurrency;
            profile.AddCurrency(currency);
            return new CollectibleRewardEntry(index, isNew, currency, source);
        }

        public ProfileSaveData ClaimHonours(out int reward)
        {
            var current = Load();
            reward = current.ClaimHonours();
            if (reward > 0) Save(current);
            return current;
        }

        public static event Action<ProfileSaveData> MainProfileCommitted;
        // Registry and Unity callbacks stay on the main thread. Only immutable JSON and
        // file paths cross to the worker. All service instances for one file share a barrier.
        private sealed class WeaponWrite
        {
            internal string Snapshot;
            internal Task Work;
            internal Action<Exception> Complete;
        }
        private static readonly Dictionary<string, Queue<WeaponWrite>> writes =
            new Dictionary<string, Queue<WeaponWrite>>(StringComparer.OrdinalIgnoreCase);

        internal void CompleteWeaponWrites(bool wait)
        {
            if (!writes.TryGetValue(savePath, out var queue)) return;
            while (queue.Count > 0)
            {
                var write = queue.Peek();
                if (!wait && !write.Work.IsCompleted) return;
                Exception failure = null;
                try { write.Work.GetAwaiter().GetResult(); }
                catch (Exception ex) { failure = ex; }
                queue.Dequeue();
                if (queue.Count == 0) writes.Remove(savePath);
                write.Complete(failure);
            }
        }

        internal void QueueWeapon(string id, string runId, Action<ProfileSaveData,bool,Exception> done)
        {
            CompleteWeaponWrites(false);
            var path = savePath;
            WeaponWrite previous = null;
            if (writes.TryGetValue(path, out var queue))
                foreach (var entry in queue) previous = entry;
            var profile = previous == null ? Load() : JsonUtility.FromJson<ProfileSaveData>(previous.Snapshot);
            if (!profile.RecordWeaponAcquisition(id, runId))
            {
                done(profile, false, null);
                return;
            }
            var snapshot = Serialize(profile);
            var collected = profile.HasWeaponCollectible(id);
            var write = new WeaponWrite
            {
                Snapshot = snapshot,
                Complete = failure =>
                {
                    if (failure == null) NotifyCommit(profile);
                    done(profile, collected, failure);
                }
            };
            // Each snapshot includes earlier acquisitions, even if the previous write failed.
            write.Work = previous == null ? Task.Run(() => CommitFile(path, snapshot)) :
                previous.Work.ContinueWith(_ => CommitFile(path, snapshot), TaskScheduler.Default);
            if (queue == null) writes.Add(path, queue = new Queue<WeaponWrite>());
            queue.Enqueue(write);
        }

        public void Save(ProfileSaveData profile)
        {
            CompleteWeaponWrites(true);
            var json = Serialize(profile);
            CommitFile(savePath, json);
            NotifyCommit(profile);
        }

        private static string Serialize(ProfileSaveData profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            if (!profile.Normalize()) throw new InvalidDataException("Cannot save a newer profile schema.");
            return JsonUtility.ToJson(profile, true);
        }

        private static void CommitFile(string savePath, string json)
        {
            var directory = Path.GetDirectoryName(savePath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            var temporaryPath = savePath + ".tmp";
            File.WriteAllText(temporaryPath, json, Encoding.UTF8);
            if (File.Exists(savePath)) File.Replace(temporaryPath, savePath, savePath + ".bak");
            else File.Move(temporaryPath, savePath);
        }

        private void NotifyCommit(ProfileSaveData profile)
        {
            if (MainProfileCommitted != null && savePath == Path.Combine(ProfileDirectory, DefaultFileName))
            {
                try { MainProfileCommitted(profile); }
                catch (Exception e) { Debug.LogWarning("Achievement notification failed: " + e.Message); }
            }
        }

        public static int CalculateCurrencyReward(RunResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            return Math.Max(1, result.Kills / 5 + result.Level * 2 + (result.IsClear ? 25 : 0));
        }

        private void PreserveCorruptFile()
        {
            try
            {
                File.Copy(savePath, CorruptBackupPath, true);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning("Corrupt profile backup could not be created: " + exception.Message);
            }
        }
    }
}
