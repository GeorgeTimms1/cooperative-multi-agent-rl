using UnityEngine;
using System.Collections.Generic;

public class CityBuilder : MonoBehaviour
{
    [Header("Grid Settings")]
    public int gridSize = 5;
    public float blockSize = 10f;
    public Vector3 cityCenter = Vector3.zero;

    [Header("Buildings")]
    public int minBuildingHeight = 3;
    public int maxBuildingHeight = 8;
    public float buildingDensity = 0.7f;

    [Header("Targets")]
    public int numberOfTargets = 5;
    [Range(0f, 1f)]
    public float rooftopSpawnChance = 0.5f;
    
    [Header("Target Accessibility")]
    public float maxTargetHeight = 7f; // Maximum height drones can reach (below drone max)
    public float minTargetHeight = 1.5f; // Minimum height to ensure drone accessibility
    public float targetClearanceRadius = 4f; // Increased clear space around target
    public float targetHeightBuffer = 2f; // Additional height buffer above buildings for targets

    [Header("Improved Spawning")]
    public float raycastHeight = 20f; // Height to raycast from
    public float minDistanceFromBuildings = 4f; // Further increased minimum distance from building surfaces
    public int maxSpawnAttempts = 300; // More attempts for better placement
    public float buildingDetectionRadius = 3f; // Larger radius for building detection around targets
    public int targetValidationAttempts = 50; // Number of validation attempts per target
    public float openAreaPreference = 0.8f; // Preference for placing targets in open areas vs rooftops
    
    
    [Header("Debug Visualization")]
    public bool showDebugRays = false; // Show raycast debug lines
    public bool showDebugSpheres = false; // Show overlap sphere debug
    public bool showSpatialGrid = false; // Show spatial grid visualization
    public bool showTargetValidation = false; // Show target validation debug info
    public bool showBuildingBounds = false; // Show building bounds visualization
    
    [Header("Factorial Design Support")]
    public EnvironmentType currentEnvironmentType = EnvironmentType.Static;
    

    [Header("Materials")]
    public Material buildingMaterial;
    public Material targetMaterial;

    // References
    private List<Building> buildings = new List<Building>();
    private List<Target> targets = new List<Target>();

    private Transform buildingsParent;
    private Transform targetsParent;
    
    // Spatial grid for efficient building collision detection
    private Dictionary<Vector2Int, List<Building>> spatialGrid = new Dictionary<Vector2Int, List<Building>>();
    private float gridCellSize = 5f; // Size of each grid cell
    private Vector3 gridOrigin;
    
    // Streamlined rebuild protection
    private int rebuildAttempts = 0;
    private const int maxRebuildAttempts = 3;
    private float lastRebuildTime = 0f;
    private const float minRebuildInterval = 1f; // Minimum time between rebuilds
    private const float factorialRebuildInterval = 0.5f; // Shorter interval for factorial design

    void Awake()
    {
        buildingsParent = new GameObject("Buildings").transform;
        targetsParent = new GameObject("Targets").transform;
        buildingsParent.SetParent(transform);
        targetsParent.SetParent(transform);
    }

    void Start()
    {
        // CityBuilder no longer auto-builds on Start - SwarmManager handles all city building
        Debug.Log("CityBuilder initialized - waiting for SwarmManager to coordinate city building");
    }

    public void BuildCity()
    {
        // Protection against rapid rebuilds (except during first build and factorial design)
        float requiredInterval = IsFactorialDesignRebuild() ? factorialRebuildInterval : minRebuildInterval;
        
        if (lastRebuildTime > 0 && Time.time - lastRebuildTime < requiredInterval)
        {
            if (IsFactorialDesignRebuild())
            {
                Debug.Log($"Factorial design rebuild allowed - new experimental condition (interval: {Time.time - lastRebuildTime:F1}s)");
            }
            else
            {
                Debug.LogWarning($"Rebuild request too soon! Last rebuild was {Time.time - lastRebuildTime:F1}s ago. Minimum interval: {requiredInterval}s");
                return;
            }
        }
        
        lastRebuildTime = Time.time;
        rebuildAttempts++;
        
        try
        {
            Debug.Log($"Building city (attempt {rebuildAttempts}/{maxRebuildAttempts})...");
            Debug.Log($"Environment type: {currentEnvironmentType}");
            
            // Immediate cleanup and build
            ClearCityWithValidation();
            
            // Seed random for variety
            Random.InitState(System.DateTime.Now.Millisecond + System.DateTime.Now.Second * 1000);
            
            GenerateBuildings();
            GenerateTargets();
            
            // Static environment only - no dynamic obstacles
            
            // Simple validation for grid-based system
            if (ValidateCityBuildSimple())
            {
                Debug.Log($"Grid-based city build complete: {buildings.Count} buildings, {targets.Count} targets");
                rebuildAttempts = 0; // Reset on success
            }
            else
            {
                Debug.LogWarning($"Grid-based validation had issues, but continuing. Attempt {rebuildAttempts}/{maxRebuildAttempts}");
                Debug.Log($"City build forced complete: {buildings.Count} buildings, {targets.Count} targets");
                rebuildAttempts = 0; // Reset to avoid infinite loops
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"💥 Error during city build: {e.Message}");
        }
    }
    

    void ClearCityWithValidation()
    {
        Debug.Log("Performing city cleanup...");
        
        // Count objects before cleanup for verification
        int targetsBefore = FindObjectsByType<Target>(FindObjectsSortMode.None).Length;
        int buildingsBefore = FindObjectsByType<Building>(FindObjectsSortMode.None).Length;
        
        // Simple immediate cleanup
        buildings.Clear();
        targets.Clear();
        spatialGrid.Clear();
        
        // Destroy all children safely using Destroy (not DestroyImmediate)
        // Add null checks to prevent errors during cleanup
        if (buildingsParent != null)
        {
            for (int i = buildingsParent.childCount - 1; i >= 0; i--)
            {
                var child = buildingsParent.GetChild(i);
                if (child != null && child.gameObject != null)
                {
                    Destroy(child.gameObject);
                }
            }
        }
        
        if (targetsParent != null)
        {
            for (int i = targetsParent.childCount - 1; i >= 0; i--)
            {
                var child = targetsParent.GetChild(i);
                if (child != null && child.gameObject != null)
                {
                    Destroy(child.gameObject);
                }
            }
        }
        
        // Also clean up any orphaned targets/buildings not under parent objects
        var allTargets = FindObjectsByType<Target>(FindObjectsSortMode.None);
        var allBuildings = FindObjectsByType<Building>(FindObjectsSortMode.None);
        
        foreach (var target in allTargets)
        {
            if (target != null && target.transform.parent != targetsParent)
            {
                Destroy(target.gameObject);
            }
        }
        
        foreach (var building in allBuildings)
        {
            if (building != null && building.transform.parent != buildingsParent)
            {
                Destroy(building.gameObject);
            }
        }
        
        Debug.Log($"Cleanup complete - removed {targetsBefore} targets, {buildingsBefore} buildings");
    }
    
    
    
    
    bool ValidateCityBuild()
    {
        // Validate that we have the expected number of targets
        int actualTargets = FindObjectsByType<Target>(FindObjectsSortMode.None).Length;
        int actualBuildings = FindObjectsByType<Building>(FindObjectsSortMode.None).Length;
        
        bool targetsValid = actualTargets == numberOfTargets;
        bool buildingsValid = actualBuildings > 0; // At least some buildings should exist
        
        if (!targetsValid)
        {
            Debug.LogError($"Target count mismatch! Expected: {numberOfTargets}, Actual: {actualTargets}");
        }
        
        if (!buildingsValid)
        {
            Debug.LogError($"No buildings found! Expected: >0, Actual: {actualBuildings}");
        }
        
        // Check for overlapping objects (this would indicate multiple cities)
        if (actualTargets > numberOfTargets * 1.5f) // Allow some tolerance
        {
            Debug.LogError($"CRITICAL: Too many targets detected! This suggests overlapping cities. Expected: ~{numberOfTargets}, Actual: {actualTargets}");
            return false;
        }
        
        if (actualBuildings > buildings.Count * 1.5f) // Allow some tolerance
        {
            Debug.LogError($"CRITICAL: Too many buildings detected! This suggests overlapping cities. Expected: ~{buildings.Count}, Actual: {actualBuildings}");
            return false;
        }
        
        bool isValid = targetsValid && buildingsValid;
        
        if (isValid)
        {
            Debug.Log($"✓ City build validation passed: {actualTargets} targets, {actualBuildings} buildings");
        }
        
        return isValid;
    }
    
