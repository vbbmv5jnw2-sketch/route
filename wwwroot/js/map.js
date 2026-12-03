window.mapFunctions = {
    map: null,
    routeLine: null,
    routeLayer: null,
    startMarker: null,
    goalMarker: null,
    heatLayer: null,
    debugNetworkLayer: null,
    dotNetHelper: null,
    isSettingGoal: false,

    initMap: function (lat, lon, dotNetRef) {
        console.log("initMap", lat, lon);

        if (dotNetRef) {
            this.dotNetHelper = dotNetRef;
        }

        if (!lat || !lon) {
            console.warn("lat/lon が未取得のため茅野駅を初期位置にします", lat, lon);
            lat = 35.9943;
            lon = 138.1523;
        }

        if (!this.map) {
            this.map = L.map("map").setView([lat, lon], 15);

            L.tileLayer("https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png", {
                maxZoom: 19
            }).addTo(this.map);

            const self = this;
            this.map.on("click", function (e) {
                if (self.isSettingGoal && self.dotNetHelper) {
                    const gLat = e.latlng.lat;
                    const gLon = e.latlng.lng;

                    if (self.goalMarker) {
                        self.map.removeLayer(self.goalMarker);
                    }
                    self.goalMarker = L.marker([gLat, gLon])
                        .addTo(self.map)
                        .bindPopup("ゴール地点")
                        .openPopup();

                    self.dotNetHelper.invokeMethodAsync("SetGoal", gLat, gLon);
                }
            });
        } else {
            this.map.setView([lat, lon], 15);
        }

        if (this.startMarker) {
            this.map.removeLayer(this.startMarker);
        }
        this.startMarker = L.marker([lat, lon])
            .addTo(this.map)
            .bindPopup("現在地")
            .openPopup();
    },

    setGoalMode: function (enabled) {
        this.isSettingGoal = Boolean(enabled);
        if (this.map && this.map.getContainer()) {
            this.map.getContainer().style.cursor = this.isSettingGoal ? "crosshair" : "";
        }
    },

    drawHeatmap: function (posts) {
        if (!this.map || !Array.isArray(posts)) return;

        const heatData = posts.map(function (p) {
            return [p.lat, p.lon, p.intensity];
        });

        if (this.heatLayer) {
            this.map.removeLayer(this.heatLayer);
        }

        if (typeof L.heatLayer === "function") {
            this.heatLayer = L.heatLayer(heatData, {
                radius: 80,
                blur: 20,
                maxZoom: 20
            }).addTo(this.map);
        }
    },

    drawRoute: function (coords) {
        if (!this.map) return;

        if (this.routeLine) {
            this.map.removeLayer(this.routeLine);
            this.routeLine = null;
        }
        if (this.routeLayer) {
            this.map.removeLayer(this.routeLayer);
            this.routeLayer = null;
        }

        if (!Array.isArray(coords) || coords.length === 0) return;

        const latlngs = coords.map(function (c) {
            return [c.lat, c.lng];
        });

        this.routeLine = L.polyline(latlngs, {
            color: "#0d6efd",
            weight: 4
        }).addTo(this.map);

        this.map.fitBounds(this.routeLine.getBounds());
    },

    drawDebugNetwork: function (data, clearOnly) {
        if (!this.map) {
            console.warn("★ デバッグ用ネットワーク表示: map がまだ初期化されていません。");
            return;
        }

        if (this.debugNetworkLayer) {
            this.map.removeLayer(this.debugNetworkLayer);
            this.debugNetworkLayer = null;
        }

        if (clearOnly || !data) {
            return;
        }

        const nodes = data.nodes || [];
        const edges = data.edges || [];
        const bounds = this.map.getBounds();
        const layerGroup = L.layerGroup();

        const maxNodeDraw = 10000;
        const maxEdgeDraw = 15000;
        const drawnNodeIndices = new Set();
        let drawnNodes = 0;
        let drawnEdges = 0;

        for (let i = 0; i < nodes.length; i++) {
            const n = nodes[i];
            if (n.lat == null || n.lon == null) continue;
            if (!bounds.contains([n.lat, n.lon])) continue;

            const marker = L.circleMarker([n.lat, n.lon], {
                radius: 3,
                color: "#d9534f",
                weight: 1,
                fillColor: "#ff6b6b",
                fillOpacity: 0.85
            });

            marker.bindTooltip("ID: " + n.id + " (Idx: " + n.index + ")", { direction: "top" });
            marker.addTo(layerGroup);

            drawnNodeIndices.add(n.index);
            drawnNodes++;
            if (drawnNodes >= maxNodeDraw) break;
        }

        for (let i = 0; i < edges.length; i++) {
            const e = edges[i];
            if (!drawnNodeIndices.has(e.fromIndex) || !drawnNodeIndices.has(e.toIndex)) continue;

            const line = L.polyline(
                [
                    [e.fromLat, e.fromLon],
                    [e.toLat, e.toLon]
                ],
                {
                    color: "#1f78b4",
                    weight: 1.5,
                    opacity: 0.75
                }
            );

            line.addTo(layerGroup);
            drawnEdges++;
            if (drawnEdges >= maxEdgeDraw) break;
        }

        layerGroup.addTo(this.map);
        this.debugNetworkLayer = layerGroup;

        console.log("★ デバッグ用ネットワーク表示: 画面内ノード " + drawnNodes + " 件, つながり " + drawnEdges + " 本");
    }
};