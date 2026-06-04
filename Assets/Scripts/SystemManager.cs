using System.Collections.Generic;
using UnityEngine;
using System;
using System.Collections;

/// <summary>
/// System Manager - Single comprehensive system for memory management, error handling, health monitoring, and performance optimization
/// Replaces MemoryManager, ErrorHandlingSystem, SystemHealthMonitor, and SystemInitializationManager
/// </summary>
public class SystemManager : MonoBehaviour
{
    [Header("System Management")]
    public bool enableSystemManagement = false; // Disabled during development
    public bool enableMemoryManagement = true;
    public bool enableErrorHandling = false; // Disabled during development
    public bool enableHealthMonitoring = false; // Disabled during development
    public bool enablePerformanceOptimization = false; // Disabled during development
    
    [Header("Memory Management")]
    public float memoryCleanupInterval = 60f;
    public float memoryThresholdMB = 500f;
    public float criticalMemoryThresholdMB = 800f;
    public int maxExperiencesPerBuffer = 50000;
    public bool enableGarbageCollection = true;
    public float gcInterval = 120f;
    
    [Header("Error Handling")]
    public int maxConsecutiveErrors = 10; // More lenient for development
    public float errorCooldownTime = 10f;
    public bool enableAutomaticRecovery = false; // Disabled during development to prevent interference
    public int maxRecoveryAttempts = 3;
    public float recoveryCooldown = 30f;
    
    [Header("Health Monitoring")]
    public float healthCheckInterval = 30f; // Much less frequent health checks
    public float performanceCheckInterval = 20f; // Much less frequent performance checks
    public float maxFrameTime = 0.2f; // 5 FPS threshold (more reasonable for development)
    public int maxConsecutiveSlowFrames = 50; // Much more lenient for development
    
    [Header("Performance Optimization")]
    public bool enableObjectPooling = true;
    public bool enableCachedSensors = true;
    public bool enableEventDrivenUpdates = true;
    public float targetCheckInterval = 0.1f;
    
    [Header("Debug & Logging")]
    public bool enableSystemLogging = true;
    public bool enablePerformanceLogging = true;
    public bool enableMemoryLogging = true;
    public float loggingInterval = 30f;
    
    // System state
    private SystemState systemState = new SystemState();
    private List<ISystemComponent> managedComponents = new List<ISystemComponent>();
    private List<IResourceCleanup> resourceCleanupComponents = new List<IResourceCleanup>();
    private List<ExperienceReplayBuffer> replayBuffers = new List<ExperienceReplayBuffer>();
    private List<MADDPGExperienceReplayBuffer> maddpgBuffers = new List<MADDPGExperienceReplayBuffer>();
    
    // Performance tracking
    private Queue<float> frameTimeHistory = new Queue<float>();
    private Queue<float> memoryHistory = new Queue<float>();
    private const int HISTORY_SIZE = 100;
    
    // Error tracking
    private Dictionary<string, int> errorCounts = new Dictionary<string, int>();
    private Dictionary<string, float> lastErrorTimes = new Dictionary<string, float>();
    private int consecutiveErrors = 0;
    private float lastErrorTime = 0f;
    
    // Timing
    private float lastMemoryCleanup = 0f;
    private float lastGC = 0f;
    private float lastHealthCheck = 0f;
    private float lastPerformanceCheck = 0f;
    private float lastLogTime = 0f;
    private float lastPerformanceOptimization = 0f;
    
