using System;
using System.Collections.Generic;

public class Dikstra
{
    public int N { get; }
    private readonly List<Edge>[] _graph;
    private readonly Dictionary<int, WayElement> indexToNode;
    private readonly DemTile dem;
    private readonly List<PostModel>? posts;

    private double[] nodeElevation = Array.Empty<double>();
    private double[] nodeMaxIntensity = Array.Empty<double>();
    private bool elevationInitialized = false;

    public Dikstra(int n, Dictionary<int, WayElement> indexToNode, DemTile dem, List<PostModel>? posts = null)
    {
        N = n;
        this.indexToNode = indexToNode;
        this.dem = dem;
        this.posts = posts;
        _graph = new List<Edge>[n];
        for (int i = 0; i < n; i++)
        {
            _graph[i] = new List<Edge>();
        }

        InitHeatmapIntensities();
    }

    public void Add(int from, int to, double distance)
    {
        if (from >= 0 && from < N && to >= 0 && to < N && distance > 0)
        {
            _graph[from].Add(new Edge(to, distance));
        }
    }

    public int GetEdgeCount(int nodeIndex)
    {
        if (nodeIndex < 0 || nodeIndex >= N) return -1;
        return _graph[nodeIndex].Count;
    }

    public int CountReachableNodes(int start)
    {
        if (start < 0 || start >= N) return 0;

        var visited = new bool[N];
        var queue = new Queue<int>();
        visited[start] = true;
        queue.Enqueue(start);
        int count = 0;

        while (queue.Count > 0)
        {
            int cur = queue.Dequeue();
            count++;

            foreach (var edge in _graph[cur])
            {
                if (!visited[edge.to])
                {
                    visited[edge.to] = true;
                    queue.Enqueue(edge.to);
                }
            }
        }

        return count;
    }

    public double GetShortestMinutes(int start, int goal, int speed)
    {
        var path = GetPath(start, goal, speed, routeMode: 0, maxExtraMinutes: null, variationIndex: 0);
        if (path == null || path.Count < 2) return double.PositiveInfinity;

        double totalMeters = 0;
        var calc = new Calculate();
        for (int i = 0; i < path.Count - 1; i++)
        {
            var n1 = indexToNode[(int)path[i]];
            var n2 = indexToNode[(int)path[i + 1]];
            if (n1.Lat.HasValue && n1.Lon.HasValue && n2.Lat.HasValue && n2.Lon.HasValue)
            {
                totalMeters += calc.GetDistance(n1.Lat.Value, n1.Lon.Value, n2.Lat.Value, n2.Lon.Value);
            }
        }

        return speed > 0 ? totalMeters / speed : double.PositiveInfinity;
    }

    private void InitHeatmapIntensities()
    {
        nodeMaxIntensity = new double[N];
        if (posts == null || posts.Count == 0) return;

        var calc = new Calculate();
        for (int i = 0; i < N; i++)
        {
            var node = indexToNode[i];
            if (!node.Lat.HasValue || !node.Lon.HasValue) continue;

            double maxInt = 0;
            foreach (var post in posts)
            {
                if (calc.GetDistance(node.Lat.Value, node.Lon.Value, post.Lat, post.Lon) < 100.0)
                {
                    if (post.Intensity > maxInt) maxInt = post.Intensity;
                }
            }
            nodeMaxIntensity[i] = maxInt;
        }
    }

    private void InitElevationIfNeeded()
    {
        if (elevationInitialized) return;

        nodeElevation = new double[N];
        for (int i = 0; i < N; i++)
        {
            var node = indexToNode[i];
            if (node.Lat.HasValue && node.Lon.HasValue)
            {
                double? elev = dem.GetElevation(node.Lat.Value, node.Lon.Value);
                nodeElevation[i] = (elev.HasValue && elev.Value > -1000) ? elev.Value : 0;
            }
        }
        elevationInitialized = true;
    }

