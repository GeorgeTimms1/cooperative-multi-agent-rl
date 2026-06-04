using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class ConstrainedAStarPlanner : MonoBehaviour
{
    [Header("Sensor Settings")]
    public int numRaycasts = 12;
    public float rayDistance = 10f;
    public LayerMask obstacleMask;
    
    [Header("A* Settings")]
    public float pathfindingUpdateInterval = 1.0f;
    public float pathfindingGridSize = 2.0f;
    public int maxIterations = 500;
    
    [Header("Replanning")]
    public int replanningStepInterval = 20;
    public bool useStepBasedReplanning = true;
    
    [Header("Exploration")]
    public float explorationRadius = 15f;
    public float minExplorationDistance = 5f;
    public float maxExplorationDistance = 25f;
    
    [Header("Movement")]
    public float moveSpeed = 5f;
    public float turnSpeed = 120f;
    
    private SwarmManager swarmManager;
    private List<DroneAgent> agents;
    private PathfindingGrid3D grid;
    
    private Dictionary<DroneAgent, Vector3> agentTargets = new Dictionary<DroneAgent, Vector3>();
    private Dictionary<DroneAgent, List<Vector3>> agentPaths = new Dictionary<DroneAgent, List<Vector3>>();
    private Dictionary<DroneAgent, int> pathIndices = new Dictionary<DroneAgent, int>();
    private Dictionary<DroneAgent, HashSet<Vector3>> agentExploredAreas = new Dictionary<DroneAgent, HashSet<Vector3>>();
    private Dictionary<DroneAgent, float> lastTargetUpdate = new Dictionary<DroneAgent, float>();
    
    private Dictionary<DroneAgent, int> agentStepCounts = new Dictionary<DroneAgent, int>();
    private Dictionary<DroneAgent, int> lastReplanningStep = new Dictionary<DroneAgent, int>();
    
    private float lastUpdate = 0f;
    
    void Start()
    {
        agents = new List<DroneAgent>();
    }
    
    public void Initialize(SwarmManager manager)
    {
        swarmManager = manager;
        agents = swarmManager.GetActiveAgents();
        
        Bounds bounds = swarmManager.GetAreaBounds();
        grid = new PathfindingGrid3D(bounds, pathfindingGridSize, 10);
        
        foreach (var agent in agents)
        {
            agentExploredAreas[agent] = new HashSet<Vector3>();
            lastTargetUpdate[agent] = 0f;
            agentStepCounts[agent] = 0;
            lastReplanningStep[agent] = 0;
        }
        
        Debug.Log($"[ConstrainedA*] Initialized for {agents.Count} agents");
    }
    
    void Update()
    {
        if (swarmManager == null || Time.time - lastUpdate < pathfindingUpdateInterval)
            return;
        
        lastUpdate = Time.time;
        agents = swarmManager.GetActiveAgents();
        
        if (agents.Count == 0) return;
        
        foreach (var agent in agents)
        {
            UpdateAgent(agent);
        }
    }
    
    private void UpdateAgent(DroneAgent agent)
    {
        if (!agentStepCounts.ContainsKey(agent))
        {
            agentStepCounts[agent] = 0;
            lastReplanningStep[agent] = 0;
        }
        agentStepCounts[agent]++;
        
        bool needsReplanning = false;
        
        if (useStepBasedReplanning)
        {
            int stepsSinceLastReplan = agentStepCounts[agent] - lastReplanningStep[agent];
            if (stepsSinceLastReplan >= replanningStepInterval)
            {
                needsReplanning = true;
                lastReplanningStep[agent] = agentStepCounts[agent];
                Debug.Log($"[ConstrainedA*] Agent {agent.name} replanning after {stepsSinceLastReplan} steps");
            }
        }
        else
        {
            needsReplanning = !agentTargets.ContainsKey(agent) || 
                             Vector3.Distance(agent.transform.position, agentTargets[agent]) < 2f ||
                             Time.time - lastTargetUpdate[agent] > 5f;
        }
        
        if (needsReplanning)
        {
            SelectNewTarget(agent);
            lastTargetUpdate[agent] = Time.time;
        }
        
        if (agentTargets.ContainsKey(agent))
        {
            PlanPathToTarget(agent, agentTargets[agent]);
        }
    }
    
    private void SelectNewTarget(DroneAgent agent)
    {
        Vector3 agentPos = agent.transform.position;
        
        List<Vector3> visibleTargets = GetVisibleTargets(agent);
        List<Vector3> unexploredAreas = GetUnexploredAreas(agent);
        
        Vector3 bestTarget = Vector3.zero;
        float bestScore = float.MinValue;
        
        foreach (var target in visibleTargets)
        {
            float distance = Vector3.Distance(agentPos, target);
            float score = 100f / (distance + 1f);
            
            if (score > bestScore)
            {
                bestScore = score;
                bestTarget = target;
            }
        }
        
        if (bestTarget == Vector3.zero && unexploredAreas.Count > 0)
        {
            foreach (var area in unexploredAreas)
            {
                float distance = Vector3.Distance(agentPos, area);
                float score = 50f / (distance + 1f);
                
                if (score > bestScore)
                {
                    bestScore = score;
                    bestTarget = area;
                }
            }
        }
        
        if (bestTarget == Vector3.zero)
        {
            bestTarget = GetRandomExplorationTarget(agent);
        }
        
        agentTargets[agent] = bestTarget;
    }
    
    private List<Vector3> GetVisibleTargets(DroneAgent agent)
    {
        List<Vector3> visibleTargets = new List<Vector3>();
        
        var targets = swarmManager.GetBeaconsForAgent(agent);
        if (targets != null)
        {
            foreach (var target in targets)
            {
                float distance = Vector3.Distance(agent.transform.position, target);
                if (distance <= rayDistance)
                {
                    if (IsTargetVisible(agent.transform.position, target))
                    {
                        visibleTargets.Add(target);
                    }
                }
            }
        }
        
        return visibleTargets;
    }
    
    private bool IsTargetVisible(Vector3 from, Vector3 to)
    {
        Vector3 direction = (to - from).normalized;
        float distance = Vector3.Distance(from, to);
        
        return !Physics.Raycast(from, direction, distance, obstacleMask);
    }
    
    private List<Vector3> GetUnexploredAreas(DroneAgent agent)
    {
        List<Vector3> unexploredAreas = new List<Vector3>();
        Vector3 agentPos = agent.transform.position;
        
        for (int i = 0; i < 8; i++)
        {
            float angle = (360f / 8f) * i;
            Vector3 direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            Vector3 potentialTarget = agentPos + direction * explorationRadius;
            
            if (!HasBeenExplored(agent, potentialTarget))
            {
                if (swarmManager.IsPositionInBounds(potentialTarget))
                {
                    unexploredAreas.Add(potentialTarget);
                }
            }
        }
        
        return unexploredAreas;
    }
    
    private bool HasBeenExplored(DroneAgent agent, Vector3 position)
    {
        if (!agentExploredAreas.ContainsKey(agent))
            return false;
        
        foreach (var exploredPos in agentExploredAreas[agent])
        {
            if (Vector3.Distance(position, exploredPos) < minExplorationDistance)
            {
                return true;
            }
        }
        
        return false;
    }
    
    private Vector3 GetRandomExplorationTarget(DroneAgent agent)
    {
        Vector3 agentPos = agent.transform.position;
        
        Vector2 randomCircle = Random.insideUnitCircle.normalized * Random.Range(minExplorationDistance, maxExplorationDistance);
        Vector3 randomTarget = agentPos + new Vector3(randomCircle.x, 0, randomCircle.y);
        
        if (!swarmManager.IsPositionInBounds(randomTarget))
        {
            randomTarget = swarmManager.GetAreaBounds().center;
        }
        
        return randomTarget;
    }
    
    private void PlanPathToTarget(DroneAgent agent, Vector3 target)
    {
        Vector3 start = agent.transform.position;
        
        List<Vector3> path = FindPathWithLimitedInfo(start, target, agent);
        
        if (path.Count > 0)
        {
            agentPaths[agent] = path;
            pathIndices[agent] = 0;
        }
    }
    
    private List<Vector3> FindPathWithLimitedInfo(Vector3 start, Vector3 goal, DroneAgent agent)
    {
        Vector3Int startGrid = grid.WorldToGrid(start);
        Vector3Int goalGrid = grid.WorldToGrid(goal);
        
        if (!grid.IsValidPosition(startGrid) || !grid.IsValidPosition(goalGrid))
        {
            return CreateDirectPath(start, goal);
        }
        
        MarkDiscoveredObstacles(agent);
        
        List<PathfindingNode3D> openList = new List<PathfindingNode3D>();
        HashSet<Vector3Int> closedList = new HashSet<Vector3Int>();
        Dictionary<Vector3Int, PathfindingNode3D> nodeDict = new Dictionary<Vector3Int, PathfindingNode3D>();
        
        PathfindingNode3D startNode = new PathfindingNode3D(startGrid, 0, Heuristic(startGrid, goalGrid), null);
        openList.Add(startNode);
        nodeDict[startGrid] = startNode;
        
        int iterations = 0;
        
        while (openList.Count > 0 && iterations < maxIterations)
        {
            iterations++;
            
            PathfindingNode3D current = openList[0];
            for (int i = 1; i < openList.Count; i++)
            {
                if (openList[i].fCost < current.fCost ||
                    (openList[i].fCost == current.fCost && openList[i].hCost < current.hCost))
                {
                    current = openList[i];
                }
            }
            
            openList.Remove(current);
            closedList.Add(current.position);
            
            if (current.position == goalGrid)
            {
                return ReconstructPath(current);
            }
            
            foreach (var neighborPos in GetNeighbors(current.position))
            {
                if (!grid.IsValidPosition(neighborPos) || 
                    closedList.Contains(neighborPos) ||
                    IsObstacleDiscovered(neighborPos, agent))
                    continue;
                
                float moveCost = Vector3Int.Distance(current.position, neighborPos);
                float newG = current.gCost + moveCost;
                
                if (!nodeDict.ContainsKey(neighborPos))
                {
                    PathfindingNode3D neighbor = new PathfindingNode3D(
                        neighborPos, newG, Heuristic(neighborPos, goalGrid), current);
                    openList.Add(neighbor);
                    nodeDict[neighborPos] = neighbor;
                }
                else if (newG < nodeDict[neighborPos].gCost)
                {
                    PathfindingNode3D neighbor = nodeDict[neighborPos];
                    neighbor.gCost = newG;
                    neighbor.fCost = newG + neighbor.hCost;
                    neighbor.parent = current;
                    
                    if (!openList.Contains(neighbor))
                        openList.Add(neighbor);
                }
            }
        }
        
        return CreateDirectPath(start, goal);
    }
    
    private void MarkDiscoveredObstacles(DroneAgent agent)
    {
        Vector3 agentPos = agent.transform.position;
        
        for (int i = 0; i < numRaycasts; i++)
        {
            float angle = (360f / numRaycasts) * i;
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            
            if (Physics.Raycast(agentPos, dir, out RaycastHit hitInfo, rayDistance, obstacleMask))
            {
                Vector3 hitPoint = hitInfo.point;
                Vector3 cellSize = new Vector3(pathfindingGridSize, pathfindingGridSize, pathfindingGridSize);
                Bounds obstacleBounds = new Bounds(hitPoint, cellSize);
                grid.MarkObstacle(obstacleBounds);
            }
        }
    }
    
    private bool IsObstacleDiscovered(Vector3Int gridPos, DroneAgent agent)
    {
        return grid.IsObstacle(gridPos);
    }
    
    private float Heuristic(Vector3Int from, Vector3Int to)
    {
        return Vector3Int.Distance(from, to);
    }
    
    private List<Vector3Int> GetNeighbors(Vector3Int pos)
    {
        List<Vector3Int> neighbors = new List<Vector3Int>();
        
        for (int x = -1; x <= 1; x++)
        {
            for (int z = -1; z <= 1; z++)
            {
                if (x == 0 && z == 0) continue;
                
                Vector3Int neighbor = new Vector3Int(pos.x + x, pos.y, pos.z + z);
                neighbors.Add(neighbor);
            }
        }
        
        return neighbors;
    }
    
    private List<Vector3> ReconstructPath(PathfindingNode3D goalNode)
    {
        List<Vector3> path = new List<Vector3>();
        PathfindingNode3D current = goalNode;
        
        while (current != null)
        {
            path.Add(grid.GridToWorld(current.position));
            current = current.parent;
        }
        
        path.Reverse();
        return path;
    }
    
    private List<Vector3> CreateDirectPath(Vector3 start, Vector3 goal)
    {
        return new List<Vector3> { start, goal };
    }
    
    public Vector3 GetNextWaypoint(DroneAgent agent)
    {
        if (agentPaths.ContainsKey(agent) && pathIndices.ContainsKey(agent))
        {
            var path = agentPaths[agent];
            var index = pathIndices[agent];
            
            if (index < path.Count)
            {
                return path[index];
            }
        }
        
        return agent.transform.position;
    }
    
    public void AdvanceWaypoint(DroneAgent agent)
    {
        if (pathIndices.ContainsKey(agent))
        {
            pathIndices[agent]++;
            
            if (agentPaths.ContainsKey(agent) && pathIndices[agent] < agentPaths[agent].Count)
            {
                Vector3 exploredPos = agentPaths[agent][pathIndices[agent] - 1];
                if (!agentExploredAreas.ContainsKey(agent))
                    agentExploredAreas[agent] = new HashSet<Vector3>();
                agentExploredAreas[agent].Add(exploredPos);
            }
        }
    }
    
    public bool HasReachedTarget(DroneAgent agent)
    {
        if (!agentPaths.ContainsKey(agent) || !pathIndices.ContainsKey(agent))
            return false;
        
        var path = agentPaths[agent];
        var index = pathIndices[agent];
        
        return index >= path.Count;
    }
}

