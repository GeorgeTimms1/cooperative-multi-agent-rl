using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cached sensor system to reduce raycast overhead across all agents
/// Provides shared sensor data with intelligent caching and batching
/// </summary>
public class CachedSensorSystem : MonoBehaviour
{
    [Header("Sensor Configuration")]
    public int numRaycasts = 12;
    public float rayDistance = 10f;
    public LayerMask obstacleMask;
    public float cacheTimeout = 0.1f; // 10 FPS updates
    public float batchUpdateInterval = 0.05f; // 20 FPS batch updates
    
    [Header("Performance")]
    public bool enableBatching = true;
    public bool enableCaching = true;
    public int maxCacheSize = 1000;
    
    // Cache for raycast results
    private Dictionary<Vector3, CachedRaycastResult> raycastCache = new Dictionary<Vector3, CachedRaycastResult>();
    private Dictionary<Vector3, CachedTargetInfo> targetCache = new Dictionary<Vector3, CachedTargetInfo>();
    
    // Batch processing
    private List<Vector3> pendingRaycastPositions = new List<Vector3>();
    private List<Vector3> pendingTargetChecks = new List<Vector3>();
    private float lastBatchUpdate = 0f;
    
    // Performance tracking
    private int cacheHits = 0;
    private int cacheMisses = 0;
    private int totalRaycasts = 0;
    