    // Singleton pattern
    private static SystemManager _instance;
    public static SystemManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<SystemManager>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("SystemManager");
                    _instance = go.AddComponent<SystemManager>();
                }
            }
            return _instance;
        }
    }
    
    void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeSystem();
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
        }
    }
    
    void Start()
    {
        if (enableSystemManagement)
        {
            StartCoroutine(SystemManagementCoroutine());
        }
    }
    
    void Update()
    {
        if (enableSystemManagement)
        {
            UpdateFrameMetrics();
            CheckForPerformanceIssues();
        }
    }
    
    private void InitializeSystem()
    {
        // Initialize system state
        systemState = new SystemState
        {
            isInitialized = true,
            isHealthy = true,
            memoryUsageMB = 0f,
            frameRate = 0f,
            totalErrors = 0,
            lastHealthCheck = Time.time
        };
        
        // Set up global error handler
        Application.logMessageReceived += OnLogMessageReceived;
        
        if (enableSystemLogging)
        {
            Debug.Log("SystemManager initialized - All systems integrated");
        }
    }
    
    private IEnumerator SystemManagementCoroutine()
    {
        while (enableSystemManagement)
        {
            yield return new WaitForSeconds(1f);
            
            float currentTime = Time.time;
            
            // Memory management
            if (enableMemoryManagement && currentTime - lastMemoryCleanup > memoryCleanupInterval)
            {
                PerformMemoryCleanup();
                lastMemoryCleanup = currentTime;
            }
            
            // Garbage collection
            if (enableGarbageCollection && currentTime - lastGC > gcInterval)
            {
                ForceGarbageCollection();
                lastGC = currentTime;
            }
            
            // Health monitoring
            if (enableHealthMonitoring && currentTime - lastHealthCheck > healthCheckInterval)
            {
                PerformHealthCheck();
                lastHealthCheck = currentTime;
            }
            
            // Performance monitoring
            if (enablePerformanceOptimization && currentTime - lastPerformanceCheck > performanceCheckInterval)
            {
                PerformPerformanceCheck();
                lastPerformanceCheck = currentTime;
            }
            
            // System logging
            if (enableSystemLogging && currentTime - lastLogTime > loggingInterval)
            {
                LogSystemStatus();
                lastLogTime = currentTime;
            }
        }
    }
    
    private void UpdateFrameMetrics()
    {
        float frameTime = Time.deltaTime;
        frameTimeHistory.Enqueue(frameTime);
        
        if (frameTimeHistory.Count > HISTORY_SIZE)
        {
            frameTimeHistory.Dequeue();
        }
        
        // Update system state
        systemState.frameTime = frameTime;
        systemState.frameRate = 1f / frameTime;
        
        // Check for slow frames
        if (frameTime > maxFrameTime)
        {
            systemState.consecutiveSlowFrames++;
        }
        else
        {
            systemState.consecutiveSlowFrames = 0;
        }
    }
    
    private void CheckForPerformanceIssues()
    {
        // Check memory usage
        if (systemState.memoryUsageMB > criticalMemoryThresholdMB)
        {
            CreateAlert(AlertType.Critical, $"Critical memory usage: {systemState.memoryUsageMB:F2} MB");
            if (enableAutomaticRecovery)
            {
                PerformEmergencyRecovery();
            }
        }
        else if (systemState.memoryUsageMB > memoryThresholdMB)
        {
            CreateAlert(AlertType.Warning, $"High memory usage: {systemState.memoryUsageMB:F2} MB");
        }
        
        // Check frame rate (only warn if very low)
        if (systemState.frameRate < 5f)
        {
            CreateAlert(AlertType.Warning, $"Very low frame rate: {systemState.frameRate:F1} FPS");
        }
        
        // Check consecutive slow frames
        if (systemState.consecutiveSlowFrames > maxConsecutiveSlowFrames)
        {
            CreateAlert(AlertType.Critical, $"Consecutive slow frames: {systemState.consecutiveSlowFrames}");
        }
        
        // Check consecutive errors
        if (consecutiveErrors > maxConsecutiveErrors)
        {
            CreateAlert(AlertType.Critical, $"Too many consecutive errors: {consecutiveErrors}");
            if (enableAutomaticRecovery)
            {
                PerformEmergencyRecovery();
            }
        }
    }
    
    #region Memory Management
    
    private void PerformMemoryCleanup()
    {
        if (!enableMemoryManagement) return;
        
        int cleanedComponents = 0;
        int cleanedBuffers = 0;
        
        // Cleanup registered components
        foreach (var component in resourceCleanupComponents)
        {
            if (component != null)
            {
                try
                {
                    component.CleanupResources();
                    cleanedComponents++;
                }
                catch (Exception e)
                {
                    LogError($"Error cleaning up component: {e.Message}");
                }
            }
        }
        
        // Cleanup experience replay buffers
        foreach (var buffer in replayBuffers)
        {
            if (buffer != null && buffer.Size() > maxExperiencesPerBuffer)
            {
                buffer.ForceCleanup();
                cleanedBuffers++;
            }
        }
        
        foreach (var buffer in maddpgBuffers)
        {
            if (buffer != null && buffer.Size() > maxExperiencesPerBuffer)
            {
                buffer.ForceCleanup();
                cleanedBuffers++;
            }
        }
        
        systemState.totalCleanups++;
        
        if (cleanedComponents > 0 || cleanedBuffers > 0)
        {
            LogInfo($"Memory cleanup: {cleanedComponents} components, {cleanedBuffers} buffers cleaned");
        }
    }
    
    public void ForceMemoryCleanup()
    {
        LogWarning("Forcing immediate memory cleanup...");
        
        // Emergency cleanup of all resources
        foreach (var component in resourceCleanupComponents)
        {
            if (component != null)
            {
                try
                {
                    component.CleanupResources();
                }
                catch (Exception e)
                {
                    LogError($"Error in force cleanup: {e.Message}");
                }
            }
        }
        
        // Force cleanup all replay buffers
        foreach (var buffer in replayBuffers)
        {
            if (buffer != null) buffer.ForceCleanup();
        }
        
        foreach (var buffer in maddpgBuffers)
        {
            if (buffer != null) buffer.ForceCleanup();
        }
        
        ForceGarbageCollection();
        LogInfo("Force memory cleanup completed");
    }
    
    #endregion
    
    #region Error Handling
    
    private void OnLogMessageReceived(string logString, string stackTrace, LogType type)
    {
        if (!enableErrorHandling) return;
        
        // Ignore our own system manager logs to prevent feedback loops
        if (logString.Contains("[SystemManager]"))
        {
            return;
        }
        
        string errorKey = $"{type}_{logString}";
        
        // Track error frequency
        if (!errorCounts.ContainsKey(errorKey))
        {
            errorCounts[errorKey] = 0;
        }
        errorCounts[errorKey]++;
        
        // Update system state
        systemState.totalErrors++;
        if (type == LogType.Error || type == LogType.Exception)
        {
            systemState.criticalErrors++;
            consecutiveErrors++;
            lastErrorTime = Time.time;
        }
        else if (type == LogType.Warning)
        {
            consecutiveErrors = Mathf.Max(0, consecutiveErrors - 1);
        }
        
        // Check for error patterns
        if (errorCounts[errorKey] > 10)
        {
            LogWarning($"Recurring error: {errorKey} (Count: {errorCounts[errorKey]})");
            if (enableAutomaticRecovery)
            {
                AttemptAutomaticRecovery(errorKey, type);
            }
        }
    }
    
    private void AttemptAutomaticRecovery(string errorKey, LogType type)
    {
        LogInfo($"Attempting automatic recovery for: {errorKey}");
        
        try
        {
            if (errorKey.Contains("NullReferenceException"))
            {
                PerformNullReferenceRecovery();
            }
            else if (errorKey.Contains("OutOfMemoryException"))
            {
                ForceMemoryCleanup();
            }
            else if (errorKey.Contains("StackOverflowException"))
            {
                RestartAllComponents();
            }
            else
            {
                PerformGenericRecovery();
            }
            
            systemState.recoveredErrors++;
            LogInfo($"Automatic recovery completed for: {errorKey}");
        }
        catch (Exception e)
        {
            LogError($"Recovery failed for {errorKey}: {e.Message}");
        }
    }
    
    #endregion
    
    #region Health Monitoring
    
    private void PerformHealthCheck()
    {
        if (!enableHealthMonitoring) return;
        
        bool systemHealthy = true;
        int componentErrors = 0;
        
        // Check managed components
        foreach (var component in managedComponents)
        {
            if (component != null)
            {
                try
                {
                    if (!component.IsHealthy())
                    {
                        systemHealthy = false;
                        componentErrors++;
                        LogWarning($"Component health check failed: {component.GetType().Name}");
                    }
                }
                catch (Exception e)
                {
                    systemHealthy = false;
                    componentErrors++;
                    LogError($"Error checking component health: {e.Message}");
                }
            }
        }
        
        // Check memory usage
        UpdateMemoryMetrics();
        if (systemState.memoryUsageMB > memoryThresholdMB)
        {
            systemHealthy = false;
        }
        
        // Update system state
        systemState.isHealthy = systemHealthy;
        systemState.componentErrors = componentErrors;
        systemState.lastHealthCheck = Time.time;
        
        if (!systemHealthy)
        {
            LogWarning($"System health check failed. Component errors: {componentErrors}");
            if (enableAutomaticRecovery)
            {
                PerformSystemRecovery();
            }
        }
        else
        {
            consecutiveErrors = 0; // Reset consecutive errors on healthy check
        }
    }
    
    private void UpdateMemoryMetrics()
    {
        long currentMemory = System.GC.GetTotalMemory(false);
        systemState.memoryUsageMB = currentMemory / (1024f * 1024f);
        
        if (currentMemory > systemState.peakMemoryUsage)
        {
            systemState.peakMemoryUsage = currentMemory;
        }
        
        // Track memory history
        memoryHistory.Enqueue(systemState.memoryUsageMB);
        if (memoryHistory.Count > HISTORY_SIZE)
        {
            memoryHistory.Dequeue();
        }
    }
    
    #endregion
    
    #region Performance Optimization
    
    private void PerformPerformanceCheck()
    {
        if (!enablePerformanceOptimization) return;
        
        // Calculate average frame time
        if (frameTimeHistory.Count > 0)
        {
            float totalFrameTime = 0f;
            foreach (float frameTime in frameTimeHistory)
            {
                totalFrameTime += frameTime;
            }
            systemState.averageFrameTime = totalFrameTime / frameTimeHistory.Count;
        }
        
        // Calculate system load
        systemState.systemLoad = CalculateSystemLoad();
        
        // Performance optimization actions (with cooldown)
        if (systemState.systemLoad > 0.8f && Time.time - lastPerformanceOptimization > 30f)
        {
            LogWarning($"High system load: {systemState.systemLoad:F2}");
            if (enableAutomaticRecovery)
            {
                PerformPerformanceOptimization();
                lastPerformanceOptimization = Time.time;
            }
        }
    }
    
    private float CalculateSystemLoad()
    {
        float memoryLoad = systemState.memoryUsageMB / criticalMemoryThresholdMB;
        float frameLoad = systemState.averageFrameTime / maxFrameTime;
        float componentLoad = (float)systemState.componentErrors / Mathf.Max(1, managedComponents.Count);
        
        return (memoryLoad + frameLoad + componentLoad) / 3f;
    }
    
    private void PerformPerformanceOptimization()
    {
        LogInfo("Performing performance optimization...");
        
        // Force memory cleanup
        ForceMemoryCleanup();
        
        // Restart unhealthy components
        foreach (var component in managedComponents)
        {
            if (component != null && !component.IsHealthy())
            {
                try
                {
                    component.Restart();
                    LogInfo($"Restarted component: {component.GetType().Name}");
                }
                catch (Exception e)
                {
                    LogError($"Failed to restart component: {e.Message}");
                }
            }
        }
    }
    
    #endregion
    
    #region Recovery Methods
    
    private void PerformSystemRecovery()
    {
        LogInfo("Performing system recovery...");
        
        try
        {
            // Execute component recovery
            foreach (var component in managedComponents)
            {
                if (component != null)
                {
                    try
                    {
                        component.Restart();
                    }
                    catch (Exception e)
                    {
                        LogError($"Failed to restart component: {e.Message}");
                    }
                }
            }
            
            // Memory cleanup
            ForceMemoryCleanup();
            
            LogInfo("System recovery completed");
        }
        catch (Exception e)
        {
            LogError($"System recovery failed: {e.Message}");
        }
    }
    
    private void PerformEmergencyRecovery()
    {
        LogError("EMERGENCY RECOVERY INITIATED!");
        
        try
        {
            // Reset error counters
            consecutiveErrors = 0;
            errorCounts.Clear();
            
            // Emergency memory cleanup
            ForceMemoryCleanup();
            
            // Restart all components
            RestartAllComponents();
            
            // Force garbage collection
            ForceGarbageCollection();
            
            LogError("Emergency recovery completed");
        }
        catch (Exception e)
        {
            LogError($"Emergency recovery failed: {e.Message}");
        }
    }
    
    private void RestartAllComponents()
    {
        foreach (var component in managedComponents)
        {
            if (component != null)
            {
                try
                {
                    component.Restart();
                }
                catch (Exception e)
                {
                    LogError($"Failed to restart component: {e.Message}");
                }
            }
        }
    }
    
    private void PerformNullReferenceRecovery()
    {
        LogInfo("Performing null reference recovery...");
        ForceGarbageCollection();
    }
    
    private void PerformGenericRecovery()
    {
        LogInfo("Performing generic recovery...");
        ForceMemoryCleanup();
    }
    
    #endregion
    
    #region Component Registration
    
    public void RegisterComponent(ISystemComponent component)
    {
        if (component != null && !managedComponents.Contains(component))
        {
            managedComponents.Add(component);
            LogInfo($"Registered component: {component.GetType().Name}");
        }
    }
    
    public void UnregisterComponent(ISystemComponent component)
    {
        if (component != null && managedComponents.Contains(component))
        {
            managedComponents.Remove(component);
            LogInfo($"Unregistered component: {component.GetType().Name}");
        }
    }
    
    public void RegisterResourceCleanup(IResourceCleanup component)
    {
        if (component != null && !resourceCleanupComponents.Contains(component))
        {
            resourceCleanupComponents.Add(component);
            LogInfo($"Registered resource cleanup: {component.GetType().Name}");
        }
    }
    
    public void RegisterReplayBuffer(ExperienceReplayBuffer buffer)
    {
        if (buffer != null && !replayBuffers.Contains(buffer))
        {
            replayBuffers.Add(buffer);
            LogInfo("Registered QMIX replay buffer");
        }
    }
    
    public void RegisterMADDPGBuffer(MADDPGExperienceReplayBuffer buffer)
    {
        if (buffer != null && !maddpgBuffers.Contains(buffer))
        {
            maddpgBuffers.Add(buffer);
            LogInfo("Registered MADDPG replay buffer");
        }
    }
    
    #endregion
    
    #region Utility Methods
    
    private void ForceGarbageCollection()
    {
        if (!enableGarbageCollection) return;
        
        long memoryBefore = System.GC.GetTotalMemory(false);
        System.GC.Collect();
        System.GC.WaitForPendingFinalizers();
        System.GC.Collect();
        long memoryAfter = System.GC.GetTotalMemory(false);
        
        systemState.totalGarbageCollections++;
        
        float memoryFreedMB = (memoryBefore - memoryAfter) / (1024f * 1024f);
        LogInfo($"Garbage collection completed. Memory freed: {memoryFreedMB:F2} MB");
    }
    
    private void CreateAlert(AlertType type, string message)
    {
        systemState.activeAlerts.Add(new SystemAlert
        {
            type = type,
            message = message,
            timestamp = Time.time,
            severity = GetAlertSeverity(type)
        });
        
        if (type == AlertType.Critical)
        {
            LogError($"CRITICAL ALERT: {message}");
        }
        else
        {
            LogWarning($"ALERT: {message}");
        }
    }
    
    private AlertSeverity GetAlertSeverity(AlertType type)
    {
        switch (type)
        {
            case AlertType.Critical:
                return AlertSeverity.Critical;
            case AlertType.Warning:
                return AlertSeverity.Warning;
            default:
                return AlertSeverity.Info;
        }
    }
    
    private void LogSystemStatus()
    {
        if (!enableSystemLogging) return;
        
        LogInfo($"=== SYSTEM STATUS ===");
        LogInfo($"Health: {(systemState.isHealthy ? "HEALTHY" : "UNHEALTHY")}");
        LogInfo($"Memory: {systemState.memoryUsageMB:F2} MB (Peak: {systemState.peakMemoryUsage / (1024f * 1024f):F2} MB)");
        LogInfo($"Frame Rate: {systemState.frameRate:F1} FPS");
        LogInfo($"Total Errors: {systemState.totalErrors}");
        LogInfo($"Critical Errors: {systemState.criticalErrors}");
        LogInfo($"Recovered Errors: {systemState.recoveredErrors}");
        LogInfo($"Managed Components: {managedComponents.Count}");
        LogInfo($"Active Alerts: {systemState.activeAlerts.Count}");
    }
    
    private void LogInfo(string message)
    {
        if (enableSystemLogging)
        {
            Debug.Log($"[SystemManager] {message}");
        }
    }
    
    private void LogWarning(string message)
    {
        if (enableSystemLogging)
        {
            Debug.LogWarning($"[SystemManager] {message}");
        }
    }
    
    private void LogError(string message)
    {
        if (enableSystemLogging)
        {
            Debug.LogError($"[SystemManager] {message}");
        }
    }
    
    #endregion
    
    #region Public API
    
    public SystemState GetSystemState()
    {
        return systemState;
    }
    
    public bool IsSystemHealthy()
    {
        return systemState.isHealthy && consecutiveErrors < maxConsecutiveErrors;
    }
    
    public float GetMemoryUsageMB()
    {
        return systemState.memoryUsageMB;
    }
    
    public float GetPeakMemoryUsageMB()
    {
        return systemState.peakMemoryUsage / (1024f * 1024f);
    }
    
    public List<SystemAlert> GetActiveAlerts()
    {
        return new List<SystemAlert>(systemState.activeAlerts);
    }
    
    public Dictionary<string, int> GetErrorStatistics()
    {
        return new Dictionary<string, int>(errorCounts);
    }
    
    #endregion
    
    void OnDestroy()
    {
        Application.logMessageReceived -= OnLogMessageReceived;
    }
}