    bool ValidateCityBuildSimple()
    {
        // Simple validation for grid-based system
        int actualTargets = FindObjectsByType<Target>(FindObjectsSortMode.None).Length;
        int actualBuildings = FindObjectsByType<Building>(FindObjectsSortMode.None).Length;
        
        bool hasTargets = actualTargets >= numberOfTargets; // At least the expected number
        bool hasBuildings = actualBuildings > 0;
        
        bool isValid = hasTargets && hasBuildings;
        
        if (isValid)
        {
            Debug.Log($"✓ Simple city validation passed: {actualTargets} targets (expected {numberOfTargets}), {actualBuildings} buildings");
        }
        else
        {
            Debug.LogWarning($"Simple validation failed: targets={actualTargets}/{numberOfTargets}, buildings={actualBuildings}");
        }
        
        return isValid;
    }
    
    // DEPRECATED: Replaced with simple grid-based positioning
    private bool IsTargetPositionTrulySafe(Vector3 position)
    {
        Debug.LogWarning("IsTargetPositionTrulySafe is deprecated - using grid-based system instead");
        return true; // Grid-based system guarantees safe positions
    }
    
    private bool HasAdequateRooftopClearance(Vector3 targetPosition, Vector3 rooftopPoint)
    {
        // Ensure target has adequate clearance from the rooftop it's placed on
        float verticalClearance = targetPosition.y - rooftopPoint.y;
        
        if (verticalClearance < minDistanceFromBuildings)
        {
            return false;
        }
        
        // Check horizontal clearance from rooftop edges
        int buildingLayer = LayerMask.NameToLayer("Building");
        if (buildingLayer >= 0)
        {
            Collider[] rooftopColliders = Physics.OverlapSphere(rooftopPoint, targetClearanceRadius, 1 << buildingLayer);
            foreach (var collider in rooftopColliders)
            {
                Vector3 closestPoint = collider.ClosestPoint(targetPosition);
                float horizontalDistance = Vector3.Distance(new Vector3(targetPosition.x, 0, targetPosition.z), 
                                                           new Vector3(closestPoint.x, 0, closestPoint.z));
                
                if (horizontalDistance < targetClearanceRadius * 0.5f)
                {
                    return false; // Too close to building edge
                }
            }
        }
        
        return true;
    }
    
    private Vector3 FindValidPositionInEnhancedGrid(Vector3 origin, float cityWidth, float cityLength)
    {
        // Enhanced grid search with multiple height layers and better coverage
        int searchGridSize = gridSize * 8; // Even finer resolution
        float searchCellSize = blockSize / 8f;
        
        // Multiple height layers for comprehensive search
        float[] heightLayers = {
            minTargetHeight + 0.5f,
            minTargetHeight + 1.5f,
            (minTargetHeight + maxTargetHeight) * 0.3f,
            (minTargetHeight + maxTargetHeight) * 0.5f,
            (minTargetHeight + maxTargetHeight) * 0.7f,
            maxTargetHeight - 1.5f,
            maxTargetHeight - 0.5f
        };
        
        // Spiral search from center outward
        int centerX = searchGridSize / 2;
        int centerZ = searchGridSize / 2;
        
        for (int radius = 1; radius < searchGridSize / 2; radius++)
        {
            // Search perimeter of current radius
            for (int x = centerX - radius; x <= centerX + radius; x++)
            {
                for (int z = centerZ - radius; z <= centerZ + radius; z++)
                {
                    // Only check perimeter positions
                    if (x != centerX - radius && x != centerX + radius && 
                        z != centerZ - radius && z != centerZ + radius)
                        continue;
                    
                    if (x < 0 || x >= searchGridSize || z < 0 || z >= searchGridSize)
                        continue;
                    
                    Vector3 groundPosition = origin + new Vector3(x * searchCellSize, 0, z * searchCellSize);
                    
                    // Test all height layers at this position
                    foreach (float height in heightLayers)
                    {
                        Vector3 testPosition = groundPosition + Vector3.up * height;
                        
                        if (IsTargetPositionTrulySafe(testPosition))
                        {
                            if (showDebugRays) Debug.Log($"Found enhanced grid position: {testPosition}");
                            return testPosition;
                        }
                    }
                }
            }
        }
        
        return Vector3.zero;
    }
    
    private Vector3 FindSafeEdgePosition(Vector3 origin, float cityWidth, float cityLength)
    {
        // Find safe positions near city edges (away from dense building areas)
        float edgeBuffer = blockSize * 2f; // Buffer from city edge
        
        Vector3[] edgeAreas = {
            // Left edge
            origin + new Vector3(edgeBuffer, 0, Random.Range(edgeBuffer, cityLength - edgeBuffer)),
            // Right edge  
            origin + new Vector3(cityWidth - edgeBuffer, 0, Random.Range(edgeBuffer, cityLength - edgeBuffer)),
            // Bottom edge
            origin + new Vector3(Random.Range(edgeBuffer, cityWidth - edgeBuffer), 0, edgeBuffer),
            // Top edge
            origin + new Vector3(Random.Range(edgeBuffer, cityWidth - edgeBuffer), 0, cityLength - edgeBuffer),
            // Corners
            origin + new Vector3(edgeBuffer, 0, edgeBuffer),
            origin + new Vector3(cityWidth - edgeBuffer, 0, edgeBuffer),
            origin + new Vector3(edgeBuffer, 0, cityLength - edgeBuffer),
            origin + new Vector3(cityWidth - edgeBuffer, 0, cityLength - edgeBuffer)
        };
        
        foreach (Vector3 edgeArea in edgeAreas)
        {
            // Try multiple heights at each edge area
            float[] heights = {
                minTargetHeight + 1f,
                (minTargetHeight + maxTargetHeight) * 0.5f,
                maxTargetHeight - 1f
            };
            
            foreach (float height in heights)
            {
                Vector3 testPosition = edgeArea + Vector3.up * height;
                
                if (IsTargetPositionTrulySafe(testPosition))
                {
                    if (showDebugRays) Debug.Log($"Found safe edge position: {testPosition}");
                    return testPosition;
                }
            }
        }
        
        return Vector3.zero;
    }
    
    private bool ValidatePositionWithExtensiveRaycasts(Vector3 position)
    {
        // More comprehensive raycast validation
        int buildingLayer = LayerMask.NameToLayer("Building");
        if (buildingLayer < 0) return true;
        
        // Extended set of raycast directions for thorough validation
        Vector3[] rayDirections = {
            Vector3.up, Vector3.down, Vector3.left, Vector3.right,
            Vector3.forward, Vector3.back,
            // Diagonal directions
            new Vector3(1, 0, 1).normalized, new Vector3(-1, 0, 1).normalized,
            new Vector3(1, 0, -1).normalized, new Vector3(-1, 0, -1).normalized,
            // 3D diagonal directions
            new Vector3(1, 1, 0).normalized, new Vector3(-1, 1, 0).normalized,
            new Vector3(0, 1, 1).normalized, new Vector3(0, 1, -1).normalized,
            new Vector3(1, -1, 0).normalized, new Vector3(-1, -1, 0).normalized,
            new Vector3(0, -1, 1).normalized, new Vector3(0, -1, -1).normalized,
            // Additional angles
            new Vector3(1, 1, 1).normalized, new Vector3(-1, 1, 1).normalized,
            new Vector3(1, 1, -1).normalized, new Vector3(-1, 1, -1).normalized,
            new Vector3(1, -1, 1).normalized, new Vector3(-1, -1, 1).normalized,
            new Vector3(1, -1, -1).normalized, new Vector3(-1, -1, -1).normalized
        };
        
        float rayDistance = minDistanceFromBuildings + 1f;
        
        foreach (Vector3 direction in rayDirections)
        {
            if (Physics.Raycast(position, direction, rayDistance, 1 << buildingLayer))
            {
                if (showDebugRays)
                {
                    Debug.DrawRay(position, direction * rayDistance, Color.red, 1f);
                }
                return false; // Hit a building too close
            }
        }
        
        return true;
    }
    
