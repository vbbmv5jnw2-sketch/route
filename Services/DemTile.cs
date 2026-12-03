using System;
using System.Net.Http.Json;
using System.Xml.Linq;
using System.Collections.Generic;
using System.Linq;

public class TileIndexEntry
{
    public string file { get; set; }
    public double MinLat { get; set; }
    public double MaxLat { get; set; }
    public double MinLon { get; set; }
    public double MaxLon { get; set; }
}

public class DemTile
{
    private readonly HttpClient Http;

    // HttpClient をコンストラクタ注入
    public DemTile(HttpClient http)
    {
        Http = http;
    }

    // データ構造
    public double MinLat { get; set; }
    public double MaxLat { get; set; }
    public double MinLon { get; set; }
    public double MaxLon { get; set; }

    public double CellSizeLat { get; set; }
    public double CellSizeLon { get; set; }

    public int Rows { get; set; }
    public int Cols { get; set; }

    public double[,] Elevations { get; set; }

    // 全タイル管理
    public static Dictionary<string, DemTile> DemTiles = new();


    // ───────────────────────────────
    // 全ての XML DEM ファイルを読み込む
    // ───────────────────────────────
    public async Task LoadNearDemTilesAsync(double centerLat, double centerLon, double margin = 0.03)
    {
        var files = await Http.GetFromJsonAsync<List<TileIndexEntry>>($"dem/all_dem_tiles.json");


        foreach (var f in files)
        {

            // HttpClient を持ったインスタンスに差し替え
            //tile.Http = this.Http;
            // 現在地周辺かどうかをチェック
            
            if (f.MaxLat + margin >= centerLat && f.MinLat - margin <= centerLat &&
                f.MaxLon + margin >= centerLon && f.MinLon - margin <= centerLon)
            {
                var xml = await Http.GetStringAsync($"dem/{f.file}");
                var tile = ParseDemXml(xml);
                DemTiles[f.file] = tile;
                Console.WriteLine($"Loaded nearby DEM: {tile.MinLat}..{tile.MaxLat}, {tile.MinLon}..{tile.MaxLon}");
            }

        }
        
    }

    // ───────────────────────────────
    // XML（GML）から 1 タイルをパース
    // ───────────────────────────────
    public DemTile ParseDemXml(string xml)
    {
        XDocument doc = XDocument.Parse(xml);
        XNamespace gml = "http://www.opengis.net/gml/3.2";

        var lowerCorner = doc.Descendants(gml + "lowerCorner").First().Value.Split(' ');
        var upperCorner = doc.Descendants(gml + "upperCorner").First().Value.Split(' ');

        double lat1 = double.Parse(lowerCorner[0]);
        double lon1 = double.Parse(lowerCorner[1]);
        double lat2 = double.Parse(upperCorner[0]);
        double lon2 = double.Parse(upperCorner[1]);

        // ▼ ここが重要。min/max を正規化する
        double minLat = Math.Min(lat1, lat2);
        double maxLat = Math.Max(lat1, lat2);
        double minLon = Math.Min(lon1, lon2);
        double maxLon = Math.Max(lon1, lon2);


        var tupleText = doc.Descendants(gml + "tupleList")
            .First()
            .Value
            .Trim();

        // tupleList の行ごとに分解（スペースではなく行単位）
        var items = tupleText
            .Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .Where(x => x.Length > 0)
            .ToArray();


        // Grid サイズ取得
        var high = doc.Descendants(gml + "high").First().Value.Split(' ');
        int cols = int.Parse(high[1]) + 1;
        int rows = int.Parse(high[0]) + 1;

        if (items.Length != rows * cols)
            throw new Exception($"DEM size mismatch: items={items.Length}, grid={rows}x{cols}");
        double[,] elevations = new double[rows, cols];

        for (int i = 0; i < items.Length; i++)
        {
            var parts = items[i].Split(',');
            double.TryParse(parts[1], out double v);

            int y = i / cols;
            int x = i % cols;

            elevations[y, x] = v;
        }

        var tile = new DemTile(Http)
        {
            MinLat = minLat,
            MinLon = minLon,
            MaxLat = maxLat,
            MaxLon = maxLon,
            Rows = rows,
            Cols = cols,
            Elevations = elevations,
            CellSizeLat = (maxLat - minLat) / (rows - 1),
            CellSizeLon = (maxLon - minLon) / (cols - 1),
        };

        Console.WriteLine($"Loaded DEM: lat {minLat}..{maxLat}, lon {minLon}..{maxLon}, {rows}x{cols}");

        return tile;
    }

    // ───────────────────────────────
    // 緯度経度 → 標高値に変換
    // ───────────────────────────────
    public double? GetElevation(double lat, double lon)
    {


        foreach (var tile in DemTiles.Values)
        {
            if (lat >= tile.MinLat && lat <= tile.MaxLat &&
                lon >= tile.MinLon && lon <= tile.MaxLon)
            {

                int y = (int)Math.Round((lat - tile.MinLat) / tile.CellSizeLat);
                int x = (int)Math.Round((lon - tile.MinLon) / tile.CellSizeLon);
                y = Math.Clamp(y, 0, tile.Rows - 1);
                x = Math.Clamp(x, 0, tile.Cols - 1);


                return tile.Elevations[y, x];
            }
            //Console.WriteLine($"Check tile: {tile.MinLat}..{tile.MaxLat}, lon {tile.MinLon}..{tile.MaxLon}");

        }
        return null;

    }
}
