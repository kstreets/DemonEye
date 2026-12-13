using System;
using System.Collections.Generic;
using StagPoint.Collections;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEditor;
using UnityEngine;
using UnityEngine.Assertions;
using Random = UnityEngine.Random;

public class CoolerGrid : MonoBehaviour {

    [Serializable]
    public class PrecomputedCellData {
        public Vector2 position;
        public bool traversable;
    }

    [HideInInspector] public List<PrecomputedCellData> precomputedCells;

    public int width = 100;
    public int height = 100;
    public float cellSize = 0.1f;

    // Approximate ratio between straight diagonal 
    const int dijkstraOrthogonalDist = 7;
    const int dijkstraDiagonalDist = 10;
    List<GridCell> spawnCells = new(30);
    
    // The spawn cells only get regathered when one of these changes, so spawning a batch in one frame reuses them
    int lastSpawnCellUpdateFrame = -1;
    int lastSpawnCellPlayerIndex = -1;
    int lastSpawnCellInnerRadius = -1;
    int lastSpawnCellOuterRadius = -1;

    // Occupied positions sorted into square buckets as wide as the search radius, so counting the positions near a cell
    // only needs to check the 3x3 buckets around it. Positions in bucket b are bucketedPositions[bucketStarts[b]..bucketStarts[b + 1]]
    Vector2 bucketOrigin;
    float bucketSize;
    int bucketsPerSide;
    int[] bucketStarts = Array.Empty<int>();
    int[] bucketsNextOpenPosIndex = Array.Empty<int>();
    Vector2[] bucketedPositions = Array.Empty<Vector2>();
    Vector2 gridGameObjectPosition;
    Vector2 predictedPlayerPos;
    int lastReachableSourceIndex;
    JobHandle? flowFieldJobHandle;

    // Job inputs that are either fully static (positions) or only change when an obstacle
    // moves (traversables), so they are built once instead of every schedule.
    NativeArray<bool> nativeTraversables;
    NativeArray<Vector2> nativePositions;
    bool traversablesDirty;

    struct FlowFieldBuffers {
        public NativeArray<int> distances;
        public NativeArray<Vector2> results;
    }

    readonly FlowFieldBuffers[] buffers = new FlowFieldBuffers[2];
    int readBufferIndex;
    bool flowFieldReady;

    struct GridCell {
        public Vector2 position;
        public bool traversable;

        // These values get updated during runtime
        public float spawnWeight;
        public bool isObstacleObstructed;
    }
    
    // Much faster to read/write because of memory locality
    GridCell[] gridCells;

    public void Init(Vector2 startingPlayerPos) {
        predictedPlayerPos = startingPlayerPos;
        lastReachableSourceIndex = -1;
        gridGameObjectPosition = transform.position;

        int cellCount = precomputedCells.Count;
        nativeTraversables = new(cellCount, Allocator.Persistent);
        nativePositions = new(cellCount, Allocator.Persistent);
        
        for (int i = 0; i < buffers.Length; i++) {
            buffers[i] = new() {
                distances = new(cellCount, Allocator.Persistent),
                results = new(cellCount, Allocator.Persistent),
            };
        }
        readBufferIndex = 0;
        flowFieldReady = false;

        gridCells = new GridCell[cellCount];
        for (int i = 0; i < cellCount; i++) {
            PrecomputedCellData precomputedCellData = precomputedCells[i];
            gridCells[i] = new() {
                position = precomputedCellData.position,
                traversable = precomputedCellData.traversable,
            };

            // Static for the lifetime of the grid
            nativePositions[i] = precomputedCellData.position;
            nativeTraversables[i] = precomputedCellData.traversable;
        }

        traversablesDirty = false;
    }

    public void Deinit() {
        flowFieldJobHandle?.Complete();
        flowFieldJobHandle = null;

        for (int i = 0; i < buffers.Length; i++) {
            if (buffers[i].distances.IsCreated) buffers[i].distances.Dispose();
            if (buffers[i].results.IsCreated) buffers[i].results.Dispose();
        }
        if (nativeTraversables.IsCreated) nativeTraversables.Dispose();
        if (nativePositions.IsCreated) nativePositions.Dispose();
    }