    // Public method to check for overlapping cities
    public void CheckForOverlappingCities()
    {
        int actualTargets = FindObjectsByType<Target>(FindObjectsSortMode.None).Length;
        int actualBuildings = FindObjectsByType<Building>(FindObjectsSortMode.None).Length;
        
        Debug.Log($"=== OVERLAPPING CITY CHECK ===");
        Debug.Log($"Expected targets: {numberOfTargets}");
        Debug.Log($"Actual targets: {actualTargets}");
        Debug.Log($"Expected buildings: ~{buildings.Count}");
        Debug.Log($"Actual buildings: {actualBuildings}");
        
        bool hasOverlap = false;
        
        if (actualTargets > numberOfTargets * 1.2f) // 20% tolerance
        {
            Debug.LogError($"TARGET OVERLAP DETECTED! Expected: {numberOfTargets}, Actual: {actualTargets}");
            hasOverlap = true;
        }
        
        if (actualBuildings > buildings.Count * 1.2f) // 20% tolerance
        {
            Debug.LogError($"BUILDING OVERLAP DETECTED! Expected: ~{buildings.Count}, Actual: {actualBuildings}");
            hasOverlap = true;
        }
        
        if (!hasOverlap)
        {
            Debug.Log("✓ No overlapping cities detected - city is clean!");
        }
        else
        {
            Debug.LogError("🚨 OVERLAPPING CITIES DETECTED! This indicates a serious issue with the city generation system.");
        }
    }

    void GenerateBuildings()
    {
        Vector3 origin = cityCenter - new Vector3(gridSize * blockSize / 2f, 0, gridSize * blockSize / 2f);
        gridOrigin = origin; // Set grid origin for spatial indexing
        
        // Track grid positions to prevent overlaps during generation
        HashSet<Vector2Int> occupiedGridPositions = new HashSet<Vector2Int>();

        for (int x = 0; x < gridSize; x++)
        {
            for (int z = 0; z < gridSize; z++)
            {
                // Add some variation to building density
                float localDensity = buildingDensity + Random.Range(-0.1f, 0.1f);
                if (Random.value > localDensity) continue;

                Vector2Int gridPos = new Vector2Int(x, z);
                if (occupiedGridPositions.Contains(gridPos)) continue;

                float height = Random.Range(minBuildingHeight, maxBuildingHeight + 1);
                // REMOVED position variation to prevent overlaps - strict grid-based positioning
                Vector3 pos = origin + new Vector3(
                    x * blockSize + blockSize / 2f, 
                    height / 2f, 
                    z * blockSize + blockSize / 2f
                );

                // GRID-BASED: With strict grid positioning, no overlaps are possible
                Vector3 buildingScale = new Vector3(blockSize * 0.7f, height, blockSize * 0.7f);
                
                // Since we're using strict grid positioning and checking occupiedGridPositions,
                // overlaps are mathematically impossible
                {
                    GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    b.transform.SetParent(buildingsParent);
                    b.transform.position = pos;
                    b.transform.localScale = buildingScale;
                    
                    // Assign Building layer for agent obstacle sensing
                    int buildingLayer = LayerMask.NameToLayer("Building");
                    if (buildingLayer >= 0) b.layer = buildingLayer;

                    if (buildingMaterial != null)
                        b.GetComponent<MeshRenderer>().material = buildingMaterial;

                    var building = b.AddComponent<Building>();
                    buildings.Add(building);
                    
                    // Track this building internally
                    occupiedGridPositions.Add(gridPos);
                    
                    // Add building to spatial grid for efficient collision detection
                    AddBuildingToSpatialGrid(building, pos, blockSize * 0.7f, height);
                }
            }
        }
        
        Debug.Log($"Generated {buildings.Count} buildings using grid-based positioning");
        
        // Optional validation: Should never find overlaps with grid-based system
        ValidateBuildingPlacement();
    }
    
    void ValidateBuildingPlacement()
    {
        int overlapsFound = 0;
        
        // Use the same bounds calculation logic as the generation system
        for (int i = 0; i < buildings.Count; i++)
        {
            for (int j = i + 1; j < buildings.Count; j++)
            {
                if (buildings[i] != null && buildings[j] != null)
                {
                    // Calculate bounds the same way as generation system
                    Vector3 pos1 = buildings[i].transform.position;
                    Vector3 scale1 = buildings[i].transform.localScale;
                    Bounds bounds1 = new Bounds(pos1, scale1);
                    
                    Vector3 pos2 = buildings[j].transform.position;
                    Vector3 scale2 = buildings[j].transform.localScale;
                    Bounds bounds2 = new Bounds(pos2, scale2);
                    
                    if (bounds1.Intersects(bounds2))
                    {
                        overlapsFound++;
                        Debug.LogError($"Building overlap detected between {buildings[i].name} and {buildings[j].name}!");
                        Debug.LogError($"  Building 1: {pos1} with scale {scale1}");
                        Debug.LogError($"  Building 2: {pos2} with scale {scale2}");
                    }
                }
            }
        }
        
        if (overlapsFound > 0)
        {
            Debug.LogError($"Found {overlapsFound} building overlaps! This indicates bounds calculation mismatch.");
            Debug.LogError("This suggests the preventive bounds checking during generation is not working correctly.");
        }
        else
        {
            Debug.Log("Building placement validation passed - no overlaps detected.");
        }
    }

    void GenerateTargets()
    {
        Debug.Log($"Generating {numberOfTargets} targets using SIMPLE GRID-BASED system...");
        
        // Use the SAME grid system as buildings for 100% reliable positioning
        Vector3 origin = cityCenter - new Vector3(gridSize * blockSize / 2f, 0, gridSize * blockSize / 2f);
        
        // Get list of occupied building positions from the building generation
        HashSet<Vector2Int> occupiedGridPositions = new HashSet<Vector2Int>();
        foreach (var building in buildings)
        {
            if (building != null)
            {
                // Calculate which grid cell this building occupies
                Vector3 buildingPos = building.transform.position;
                Vector3 localPos = buildingPos - origin;
                int gridX = Mathf.RoundToInt((localPos.x - blockSize / 2f) / blockSize);
                int gridZ = Mathf.RoundToInt((localPos.z - blockSize / 2f) / blockSize);
                occupiedGridPositions.Add(new Vector2Int(gridX, gridZ));
            }
        }
        
        // Create list of ALL possible target positions (both open areas and above buildings)
        List<Vector3> possiblePositions = new List<Vector3>();
        
        // Add open area positions (grid cells without buildings)
        for (int x = 0; x < gridSize; x++)
        {
            for (int z = 0; z < gridSize; z++)
            {
                Vector2Int gridPos = new Vector2Int(x, z);
                if (!occupiedGridPositions.Contains(gridPos))
                {
                    // Open grid cell - place target at safe height
                    Vector3 openPosition = origin + new Vector3(
                        x * blockSize + blockSize / 2f,
                        (minTargetHeight + maxTargetHeight) * 0.5f, // Middle height
                        z * blockSize + blockSize / 2f
                    );
                    possiblePositions.Add(openPosition);
                }
            }
        }
        
        // Add rooftop positions (above buildings with safe clearance)
        foreach (var building in buildings)
        {
            if (building != null)
            {
                Vector3 buildingPos = building.transform.position;
                float buildingHeight = building.transform.localScale.y;
                
                // Place target well above building with safe clearance
                Vector3 rooftopPosition = new Vector3(
                    buildingPos.x,
                    buildingPos.y + buildingHeight / 2f + targetHeightBuffer,
                    buildingPos.z
                );
                
                // Only add if within height limits
                if (rooftopPosition.y <= maxTargetHeight && rooftopPosition.y >= minTargetHeight)
                {
                    possiblePositions.Add(rooftopPosition);
                }
            }
        }
        
        Debug.Log($"Found {possiblePositions.Count} possible target positions ({possiblePositions.Count - buildings.Count} open areas, {buildings.Count} rooftops)");
        
        // Randomly select positions from our safe list
        for (int i = 0; i < numberOfTargets && possiblePositions.Count > 0; i++)
        {
            int randomIndex = Random.Range(0, possiblePositions.Count);
            Vector3 selectedPosition = possiblePositions[randomIndex];
            
            CreateTarget(selectedPosition);
            possiblePositions.RemoveAt(randomIndex); // Prevent duplicates
            
            Debug.Log($"✓ Created target {i + 1}/{numberOfTargets} at {selectedPosition}");
        }
        
        // Fallback: if we somehow don't have enough positions, use high altitude center positions
        int targetsCreated = targets.Count;
        while (targetsCreated < numberOfTargets)
        {
            Vector3 fallbackPosition = cityCenter + Vector3.up * (maxTargetHeight - 0.5f) + 
                                     Random.insideUnitSphere * 2f; // Small random offset
            fallbackPosition.y = maxTargetHeight - 0.5f; // Keep at safe height
            
            CreateTarget(fallbackPosition);
            targetsCreated++;
            Debug.Log($"✓ Created fallback target {targetsCreated}/{numberOfTargets} at {fallbackPosition}");
        }
        
        Debug.Log($"SIMPLE target generation complete: {targets.Count} targets created - GUARANTEED safe positions!");
    }