public class PathfindingNode3D
{
    public Vector3Int position;
    public float gCost;
    public float hCost;
    public float fCost;
    public PathfindingNode3D parent;
    
    public PathfindingNode3D(Vector3Int pos, float g, float h, PathfindingNode3D p)
    {
        position = pos;
        gCost = g;
        hCost = h;
        fCost = g + h;
        parent = p;
    }
}

public class PathfindingGrid3D
{
    private bool[,,] obstacles;
    private Bounds bounds;
    private float cellSize;
    private int width, height, depth;
    private Vector3 origin;
    
    public PathfindingGrid3D(Bounds b, float size, int maxLayers)
    {
        bounds = b;
        cellSize = size;
        
        width = Mathf.CeilToInt(b.size.x / size);
        depth = Mathf.CeilToInt(b.size.z / size);
        height = Mathf.Min(Mathf.CeilToInt(b.size.y / size), maxLayers);
        
        origin = b.min;
        obstacles = new bool[width, height, depth];
        
        Debug.Log($"[Grid] {width}x{height}x{depth} = {width * height * depth} cells");
    }
    
    public Vector3Int WorldToGrid(Vector3 worldPos)
    {
        Vector3 local = worldPos - origin;
        return new Vector3Int(
            Mathf.Clamp(Mathf.FloorToInt(local.x / cellSize), 0, width - 1),
            Mathf.Clamp(Mathf.FloorToInt(local.y / cellSize), 0, height - 1),
            Mathf.Clamp(Mathf.FloorToInt(local.z / cellSize), 0, depth - 1)
        );
    }
    