#region Data Structures

/// <summary>
/// System state container
/// </summary>
[System.Serializable]
public class SystemState
{
    public bool isInitialized;
    public bool isHealthy;
    public float memoryUsageMB;
    public long peakMemoryUsage;
    public float frameRate;
    public float frameTime;
    public float averageFrameTime;
    public float systemLoad;
    public int totalErrors;
    public int criticalErrors;
    public int recoveredErrors;
    public int componentErrors;
    public int totalCleanups;
    public int totalGarbageCollections;
    public int consecutiveSlowFrames;
    public float lastHealthCheck;
    public List<SystemAlert> activeAlerts = new List<SystemAlert>();
}

/// <summary>
/// System alert container
/// </summary>
[System.Serializable]
public class SystemAlert
{
    public AlertType type;
    public string message;
    public float timestamp;
    public AlertSeverity severity;
}

/// <summary>
/// Alert types
/// </summary>
public enum AlertType
{
    Info,
    Warning,
    Critical
}

/// <summary>
/// Alert severity levels
/// </summary>
public enum AlertSeverity
{
    Info,
    Warning,
    Critical
}

/// <summary>
/// Interface for components that need resource cleanup
/// </summary>
public interface IResourceCleanup
{
    void CleanupResources();
}

/// <summary>
/// Interface for system components that can be monitored and recovered
/// </summary>
public interface ISystemComponent
{
    bool IsHealthy();
    void Restart();
    void Reset();
    void ValidateParameters();
}

#endregion