    public void AddObstacle(Vector2 position, int cellRadius) {
        for (int y = -cellRadius; y <= cellRadius; y++) {
            for (int x = -cellRadius; x <= cellRadius; x++) {
                Vector2 offset = new Vector2(x, y) * cellSize;

                int index = GetCellIndexAtPosition(position + offset);
                if (index < 0 || index >= gridCells.Length) continue;
                
                ref bool obstructed = ref gridCells[index].isObstacleObstructed;
                obstructed = true;
            }
        }

        traversablesDirty = true;
    }

    public void ClearObstacle(Vector2 position, int cellRadius) {
        for (int y = -cellRadius; y <= cellRadius; y++) {
            for (int x = -cellRadius; x <= cellRadius; x++) {
                Vector2 offset = new Vector2(x, y) * cellSize;
                
                int index = GetCellIndexAtPosition(position + offset);
                if (index < 0 || index >= gridCells.Length) continue;
                
                ref bool obstructed = ref gridCells[index].isObstacleObstructed;
                obstructed = false;
            }
        }

        traversablesDirty = true;
    }

    public void FeedPlayerVelocity(Vector2 playerPos, Vector2 playerVelocity) {
        const float lookAheadDist = 0.65f;
        const float lookAheadSpeed = 2.5f;
        predictedPlayerPos = Vector2.MoveTowards(predictedPlayerPos, playerPos + playerVelocity * lookAheadDist, Time.deltaTime * lookAheadSpeed);
    }

    public Vector3 GetSpawnPosition(Vector2 playerPosition, int innerCellRadius, int outerCellRadius, bool predictPlayerPos, List<Vector2> occupiedPositions) {
        if (!TryGetCellAtPosition(playerPosition, out GridCell playerCell, out int playerIndex)) {
            return Vector2.zero;
        }

        UpdateDataForSpawnCells(playerCell, playerIndex, innerCellRadius, outerCellRadius, predictPlayerPos, occupiedPositions);

        // Only happens when no cell in the ring is walkable, so just spawn at the ring's distance in a random direction
        if (spawnCells.Count <= 0) {
            Vector2 randomDir = Random.insideUnitCircle.normalized;
            return playerCell.position + randomDir * (outerCellRadius * cellSize);
        }

        spawnCells.Sort(static (x, y) => y.spawnWeight.CompareTo(x.spawnWeight)); // Sort in descending order 
        
        int maxIndex = Mathf.RoundToInt(spawnCells.Count * 0.2f);
        if (maxIndex > 0 && maxIndex < spawnCells.Count) {
            return spawnCells[Random.Range(0, maxIndex)].position; 
        }
        
        Vector2 slightRandomOffset = Random.insideUnitCircle * (cellSize * Random.Range(0f, 0.9f));
        return spawnCells[0].position + slightRandomOffset;
    }
    
    public void ScheduleFlowFieldCalculation(Vector2 sourcePosition) {
        UpdateFlowFieldFromPreviousJob();
        if (flowFieldJobHandle.HasValue) return;

        // Positions are static and results are fully overwritten by the job, so the only
        // per-schedule input work is refreshing traversability after an obstacle changed.
        if (traversablesDirty) {
            for (int i = 0; i < gridCells.Length; i++) {
                nativeTraversables[i] = gridCells[i].isObstacleObstructed ? false : gridCells[i].traversable;
            }
            traversablesDirty = false;
        }

        // Off the walkable grid nothing can path to the source, so keep using the last cell that was walkable
        int sourceIndex = GetCellIndexAtPosition(sourcePosition);
        if (!gridCells.IndexInRange(sourceIndex) || !nativeTraversables[sourceIndex]) {
            sourceIndex = lastReachableSourceIndex;
        }
        if (sourceIndex == -1) return;
        lastReachableSourceIndex = sourceIndex;

        int writeBufferIndex = 1 - readBufferIndex;
        FlowFieldBuffers write = buffers[writeBufferIndex];

        DijkstraJob dijkstraJob = new() {
            distances = write.distances,
            traversable = nativeTraversables,
            gridWidth = width,
            gridHeight = height,
            startingIndex = sourceIndex,
        };

        FlowFieldJob flowFieldJob = new() {
            sourceIndex = sourceIndex,
            distances = write.distances,
            traversables = nativeTraversables,
            positions = nativePositions,
            results = write.results,
            gridWidth = width,
            gridHeight = height,
        };

        JobHandle dijkstraJobHandle = dijkstraJob.Schedule();
        flowFieldJobHandle = flowFieldJob.Schedule(gridCells.Length, 128, dijkstraJobHandle);
    }