    /// <summary>
    /// ボタンを押すたびに別候補が出やすくなるよう、複数候補を生成して指定インデックスの経路を返す
    /// </summary>
    public List<long> GetPath(
        int start,
        int goal,
        int speed,
        int routeMode,
        double? maxExtraMinutes = null,
        int variationIndex = 0)
    {
        var candidates = GetPathCandidates(start, goal, speed, routeMode, maxExtraMinutes, maxCandidates: 4);
        if (candidates.Count == 0) return new List<long>();

        int idx = ((variationIndex % candidates.Count) + candidates.Count) % candidates.Count;
        return candidates[idx];
    }

    public List<List<long>> GetPathCandidates(
        int start,
        int goal,
        int speed,
        int routeMode,
        double? maxExtraMinutes = null,
        int maxCandidates = 4)
    {
        var results = new List<List<long>>();
        if (start < 0 || start >= N || goal < 0 || goal >= N) return results;
        if (start == goal)
        {
            results.Add(new List<long> { start });
            return results;
        }

        InitElevationIfNeeded();

        double? maxAllowedMinutes = null;
        if (routeMode != 0 && maxExtraMinutes.HasValue)
        {
            double baseMinutes = GetShortestMinutes(start, goal, speed);
            if (!double.IsInfinity(baseMinutes))
            {
                maxAllowedMinutes = baseMinutes + maxExtraMinutes.Value;
            }
        }

        var usedEdgeCounts = new Dictionary<(int from, int to), int>();

        for (int attempt = 0; attempt < maxCandidates; attempt++)
        {
            double diversityWeight = attempt * 1.35; // 候補ごとに既出エッジのコストを引き上げて別ルートを誘導
            var path = SearchSinglePath(start, goal, speed, routeMode, maxAllowedMinutes, usedEdgeCounts, diversityWeight);

            if (path.Count == 0)
                break;

            bool isDuplicate = results.Any(existing => existing.SequenceEqual(path));
            if (!isDuplicate)
            {
                results.Add(path);
            }

            // 次候補のために今回通ったエッジを記録
            for (int i = 0; i < path.Count - 1; i++)
            {
                int u = (int)path[i];
                int v = (int)path[i + 1];
                var key = (u, v);
                usedEdgeCounts[key] = usedEdgeCounts.TryGetValue(key, out int c) ? c + 1 : 1;
            }
        }

        Console.WriteLine($"★ 候補生成完了: mode={routeMode}, 生成候補数={results.Count}");
        return results;
    }

