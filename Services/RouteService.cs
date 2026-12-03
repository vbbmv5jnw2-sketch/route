using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

public struct LatLng
{
    public double Lat { get; set; }
    public double Lng { get; set; }

    public LatLng(double lat, double lng)
    {
        Lat = lat;
        Lng = lng;
    }
}

public class PostModel
{
    [JsonPropertyName("lat")]
    public double Lat { get; set; }
    [JsonPropertyName("lon")]
    public double Lon { get; set; }
    [JsonPropertyName("intensity")]
    public double Intensity { get; set; }
    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

public class DebugNodeDto
{
    public int Index { get; set; }
    public long Id { get; set; }
    public double Lat { get; set; }
    public double Lon { get; set; }
}

public class DebugEdgeDto
{
    public int FromIndex { get; set; }
    public int ToIndex { get; set; }
    public double FromLat { get; set; }
    public double FromLon { get; set; }
    public double ToLat { get; set; }
    public double ToLon { get; set; }
}

public class DebugNetworkDto
{
    public List<DebugNodeDto> Nodes { get; set; } = new();
    public List<DebugEdgeDto> Edges { get; set; } = new();
}

public class RouteService
{
    private readonly HttpClient Http;
    private readonly DemTile DemTile;

    private static Root? cachedRoot;
    private static List<PostModel>? cachedPosts;
    private static Dictionary<long, int>? cachedNodeIdToIndex;
    private static Dictionary<int, WayElement>? cachedIndexToNode;
    private static Dikstra? cachedGraph;
    private static bool isInitialized = false;

    public RouteService(HttpClient http, DemTile demTile)
    {
        Http = http;
        DemTile = demTile;
    }

    public async Task<List<PostModel>?> LoadPostsAsync()
    {
        if (cachedPosts != null) return cachedPosts;

        try
        {
            var json = await Http.GetStringAsync("posts.json");
            cachedPosts = JsonSerializer.Deserialize<List<PostModel>>(json);

            Console.WriteLine($"★ posts.json 読み込み成功: データの総件数は {cachedPosts?.Count ?? 0} 件です。");

            return cachedPosts;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"★ posts.json 読み込みエラー: {ex.Message}");
            return null;
        }
    }

    public async Task InitializeGraphIfNeededAsync()
    {
        if (isInitialized && cachedGraph != null) return;

        var json = await Http.GetStringAsync("export.json");
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        cachedRoot = JsonSerializer.Deserialize<Root>(json, options);

        if (cachedRoot == null) return;

        cachedPosts = await LoadPostsAsync();

        var nodeElements = cachedRoot.Elements.Where(e => e.Type == "node").ToList();
        cachedNodeIdToIndex = nodeElements
            .Select((e, index) => new { e.Id, Index = index })
            .ToDictionary(x => x.Id, x => x.Index);
        cachedIndexToNode = nodeElements
            .Select((e, index) => new { Index = index, Node = e })
            .ToDictionary(x => x.Index, x => x.Node);

        cachedGraph = new Dikstra(cachedNodeIdToIndex.Count, cachedIndexToNode, DemTile, cachedPosts);

        foreach (var way in cachedRoot.Elements.Where(e => e.Type == "way"))
        {
            if (way.Nodes == null) continue;

            for (int i = 0; i < way.Nodes.Count - 1; i++)
            {
                if (cachedNodeIdToIndex.TryGetValue(way.Nodes[i], out var idx1) &&
                    cachedNodeIdToIndex.TryGetValue(way.Nodes[i + 1], out var idx2))
                {
                    var node1 = cachedIndexToNode[idx1];
                    var node2 = cachedIndexToNode[idx2];

                    if (node1.Lat != null && node1.Lon != null && node2.Lat != null && node2.Lon != null)
                    {
                        Calculate dis = new Calculate();
                        double disMeters = dis.GetDistance(node1.Lat.Value, node1.Lon.Value, node2.Lat.Value, node2.Lon.Value);
                        if (disMeters > 0)
                        {
                            cachedGraph.Add(idx1, idx2, disMeters);
                            cachedGraph.Add(idx2, idx1, disMeters);
                        }
                    }
                }
            }
        }

        isInitialized = true;
    }