    public void UpdateFlowFieldFromPreviousJob(bool forceComplete = false) {
        bool jobExists = flowFieldJobHandle.HasValue;
        if (!jobExists) return;

        bool jobHasntFinishedYet = !flowFieldJobHandle.Value.IsCompleted;
        if (jobHasntFinishedYet && !forceComplete) return;

        flowFieldJobHandle.Value.Complete();
        flowFieldJobHandle = null;

        // The buffer the job just finished writing becomes the one readers see. Nothing is
        // copied out of it - GetFlowFieldDirection and the spawn logic index straight in.
        readBufferIndex = 1 - readBufferIndex;
        flowFieldReady = true;
    }

    public Vector2 GetFlowFieldDirection(Vector2 position) {
        if (!flowFieldReady) return Vector2.zero;
        if (TryGetCellAtPosition(position, out _, out int index)) {
            return buffers[readBufferIndex].results[index];
        }
        return Vector2.zero;
    }

    public Vector2 GetCellPosition(Vector2 position) {
        if (TryGetCellAtPosition(position, out GridCell cell, out _)) {
            return cell.position;
        }
        return Vector2.zero;
    }

    public bool IsWalkable(Vector2 position) {
        if (gridCells == null) {
            return true;
        }

        Vector2 posInGridSpace = position - gridGameObjectPosition;
        int x = Mathf.FloorToInt(posInGridSpace.x / cellSize);
        int y = Mathf.FloorToInt(posInGridSpace.y / cellSize);
        if (x < 0 || x >= width || y < 0 || y >= height) {
            return false;
        }

        int index = y * width + x;
        if (!gridCells.IndexInRange(index)) {
            return false;
        }
        
        GridCell cell = gridCells[index];
        return cell.traversable && !cell.isObstacleObstructed;
    }
    
    // Returns true if the line, thickened by radius on each side, touches an unwalkable cell
    public bool LineCast(Vector2 start, Vector2 end, float radius) {
        bool foundStart = TryGetCellAtPosition(start, out _, out _);
        bool foundEnd = TryGetCellAtPosition(end, out _, out _);
        if (!foundStart || !foundEnd) {
            return true;
        }

        float length = Vector2.Distance(start, end);
        if (length < 1e-5f) {
            return !IsWalkable(start);
        }

        // Sample every half cell, both along the line and across its width, so no cell gets skipped
        float spacing = cellSize * 0.5f;
        int steps = Mathf.CeilToInt(length / spacing);
        int sideSteps = Mathf.CeilToInt(radius / spacing);

        Vector2 dir = (end - start) / length;
        Vector2 side = new(-dir.y, dir.x);

        for (int i = 0; i <= steps; i++) {
            Vector2 point = Vector2.Lerp(start, end, i / (float)steps);

            for (int s = -sideSteps; s <= sideSteps; s++) {
                float sideOffset = sideSteps == 0 ? 0f : radius * s / sideSteps;
                if (!IsWalkable(point + side * sideOffset)) {
                    return true;
                }
            }
        }

        return false;
    }

    bool TryGetCellAtPosition(Vector2 position, out GridCell cell, out int index) {
        Vector2 posInGridSpace = position - gridGameObjectPosition;

        int x = Mathf.FloorToInt(posInGridSpace.x / cellSize);
        int y = Mathf.FloorToInt(posInGridSpace.y / cellSize);

        index = y * width + x;
        if (gridCells.IndexInRange(index)) {
            cell = gridCells[index];
            return true;
        }

        cell = new();
        index = -1;
        return false;
    }

    int GetCellIndexAtPosition(Vector2 position) {
        Vector2 posInGridSpace = position - gridGameObjectPosition;
        int x = Mathf.FloorToInt(posInGridSpace.x / cellSize);
        int y = Mathf.FloorToInt(posInGridSpace.y / cellSize);
        return y * width + x;
    }