    public Vector3 GridToWorld(Vector3Int gridPos)
    {
        return origin + new Vector3(
            (gridPos.x + 0.5f) * cellSize,
            (gridPos.y + 0.5f) * cellSize,
            (gridPos.z + 0.5f) * cellSize
        );
    }
    
    public bool IsValidPosition(Vector3Int pos)
    {
        return pos.x >= 0 && pos.x < width &&
               pos.y >= 0 && pos.y < height &&
               pos.z >= 0 && pos.z < depth;
    }
    
    public bool IsObstacle(Vector3Int pos)
    {
        if (!IsValidPosition(pos)) return true;
        return obstacles[pos.x, pos.y, pos.z];
    }
    
    public void MarkObstacle(Bounds obstacleBounds)
    {
        Vector3Int min = WorldToGrid(obstacleBounds.min);
        Vector3Int max = WorldToGrid(obstacleBounds.max);
        
        for (int x = min.x; x <= max.x; x++)
        {
            for (int y = min.y; y <= max.y; y++)
            {
                for (int z = min.z; z <= max.z; z++)
                {
                    if (IsValidPosition(new Vector3Int(x, y, z)))
                    {
                        obstacles[x, y, z] = true;
                    }
                }
            }
        }
    }
    
    public int GetTotalCells() => width * height * depth;
    public string GetDimensions() => $"{width}x{height}x{depth}";
}
