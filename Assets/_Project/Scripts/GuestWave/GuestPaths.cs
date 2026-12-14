using System.Collections.Generic;
using UnityEngine;

// Palmhaven's paved paths in island X/Z coordinates. Built once per wave after
// purchases and tier changes, shared by every guest. The dock is node zero.
internal sealed class GuestPaths
{
    internal const int Version = 2;
    private readonly List<Vector3> points = new();
    private readonly List<(int a, int b)> edges = new();
    private readonly Dictionary<ResortNeed, int> doors = new();
    private readonly float ground;
    private readonly int plaza;
    private readonly int[,] next;
    private readonly float[,] distance;

    internal GuestPaths(Vector3 dock, Dictionary<ResortNeed, BuildingSlot> sites)
    {
        ground = dock.y;
        points.Add(dock);
        int landing = Add(0, .4f, -7.5f);
        int west = Add(landing, -.65f, -7.05f);
        west = Add(west, -1.2f, -5.95f);
        west = Add(west, -1.25f, -4.7f);
        plaza = Add(west, -.9f, -3f);
        int bend = Add(plaza, -1.8f, -2.1f);
        int garden = Add(bend, -2.1f, -.8f);
        int fork = Add(garden, -1.95f, 1.45f);
        int westFork = Add(fork, -3.4f, 1.9f);
        // The dock has one connection. The eastern promenade is a dead end
        // at the Bungalows, reached only from the south side of the plaza.
        int south = Add(plaza, .4f, -3.1f);
        int barTurn = Add(south, 2.35f, -3f);
        int shore = Add(barTurn, 3.25f, -2.45f);
        shore = Add(shore, 4.1f, -.85f);
        int beachFork = Add(shore, 4.75f, -.42f);

        foreach (var pair in sites)
        {
            BuildingSlot site = pair.Value;
            int level = site.Level;
            Vector3 center = site.GuestSiteCenter;
            // Each final segment is traversed in reverse on exit. Offsets are
            // measured from the fitted mesh center, not the grid selection pivot.
            int Door(int from, float x, float z) => Add(from, center.x + x, center.z + z);
            switch (pair.Key)
            {
                case ResortNeed.Rooms:
                    int lobby = Add(fork, -1.1f, 2.6f);
                    lobby = Add(lobby, .1f, 3.15f);
                    lobby = Add(lobby, 2.25f, 3.15f);
                    doors[pair.Key] = Door(lobby, -.88f, -1.18f);
                    break;
                case ResortNeed.Food:
                    int steps = Add(westFork, -4.1f, 2.45f);
                    doors[pair.Key] = Door(steps, -.28f, -1.95f - .28f * (level - 1));
                    break;
                case ResortNeed.Drinks:
                    doors[pair.Key] = Door(beachFork, level == 1 ? -1.22f : -1.28f, level == 1 ? -.6f : -.66f);
                    break;
                case ResortNeed.Relax:
                    // Follow the west promenade to the pool's north rim.
                    int pool = Add(westFork, -3.85f, .85f);
                    pool = Add(pool, -4.75f, .43f);
                    pool = Add(pool, -6.81f, .43f);
                    pool = Add(pool, -7.36f, -.02f);
                    doors[pair.Key] = Door(pool, -.9f, level == 1 ? 2.03f : 2.8f + .32f * (level - 2));
                    break;
                case ResortNeed.OceanView:
                    int huts = Add(barTurn, 2.3f, -4.8f);
                    huts = Add(huts, 2.48f, -5.93f);
                    huts = Add(huts, 3.4f, -6.92f);
                    doors[pair.Key] = Door(huts, -1.55f - .23f * (level - 1), -.65f);
                    break;
            }
        }

        // Precompute shortest routes on this small, fixed graph.
        int count = points.Count;
        next = new int[count, count];
        distance = new float[count, count];
        for (int i = 0; i < count; i++)
            for (int j = 0; j < count; j++)
                distance[i, j] = i == j ? 0f : float.PositiveInfinity;
        foreach (var (a, b) in edges)
        {
            distance[a, b] = distance[b, a] = Vector3.Distance(points[a], points[b]);
            next[a, b] = b;
            next[b, a] = a;
        }
        for (int k = 0; k < count; k++)
            for (int i = 0; i < count; i++)
                for (int j = 0; j < count; j++)
                {
                    float via = distance[i, k] + distance[k, j];
                    if (via >= distance[i, j]) continue;
                    distance[i, j] = via;
                    next[i, j] = next[i, k];
                }
    }

    private int Add(int parent, float x, float z)
    {
        int index = points.Count;
        points.Add(new Vector3(x, ground, z));
        edges.Add((parent, index));
        return index;
    }

    internal Vector3 Entrance(ResortNeed need) => points[doors[need]];

    internal bool OnDock(Vector3 position) => position.z < points[1].z;

    internal void Route(Vector3 position, ResortNeed? need, Queue<Vector3> route)
    {
        route.Clear();
        int target = need.HasValue ? doors[need.Value] : 0;
        if (OnDock(position))
        {
            // Keep the current lane even for guests from older, three-lane saves.
            if (target == 0)
            {
                route.Enqueue(new Vector3(position.x, ground, points[0].z));
                return;
            }
            route.Enqueue(points[1]);
            AppendPath(1, target, route, true);
            return;
        }
        float nearest = float.PositiveInfinity;
        int start = 0;
        Vector3 join = position;
        foreach (var (a, b) in edges)
        {
            Vector3 segment = points[b] - points[a];
            float t = Mathf.Clamp01(Vector3.Dot(position - points[a], segment) / segment.sqrMagnitude);
            Vector3 point = points[a] + segment * t;
            float gap = (position - point).sqrMagnitude;
            if (gap >= nearest) continue;
            nearest = gap;
            join = point;
            start = distance[a, target] + Vector3.Distance(point, points[a])
                < distance[b, target] + Vector3.Distance(point, points[b]) ? a : b;
        }
        if (nearest > .0001f) route.Enqueue(join);
        AppendPath(start, target, route, false);
    }

    private void AppendPath(int start, int target, Queue<Vector3> route, bool leavingDock)
    {
        var path = new List<int> { start };
        while (start != target)
        {
            start = next[start, target];
            path.Add(start);
        }
        // Keep the two streams side by side on the same western walkway.
        // Guests from the restaurant keep west, those from the bar keep east.
        int merge = target == 0 ? path.IndexOf(plaza) : -1;
        float returnOffset = merge > 0 && points[path[merge - 1]].x < points[plaza].x ? .28f : -.28f;
        for (int i = leavingDock ? 1 : 0; i < path.Count; i++)
        {
            int node = path[i];
            Vector3 point = points[node];
            if (i > 0 && i < path.Count - 1)
            {
                Vector3 incoming = (point - points[path[i - 1]]).normalized;
                Vector3 outgoing = (points[path[i + 1]] - point).normalized;
                float offset = target != 0 ? .24f : node <= plaza ? returnOffset : 0f;
                point += Vector3.Cross(Vector3.up, (incoming + outgoing).normalized) * offset;
            }
            route.Enqueue(point);
        }
    }
}