    void UpdateDataForSpawnCells(GridCell playerCell, int playerIndex, int innerRadius, int outerRadius, bool predictPlayerPos, List<Vector2> occupiedPositions) {
        Assert.IsTrue(innerRadius != outerRadius, $"{nameof(innerRadius)} cannot equal {nameof(outerRadius)}");

        bool sameRingAsLastCall = Time.frameCount == lastSpawnCellUpdateFrame && playerIndex == lastSpawnCellPlayerIndex &&
                                  innerRadius == lastSpawnCellInnerRadius && outerRadius == lastSpawnCellOuterRadius;
        if (!sameRingAsLastCall) {
            lastSpawnCellUpdateFrame = Time.frameCount;
            lastSpawnCellPlayerIndex = playerIndex;
            lastSpawnCellInnerRadius = innerRadius;
            lastSpawnCellOuterRadius = outerRadius;

            GatherSpawnCells(playerCell, innerRadius, outerRadius, useFlowFieldDist: true);

            // Flow field distances are measured from the predicted player position, not the player, so when that's far
            // away (running, teleporting, other side of a wall) every cell in the ring can get filtered out
            if (spawnCells.Count <= 0) {
                GatherSpawnCells(playerCell, innerRadius, outerRadius, useFlowFieldDist: false);
            }
        }
        
        // Assign weights for each spawn cell on every call to account for enemies that spawned earlier this frame
        {
            float occupiedTestRadius = cellSize * 10f;
            // Covers every spawn cell plus the test radius around it, so no position that could be counted gets left out
            float bucketHalfExtent = (outerRadius + 1) * cellSize + occupiedTestRadius;
            BuildPositionBuckets(playerCell.position, bucketHalfExtent, occupiedTestRadius, occupiedPositions);

            float distFromCellToPredictedPlayerPos = Vector2.Distance(predictedPlayerPos, playerCell.position);
            Vector2 dirToPredictedPos = (predictedPlayerPos - playerCell.position).normalized;
            
            const float minDistToIncludeDirectionWeight = 0.12f;
            bool addDirectionalWeight = predictPlayerPos && distFromCellToPredictedPlayerPos > minDistToIncludeDirectionWeight;

            for (int i = 0; i < spawnCells.Count; i++) {
                GridCell cell = spawnCells[i];
                const float enemyWeight = 1f;
                const float dirWeight = 1.1f;

                int enemyCount = CountBucketedPositionsInRadius(cell.position, occupiedTestRadius);
                
                float weight = (1f / (enemyCount + 1f)) * enemyWeight;

                if (addDirectionalWeight) {
                    Vector2 dir = (cell.position - playerCell.position).normalized;
                    float dotInRange01 = (Vector2.Dot(dir, dirToPredictedPos) + 1) * 0.5f;
                    float sectorWeight = dotInRange01 switch {
                        >= 0.75f => 1f,
                        >= 0.50f => 0.8f,
                        >= 0.25f => 0.4f,
                        _ => 0f,
                    };
                    weight += sectorWeight * dirWeight;
                }

                cell.spawnWeight = weight;
                spawnCells[i] = cell;
            }
        }
    }

    void GatherSpawnCells(GridCell playerCell, int innerRadius, int outerRadius, bool useFlowFieldDist) {
        spawnCells.Clear();

        const float maxDistScaler = 1.3f;
        float maxDistCellCanBeFromPlayer = (outerRadius * maxDistScaler) * cellSize;

        for (int y = -outerRadius; y <= outerRadius; y++) {
            for (int x = -outerRadius; x <= outerRadius; x++) {
                bool isCellWereWorkingOn = x == 0 && y == 0;
                bool isInsideInnerRadius = Mathf.Abs(x) <= innerRadius && Mathf.Abs(y) <= innerRadius;
                if (isCellWereWorkingOn || isInsideInnerRadius) continue;

                Vector2 neighborPos = playerCell.position + new Vector2(x, y) * cellSize;
                if (!TryGetCellAtPosition(neighborPos, out GridCell neighbor, out int neighborIndex)) continue;
                if (!neighbor.traversable || neighbor.isObstacleObstructed) continue;

                if (!useFlowFieldDist) {
                    spawnCells.Add(neighbor);
                    continue;
                }

                // Before the first flow field completes, treat every cell as reachable
                // (distance 0) instead of walking the unreachable path for all of them.
                int neighborDist = flowFieldReady ? buffers[readBufferIndex].distances[neighborIndex] : 0;

                // Convert dijkstra distance into world distance
                float distFromPlayer = (neighborDist / (float)dijkstraOrthogonalDist) * cellSize;
                if (distFromPlayer > maxDistCellCanBeFromPlayer) continue;

                spawnCells.Add(neighbor);
            }
        }
    }