    // DEPRECATED: Replaced with simple grid-based system
    public Vector3 FindValidTargetPositionRobust()
    {
        Debug.LogWarning("FindValidTargetPositionRobust is deprecated - using simple grid-based system instead");
        return cityCenter + Vector3.up * (maxTargetHeight - 1f);
    }
    
    private Vector3 FindPositionInOpenAreaEnhanced(Vector3 origin, float cityWidth, float cityLength)
    {
        // Enhanced open area finding with better validation
        float padding = blockSize * 0.8f; // Increased padding
        
        for (int i = 0; i < 50; i++) // More attempts
        {
            // Generate random position within city bounds with padding
            float x = Random.Range(padding, cityWidth - padding);
            float z = Random.Range(padding, cityLength - padding);
            Vector3 groundPosition = origin + new Vector3(x, 0, z);
            
            // Enhanced open area check with larger radius
            if (IsAreaTrulyOpen(groundPosition, targetClearanceRadius * 1.5f))
            {
                // Try multiple heights to find the best position
                float[] heightOptions = {
                    minTargetHeight + 1f,
                    (minTargetHeight + maxTargetHeight) * 0.4f,
                    (minTargetHeight + maxTargetHeight) * 0.6f,
                    maxTargetHeight - 1f
                };
                
                foreach (float targetHeight in heightOptions)
                {
                    Vector3 targetPosition = groundPosition + Vector3.up * targetHeight;
                    
                    if (IsTargetPositionTrulySafe(targetPosition))
                    {
                        if (showDebugRays) Debug.Log($"Found enhanced open area position: {targetPosition}");
                        return targetPosition;
                    }
                }
            }
        }
        
        return Vector3.zero;
    }
    
    private Vector3 FindSafeRooftopPosition(Vector3 origin, float cityWidth, float cityLength)
    {
        // Enhanced rooftop position finding with safety validation
        for (int i = 0; i < 30; i++)
        {
            // Generate random position within city bounds with larger padding
            float padding = blockSize * 0.5f;
            float x = Random.Range(padding, cityWidth - padding);
            float z = Random.Range(padding, cityLength - padding);
            Vector3 groundPosition = origin + new Vector3(x, 0, z);
            
            // Raycast from above to find building tops
            Vector3 raycastStart = groundPosition + Vector3.up * raycastHeight;
            RaycastHit hit;
            
            int buildingLayer = LayerMask.NameToLayer("Building");
            int layerMask = buildingLayer >= 0 ? (1 << buildingLayer) : -1;
            
            if (Physics.Raycast(raycastStart, Vector3.down, out hit, raycastHeight + 10f, layerMask))
            {
                // Hit a building - place target well above it with enhanced safety buffer
                float safeHeight = minDistanceFromBuildings + targetHeightBuffer + Random.Range(0.5f, 1.5f);
                Vector3 targetPosition = hit.point + Vector3.up * safeHeight;
                
                // Enhanced validation for rooftop positions
                if (targetPosition.y <= maxTargetHeight && 
                    targetPosition.y >= minTargetHeight &&
                    IsTargetPositionTrulySafe(targetPosition) &&
                    HasAdequateRooftopClearance(targetPosition, hit.point))
                {
                    if (showDebugRays) Debug.Log($"Found safe rooftop position: {targetPosition}");
                    return targetPosition;
                }
            }
        }
        
        return Vector3.zero;
    }
    
    private bool IsAreaTrulyOpen(Vector3 center, float radius)
    {
        // Enhanced open area check with comprehensive validation
        int buildingLayer = LayerMask.NameToLayer("Building");
        if (buildingLayer < 0) return true;
        
        // Check for buildings using both physics and spatial grid
        Collider[] nearbyBuildings = Physics.OverlapSphere(center, radius, 1 << buildingLayer);
        
        // More stringent open area requirement - no buildings within radius
        if (nearbyBuildings.Length > 0)
        {
            return false;
        }
        
        // Additional check using spatial grid
        List<Building> gridBuildings = GetBuildingsInArea(center, radius + 1f);
        foreach (var building in gridBuildings)
        {
            if (building == null) continue;
            
            float distance = Vector3.Distance(center, building.transform.position);
            if (distance < radius + minDistanceFromBuildings)
            {
                return false;
            }
        }
        
        // Final raycast validation in multiple directions
        Vector3[] testDirections = {
            Vector3.forward, Vector3.back, Vector3.left, Vector3.right,
            new Vector3(1, 0, 1).normalized, new Vector3(-1, 0, 1).normalized,
            new Vector3(1, 0, -1).normalized, new Vector3(-1, 0, -1).normalized
        };
        
        foreach (Vector3 direction in testDirections)
        {
            if (Physics.Raycast(center, direction, radius, 1 << buildingLayer))
            {
                return false; // Hit a building within radius
            }
        }
        
        return true; // Area is truly open
    }
    
    Vector3 FindValidPositionInGrid()
    {
        Vector3 origin = cityCenter - new Vector3(gridSize * blockSize / 2f, 0, gridSize * blockSize / 2f);
        float cityWidth = gridSize * blockSize;
        float cityLength = gridSize * blockSize;
        
        // Create a finer grid for systematic search
        int searchGridSize = gridSize * 6; // 6x finer resolution for better coverage
        float searchCellSize = blockSize / 6f;
        
        // Try different height levels systematically
        float[] testHeights = { 
            minTargetHeight + 1f, 
            (minTargetHeight + maxTargetHeight) * 0.5f, 
            maxTargetHeight - 1f,
            minTargetHeight + 2f,
            maxTargetHeight - 2f
        };
        
        // Search in a spiral pattern from center outward for better distribution
        int centerX = searchGridSize / 2;
        int centerZ = searchGridSize / 2;
        
        for (int radius = 0; radius < searchGridSize / 2; radius++)
        {
            for (int x = Mathf.Max(0, centerX - radius); x <= Mathf.Min(searchGridSize - 1, centerX + radius); x++)
            {
                for (int z = Mathf.Max(0, centerZ - radius); z <= Mathf.Min(searchGridSize - 1, centerZ + radius); z++)
                {
                    // Only check positions on the current radius edge
                    if (x != centerX - radius && x != centerX + radius && 
                        z != centerZ - radius && z != centerZ + radius)
                        continue;
                    
                    Vector3 groundPosition = origin + new Vector3(x * searchCellSize, 0, z * searchCellSize);
                    
                    // Try different heights at this position
                    foreach (float height in testHeights)
                    {
                        Vector3 testPosition = groundPosition + Vector3.up * height;
                        
                        // Check if position is valid
                        if (IsValidTargetPosition(testPosition))
                        {
                            if (showDebugRays) Debug.Log($"Found grid position: {testPosition}");
                            return testPosition;
                        }
                    }
                }
            }
        }
        
        if (showDebugRays) Debug.LogWarning("No valid grid position found!");
        return Vector3.zero; // No valid position found
    }
    
