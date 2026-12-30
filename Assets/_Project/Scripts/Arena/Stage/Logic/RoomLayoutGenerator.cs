using System.Collections.Generic;
using UnityEngine;

namespace ScrapCircuit.Arena
{
    public enum RoomCellState
    {
        Empty = 0,
        Reserved = 1,
        Obstacle = 2
    }

    public readonly struct ObstacleSpec
    {
        public readonly int PoolIndex;
        public readonly Vector2Int Footprint;
        public readonly float Weight;
        public readonly int MaxPerRoom;

        public ObstacleSpec(int poolIndex, Vector2Int footprint, float weight, int maxPerRoom = 0)
        {
            PoolIndex = poolIndex;
            Footprint = new Vector2Int(Mathf.Max(1, footprint.x), Mathf.Max(1, footprint.y));
            Weight = Mathf.Max(0.01f, weight);
            MaxPerRoom = Mathf.Max(0, maxPerRoom);
        }
    }

    public readonly struct PlacedObstacle
    {
        public readonly int PoolIndex;
        public readonly Vector2Int Origin;
        public readonly Vector2Int Footprint;

        public PlacedObstacle(int poolIndex, Vector2Int origin, Vector2Int footprint)
        {
            PoolIndex = poolIndex;
            Origin = origin;
            Footprint = footprint;
        }
    }

    public struct RoomLayoutRequest
    {
        public int Width;
        public int Height;
        public int Seed;
        public Vector2Int[] Anchors;
        public int AnchorClearance;
        public ObstacleSpec[] Obstacles;
        public int MinObstacles;
        public int MaxObstacles;
        public float MaxObstacleCoverage;
        public int ObstaclePadding;
        public int SpawnCount;
        public int MinSpawnDistanceFromEntry;
        public int HazardCount;
    }

    public sealed class RoomLayout
    {
        private readonly RoomCellState[,] _cells;
        private readonly List<PlacedObstacle> _obstacles = new List<PlacedObstacle>();
        private readonly List<Vector2Int> _spawnCells = new List<Vector2Int>();
        private readonly List<Vector2Int> _hazardCells = new List<Vector2Int>();

        public RoomLayout(int width, int height, int seed)
        {
            Width = Mathf.Max(1, width);
            Height = Mathf.Max(1, height);
            Seed = seed;
            _cells = new RoomCellState[Width, Height];
        }

        public int Width { get; }
        public int Height { get; }
        public int Seed { get; }
        public IReadOnlyList<PlacedObstacle> Obstacles => _obstacles;
        public IReadOnlyList<Vector2Int> SpawnCells => _spawnCells;
        public IReadOnlyList<Vector2Int> HazardCells => _hazardCells;

        public int ObstacleCellCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _obstacles.Count; i++)
                {
                    count += _obstacles[i].Footprint.x * _obstacles[i].Footprint.y;
                }