    // Positions outside the square of halfExtent around center are dropped, so it needs to cover everything that will be queried
    void BuildPositionBuckets(Vector2 center, float halfExtent, float size, List<Vector2> positions) {
        bucketSize = size;
        bucketsPerSide = Mathf.CeilToInt(halfExtent * 2f / size);
        bucketOrigin = center - Vector2.one * halfExtent;

        int sqrBucketsCount = bucketsPerSide * bucketsPerSide;
        if (bucketStarts.Length < sqrBucketsCount + 1) {
            bucketStarts = new int[sqrBucketsCount + 1];
            bucketsNextOpenPosIndex = new int[sqrBucketsCount];
        }
        if (bucketedPositions.Length < positions.Count) {
            bucketedPositions = new Vector2[positions.Count];
        }
        Array.Clear(bucketStarts, 0, sqrBucketsCount + 1);

        // Count the positions in each bucket, then turn the counts into each bucket's start offset
        foreach (Vector2 pos in positions) {
            int bucket = GetBucketIndex(pos);
            if (bucket != -1) {
                bucketStarts[bucket + 1]++;
            }
        }

        for (int i = 0; i < sqrBucketsCount; i++) {
            bucketStarts[i + 1] += bucketStarts[i];
            bucketsNextOpenPosIndex[i] = bucketStarts[i];
        }
        foreach (Vector2 pos in positions) {
            int bucket = GetBucketIndex(pos);
            if (bucket != -1) {
                bucketedPositions[bucketsNextOpenPosIndex[bucket]++] = pos;
            }
        }
    }

    int GetBucketIndex(Vector2 position) {
        int x = Mathf.FloorToInt((position.x - bucketOrigin.x) / bucketSize);
        int y = Mathf.FloorToInt((position.y - bucketOrigin.y) / bucketSize);
        if (x < 0 || y < 0 || x >= bucketsPerSide || y >= bucketsPerSide) return -1;
        return y * bucketsPerSide + x;
    }

    // Radius can't be bigger than the bucket size, otherwise positions outside the 3x3 buckets could be in range
    int CountBucketedPositionsInRadius(Vector2 center, float radius) {
        int centerX = Mathf.FloorToInt((center.x - bucketOrigin.x) / bucketSize);
        int centerY = Mathf.FloorToInt((center.y - bucketOrigin.y) / bucketSize);
        float sqrRadius = radius * radius;

        int count = 0;
        for (int y = Mathf.Max(0, centerY - 1); y <= Mathf.Min(bucketsPerSide - 1, centerY + 1); y++) {
            for (int x = Mathf.Max(0, centerX - 1); x <= Mathf.Min(bucketsPerSide - 1, centerX + 1); x++) {
                int bucket = y * bucketsPerSide + x;
                for (int i = bucketStarts[bucket]; i < bucketStarts[bucket + 1]; i++) {
                    if ((bucketedPositions[i] - center).sqrMagnitude < sqrRadius) {
                        count++;
                    }
                }
            }
        }
        return count;
    }

    Vector2 CalculateCellPosition(int widthIndex, int heightIndex) {
        Vector3 posOffset = new(cellSize / 2f, cellSize / 2f, 0f);
        Vector2 cellPos = transform.position + posOffset + new Vector3(widthIndex * cellSize, heightIndex * cellSize);
        return cellPos;
    }

    [BurstCompile]
    struct DijkstraJob : IJob {
        public int startingIndex;
        public NativeArray<int> distances;
        [ReadOnly] public NativeArray<bool> traversable;
        public int gridWidth;
        public int gridHeight;

        struct QueueItem : IComparable<QueueItem>, IEquatable<QueueItem> {
            public int distance;
            public int indexIntoArrays;
            public int CompareTo(QueueItem other) => distance < other.distance ? -1 : 1;
            public bool Equals(QueueItem other) => indexIntoArrays == other.indexIntoArrays;
        }