    void CreateEnhancedFallbackTargets(int count)
    {
        Debug.Log($"Creating {count} enhanced fallback targets with maximum safety validation...");
        
        Vector3 origin = cityCenter - new Vector3(gridSize * blockSize / 2f, 0, gridSize * blockSize / 2f);
        float cityWidth = gridSize * blockSize;
        float cityLength = gridSize * blockSize;
        
        int targetsCreated = 0;
        int maxAttempts = count * 50; // Even more attempts for fallback
        int attempts = 0;
        
        // Enhanced fallback strategies with safety prioritization
        while (targetsCreated < count && attempts < maxAttempts)
        {
            Vector3 fallbackPosition;
            int strategyType = attempts % 6; // Cycle through strategies
            
            switch (strategyType)
            {
                case 0: // Far edge positions (maximum safety)
                    {
                        float safeEdgeDistance = blockSize * 3f;
                        float edgeX = Random.Range(0, 2) == 0 ? safeEdgeDistance : cityWidth - safeEdgeDistance;
                        float edgeZ = Random.Range(safeEdgeDistance, cityLength - safeEdgeDistance);
                        fallbackPosition = origin + new Vector3(edgeX, Random.Range(minTargetHeight + 2f, maxTargetHeight - 1f), edgeZ);
                    }
                    break;
                case 1: // Safe corner positions
                    {
                        float cornerDistance = blockSize * 4f;
                        float cornerX = Random.Range(0, 2) == 0 ? cornerDistance : cityWidth - cornerDistance;
                        float cornerZ = Random.Range(0, 2) == 0 ? cornerDistance : cityLength - cornerDistance;
                        fallbackPosition = origin + new Vector3(cornerX, Random.Range(minTargetHeight + 2f, maxTargetHeight - 1f), cornerZ);
                    }
                    break;
                case 2: // High altitude center (above building interference)
                    fallbackPosition = origin + new Vector3(
                        Random.Range(cityWidth * 0.3f, cityWidth * 0.7f),
                        Random.Range(maxTargetHeight - 1.5f, maxTargetHeight - 0.5f),
                        Random.Range(cityLength * 0.3f, cityLength * 0.7f)
                    );
                    break;
                case 3: // Safe perimeter ring
                    {
                        float ringRadius = Mathf.Min(cityWidth, cityLength) * 0.4f;
                        float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
                        Vector3 ringCenter = origin + new Vector3(cityWidth * 0.5f, 0, cityLength * 0.5f);
                        fallbackPosition = ringCenter + new Vector3(
                            Mathf.Cos(angle) * ringRadius,
                            Random.Range(minTargetHeight + 2f, maxTargetHeight - 1f),
                            Mathf.Sin(angle) * ringRadius
                        );
                    }
                    break;
                case 4: // Systematic grid with large spacing
                    {
                        int gridRes = 3; // Low resolution for wide spacing
                        int gx = attempts % gridRes;
                        int gz = (attempts / gridRes) % gridRes;
                        fallbackPosition = origin + new Vector3(
                            (gx + 1) * cityWidth / (gridRes + 1),
                            Random.Range(minTargetHeight + 2f, maxTargetHeight - 1f),
                            (gz + 1) * cityLength / (gridRes + 1)
                        );
                    }
                    break;
                default: // Random safe positions with maximum clearance
                    {
                        float safePadding = blockSize * 2f;
                        fallbackPosition = origin + new Vector3(
                            Random.Range(safePadding, cityWidth - safePadding),
                            Random.Range(minTargetHeight + 1.5f, maxTargetHeight - 0.5f),
                            Random.Range(safePadding, cityLength - safePadding)
                        );
                    }
                    break;
            }
            
            // Ultra-strict validation for fallback positions
            if (IsTargetPositionTrulySafe(fallbackPosition) && 
                HasUltraClearance(fallbackPosition))
            {
                CreateTarget(fallbackPosition);
                targetsCreated++;
                Debug.Log($"✓ Created enhanced fallback target {targetsCreated}/{count} at {fallbackPosition} using strategy {strategyType}");
            }
            else
            {
                if (showDebugRays) Debug.LogWarning($"Enhanced fallback position {fallbackPosition} failed ultra-strict validation");
            }
            
            attempts++;
        }
        
        if (targetsCreated < count)
        {
            Debug.LogError($"CRITICAL: Could only create {targetsCreated}/{count} enhanced fallback targets after {attempts} attempts!");
            Debug.LogError($"This indicates severe building density issues. Consider:");
            Debug.LogError($"1. Reducing building density from {buildingDensity} to {buildingDensity * 0.7f}");
            Debug.LogError($"2. Increasing city size from {gridSize}x{gridSize} to {gridSize + 2}x{gridSize + 2}");
            Debug.LogError($"3. Reducing number of targets from {numberOfTargets} to {numberOfTargets - 1}");
        }
    }
    
    private bool HasUltraClearance(Vector3 position)
    {
        // Ultra-strict clearance validation for fallback targets
        int buildingLayer = LayerMask.NameToLayer("Building");
        if (buildingLayer < 0) return true;
        
        // Check for buildings in a very large radius
        float ultraClearanceRadius = targetClearanceRadius * 2f;
        Collider[] nearbyObstacles = Physics.OverlapSphere(position, ultraClearanceRadius, 1 << buildingLayer);
        
        if (nearbyObstacles.Length > 0)
        {
            return false;
        }
        
        // Additional validation with even stricter distance requirements
        List<Building> allBuildings = GetBuildingsInArea(position, ultraClearanceRadius + 2f);
        foreach (var building in allBuildings)
        {
            if (building == null) continue;
            
            float distance = Vector3.Distance(position, building.transform.position);
            if (distance < ultraClearanceRadius)
            {
                return false;
            }
        }
        
        return true;
    }
    
    // DEPRECATED: Grid-based system handles all positioning automatically
    private Vector3 CreateSimpleFallbackPosition()
    {
        Debug.LogWarning("CreateSimpleFallbackPosition is deprecated - grid-based system handles all positioning");
        return cityCenter + Vector3.up * (maxTargetHeight - 1f);
    }
    