                return count;
            }
        }

        public bool IsInBounds(int x, int y)
        {
            return x >= 0 && y >= 0 && x < Width && y < Height;
        }

        public RoomCellState GetCell(int x, int y)
        {
            return IsInBounds(x, y) ? _cells[x, y] : RoomCellState.Obstacle;
        }

        public bool IsWalkable(int x, int y)
        {
            return IsInBounds(x, y) && _cells[x, y] != RoomCellState.Obstacle;
        }

        public void SetCell(int x, int y, RoomCellState state)
        {
            if (IsInBounds(x, y))
            {
                _cells[x, y] = state;
            }
        }

        internal void AddObstacle(PlacedObstacle obstacle) => _obstacles.Add(obstacle);
        internal void AddSpawnCell(Vector2Int cell) => _spawnCells.Add(cell);
        internal void AddHazardCell(Vector2Int cell) => _hazardCells.Add(cell);
    }

    public static class RoomLayoutGenerator
    {
        private static readonly Vector2Int[] CardinalDirections =
        {
            new Vector2Int(1, 0),
            new Vector2Int(-1, 0),
            new Vector2Int(0, 1),
            new Vector2Int(0, -1)
        };

        public static RoomLayout Generate(in RoomLayoutRequest request)
        {
            var layout = new RoomLayout(request.Width, request.Height, request.Seed);
            var rng = new System.Random(request.Seed);
            Vector2Int[] anchors = request.Anchors ?? System.Array.Empty<Vector2Int>();

            ReserveAnchors(layout, anchors, Mathf.Max(0, request.AnchorClearance));

            int minObstacles = Mathf.Max(0, request.MinObstacles);
            int maxObstacles = Mathf.Max(minObstacles, request.MaxObstacles);
            int target = rng.Next(minObstacles, maxObstacles + 1);
            float coverage = request.MaxObstacleCoverage > 0f ? request.MaxObstacleCoverage : 0.2f;
            int maxObstacleCells = Mathf.FloorToInt(layout.Width * layout.Height * Mathf.Clamp01(coverage));

            if (request.Obstacles != null && request.Obstacles.Length > 0 && target > 0)
            {
                PlaceObstacles(layout, rng, anchors, request.Obstacles, target, maxObstacleCells, Mathf.Max(0, request.ObstaclePadding));
            }

            bool[,] reachable = anchors.Length > 0 && layout.IsWalkable(anchors[0].x, anchors[0].y)
                ? ComputeReachableMask(layout, anchors[0])
                : null;
            Vector2Int entry = anchors.Length > 0 ? anchors[0] : new Vector2Int(-1000, -1000);

            List<Vector2Int> freeCells = CollectFreeCells(layout, reachable, entry, Mathf.Max(0, request.MinSpawnDistanceFromEntry));
            Shuffle(freeCells, rng);

            int hazardCount = Mathf.Min(Mathf.Max(0, request.HazardCount), freeCells.Count / 3);
            for (int i = 0; i < hazardCount; i++)
            {
                layout.AddHazardCell(freeCells[i]);
            }

            int spawnCount = Mathf.Min(Mathf.Max(0, request.SpawnCount), freeCells.Count - hazardCount);
            for (int i = 0; i < spawnCount; i++)
            {
                layout.AddSpawnCell(freeCells[hazardCount + i]);
            }

            return layout;
        }

        public static bool AreAnchorsConnected(RoomLayout layout, IReadOnlyList<Vector2Int> anchors)
        {
            if (layout == null || anchors == null || anchors.Count == 0)
            {
                return true;
            }

            Vector2Int start = anchors[0];
            if (!layout.IsWalkable(start.x, start.y))
            {
                return false;
            }

            bool[,] reachable = ComputeReachableMask(layout, start);
            for (int i = 0; i < anchors.Count; i++)
            {
                Vector2Int anchor = anchors[i];
                if (!layout.IsInBounds(anchor.x, anchor.y) || !reachable[anchor.x, anchor.y])
                {
                    return false;
                }
            }

            return true;
        }

        public static bool IsCellReachableFrom(RoomLayout layout, Vector2Int from, Vector2Int to)
        {
            if (layout == null || !layout.IsWalkable(from.x, from.y) || !layout.IsWalkable(to.x, to.y))
            {
                return false;
            }

            return ComputeReachableMask(layout, from)[to.x, to.y];
        }

        private static void ReserveAnchors(RoomLayout layout, Vector2Int[] anchors, int clearance)
        {
            for (int i = 0; i < anchors.Length; i++)
            {
                for (int dx = -clearance; dx <= clearance; dx++)
                {
                    for (int dy = -clearance; dy <= clearance; dy++)
                    {
                        layout.SetCell(anchors[i].x + dx, anchors[i].y + dy, RoomCellState.Reserved);
                    }
                }
            }
        }

        private static void PlaceObstacles(
            RoomLayout layout,
            System.Random rng,
            Vector2Int[] anchors,
            ObstacleSpec[] specs,
            int target,
            int maxObstacleCells,
            int padding)
        {
            var usedCounts = new int[specs.Length];
            int attempts = Mathf.Max(target * 20, 40);
            int placedCells = 0;

            for (int attempt = 0; attempt < attempts && layout.Obstacles.Count < target; attempt++)
            {
                int specIndex = PickWeighted(rng, specs, usedCounts);
                if (specIndex < 0)
                {
                    return;
                }

                ObstacleSpec spec = specs[specIndex];
                int cellCost = spec.Footprint.x * spec.Footprint.y;
                if (placedCells + cellCost > maxObstacleCells)
                {
                    continue;
                }

                int minCoord = padding;
                int maxX = layout.Width - spec.Footprint.x - padding;
                int maxY = layout.Height - spec.Footprint.y - padding;
                if (maxX < minCoord || maxY < minCoord)
                {
                    continue;
                }

                var origin = new Vector2Int(rng.Next(minCoord, maxX + 1), rng.Next(minCoord, maxY + 1));
                if (!CanFit(layout, origin, spec.Footprint, padding))
                {
                    continue;
                }

                Fill(layout, origin, spec.Footprint, RoomCellState.Obstacle);
                if (AreAnchorsConnected(layout, anchors))
                {
                    layout.AddObstacle(new PlacedObstacle(spec.PoolIndex, origin, spec.Footprint));
                    usedCounts[specIndex]++;
                    placedCells += cellCost;
                }
                else
                {
                    Fill(layout, origin, spec.Footprint, RoomCellState.Empty);
                }
            }
        }

        private static int PickWeighted(System.Random rng, ObstacleSpec[] specs, int[] usedCounts)
        {
            double total = 0d;
            for (int i = 0; i < specs.Length; i++)
            {
                if (IsAvailable(specs[i], usedCounts[i]))
                {
                    total += specs[i].Weight;
                }
            }

            if (total <= 0d)
            {
                return -1;
            }

            double roll = rng.NextDouble() * total;
            double accumulated = 0d;
            int lastAvailable = -1;
            for (int i = 0; i < specs.Length; i++)
            {
                if (!IsAvailable(specs[i], usedCounts[i]))
                {
                    continue;
                }

                lastAvailable = i;
                accumulated += specs[i].Weight;
                if (roll <= accumulated)
                {
                    return i;
                }
            }

            return lastAvailable;
        }

        private static bool IsAvailable(ObstacleSpec spec, int used)
        {
            return spec.MaxPerRoom <= 0 || used < spec.MaxPerRoom;
        }

        private static bool CanFit(RoomLayout layout, Vector2Int origin, Vector2Int footprint, int padding)
        {
            for (int dx = 0; dx < footprint.x; dx++)
            {
                for (int dy = 0; dy < footprint.y; dy++)
                {
                    if (layout.GetCell(origin.x + dx, origin.y + dy) != RoomCellState.Empty)
                    {
                        return false;
                    }
                }
            }

            if (padding <= 0)
            {
                return true;
            }

            for (int dx = -padding; dx < footprint.x + padding; dx++)
            {
                for (int dy = -padding; dy < footprint.y + padding; dy++)
                {
                    int cx = origin.x + dx;
                    int cy = origin.y + dy;
                    if (!layout.IsInBounds(cx, cy) || layout.GetCell(cx, cy) == RoomCellState.Obstacle)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static void Fill(RoomLayout layout, Vector2Int origin, Vector2Int footprint, RoomCellState state)
        {
            for (int dx = 0; dx < footprint.x; dx++)
            {
                for (int dy = 0; dy < footprint.y; dy++)
                {
                    layout.SetCell(origin.x + dx, origin.y + dy, state);
                }
            }
        }

        private static List<Vector2Int> CollectFreeCells(RoomLayout layout, bool[,] reachable, Vector2Int entry, int minDistance)
        {
            var cells = new List<Vector2Int>();
            for (int x = 0; x < layout.Width; x++)
            {
                for (int y = 0; y < layout.Height; y++)
                {
                    if (layout.GetCell(x, y) != RoomCellState.Empty)
                    {
                        continue;
                    }

                    if (reachable != null && !reachable[x, y])
                    {
                        continue;
                    }

                    if (Mathf.Abs(x - entry.x) + Mathf.Abs(y - entry.y) < minDistance)
                    {
                        continue;
                    }

                    cells.Add(new Vector2Int(x, y));
                }
            }

            return cells;
        }

        private static void Shuffle(List<Vector2Int> cells, System.Random rng)
        {
            for (int i = cells.Count - 1; i > 0; i--)
            {
                int swap = rng.Next(0, i + 1);
                (cells[i], cells[swap]) = (cells[swap], cells[i]);
            }
        }

        private static bool[,] ComputeReachableMask(RoomLayout layout, Vector2Int start)
        {
            var visited = new bool[layout.Width, layout.Height];
            var queue = new Queue<Vector2Int>();
            visited[start.x, start.y] = true;
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();
                for (int i = 0; i < CardinalDirections.Length; i++)
                {
                    int nx = current.x + CardinalDirections[i].x;
                    int ny = current.y + CardinalDirections[i].y;
                    if (!layout.IsWalkable(nx, ny) || visited[nx, ny])
                    {
                        continue;
                    }

                    visited[nx, ny] = true;
                    queue.Enqueue(new Vector2Int(nx, ny));
                }
            }

            return visited;
        }
    }
}