        public void Execute() {
            // Reset distances here, inside the Burst job, instead of on the main thread
            for (int i = 0; i < distances.Length; i++) {
                distances[i] = int.MaxValue;
            }
            distances[startingIndex] = 0;

            NativeArray<bool> visited = new(distances.Length, Allocator.Temp);
            NativePriorityQueue<QueueItem> unvisited = new(distances.Length, Allocator.Temp);

            unvisited.Enqueue(new() {
                distance = distances[startingIndex],
                indexIntoArrays = startingIndex,
            });
            
            while (unvisited.Length > 0) {
                QueueItem curCell = unvisited.Dequeue();
                if (visited[curCell.indexIntoArrays]) continue;

                visited[curCell.indexIntoArrays] = true;

                for (int i = 0; i < 9; i++) {
                    int neighborIndex = GetNeighborIndex(gridWidth, gridHeight, curCell.indexIntoArrays, i);
                    if (neighborIndex == -1 || !CanStepToNeighbor(traversable, gridWidth, curCell.indexIntoArrays, neighborIndex, i)) continue;

                    bool neighborIsDiagonal = i == 0 || i == 2 || i == 6 || i == 8;
                    int dist = neighborIsDiagonal ? dijkstraDiagonalDist : dijkstraOrthogonalDist;
                        
                    int distFromCurToNeighbor = distances[curCell.indexIntoArrays] + dist;
                    if (distFromCurToNeighbor < distances[neighborIndex]) {
                        distances[neighborIndex] = distFromCurToNeighbor;

                        if (!visited[neighborIndex]) {
                            unvisited.Enqueue(new() {
                                distance = distFromCurToNeighbor,
                                indexIntoArrays = neighborIndex,
                            });
                        }
                        else {
                            QueueItem updatedNeighborItem = new() {
                                distance = distFromCurToNeighbor,
                                indexIntoArrays = neighborIndex,
                            };
                            unvisited.UpdateItem(updatedNeighborItem);
                        }
                    }
                }
            }
            
            unvisited.Dispose();
            visited.Dispose();
        }
    }

    [BurstCompile]
    struct FlowFieldJob : IJobParallelFor {
        [ReadOnly] public NativeArray<int> distances;
        [ReadOnly] public NativeArray<bool> traversables;
        [ReadOnly] public NativeArray<Vector2> positions;
        [WriteOnly] public NativeArray<Vector2> results;
        
        public int gridWidth;
        public int gridHeight;
        public int sourceIndex;

        public void Execute(int index) {
            if (index == sourceIndex) {
                results[index] = Vector2.zero;
                return;
            }

            // Nothing in the way, so head straight there instead of following the 8 neighbor directions
            if (traversables[index] && HasLineOfSight(traversables, gridWidth, gridHeight, index, sourceIndex)) {
                results[index] = (positions[sourceIndex] - positions[index]).normalized;
                return;
            }

            int smallestDist = int.MaxValue;
            int closestCellIndex = -1;
            
            for (int i = 0; i < 9; i++) {
                if (i == 4) continue;
                if (!traversables[index] && (i == 0 || i == 2 || i == 6 || i == 8)) continue;
                int neighborIndex = GetNeighborIndex(gridWidth, gridHeight, index, i);

                if (neighborIndex == -1 || !CanStepToNeighbor(traversables, gridWidth, index, neighborIndex, i)) continue;

                if (closestCellIndex == -1) {
                    smallestDist = distances[neighborIndex];
                    closestCellIndex = neighborIndex;
                    continue;
                }

                if (distances[neighborIndex] < smallestDist) {
                    smallestDist = distances[neighborIndex];
                    closestCellIndex = neighborIndex;
                }
            }
            
            if (closestCellIndex == -1) {
                results[index] = Vector2.zero;
                return;
            }

            if (!traversables[index]) {
                results[index] = (positions[closestCellIndex] - positions[index]).normalized;
                return;
            }

            Vector2 averagePosition = Vector2.zero;
            int averageCount = 0;
            for (int i = 0; i < 9; i++) {
                if (i == 4) continue;
                int neighborIndex = GetNeighborIndex(gridWidth, gridHeight, index, i);

                if (neighborIndex == -1 || !CanStepToNeighbor(traversables, gridWidth, index, neighborIndex, i)) continue;
                if (distances[neighborIndex] == smallestDist) {
                    averagePosition += positions[neighborIndex];
                    averageCount += 1;
                }
            }

            averagePosition /= averageCount;
            Vector2 finalDir = (averagePosition - positions[index]).normalized;

            if (Mathf.Approximately(finalDir.x, 0f) && Mathf.Approximately(finalDir.y, 0f)) {
                results[index] = (positions[closestCellIndex] - positions[index]).normalized;
            }
            else {
                results[index] = finalDir;
            }
        }
    }