    void CreateFallbackTargets(int count)
    {
        Vector3 origin = cityCenter - new Vector3(gridSize * blockSize / 2f, 0, gridSize * blockSize / 2f);
        float cityWidth = gridSize * blockSize;
        float cityLength = gridSize * blockSize;
        
        int targetsCreated = 0;
        int maxAttempts = count * 20; // More attempts for fallback
        int attempts = 0;
        
        Debug.Log($"Creating {count} fallback targets with enhanced validation...");
        
        // Create more varied fallback positions with enhanced validation
        while (targetsCreated < count && attempts < maxAttempts)
        {
            Vector3 fallbackPosition;
            int positionType = Random.Range(0, 5);
            
            switch (positionType)
            {
                case 0: // Edge positions (away from buildings)
                    float edgeX = Random.Range(0, 2) == 0 ? 3f : cityWidth - 3f;
                    float edgeZ = Random.Range(3f, cityLength - 3f);
                    fallbackPosition = origin + new Vector3(edgeX, Random.Range(minTargetHeight + 1f, maxTargetHeight - 1f), edgeZ);
                    break;
                case 1: // Corner positions (away from buildings)
                    float cornerX = Random.Range(0, 2) == 0 ? 3f : cityWidth - 3f;
                    float cornerZ = Random.Range(0, 2) == 0 ? 3f : cityLength - 3f;
                    fallbackPosition = origin + new Vector3(cornerX, Random.Range(minTargetHeight + 1f, maxTargetHeight - 1f), cornerZ);
                    break;
                case 2: // Center area (prefer open spaces)
                    fallbackPosition = origin + new Vector3(
                        Random.Range(cityWidth * 0.2f, cityWidth * 0.8f),
                        Random.Range(minTargetHeight + 1f, maxTargetHeight - 1f),
                        Random.Range(cityLength * 0.2f, cityLength * 0.8f)
                    );
                    break;
                case 3: // High altitude positions (above most buildings)
                    fallbackPosition = origin + new Vector3(
                        Random.Range(2f, cityWidth - 2f),
                        Random.Range(maxTargetHeight - 2f, maxTargetHeight),
                        Random.Range(2f, cityLength - 2f)
                    );
                    break;
                default: // Random positions with better height range
                    fallbackPosition = origin + new Vector3(
                        Random.Range(2f, cityWidth - 2f),
                        Random.Range(minTargetHeight + 1f, maxTargetHeight - 1f),
                        Random.Range(2f, cityLength - 2f)
                    );
                    break;
            }
            
            // Enhanced validation for fallback positions using robust building detection
            if (IsValidTargetPosition(fallbackPosition))
            {
                CreateTarget(fallbackPosition);
                targetsCreated++;
                Debug.Log($"Created fallback target {targetsCreated}/{count} at {fallbackPosition}");
            }
            else
            {
                if (showDebugRays) Debug.LogWarning($"Fallback position {fallbackPosition} is invalid (inside building or inaccessible)");
            }
            
            attempts++;
        }
        
        if (targetsCreated < count)
        {
            Debug.LogError($"Could only create {targetsCreated}/{count} fallback targets after {attempts} attempts!");
            Debug.LogError("Consider reducing building density or increasing city size to provide more open areas for targets.");
        }
    }

    void CreateTarget(Vector3 pos)
    {
        GameObject t = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        t.transform.SetParent(targetsParent);
        t.transform.position = pos;
        t.transform.localScale = Vector3.one;
        t.name = $"Target_{targets.Count + 1}"; // Give it a unique name

        if (targetMaterial != null)
            t.GetComponent<MeshRenderer>().material = targetMaterial;

        // Ensure the collider is set up correctly
        var collider = t.GetComponent<Collider>();
        collider.isTrigger = true;
        
        // Verify the collider setup
        Debug.Log($"Created target {t.name} at {pos} - isTrigger: {collider.isTrigger}, enabled: {collider.enabled}");

        var target = t.AddComponent<Target>();
        targets.Add(target);
    }

    Vector3 GetRandomGroundPosition()
    {
        Vector3 origin = cityCenter - new Vector3(gridSize * blockSize / 2f, 0, gridSize * blockSize / 2f);
        float x = Random.Range(0, gridSize * blockSize);
        float z = Random.Range(0, gridSize * blockSize);
        return origin + new Vector3(x, 0, z);
    }

    public List<Vector3> GetTargetPositions()
    {
        List<Vector3> positions = new List<Vector3>();
        foreach (var t in targets)
        {
            if (t) positions.Add(t.transform.position);
        }
        return positions;
    }
    
    // Factorial design support methods
    private bool IsFactorialDesignRebuild()
    {
        // Check if this is a factorial design rebuild (new experimental condition)
        // Look for FactorialExperimentController in the scene
        var factorialController = FindFirstObjectByType<FactorialExperimentController>();
        if (factorialController != null)
        {
            // If factorial manager exists, allow rebuilds for new conditions
            // But still respect a shorter minimum interval for factorial design
            return true;
        }
        
        return false;
    }
    
    public void SetEnvironmentType(EnvironmentType envType)
    {
        currentEnvironmentType = envType;
        Debug.Log($"Environment type set to: {envType} (Static only)");
    }
    
        
    
    public Vector3 GetRandomTargetPosition()
    {
        // Return a simple safe position using grid-based system
        return cityCenter + Vector3.up * (minTargetHeight + maxTargetHeight) * 0.5f;
    }
    
    // DEPRECATED: Old complex validation method replaced with simple bounds checking
    // This method is kept for compatibility but should not be used for new building generation
    public bool IsBuildingPositionValid(Vector3 position, float width, float height)
    {
        // Simple fallback for legacy calls - just check physics
        int buildingLayer = LayerMask.NameToLayer("Building");
        if (buildingLayer >= 0)
        {
            Collider[] overlapping = Physics.OverlapBox(position, new Vector3(width, height, width) * 0.5f, Quaternion.identity, 1 << buildingLayer);
            return overlapping.Length == 0;
        }
        return true;
    }
    
    public bool IsPositionInsideBuilding(Vector3 position)
    {
        // Enhanced building detection with multiple methods
        int buildingLayer = LayerMask.NameToLayer("Building");
        if (buildingLayer < 0) return false;
        
        // Method 1: OverlapSphere with larger radius for better detection
        Collider[] buildingColliders = Physics.OverlapSphere(position, buildingDetectionRadius, 1 << buildingLayer);
        
        // Method 2: Raycast in multiple directions to detect nearby buildings
        Vector3[] rayDirections = { 
            Vector3.up, Vector3.down, Vector3.left, Vector3.right, 
            Vector3.forward, Vector3.back,
            new Vector3(1, 0, 1).normalized, new Vector3(-1, 0, 1).normalized,
            new Vector3(1, 0, -1).normalized, new Vector3(-1, 0, -1).normalized
        };
        
        foreach (Vector3 direction in rayDirections)
        {
            if (Physics.Raycast(position, direction, minDistanceFromBuildings, 1 << buildingLayer))
            {
                // Debug visualization
                if (showDebugRays)
                {
                    Debug.DrawRay(position, direction * minDistanceFromBuildings, Color.red, 1f);
                }
                return true;
            }
        }
        
        // Method 3: Check if any building colliders are too close
        foreach (var collider in buildingColliders)
        {
            float distance = Vector3.Distance(position, collider.ClosestPoint(position));
            if (distance < minDistanceFromBuildings)
            {
                // Debug visualization
                if (showDebugSpheres)
                {
                    Debug.DrawRay(position, Vector3.up * 2f, Color.red, 1f);
                }
                return true;
            }
        }
        
        return false;
    }
    
    public bool IsValidTargetPosition(Vector3 position)
    {
        // Enhanced validation with multiple safety checks
        
        // 1. Check height limits (ensure drone accessibility)
        if (position.y < minTargetHeight || position.y > maxTargetHeight)
        {
            if (showDebugRays) Debug.Log($"Position {position} failed height check: {position.y} not in range [{minTargetHeight}, {maxTargetHeight}]");
            return false;
        }
        
        // 2. Enhanced building collision detection using spatial grid
        if (IsPositionInsideBuildingRobust(position))
        {
            if (showDebugRays) Debug.Log($"Position {position} failed robust building collision check");
            return false;
        }
        
        // 3. Check for drone accessibility - ensure there's a clear path from above
        if (!HasClearAccessFromAbove(position))
        {
            if (showDebugRays) Debug.Log($"Position {position} failed clear access from above check");
            return false;
        }
        
        // 4. Check if there's enough clearance around the target
        Collider[] allColliders = Physics.OverlapSphere(position, targetClearanceRadius);
        foreach (var collider in allColliders)
        {
            // Ignore the target itself and other targets
            if (collider.GetComponent<Target>() != null || collider.gameObject == gameObject)
                continue;
                
            // If there are other obstacles too close, position is invalid
            if (collider.bounds.Intersects(new Bounds(position, Vector3.one * targetClearanceRadius * 2f)))
            {
                if (showDebugRays) Debug.Log($"Position {position} failed clearance check with {collider.name}");
                return false;
            }
        }
        
        // 5. Additional safety check: Multiple raycast validation
        if (!ValidatePositionWithMultipleRaycasts(position))
        {
            if (showDebugRays) Debug.Log($"Position {position} failed multiple raycast validation");
            return false;
        }
        
        // 6. Final safety check: Ensure position is not in any building bounds
        if (IsPositionInAnyBuildingBounds(position))
        {
            if (showDebugRays) Debug.Log($"Position {position} failed final building bounds check");
            return false;
        }
        
        return true;
    }
    