    private List<long> SearchSinglePath(
        int start,
        int goal,
        int speed,
        int routeMode,
        double? maxAllowedMinutes,
        Dictionary<(int from, int to), int> usedEdgeCounts,
        double diversityWeight)
    {
        double baseSpeed = Math.Max(speed, 1);
        double hardLimit = maxAllowedMinutes ?? double.PositiveInfinity;

        // 状態: (node, prevNode) として「直前の道へ折り返す（往復する）」動きを防止
        var bestCost = new Dictionary<(int node, int prev), double>();
        var actualMinutesMap = new Dictionary<(int node, int prev), double>();
        var parentState = new Dictionary<(int node, int prev), (int node, int prev)>();

        var startState = (node: start, prev: -1);
        bestCost[startState] = 0;
        actualMinutesMap[startState] = 0;
        parentState[startState] = (-1, -1);

        var pq = new PriorityQueue<(int node, int prev), double>();
        pq.Enqueue(startState, 0);

        (int node, int prev) bestGoalState = (-1, -1);
        double bestGoalScore = double.PositiveInfinity;

        int steps = 0;
        const int maxSteps = 350000;

        while (pq.TryDequeue(out var curState, out double curCost))
        {
            if (++steps > maxSteps)
            {
                Console.WriteLine($"★ 探索上限({maxSteps})に到達しました。");
                break;
            }

            if (bestCost.TryGetValue(curState, out double knownBest) && curCost > knownBest)
                continue;

            double curMinutes = actualMinutesMap[curState];

            if (curState.node == goal)
            {
                double overPenalty = 0;
                if (maxAllowedMinutes.HasValue && curMinutes > maxAllowedMinutes.Value)
                {
                    overPenalty = (curMinutes - maxAllowedMinutes.Value) * 25.0;
                }

                double finalScore = curCost + overPenalty;
                if (finalScore < bestGoalScore)
                {
                    bestGoalScore = finalScore;
                    bestGoalState = curState;
                }
                continue;
            }

            foreach (var edge in _graph[curState.node])
            {
                // 直前に来たノードへそのまま戻る（往復・折り返し）のを禁止
                if (edge.to == curState.prev)
                    continue;

                double stepMinutes = edge.distance / baseSpeed;
                double nextMinutes = curMinutes + stepMinutes;

                // 許容追加時間の上限を超える場合は強いペナルティ（ただし到達不能を防ぐため完全遮断ではなく高コスト化）
                double limitPenalty = 0;
                if (maxAllowedMinutes.HasValue && nextMinutes > maxAllowedMinutes.Value)
                {
                    limitPenalty = 200.0 + (nextMinutes - maxAllowedMinutes.Value) * 30.0;
                }
                else if (!double.IsInfinity(hardLimit) && nextMinutes > hardLimit)
                {
                    continue;
                }

                double edgeCost = CalcEdgeCost(curState.node, edge.to, edge.distance, speed, routeMode);
                if (edgeCost <= 0 || double.IsNaN(edgeCost) || double.IsInfinity(edgeCost))
                    continue;

                // 別候補を出しやすくするための既出エッジペナルティ
                double usedPenalty = 0;
                if (diversityWeight > 0 && usedEdgeCounts.TryGetValue((curState.node, edge.to), out int usedCount))
                {
                    usedPenalty = usedCount * diversityWeight * edgeCost;
                }

                double nextCost = curCost + edgeCost + limitPenalty + usedPenalty;
                var nextState = (node: edge.to, prev: curState.node);

                if (!bestCost.TryGetValue(nextState, out double prevBest) || nextCost < prevBest)
                {
                    bestCost[nextState] = nextCost;
                    actualMinutesMap[nextState] = nextMinutes;
                    parentState[nextState] = curState;
                    pq.Enqueue(nextState, nextCost);
                }
            }
        }

        if (bestGoalState.node == -1)
        {
            return new List<long>();
        }

        Console.WriteLine(
            $"★ 経路確定: mode={routeMode}, steps={steps}, 実所要時間={actualMinutesMap[bestGoalState]:F1}分" +
            (maxAllowedMinutes.HasValue ? $", 許容上限={maxAllowedMinutes.Value:F1}分" : "")
        );

        var path = new List<long>();
        var trace = bestGoalState;
        while (trace.node != -1)
        {
            path.Add(trace.node);
            trace = parentState.TryGetValue(trace, out var p) ? p : (-1, -1);
        }
        path.Reverse();
        return path;
    }

    private double CalcEdgeCost(int from, int to, double distance, int speed, int routeMode)
    {
        double baseSpeed = Math.Max(speed, 1);
        double minutes = distance / baseSpeed;

        if (nodeMaxIntensity.Length > from && nodeMaxIntensity.Length > to)
        {
            double intensity = Math.Max(nodeMaxIntensity[from], nodeMaxIntensity[to]);
            if (routeMode == 1) // 映え優先
            {
                minutes *= Math.Max(0.15, 1.0 - (intensity * 0.65));
            }
            else if (routeMode == 2) // 混雑回避
            {
                minutes *= (1.0 + (intensity * 1.8));
            }
        }

        return minutes;
    }

    private readonly struct Edge
    {
        public readonly int to;
        public readonly double distance;

        public Edge(int to, double distance)
        {
            this.to = to;
            this.distance = distance;
        }
    }
}