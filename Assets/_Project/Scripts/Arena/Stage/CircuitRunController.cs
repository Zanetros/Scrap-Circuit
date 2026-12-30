using System;
using System.Collections;
using System.Collections.Generic;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Arena
{
    [DisallowMultipleComponent]
    public sealed class CircuitRunController : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private StageDefinition stageDefinition;
        [SerializeField] private ProceduralRoomBuilder roomBuilder;
        [SerializeField] private bool useRandomSeed = true;
        [SerializeField] private int fixedSeed = 104729;

        private RoomEncounterSpawner _spawner;
        private CircuitRunState _runState;
        private RoomPoolSelector _roomPoolSelector;
        private readonly ScrapWallet _scrapWallet = new ScrapWallet();
        private BuiltRoomInstance _currentRoom;
        private Coroutine _spawnRoutine;
        private Coroutine _transitionRoutine;
        private ExtractionPad _activeExtraction;
        private CircuitBusType _optionA;
        private CircuitBusType _optionB;
        private bool _isRoomCleared;
        private bool _isBossDefeated;
        private bool _isKeyCollected;
        private bool _isTransitioningRoom;
        private int _spawnedRepairStationsInRun;

        public event Action<CircuitRunSnapshot> StateChanged;
        public event Action<float> TransitionFadeChanged;

        public StageDefinition StageDefinition => stageDefinition;
        public CircuitRunState RunState => _runState;
        public ScrapWallet ScrapWallet => _scrapWallet;

        public void Configure(StageDefinition definition, ProceduralRoomBuilder builder)
        {
            stageDefinition = definition;
            roomBuilder = builder;
        }

        private void Awake()
        {
            roomBuilder = roomBuilder ?? GetComponent<ProceduralRoomBuilder>() ?? gameObject.AddComponent<ProceduralRoomBuilder>();

            Transform poolParent = new GameObject("SpawnIndicatorPool").transform;
            poolParent.SetParent(transform, false);
            _spawner = new RoomEncounterSpawner(poolParent);
            _spawner.AliveCountChanged += _ => NotifyStateChanged();
            _spawner.EncounterCleared += OnEncounterCleared;
        }

        private void Start()
        {
            if (stageDefinition == null)
            {
                Debug.LogError("[CircuitRunController] StageDefinition is not assigned.");
                return;
            }

            int seed = useRandomSeed ? Environment.TickCount ^ UnityEngine.Random.Range(1, int.MaxValue) : fixedSeed;
            StartRun(seed);
        }

        private void OnDestroy()
        {
            UnsubscribeCurrentRoomDoors();
            _spawner?.Reset();
        }

        public void StartRun(int seed)
        {
            PlayerControlGate.Reset();
            _runState = new CircuitRunState(stageDefinition.NormalRoomCount, seed);
            int poolCount = stageDefinition.RoomPrefabs != null ? stageDefinition.RoomPrefabs.Length : 0;
            _roomPoolSelector = new RoomPoolSelector(poolCount, seed);
            _scrapWallet.Reset();
            _spawnedRepairStationsInRun = 0;
            _isBossDefeated = false;
            _isKeyCollected = false;
            LoadCurrentRoom();
        }

        private void LoadCurrentRoom()
        {
            if (_spawnRoutine != null)
            {
                StopCoroutine(_spawnRoutine);
                _spawnRoutine = null;
            }

            UnsubscribeCurrentRoomDoors();
            _spawner.Reset();
            _activeExtraction = null;
            _isRoomCleared = false;
            _optionA = CircuitBusType.None;
            _optionB = CircuitBusType.None;

            int roomSeed = _runState.GetRoomSeed(_runState.CurrentRoomIndex);
            RoomShell selectedRoomPrefab = SelectRoomPrefab(_runState.IsBossRoom);
            CircuitBusProfile activeProfile = CircuitBusInfo.GetProfile(_runState.CurrentBus);

            bool spawnRepairStation = RoomRewardPlanner.ShouldSpawnRepairStation(
                _runState.IsBossRoom,
                _runState.CurrentRoomIndex,
                activeProfile.SpawnsRepairStation,
                _runState.IsOverloaded,
                _spawnedRepairStationsInRun,
                stageDefinition.MaxRepairStationsPerRun,
                stageDefinition.WorkshopRepairChance,
                roomSeed);

            _currentRoom = roomBuilder.BuildRoom(
                stageDefinition,
                selectedRoomPrefab,
                roomSeed,
                _runState.CurrentBus,
                _runState.IsOverloaded,
                _runState.IsBossRoom,
                _runState.IsFinalNormalRoom,
                spawnRepairStation);

            if (_currentRoom == null) return;

            if (_currentRoom.RepairStation != null)
            {
                _spawnedRepairStationsInRun++;
            }

            BindRoomDoors(_currentRoom.Shell);
            WarpPlayerToEntry(_currentRoom.Shell);
            NotifyStateChanged();

            _spawnRoutine = StartCoroutine(_runState.IsBossRoom
                ? _spawner.SpawnBoss(stageDefinition, _currentRoom)
                : _spawner.SpawnNormalRoom(stageDefinition, _currentRoom, _runState, roomSeed));
        }

        private RoomShell SelectRoomPrefab(bool isBossRoom)
        {
            if (isBossRoom)
            {
                return stageDefinition.BossRoomPrefab;
            }

            RoomShell[] pool = stageDefinition.RoomPrefabs;
            if (pool == null || pool.Length == 0)
            {
                return stageDefinition.BossRoomPrefab;
            }

            for (int attempts = 0; attempts < pool.Length; attempts++)
            {
                int index = _roomPoolSelector.DrawNextIndex();
                if (index >= 0 && index < pool.Length && pool[index] != null)
                {
                    return pool[index];
                }
            }

            return stageDefinition.BossRoomPrefab;
        }

        private void OnEncounterCleared()
        {
            if (_isRoomCleared) return;
            _isRoomCleared = true;
            DisableRoomHazards();

            if (_runState.IsBossRoom)
            {
                HandleBossDefeated();
                return;
            }

            HandleNormalRoomCleared();
        }

        private void HandleNormalRoomCleared()
        {
            SpawnNormalRoomReward();
            _currentRoom.Shell.SetRoutingPanelActive(true);
            UnlockNextRoomDoors();
            NotifyStateChanged();
        }

        private void SpawnNormalRoomReward()
        {
            StageEnemyEntry[] enemyPool = stageDefinition.EnemyPool;
            var eligibleEnemyIndices = new List<int>();
            IReadOnlyList<int> spawnedIndices = _spawner.SpawnedEnemyPoolIndices;

            if (enemyPool != null && spawnedIndices != null)
            {
                for (int i = 0; i < spawnedIndices.Count; i++)
                {
                    int poolIndex = spawnedIndices[i];
                    if (poolIndex >= 0 && poolIndex < enemyPool.Length && enemyPool[poolIndex].modulePickupPrefab != null)
                    {
                        eligibleEnemyIndices.Add(poolIndex);
                    }
                }
            }

            int roomSeed = _runState.GetRoomSeed(_runState.CurrentRoomIndex);
            RoomRewardDecision decision = RoomRewardPlanner.PlanNormalRoomReward(
                eligibleEnemyIndices,
                stageDefinition.ModuleRewardChance,
                stageDefinition.MinScrapReward,
                stageDefinition.MaxScrapReward,
                _runState.IsOverloaded,
                roomSeed);

            Vector3 rewardPos = _currentRoom.Shell.GetRewardPosition(0.75f);
            if (decision.Kind == RoomRewardKind.Module &&
                enemyPool != null &&
                decision.EnemyPoolIndex >= 0 &&
                decision.EnemyPoolIndex < enemyPool.Length)
            {
                GameObject modulePrefab = enemyPool[decision.EnemyPoolIndex].modulePickupPrefab;
                if (modulePrefab != null)
                {
                    Instantiate(modulePrefab, rewardPos, Quaternion.identity, _currentRoom.Shell.DynamicContentRoot);
                    return;
                }
            }

            if (decision.Kind == RoomRewardKind.Scrap && stageDefinition.ScrapPickupPrefab != null)
            {
                ScrapPickup pickup = Instantiate(
                    stageDefinition.ScrapPickupPrefab,
                    _currentRoom.Shell.GetRewardPosition(0f),
                    Quaternion.identity,
                    _currentRoom.Shell.DynamicContentRoot);
                pickup.Configure(decision.ScrapAmount);
                pickup.Collected += OnScrapCollected;
            }
        }

        private void OnScrapCollected(int amount)
        {
            _scrapWallet.Add(amount);
            NotifyStateChanged();
        }

        private void UnlockNextRoomDoors()
        {
            if (_runState.IsFinalNormalRoom)
            {
                _currentRoom.Shell.ExitDoorA?.UnlockForBoss();
                return;
            }

            _runState.GetRouteOptions(_runState.CurrentRoomIndex, out _optionA, out _optionB);
            bool aOverloads = _optionA == _runState.CurrentBus && _runState.CurrentBus != CircuitBusType.None;
            bool bOverloads = _optionB == _runState.CurrentBus && _runState.CurrentBus != CircuitBusType.None;
            _currentRoom.Shell.ExitDoorA?.UnlockForBus(_optionA, aOverloads);
            _currentRoom.Shell.ExitDoorB?.UnlockForBus(_optionB, bOverloads);
        }

        private void HandleBossDefeated()
        {
            _isBossDefeated = true;
            SpawnBossKeyAndExtraction();
            NotifyStateChanged();
        }

        private void SpawnBossKeyAndExtraction()
        {
            Vector3 keyPos = _currentRoom.Shell.GetRewardPosition(0.8f);
            if (stageDefinition.BossKeyPickupPrefab != null)
            {
                BossKeyPickup key = Instantiate(stageDefinition.BossKeyPickupPrefab, keyPos, Quaternion.identity, _currentRoom.Shell.DynamicContentRoot);
                key.Configure(stageDefinition.BossRewardKeyId, stageDefinition.StageId);
                key.Collected += OnBossKeyCollected;
            }
            else
            {
                StageProgressStore.Shared.GrantKey(stageDefinition.BossRewardKeyId);
                StageProgressStore.Shared.MarkStageCompleted(stageDefinition.StageId);
                StageProgressStore.SaveShared();
                _isKeyCollected = true;
            }

            if (stageDefinition.ExtractionPadPrefab != null)
            {
                Vector3 padPos = _currentRoom.Shell.GetExtractionPosition(0f);
                _activeExtraction = Instantiate(stageDefinition.ExtractionPadPrefab, padPos, Quaternion.identity, _currentRoom.Shell.DynamicContentRoot);
                _activeExtraction.Configure(stageDefinition.HubSceneName, _isKeyCollected);
            }
        }

        private void OnBossKeyCollected(string keyId)
        {
            _isKeyCollected = true;
            _activeExtraction?.SetReady(true);
            NotifyStateChanged();
        }

        private void OnExitDoorEntered(CircuitExitDoor door, CircuitBusType busType, bool isBossDoor)
        {
            if (!_isRoomCleared || _isTransitioningRoom) return;

            if (_transitionRoutine != null)
            {
                StopCoroutine(_transitionRoutine);
            }

            _transitionRoutine = StartCoroutine(TransitionToNextRoom(busType, isBossDoor));
        }

        private IEnumerator TransitionToNextRoom(CircuitBusType busType, bool isBossDoor)
        {
            _isTransitioningRoom = true;
            PlayerControlGate.PushLock();

            yield return AnimateFade(0f, 1f, 0.18f);

            bool advanced = isBossDoor ? _runState.EnterBossRoom() : _runState.AdvanceToNextRoom(busType);
            if (advanced)
            {
                LoadCurrentRoom();
            }

            PlayerControlGate.PopLock();
            yield return AnimateFade(1f, 0f, 0.25f);

            _isTransitioningRoom = false;
            _transitionRoutine = null;
        }

        private IEnumerator AnimateFade(float from, float to, float duration)
        {
            float elapsed = 0f;
            float safeDuration = Mathf.Max(0.01f, duration);
            TransitionFadeChanged?.Invoke(from);

            while (elapsed < safeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / safeDuration));
                TransitionFadeChanged?.Invoke(Mathf.Lerp(from, to, t));
                yield return null;
            }

            TransitionFadeChanged?.Invoke(to);
        }

        private void BindRoomDoors(RoomShell shell)
        {
            BindDoor(shell.ExitDoorA);
            BindDoor(shell.ExitDoorB);
        }

        private void BindDoor(CircuitExitDoor door)
        {
            if (door == null) return;
            door.SetLocked();
            door.Entered += OnExitDoorEntered;
        }

        private void UnsubscribeCurrentRoomDoors()
        {
            if (_currentRoom?.Shell == null) return;
            if (_currentRoom.Shell.ExitDoorA != null) _currentRoom.Shell.ExitDoorA.Entered -= OnExitDoorEntered;
            if (_currentRoom.Shell.ExitDoorB != null) _currentRoom.Shell.ExitDoorB.Entered -= OnExitDoorEntered;
        }

        private void DisableRoomHazards()
        {
            if (_currentRoom == null) return;
            for (int i = 0; i < _currentRoom.Hazards.Count; i++)
            {
                _currentRoom.Hazards[i]?.SetHazardActive(false);
            }
        }

        private static void WarpPlayerToEntry(RoomShell shell)
        {
            Transform player = PlayerLocator.Transform;
            if (player == null) return;

            Vector3 targetPos = shell.GetEntryPosition(player.position.y);
            CharacterController controller = player.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false;
            player.SetPositionAndRotation(targetPos, Quaternion.identity);
            if (controller != null) controller.enabled = true;
        }

        private void NotifyStateChanged()
        {
            if (_runState == null) return;

            StateChanged?.Invoke(new CircuitRunSnapshot
            {
                StageDisplayName = stageDefinition.DisplayName,
                CurrentRoomIndex = _runState.CurrentRoomIndex,
                NormalRoomCount = _runState.NormalRoomCount,
                IsBossRoom = _runState.IsBossRoom,
                IsRoomCleared = _isRoomCleared,
                IsBossDefeated = _isBossDefeated,
                IsKeyCollected = _isKeyCollected,
                ActiveBus = _runState.CurrentBus,
                IsOverloaded = _runState.IsOverloaded,
                OptionA = _optionA,
                OptionB = _optionB,
                OptionAOverloads = _optionA == _runState.CurrentBus && _runState.CurrentBus != CircuitBusType.None,
                OptionBOverloads = _optionB == _runState.CurrentBus && _runState.CurrentBus != CircuitBusType.None,
                RemainingEnemies = _spawner.AliveCount,
                ScrapBalance = _scrapWallet.Balance,
                RoutedHistory = _runState.RoutedHistory
            });
        }
    }
}
