using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ScrapCircuit.Core
{
    public sealed class StageProgressStore
    {
        public const string DefaultFileName = "scrap_circuit_progress.json";

        private static StageProgressStore _shared;

        private readonly HashSet<string> _ownedKeys = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _unlockedStages = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _completedStages = new HashSet<string>(StringComparer.Ordinal);

        public static string DefaultFilePath => Path.Combine(Application.persistentDataPath, DefaultFileName);

        public static StageProgressStore Shared
        {
            get
            {
                if (_shared == null)
                {
                    _shared = new StageProgressStore();
                    try
                    {
                        _shared.LoadFromFile(DefaultFilePath);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogWarning($"[StageProgressStore] Could not load progress: {exception.Message}");
                        _shared.Reset();
                    }
                }

                return _shared;
            }
        }

        public IReadOnlyCollection<string> OwnedKeys => _ownedKeys;
        public IReadOnlyCollection<string> UnlockedStages => _unlockedStages;
        public IReadOnlyCollection<string> CompletedStages => _completedStages;

        public static void SaveShared()
        {
            try
            {
                Shared.SaveToFile(DefaultFilePath);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[StageProgressStore] Could not save progress: {exception.Message}");
            }
        }

        public bool HasKey(string keyId)
        {
            return TryNormalize(keyId, out string normalized) && _ownedKeys.Contains(normalized);
        }

        public bool IsStageUnlocked(string stageId)
        {
            return TryNormalize(stageId, out string normalized) && _unlockedStages.Contains(normalized);
        }

        public bool IsStageCompleted(string stageId)
        {
            return TryNormalize(stageId, out string normalized) && _completedStages.Contains(normalized);
        }

        public bool GrantKey(string keyId)
        {
            return TryNormalize(keyId, out string normalized) && _ownedKeys.Add(normalized);
        }

        public bool UnlockStage(string stageId)
        {
            return TryNormalize(stageId, out string normalized) && _unlockedStages.Add(normalized);
        }

        public bool MarkStageCompleted(string stageId)
        {
            return TryNormalize(stageId, out string normalized) && _completedStages.Add(normalized);
        }

        public bool TryUnlockStageWithKey(string stageId, string requiredKeyId)
        {
            if (!TryNormalize(stageId, out string normalizedStage))
            {
                return false;
            }

            if (_unlockedStages.Contains(normalizedStage))
            {
                return true;
            }

            if (TryNormalize(requiredKeyId, out _) && !HasKey(requiredKeyId))
            {
                return false;
            }

            return _unlockedStages.Add(normalizedStage);
        }

        public void Reset()
        {
            _ownedKeys.Clear();
            _unlockedStages.Clear();
            _completedStages.Clear();
        }

        public string ToJson()
        {
            var payload = new ProgressPayload
            {
                ownedKeys = ToSortedList(_ownedKeys),
                unlockedStages = ToSortedList(_unlockedStages),
                completedStages = ToSortedList(_completedStages)
            };

            return JsonUtility.ToJson(payload, true);
        }

        public void LoadFromJson(string json)
        {
            Reset();
            if (string.IsNullOrWhiteSpace(json))
            {
                return;
            }

            ProgressPayload payload = JsonUtility.FromJson<ProgressPayload>(json);
            if (payload == null)
            {
                return;
            }

            AddAll(payload.ownedKeys, _ownedKeys);
            AddAll(payload.unlockedStages, _unlockedStages);
            AddAll(payload.completedStages, _completedStages);
        }

        public void SaveToFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("File path cannot be empty.", nameof(filePath));
            }

            string directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(filePath, ToJson());
        }

        public bool LoadFromFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                Reset();
                return false;
            }

            LoadFromJson(File.ReadAllText(filePath));
            return true;
        }

        private static bool TryNormalize(string raw, out string normalized)
        {
            normalized = string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
            return normalized != null;
        }

        private static List<string> ToSortedList(HashSet<string> source)
        {
            var list = new List<string>(source);
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        private static void AddAll(List<string> source, HashSet<string> destination)
        {
            if (source == null)
            {
                return;
            }

            for (int i = 0; i < source.Count; i++)
            {
                if (TryNormalize(source[i], out string normalized))
                {
                    destination.Add(normalized);
                }
            }
        }

        [Serializable]
        private sealed class ProgressPayload
        {
            public List<string> ownedKeys = new List<string>();
            public List<string> unlockedStages = new List<string>();
            public List<string> completedStages = new List<string>();
        }
    }
}