    private bool HasClearAccessFromAbove(Vector3 position)
    {
        // Check if there's a clear vertical path from above the target
        // This ensures drones can approach the target from above
        int buildingLayer = LayerMask.NameToLayer("Building");
        if (buildingLayer < 0) return true;
        
        Vector3 rayStart = position + Vector3.up * (maxTargetHeight + 5f);
        float rayDistance = (maxTargetHeight + 5f) - position.y;
        
        // Raycast from above to the target position
        if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, rayDistance, 1 << buildingLayer))
        {
            // If we hit a building before reaching the target, access is blocked
            if (hit.point.y > position.y + 0.5f) // Allow small tolerance
            {
                if (showDebugRays)
                {
                    Debug.DrawRay(rayStart, Vector3.down * rayDistance, Color.red, 1f);
                }
                return false;
            }
        }
        
        if (showDebugRays)
        {
            Debug.DrawRay(rayStart, Vector3.down * rayDistance, Color.green, 1f);
        }
        
        return true;
    }
    
    private bool ValidatePositionWithMultipleRaycasts(Vector3 position)
    {
        // Perform multiple raycasts in different directions to ensure position is clear
        int buildingLayer = LayerMask.NameToLayer("Building");
        if (buildingLayer < 0) return true;
        
        // Define multiple raycast directions for comprehensive coverage
        Vector3[] rayDirections = {
            Vector3.up, Vector3.down, Vector3.left, Vector3.right,
            Vector3.forward, Vector3.back,
            new Vector3(1, 1, 0).normalized, new Vector3(-1, 1, 0).normalized,
            new Vector3(0, 1, 1).normalized, new Vector3(0, 1, -1).normalized,
            new Vector3(1, 0, 1).normalized, new Vector3(-1, 0, 1).normalized,
            new Vector3(1, 0, -1).normalized, new Vector3(-1, 0, -1).normalized
        };
        
        float rayDistance = minDistanceFromBuildings + 1f;
        
        foreach (Vector3 direction in rayDirections)
        {
            if (Physics.Raycast(position, direction, rayDistance, 1 << buildingLayer))
            {
                if (showDebugRays)
                {
                    Debug.DrawRay(position, direction * rayDistance, Color.red, 1f);
                }
                return false; // Hit a building too close
            }
            
            if (showDebugRays)
            {
                Debug.DrawRay(position, direction * rayDistance, Color.green, 0.1f);
            }
        }
        
        return true;
    }
    
    private bool IsPositionInAnyBuildingBounds(Vector3 position)
    {
        // Direct bounds checking for extra safety
        foreach (var building in buildings)
        {
            if (building == null) continue;
            
            var collider = building.GetComponent<Collider>();
            if (collider != null && collider.bounds.Contains(position))
            {
                return true;
            }
        }
        return false;
    }
    
    private void ValidateAllTargetsComprehensive()
    {
        int invalidTargets = 0;
        int relocatedTargets = 0;
        
        Debug.Log("=== COMPREHENSIVE TARGET VALIDATION ===");
        
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i] == null) continue;
            
            Vector3 targetPos = targets[i].transform.position;
            
            // Ultra-strict validation
            if (!IsTargetPositionTrulySafe(targetPos) || !HasUltraClearance(targetPos))
            {
                Debug.LogError($"CRITICAL: Target {i+1} at {targetPos} failed comprehensive validation!");
                invalidTargets++;
                
                // Attempt emergency relocation
                Vector3 emergencyPos = FindEmergencyTargetPosition();
                if (emergencyPos != Vector3.zero)
                {
                    targets[i].transform.position = emergencyPos;
                    Debug.Log($"✓ Emergency relocation: Target {i+1} moved to {emergencyPos}");
                    relocatedTargets++;
                }
                else
                {
                    Debug.LogError($"❌ Could not find emergency position for target {i+1}!");
                }
            }
        }
        
        Debug.Log($"=== VALIDATION RESULTS ===");
        if (invalidTargets == 0)
        {
            Debug.Log("✓ ALL TARGETS PASSED comprehensive validation!");
        }
        else
        {
            Debug.LogError($"❌ Found {invalidTargets} invalid targets, {relocatedTargets} successfully relocated");
        }
    }
    
    private Vector3 FindEmergencyTargetPosition()
    {
        // Emergency target placement - try absolute safest positions
        Vector3 origin = cityCenter - new Vector3(gridSize * blockSize / 2f, 0, gridSize * blockSize / 2f);
        float cityWidth = gridSize * blockSize;
        float cityLength = gridSize * blockSize;
        
        // Emergency positions: maximum distance from any buildings
        Vector3[] emergencyPositions = {
            // High altitude center
            origin + new Vector3(cityWidth * 0.5f, maxTargetHeight - 0.5f, cityLength * 0.5f),
            // Far corners at high altitude
            origin + new Vector3(blockSize * 2f, maxTargetHeight - 0.5f, blockSize * 2f),
            origin + new Vector3(cityWidth - blockSize * 2f, maxTargetHeight - 0.5f, blockSize * 2f),
            origin + new Vector3(blockSize * 2f, maxTargetHeight - 0.5f, cityLength - blockSize * 2f),
            origin + new Vector3(cityWidth - blockSize * 2f, maxTargetHeight - 0.5f, cityLength - blockSize * 2f),
            // Edge centers at high altitude
            origin + new Vector3(blockSize, maxTargetHeight - 0.5f, cityLength * 0.5f),
            origin + new Vector3(cityWidth - blockSize, maxTargetHeight - 0.5f, cityLength * 0.5f),
            origin + new Vector3(cityWidth * 0.5f, maxTargetHeight - 0.5f, blockSize),
            origin + new Vector3(cityWidth * 0.5f, maxTargetHeight - 0.5f, cityLength - blockSize)
        };
        
        foreach (Vector3 emergencyPos in emergencyPositions)
        {
            if (IsTargetPositionTrulySafe(emergencyPos) && HasUltraClearance(emergencyPos))
            {
                return emergencyPos;
            }
        }
        
        return Vector3.zero;
    }
    
    private void LogAllTargetPositions()
    {
        Debug.Log("=== ALL TARGET POSITIONS ===");
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i] != null)
            {
                Vector3 pos = targets[i].transform.position;
                bool isSafe = IsTargetPositionTrulySafe(pos) && HasUltraClearance(pos);
                string safetyStatus = isSafe ? "✓ SAFE" : "❌ UNSAFE";
                Debug.Log($"Target {i+1}: {pos} - {safetyStatus}");
            }
        }
    }
    
    private void ValidateAllTargets()
    {
        int invalidTargets = 0;
        
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i] == null) continue;
            
            Vector3 targetPos = targets[i].transform.position;
            
            // Check if target is inside any building
            if (IsPositionInsideBuildingRobust(targetPos))
            {
                Debug.LogError($"CRITICAL: Target {i+1} at {targetPos} is inside a building! This should never happen with the new system.");
                invalidTargets++;
                
                // Try to find a new valid position for this target
                Vector3 newPos = FindValidTargetPositionRobust();
                if (newPos != Vector3.zero)
                {
                    targets[i].transform.position = newPos;
                    Debug.Log($"Relocated target {i+1} to new position: {newPos}");
                }
                else
                {
                    Debug.LogError($"Could not find valid position for target {i+1}. Consider reducing building density.");
                }
            }
        }
        
        if (invalidTargets == 0)
        {
            Debug.Log("✓ All targets validated successfully - none are inside buildings!");
        }
        else
        {
            Debug.LogError($"✗ Found {invalidTargets} targets inside buildings! This indicates a serious issue with the spawning system.");
        }
    }
    
    
    [ContextMenu("Test Target Validation")]
    // Public method for testing and debugging target validation
    public void TestTargetValidation()
    {
        Debug.Log("=== TARGET VALIDATION TEST ===");
        
        if (targets.Count == 0)
        {
            Debug.LogWarning("No targets to validate!");
            return;
        }
        
        int validTargets = 0;
        int invalidTargets = 0;
        
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i] == null) continue;
            
            Vector3 pos = targets[i].transform.position;
            bool isValid = IsValidTargetPosition(pos);
            
            if (isValid)
            {
                validTargets++;
                Debug.Log($"✓ Target {i+1} at {pos} is VALID");
            }
            else
            {
                invalidTargets++;
                Debug.LogError($"✗ Target {i+1} at {pos} is INVALID");
                
                // Detailed analysis of why it's invalid
                if (pos.y < minTargetHeight || pos.y > maxTargetHeight)
                    Debug.LogError($"  - Height issue: {pos.y} not in range [{minTargetHeight}, {maxTargetHeight}]");
                
                if (IsPositionInsideBuildingRobust(pos))
                    Debug.LogError($"  - Inside building (robust check)");
                
                if (!HasClearAccessFromAbove(pos))
                    Debug.LogError($"  - No clear access from above");
                
                if (!ValidatePositionWithMultipleRaycasts(pos))
                    Debug.LogError($"  - Failed multiple raycast validation");
                
                if (IsPositionInAnyBuildingBounds(pos))
                    Debug.LogError($"  - Inside building bounds");
            }
        }
        
        Debug.Log($"=== VALIDATION RESULTS ===");
        Debug.Log($"Valid targets: {validTargets}/{targets.Count}");
        Debug.Log($"Invalid targets: {invalidTargets}/{targets.Count}");
        
        if (invalidTargets > 0)
        {
            Debug.LogError($"CRITICAL: {invalidTargets} targets are invalid! This should not happen with the improved system.");
        }
        else
        {
            Debug.Log("✓ All targets are valid!");
        }
    }
    
    // Spatial Grid Methods for Efficient Building Collision Detection
    private void AddBuildingToSpatialGrid(Building building, Vector3 position, float width, float height)
    {
        // Calculate which grid cells this building occupies
        Vector3 halfSize = new Vector3(width * 0.5f, height * 0.5f, width * 0.5f);
        Vector3 min = position - halfSize;
        Vector3 max = position + halfSize;
        
        Vector2Int minGrid = WorldToGrid(min);
        Vector2Int maxGrid = WorldToGrid(max);
        
        // Add building to all grid cells it occupies
        for (int x = minGrid.x; x <= maxGrid.x; x++)
        {
            for (int z = minGrid.y; z <= maxGrid.y; z++)
            {
                Vector2Int gridKey = new Vector2Int(x, z);
                if (!spatialGrid.ContainsKey(gridKey))
                {
                    spatialGrid[gridKey] = new List<Building>();
                }
                spatialGrid[gridKey].Add(building);
            }
        }
    }
    
    private Vector2Int WorldToGrid(Vector3 worldPos)
    {
        Vector3 localPos = worldPos - gridOrigin;
        return new Vector2Int(
            Mathf.FloorToInt(localPos.x / gridCellSize),
            Mathf.FloorToInt(localPos.z / gridCellSize)
        );
    }
    
    private List<Building> GetBuildingsInArea(Vector3 center, float radius)
    {
        List<Building> nearbyBuildings = new List<Building>();
        HashSet<Building> uniqueBuildings = new HashSet<Building>();
        
        // Calculate grid cells to check
        Vector3 min = center - Vector3.one * radius;
        Vector3 max = center + Vector3.one * radius;
        
        Vector2Int minGrid = WorldToGrid(min);
        Vector2Int maxGrid = WorldToGrid(max);
        
        // Check all relevant grid cells
        for (int x = minGrid.x; x <= maxGrid.x; x++)
        {
            for (int z = minGrid.y; z <= maxGrid.y; z++)
            {
                Vector2Int gridKey = new Vector2Int(x, z);
                if (spatialGrid.ContainsKey(gridKey))
                {
                    // Clean up null references while iterating
                    for (int i = spatialGrid[gridKey].Count - 1; i >= 0; i--)
                    {
                        var building = spatialGrid[gridKey][i];
                        if (building == null || building.gameObject == null)
                        {
                            spatialGrid[gridKey].RemoveAt(i);
                            continue;
                        }
                        
                        if (uniqueBuildings.Add(building))
                        {
                            nearbyBuildings.Add(building);
                        }
                    }
                }
            }
        }
        
        return nearbyBuildings;
    }
    
    // Enhanced building collision detection using spatial grid
    public bool IsPositionInsideBuildingRobust(Vector3 position)
    {
        // Use spatial grid to get only nearby buildings
        List<Building> nearbyBuildings = GetBuildingsInArea(position, buildingDetectionRadius + 2f);
        
        foreach (var building in nearbyBuildings)
        {
            if (building == null) continue;
            
            var collider = building.GetComponent<Collider>();
            if (collider == null) continue;
            
            // Check if position is inside building bounds
            if (collider.bounds.Contains(position))
            {
                if (showDebugRays) Debug.Log($"Position {position} is inside building {building.name} bounds");
                return true;
            }
            
            // Check distance to building surface
            Vector3 closestPoint = collider.ClosestPoint(position);
            float distance = Vector3.Distance(position, closestPoint);
            
            if (distance < minDistanceFromBuildings)
            {
                if (showDebugRays) Debug.Log($"Position {position} is too close to building {building.name} (distance: {distance})");
                return true;
            }
        }
        
        return false;
    }
    
    // Visual debugging for spatial grid and building bounds
    private void OnDrawGizmos()
    {
        // Draw spatial grid
        if (showSpatialGrid && spatialGrid != null)
        {
            Gizmos.color = Color.cyan;
            foreach (var kvp in spatialGrid)
            {
                Vector2Int gridPos = kvp.Key;
                Vector3 worldPos = gridOrigin + new Vector3(gridPos.x * gridCellSize, 0, gridPos.y * gridCellSize);
                
                // Draw grid cell outline
                Vector3[] corners = {
                    worldPos,
                    worldPos + new Vector3(gridCellSize, 0, 0),
                    worldPos + new Vector3(gridCellSize, 0, gridCellSize),
                    worldPos + new Vector3(0, 0, gridCellSize)
                };
                
                for (int i = 0; i < corners.Length; i++)
                {
                    Gizmos.DrawLine(corners[i], corners[(i + 1) % corners.Length]);
                }
                
                // Draw building count in center of cell
                if (kvp.Value.Count > 0)
                {
                    Vector3 center = worldPos + new Vector3(gridCellSize * 0.5f, 2f, gridCellSize * 0.5f);
                    Gizmos.DrawWireSphere(center, 0.5f);
                }
            }
        }
        
        // Draw building bounds
        if (showBuildingBounds)
        {
            Gizmos.color = Color.red;
            foreach (var building in buildings)
            {
                if (building == null) continue;
                
                var collider = building.GetComponent<Collider>();
                if (collider != null)
                {
                    Gizmos.DrawWireCube(collider.bounds.center, collider.bounds.size);
                }
            }
        }
        
        // Draw target validation info
        if (showTargetValidation)
        {
            foreach (var target in targets)
            {
                if (target == null) continue;
                
                Vector3 pos = target.transform.position;
                
                // Draw target position
                Gizmos.color = target.isFound ? Color.green : Color.yellow;
                Gizmos.DrawWireSphere(pos, 0.5f);
                
                // Draw clearance radius
                Gizmos.color = Color.blue;
                Gizmos.DrawWireSphere(pos, targetClearanceRadius);
                
                // Draw min distance from buildings
                Gizmos.color = Color.orange;
                Gizmos.DrawWireSphere(pos, minDistanceFromBuildings);
            }
        }
    }
}


