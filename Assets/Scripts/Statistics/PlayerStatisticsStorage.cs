using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Unite.Statistics
{
    /// <summary>
    /// Persistence abstraction for local career statistics.
    /// Allows swapping in Cloud Save later or using in-memory storage in tests.
    /// </summary>
    public interface IPlayerStatisticsStorage
    {
        CareerStatisticsData Load();
        void Save(CareerStatisticsData data);
        void Clear();
    }

    /// <summary>
    /// Versioned JSON file storage under Application.persistentDataPath with atomic writes and backup recovery.
    /// </summary>
    public sealed class JsonFilePlayerStatisticsStorage : IPlayerStatisticsStorage
    {
        public string FilePath { get; }
        public string BackupPath => FilePath + ".bak";
        public string TempPath => FilePath + ".tmp";

        public JsonFilePlayerStatisticsStorage(string filePath = null)
        {
            FilePath = string.IsNullOrWhiteSpace(filePath)
                ? Path.Combine(Application.persistentDataPath, "Statistics", "career_stats.json")
                : filePath;
        }

        public CareerStatisticsData Load()
        {
            if (TryReadFile(FilePath, out var primary))
            {
                return MigrateIfNeeded(primary);
            }

            if (TryReadFile(BackupPath, out var backup))
            {
                Debug.LogWarning($"[Statistics] Primary career stats file unavailable or invalid; recovered from backup '{BackupPath}'.");
                return MigrateIfNeeded(backup);
            }

            return new CareerStatisticsData();
        }

        public void Save(CareerStatisticsData data)
        {
            if (data == null) return;
            data.EnsureInitialized();
            data.schemaVersion = CareerStatisticsData.CurrentSchemaVersion;

            try
            {
                string directory = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(TempPath, json, Encoding.UTF8);

                if (File.Exists(FilePath))
                {
                    File.Copy(FilePath, BackupPath, true);
                    File.Delete(FilePath);
                }

                File.Move(TempPath, FilePath);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Statistics] Failed to save career statistics to '{FilePath}': {ex.Message}");
            }
        }

        public void Clear()
        {
            TryDelete(FilePath);
            TryDelete(BackupPath);
            TryDelete(TempPath);
        }

        private static bool TryReadFile(string path, out CareerStatisticsData data)
        {
            data = null;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json)) return false;

                var parsed = JsonUtility.FromJson<CareerStatisticsData>(json);
                if (parsed == null) return false;
                parsed.EnsureInitialized();
                data = parsed;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Statistics] Failed to read career statistics from '{path}': {ex.Message}");
                return false;
            }
        }

        private static CareerStatisticsData MigrateIfNeeded(CareerStatisticsData data)
        {
            data.EnsureInitialized();
            if (data.schemaVersion <= 0)
            {
                data.schemaVersion = CareerStatisticsData.CurrentSchemaVersion;
            }
            return data;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Statistics] Failed to delete '{path}': {ex.Message}");
            }
        }
    }

    /// <summary>
    /// In-memory storage backend for deterministic unit tests.
    /// </summary>
    public sealed class InMemoryPlayerStatisticsStorage : IPlayerStatisticsStorage
    {
        private string serializedJson;

        public int SaveCount { get; private set; }
        public int LoadCount { get; private set; }

        public CareerStatisticsData Load()
        {
            LoadCount++;
            if (string.IsNullOrEmpty(serializedJson)) return new CareerStatisticsData();
            var parsed = JsonUtility.FromJson<CareerStatisticsData>(serializedJson) ?? new CareerStatisticsData();
            parsed.EnsureInitialized();
            return parsed;
        }

        public void Save(CareerStatisticsData data)
        {
            SaveCount++;
            if (data == null)
            {
                serializedJson = null;
                return;
            }
            data.EnsureInitialized();
            serializedJson = JsonUtility.ToJson(data);
        }

        public void Clear()
        {
            serializedJson = null;
        }
    }
}