    public async Task<DebugNetworkDto> GetDebugNetworkAsync()
    {
        await InitializeGraphIfNeededAsync();

        var result = new DebugNetworkDto();
        if (cachedRoot?.Elements == null || cachedNodeIdToIndex == null || cachedIndexToNode == null)
            return result;

        foreach (var kvp in cachedIndexToNode)
        {
            var node = kvp.Value;
            if (!node.Lat.HasValue || !node.Lon.HasValue) continue;

            result.Nodes.Add(new DebugNodeDto
            {
                Index = kvp.Key,
                Id = node.Id,
                Lat = node.Lat.Value,
                Lon = node.Lon.Value
            });
        }

        foreach (var way in cachedRoot.Elements.Where(e => e.Type == "way"))
        {
            if (way.Nodes == null) continue;

            for (int i = 0; i < way.Nodes.Count - 1; i++)
            {
                if (cachedNodeIdToIndex.TryGetValue(way.Nodes[i], out var idx1) &&
                    cachedNodeIdToIndex.TryGetValue(way.Nodes[i + 1], out var idx2))
                {
                    if (!cachedIndexToNode.TryGetValue(idx1, out var n1) || !cachedIndexToNode.TryGetValue(idx2, out var n2))
                        continue;
                    if (!n1.Lat.HasValue || !n1.Lon.HasValue || !n2.Lat.HasValue || !n2.Lon.HasValue)
                        continue;

                    result.Edges.Add(new DebugEdgeDto
                    {
                        FromIndex = idx1,
                        ToIndex = idx2,
                        FromLat = n1.Lat.Value,
                        FromLon = n1.Lon.Value,
                        ToLat = n2.Lat.Value,
                        ToLon = n2.Lon.Value
                    });
                }
            }
        }

        return result;
    }

    public async Task<List<LatLng>> LoadRouteAsync(
        int speed,
        double startLat,
        double startLon,
        double goalLat,
        double goalLon,
        int routeMode = 0,
        double? maxExtraMinutes = null,
        int variationIndex = 0)
    {
        await InitializeGraphIfNeededAsync();

        if (cachedRoot == null || cachedGraph == null || cachedNodeIdToIndex == null || cachedIndexToNode == null)
        {
            Console.WriteLine("★ グラフまたはルートデータが初期化されていません。");
            return new List<LatLng>();
        }

        var nodes = cachedRoot.Elements
            .Where(e => e.Type == "node" && e.Lat.HasValue && e.Lon.HasValue)
            .ToList();

        long startNodeId = FindNearestNodeOptimized(startLat, startLon, nodes, out double startDist);
        long goalNodeId = FindNearestNodeOptimized(goalLat, goalLon, nodes, out double goalDist);

        Console.WriteLine($"★ スタート最寄りノードID: {startNodeId}（距離: {startDist:F1}m）, ゴール最寄りノードID: {goalNodeId}（距離: {goalDist:F1}m）");

        if (startNodeId == -1 || goalNodeId == -1)
        {
            Console.WriteLine("★ 最寄りのノードが見つかりませんでした。");
            return new List<LatLng>();
        }

        if (!cachedNodeIdToIndex.TryGetValue(startNodeId, out var startIndex) ||
            !cachedNodeIdToIndex.TryGetValue(goalNodeId, out var goalIndex))
        {
            Console.WriteLine("★ スタートまたはゴールのインデックスが見つかりませんでした。");
            return new List<LatLng>();
        }

        var routeIndexes = cachedGraph.GetPath(
            startIndex, goalIndex, speed, routeMode, maxExtraMinutes, variationIndex);

        if (routeIndexes == null || routeIndexes.Count == 0)
        {
            Console.WriteLine("★ 警告: ゴール最寄りノードまでの経路が見つかりませんでした（別ネットワーク・探索上限到達など）。");
            return new List<LatLng>();
        }

        var result = routeIndexes
            .Select(idx => new LatLng(cachedIndexToNode[(int)idx].Lat!.Value, cachedIndexToNode[(int)idx].Lon!.Value))
            .ToList();

        Console.WriteLine($"★ ゴール最寄りノードまでの経路生成成功！ 経由ノード数: {result.Count}（候補 #{variationIndex + 1}）");
        return result;
    }

    private long FindNearestNodeOptimized(double lat, double lon, List<WayElement> nodes, out double nearestDistance)
    {
        double minDist = double.MaxValue;
        long nearestId = -1;
        var calc = new Calculate();

        foreach (var node in nodes)
        {
            if (!node.Lat.HasValue || !node.Lon.HasValue) continue;
            if (Math.Abs(node.Lat.Value - lat) > 0.05 || Math.Abs(node.Lon.Value - lon) > 0.05) continue;

            double d = calc.GetDistance(lat, lon, node.Lat.Value, node.Lon.Value);
            if (d < minDist)
            {
                minDist = d;
                nearestId = node.Id;
            }
        }

        if (nearestId == -1)
        {
            foreach (var node in nodes)
            {
                if (!node.Lat.HasValue || !node.Lon.HasValue) continue;

                double d = calc.GetDistance(lat, lon, node.Lat.Value, node.Lon.Value);
                if (d < minDist)
                {
                    minDist = d;
                    nearestId = node.Id;
                }
            }
        }

        nearestDistance = nearestId != -1 ? minDist : -1;
        return nearestId;
    }
}