    // Steps along the line in half cells, in cell coordinates
    [BurstCompile]
    static bool HasLineOfSight(NativeArray<bool> traversable, int width, int height, int fromIndex, int toIndex) {
        Vector2 from = new(fromIndex % width, fromIndex / width);
        Vector2 to = new(toIndex % width, toIndex / width);
        float length = Vector2.Distance(from, to);
        
        // Only checked near the source to keep the job cheap, farther cells follow the flow field    
        const int maxSightCells = 50;
        if (length > maxSightCells) {
            return false;
        }
        
        const float sightHalfWidthCells = 1f;
        Vector2 dir = (to - from) / length;
        Vector2 side = new Vector2(-dir.y, dir.x) * sightHalfWidthCells;
        int steps = Mathf.CeilToInt(length * 2f);
        
        for (int i = 1; i <= steps; i++) {
            Vector2 point = Vector2.Lerp(from, to, i / (float)steps);
            if (!IsTraversableAt(traversable, width, height, point) ||
                !IsTraversableAt(traversable, width, height, point + side) ||
                !IsTraversableAt(traversable, width, height, point - side)) {
                return false;
            }
        }
        return true;
    }

    [BurstCompile]
    static bool IsTraversableAt(NativeArray<bool> traversable, int width, int height, Vector2 cellPoint) {
        int x = Mathf.RoundToInt(cellPoint.x);
        int y = Mathf.RoundToInt(cellPoint.y);
        if (x < 0 || x >= width || y < 0 || y >= height) {
            return false;
        }
        return traversable[y * width + x];
    }

    // Diagonal steps can't squeeze between two cells where either side is blocked
    [BurstCompile]
    static bool CanStepToNeighbor(NativeArray<bool> traversable, int gridWidth, int fromIndex, int toIndex, int neighborId) {
        if (!traversable[toIndex]) {
            return false;
        }
        
        bool isDiagonal = neighborId == 0 || neighborId == 2 || neighborId == 6 || neighborId == 8;
        if (!isDiagonal) {
            return true;
        }

        int fromX = fromIndex % gridWidth;
        int toX = toIndex % gridWidth;
        return traversable[fromIndex - fromX + toX] && traversable[toIndex - toX + fromX];
    }

    [BurstCompile]
    static int GetNeighborIndex(int width, int height, int curIndex, int neighborId) {
        int row = curIndex / width;
        int col = curIndex % width;

        switch (neighborId) {
            case 0:  return (row > 0 && col > 0) ? curIndex - width - 1 : -1;                  // bottom-left
            case 1:  return (row > 0) ? curIndex - width : -1;                                 // bottom-center
            case 2:  return (row > 0 && col < width - 1) ? curIndex - width + 1 : -1;          // bottom-right
            case 3:  return (col > 0) ? curIndex - 1 : -1;                                     // middle-left
            case 4:  return -1;                                                                // the cell were finding the neighbors of
            case 5:  return (col < width - 1) ? curIndex + 1 : -1;                             // middle-right
            case 6:  return (row < height - 1 && col > 0) ? curIndex + width - 1 : -1;         // top-left
            case 7:  return (row < height - 1) ? curIndex + width : -1;                        // top-center
            case 8:  return (row < height - 1 && col < width - 1) ? curIndex + width + 1 : -1; // top-right
            default: return -1;
        }
    }

#if UNITY_EDITOR