    // Singleton pattern for global access
    private static CachedSensorSystem instance;
    public static CachedSensorSystem Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<CachedSensorSystem>();
                if (instance == null)
                {
                    GameObject go = new GameObject("CachedSensorSystem");
                    instance = go.AddComponent<CachedSensorSystem>();
                }
            }
            return instance;
        }
    }
    
    void Start()
    {
        // Initialize cache with reasonable capacity
        raycastCache = new Dictionary<Vector3, CachedRaycastResult>(maxCacheSize);
        targetCache = new Dictionary<Vector3, CachedTargetInfo>(maxCacheSize);
        
        Debug.Log($"[CachedSensorSystem] Initialized with {numRaycasts} rays, {rayDistance}m range, {cacheTimeout}s timeout");
    }
    
    void Update()
    {
        if (enableBatching && Time.time - lastBatchUpdate >= batchUpdateInterval)
        {
            ProcessBatchRaycasts();
            ProcessBatchTargetChecks();
            lastBatchUpdate = Time.time;
        }
        
        // Clean expired cache entries
        CleanExpiredCache();
    }
    
    /// <summary>
    /// Get sensor observations for an agent position with caching
    /// </summary>
    public SensorObservations GetSensorObservations(Vector3 agentPosition, SwarmManager swarmManager)
    {
        var observations = new SensorObservations();
        
        // Get cached raycast data
        observations.raycastDistances = GetCachedRaycastData(agentPosition);
        
        // Get cached target information
        observations.visibleTargets = GetCachedTargetData(agentPosition, swarmManager);
        
        // Get agent state
        observations.agentPosition = agentPosition;
        observations.agentVelocity = Vector3.zero; // Will be filled by caller
        
        return observations;
    }
    
    /// <summary>
    /// Get cached raycast data for a position
    /// </summary>
    private float[] GetCachedRaycastData(Vector3 position)
    {
        float[] distances = new float[numRaycasts];
        
        for (int i = 0; i < numRaycasts; i++)
        {
            float angle = (360f / numRaycasts) * i;
            Vector3 direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            Vector3 rayKey = position + direction * 0.1f; // Small offset for cache key
            
            if (enableCaching && raycastCache.TryGetValue(rayKey, out CachedRaycastResult cachedResult))
            {
                if (Time.time - cachedResult.timestamp < cacheTimeout)
                {
                    distances[i] = cachedResult.distance;
                    cacheHits++;
                    continue;
                }
            }
            
            // Perform raycast and cache result
            bool hit = Physics.Raycast(position, direction, out RaycastHit hitInfo, rayDistance, obstacleMask);
            float distance = hit ? hitInfo.distance / rayDistance : 1f;
            distances[i] = distance;
            
            if (enableCaching)
            {
                raycastCache[rayKey] = new CachedRaycastResult
                {
                    distance = distance,
                    timestamp = Time.time
                };
                cacheMisses++;
            }
            
            totalRaycasts++;
        }
        
        return distances;
    }
    
    /// <summary>
    /// Get cached target information for a position
    /// </summary>
    private List<Vector3> GetCachedTargetData(Vector3 position, SwarmManager swarmManager)
    {
        if (enableCaching && targetCache.TryGetValue(position, out CachedTargetInfo cachedTargets))
        {
            if (Time.time - cachedTargets.timestamp < cacheTimeout)
            {
                cacheHits++;
                return cachedTargets.visibleTargets;
            }
        }
        
        // Get visible targets within sensor range
        List<Vector3> visibleTargets = new List<Vector3>();
        var allTargets = swarmManager.GetBeaconsForAgent(null);
        
        foreach (var target in allTargets)
        {
            float distance = Vector3.Distance(position, target);
            if (distance <= rayDistance)
            {
                // Check if target is visible (not blocked by obstacles)
                Vector3 direction = (target - position).normalized;
                if (!Physics.Raycast(position, direction, distance, obstacleMask))
                {
                    visibleTargets.Add(target);
                }
            }
        }
        
        if (enableCaching)
        {
            targetCache[position] = new CachedTargetInfo
            {
                visibleTargets = visibleTargets,
                timestamp = Time.time
            };
            cacheMisses++;
        }
        
        return visibleTargets;
    }
    
    /// <summary>
    /// Batch process multiple raycast positions
    /// </summary>
    public void QueueRaycastBatch(Vector3 position)
    {
        if (enableBatching)
        {
            pendingRaycastPositions.Add(position);
        }
    }
    
    /// <summary>
    /// Batch process multiple target checks
    /// </summary>
    public void QueueTargetBatch(Vector3 position)
    {
        if (enableBatching)
        {
            pendingTargetChecks.Add(position);
        }
    }
    
    private void ProcessBatchRaycasts()
    {
        if (pendingRaycastPositions.Count == 0) return;
        
        // Process all pending raycast positions
        foreach (var position in pendingRaycastPositions)
        {
            GetCachedRaycastData(position);
        }
        
        pendingRaycastPositions.Clear();
    }
    
    private void ProcessBatchTargetChecks()
    {
        if (pendingTargetChecks.Count == 0) return;
        
        // Process all pending target checks
        var swarmManager = FindFirstObjectByType<SwarmManager>();
        if (swarmManager != null)
        {
            foreach (var position in pendingTargetChecks)
            {
                GetCachedTargetData(position, swarmManager);
            }
        }
        
        pendingTargetChecks.Clear();
    }
    
    private void CleanExpiredCache()
    {
        float currentTime = Time.time;
        
        // Clean raycast cache
        var expiredRaycastKeys = new List<Vector3>();
        foreach (var kvp in raycastCache)
        {
            if (currentTime - kvp.Value.timestamp > cacheTimeout)
            {
                expiredRaycastKeys.Add(kvp.Key);
            }
        }
        
        foreach (var key in expiredRaycastKeys)
        {
            raycastCache.Remove(key);
        }
        
        // Clean target cache
        var expiredTargetKeys = new List<Vector3>();
        foreach (var kvp in targetCache)
        {
            if (currentTime - kvp.Value.timestamp > cacheTimeout)
            {
                expiredTargetKeys.Add(kvp.Key);
            }
        }
        
        foreach (var key in expiredTargetKeys)
        {
            targetCache.Remove(key);
        }
    }
    
    /// <summary>
    /// Get performance statistics
    /// </summary>
    public SensorPerformanceStats GetPerformanceStats()
    {
        return new SensorPerformanceStats
        {
            cacheHits = cacheHits,
            cacheMisses = cacheMisses,
            totalRaycasts = totalRaycasts,
            cacheHitRate = cacheHits / (float)(cacheHits + cacheMisses),
            raycastCacheSize = raycastCache.Count,
            targetCacheSize = targetCache.Count
        };
    }
    
    /// <summary>
    /// Clear all caches
    /// </summary>
    public void ClearCaches()
    {
        raycastCache.Clear();
        targetCache.Clear();
        cacheHits = 0;
        cacheMisses = 0;
        totalRaycasts = 0;
    }
}

/// <summary>
/// Cached raycast result
/// </summary>
[System.Serializable]
public struct CachedRaycastResult
{
    public float distance;
    public float timestamp;
}

/// <summary>
/// Cached target information
/// </summary>
[System.Serializable]
public struct CachedTargetInfo
{
    public List<Vector3> visibleTargets;
    public float timestamp;
}

/// <summary>
/// Complete sensor observations for an agent
/// </summary>
[System.Serializable]
public struct SensorObservations
{
    public float[] raycastDistances;
    public List<Vector3> visibleTargets;
    public Vector3 agentPosition;
    public Vector3 agentVelocity;
}

/// <summary>
/// Performance statistics for the sensor system
/// </summary>
[System.Serializable]
public struct SensorPerformanceStats
{
    public int cacheHits;
    public int cacheMisses;
    public int totalRaycasts;
    public float cacheHitRate;
    public int raycastCacheSize;
    public int targetCacheSize;
}
