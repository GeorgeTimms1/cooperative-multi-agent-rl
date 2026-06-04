using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Event-driven system to replace Update loops with efficient event-based architecture
/// Reduces CPU overhead by only processing when events occur
/// </summary>
public class EventDrivenSystem : MonoBehaviour
{
    [Header("Event System Configuration")]
    public bool enableEventDrivenUpdates = true;
    public float eventProcessingInterval = 0.1f; // 10 FPS event processing
    public int maxEventsPerFrame = 10;
    
    [Header("Performance Monitoring")]
    public bool enablePerformanceMonitoring = true;
    public float performanceLogInterval = 5f;
    
    // Event queues
    private Queue<SystemEvent> eventQueue = new Queue<SystemEvent>();
    private List<SystemEvent> processedEvents = new List<SystemEvent>();
    
    // Event handlers
    private Dictionary<EventType, List<Action<SystemEvent>>> eventHandlers = new Dictionary<EventType, List<Action<SystemEvent>>>();
    
    // Performance tracking
    private int eventsProcessed = 0;
    private int eventsQueued = 0;
    private float lastPerformanceLog = 0f;
    
    // Singleton pattern
    private static EventDrivenSystem instance;
    public static EventDrivenSystem Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<EventDrivenSystem>();
                if (instance == null)
                {
                    GameObject go = new GameObject("EventDrivenSystem");
                    instance = go.AddComponent<EventDrivenSystem>();
                }
            }
            return instance;
        }
    }
    
    void Start()
    {
        InitializeEventSystem();
    }
    
    private void InitializeEventSystem()
    {
        // Initialize event handlers for all event types
        foreach (EventType eventType in Enum.GetValues(typeof(EventType)))
        {
            eventHandlers[eventType] = new List<Action<SystemEvent>>();
        }
        
        Debug.Log("[EventDrivenSystem] Initialized with event-driven architecture");
    }
    
    void Update()
    {
        if (!enableEventDrivenUpdates) return;
        
        // Process events at controlled rate
        if (Time.time - lastPerformanceLog >= eventProcessingInterval)
        {
            ProcessEvents();
            lastPerformanceLog = Time.time;
        }
        
        // Log performance periodically
        if (enablePerformanceMonitoring && Time.time - lastPerformanceLog >= performanceLogInterval)
        {
            LogPerformanceStats();
            lastPerformanceLog = Time.time;
        }
    }
    
    /// <summary>
    /// Queue an event for processing
    /// </summary>
    public void QueueEvent(EventType eventType, object data = null, float priority = 0f)
    {
        if (!enableEventDrivenUpdates) return;
        
        var systemEvent = new SystemEvent
        {
            eventType = eventType,
            data = data,
            priority = priority,
            timestamp = Time.time,
            id = System.Guid.NewGuid().ToString()
        };
        
        eventQueue.Enqueue(systemEvent);
        eventsQueued++;
    }
    
    /// <summary>
    /// Subscribe to an event type
    /// </summary>
    public void Subscribe(EventType eventType, Action<SystemEvent> handler)
    {
        if (eventHandlers.ContainsKey(eventType))
        {
            eventHandlers[eventType].Add(handler);
        }
    }
    
    /// <summary>
    /// Unsubscribe from an event type
    /// </summary>
    public void Unsubscribe(EventType eventType, Action<SystemEvent> handler)
    {
        if (eventHandlers.ContainsKey(eventType))
        {
            eventHandlers[eventType].Remove(handler);
        }
    }
    
    /// <summary>
    /// Process all queued events
    /// </summary>
    private void ProcessEvents()
    {
        int eventsProcessedThisFrame = 0;
        processedEvents.Clear();
        
        while (eventQueue.Count > 0 && eventsProcessedThisFrame < maxEventsPerFrame)
        {
            var systemEvent = eventQueue.Dequeue();
            processedEvents.Add(systemEvent);
            
            // Process event
            ProcessEvent(systemEvent);
            
            eventsProcessedThisFrame++;
            eventsProcessed++;
        }
    }
    
    /// <summary>
    /// Process a single event
    /// </summary>
    private void ProcessEvent(SystemEvent systemEvent)
    {
        if (eventHandlers.ContainsKey(systemEvent.eventType))
        {
            foreach (var handler in eventHandlers[systemEvent.eventType])
            {
                try
                {
                    handler.Invoke(systemEvent);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[EventDrivenSystem] Error processing event {systemEvent.eventType}: {e.Message}");
                }
            }
        }
    }
    
    /// <summary>
    /// Log performance statistics
    /// </summary>
    private void LogPerformanceStats()
    {
        float eventsPerSecond = eventsProcessed / performanceLogInterval;
        int queueSize = eventQueue.Count;
        
        Debug.Log($"[EventDrivenSystem] Performance: {eventsPerSecond:F1} events/sec, Queue: {queueSize}, Processed: {eventsProcessed}");
        
        // Reset counters
        eventsProcessed = 0;
        eventsQueued = 0;
    }
    
    /// <summary>
    /// Get current system statistics
    /// </summary>
    public EventSystemStats GetStats()
    {
        return new EventSystemStats
        {
            eventsInQueue = eventQueue.Count,
            eventsProcessed = eventsProcessed,
            eventsQueued = eventsQueued,
            activeHandlers = GetActiveHandlerCount()
        };
    }
    
    private int GetActiveHandlerCount()
    {
        int count = 0;
        foreach (var handlers in eventHandlers.Values)
        {
            count += handlers.Count;
        }
        return count;
    }
}

/// <summary>
/// System event structure
/// </summary>
[System.Serializable]
public struct SystemEvent
{
    public EventType eventType;
    public object data;
    public float priority;
    public float timestamp;
    public string id;
}

/// <summary>
/// Event types in the system
/// </summary>
public enum EventType
{
    // Agent events
    AgentMoved,
    AgentTargetReached,
    AgentCollision,
    AgentEpisodeEnd,
    
    // Algorithm events
    AlgorithmChanged,
    AlgorithmPerformanceUpdated,
    AlgorithmTrainingStep,
    
    // Environment events
    TargetFound,
    TargetLost,
    EnvironmentChanged,
    EpisodeComplete,
    
    // System events
    PerformanceMetricsUpdated,
    SystemInitialized,
    SystemShutdown,
    
    // Sensor events
    SensorDataUpdated,
    RaycastBatchComplete,
    TargetDetectionBatchComplete
}

/// <summary>
/// Event system statistics
/// </summary>
[System.Serializable]
public struct EventSystemStats
{
    public int eventsInQueue;
    public int eventsProcessed;
    public int eventsQueued;
    public int activeHandlers;
}

/// <summary>
/// Event data structures for common events
/// </summary>
[System.Serializable]
public struct AgentMovedEventData
{
    public DroneAgent agent;
    public Vector3 fromPosition;
    public Vector3 toPosition;
    public float distance;
}

[System.Serializable]
public struct TargetFoundEventData
{
    public DroneAgent agent;
    public Vector3 targetPosition;
    public float detectionTime;
    public int targetsRemaining;
}

[System.Serializable]
public struct AlgorithmChangedEventData
{
    public AlgorithmType fromAlgorithm;
    public AlgorithmType toAlgorithm;
    public float switchTime;
}

[System.Serializable]
public struct PerformanceUpdatedEventData
{
    public PerformanceMetrics metrics;
    public float updateTime;
    public bool isSignificant;
}