    [VInspector.Button("Generate")]
    public void Generate() {
        Physics2D.SyncTransforms();
        
        const float traversableRatioPerTile = 0.7f;
        Vector2 traversableTestBoxSize = new Vector2(cellSize, cellSize) * traversableRatioPerTile;

        precomputedCells = new();
        for (int y = 0; y < height; y++) {
            for (int x = 0; x < width; x++) {
                Vector2 pos = CalculateCellPosition(x, y);
                
                bool traversable = true;
                if (Physics2D.OverlapBox(pos, traversableTestBoxSize, 0f, Masks.StaticLevelMask)) {
                    traversable = false;
                }

                precomputedCells.Add(new() {
                    position = pos,
                    traversable = traversable,
                });
            }
        }

        // Saftey check for rogue cells due to the smaller overlap testing size needed
        // Isolated traversable cells (no traversable neighbor) get marked as not traversable
        for (int i = 0; i < precomputedCells.Count; i++) {
            if (!precomputedCells[i].traversable) continue;

            bool traversableNeighbor = false;
            for (int n = 0; n < 9; n++) {
                int neighborIndex = GetNeighborIndex(width, height, i, n);
                if (neighborIndex != -1 && precomputedCells[neighborIndex].traversable) {
                    traversableNeighbor = true;
                    break;
                }
            }

            if (!traversableNeighbor) {
                precomputedCells[i].traversable = false;
            }
        }

        EditorUtility.SetDirty(this);
    }

    [VInspector.Button("Clear")]
    public void Clear() {
        precomputedCells = null;
        EditorUtility.SetDirty(this);
    }

    [VInspector.Button("Snap Position to Cell Factor")]
    void SnapPositionToGrid() {
        float size = cellSize;
        Vector3 pos = transform.position;
        pos.x = Mathf.Round(pos.x / size) * size;
        pos.y = Mathf.Round(pos.y / size) * size;
        pos.z = Mathf.Round(pos.z / size) * size;
        transform.position = pos;
        EditorUtility.SetDirty(this);
    }
    
    public Transform sourcePosForTesting;
    
    [VInspector.Button("Generate Flow Field")]
    void GenerateFlowField() {
        if (sourcePosForTesting == null) {
            Debug.LogError("Must assign sourcePosForTesting");
            return;
        }
        
        if (precomputedCells == null) {
            Generate();
        }
        
        Init(Vector2.zero);
        ScheduleFlowFieldCalculation(sourcePosForTesting.position);
        UpdateFlowFieldFromPreviousJob(forceComplete: true);
        Deinit();
    }

    public bool drawGizmos;
    public bool showFlowField;

    void OnDrawGizmos() {
        if (!drawGizmos) return;
        
        Color nonGeneratedColor = new(175f / 255f, 66f / 255f, 26f / 255f);
        Color gridColor = new(154f / 255f, 1f, 0f, 0.1f);
        Color gridFill = new(45f / 255f, 1f, 0f, 0.2f);
        
        if (precomputedCells == null || precomputedCells.Count == 0) {
            for (int i = 0; i < width; i++) {
                for (int j = 0; j < height; j++) {
                    Bounds bounds = new() {
                        center = CalculateCellPosition(i, j),
                        size = Vector3.one * cellSize,
                    };
                    DebugExtension.DrawBounds(bounds, nonGeneratedColor);
                }
            }
            return;
        }
        
        // if (cells != null && showFlowField) {
        //     foreach (GridCell cell in cells) {
        //         Vector2 flowDir = cell.flowDir;
        //         if (flowDir == Vector2.zero) continue;
        //
        //         Vector2 cellPos = cell.position;
        //         DebugExtension.DrawArrow(cellPos, flowDir * 0.05f);
        //     }
        //
        //     return;
        // }

        if (precomputedCells != null && !showFlowField) {
            for (int i = 0; i < precomputedCells.Count; i++) {
                PrecomputedCellData cell = precomputedCells[i];
                if (!cell.traversable) continue;

                if (gridCells != null && gridCells.Length > 0) {
                    if (gridCells[i].isObstacleObstructed) continue;
                }

                Bounds bounds = new() {
                center = cell.position,
                size = Vector3.one * cellSize,
                };

                DebugExtension.DrawBounds(bounds, gridColor);
                Gizmos.color = gridFill;
                Gizmos.DrawCube(cell.position, Vector3.one * cellSize);
            }

            return;
        }
        
    }

#endif 
    
}