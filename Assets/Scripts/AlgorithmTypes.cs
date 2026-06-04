using System;

/// <summary>
/// Enumeration of supported algorithms for the research comparison
/// </summary>
public enum AlgorithmType
{
    QMIX,       // QMIX for cooperative multi-agent learning
    MADDPG,     // Multi-Agent Deep Deterministic Policy Gradient
    AStar       // Centralized A* planning baseline
}

/// <summary>
/// Configuration for algorithm-specific parameters
/// </summary>
[Serializable]
public class AlgorithmConfig
{
    public AlgorithmType algorithmType;
    public string configPath;
    public bool isCentralized;
    public bool requiresCommunication;
    public float communicationRange = 50f;
    public int maxSteps = 1000000;
    public float learningRate = 1e-3f;
    
    // QMIX specific parameters
    public int mixingNetworkSize = 32;
    public float epsilonStart = 1.0f;
    public float epsilonEnd = 0.05f;
    public int epsilonDecaySteps = 100000;
    
    // MADDPG specific parameters
    public float tau = 0.01f; // Soft update parameter
    public float noiseScale = 0.1f;
    public int replayBufferSize = 100000;
    
    // A* specific parameters
    public float pathfindingUpdateInterval = 0.1f;
    public bool useDynamicReplanning = true;
    public float replanningThreshold = 2.0f;
}

/// <summary>
/// Performance metrics for algorithm comparison
/// </summary>
[Serializable]
public class PerformanceMetrics
{
    public AlgorithmType algorithmType;
    public float episodeTime;
    public int targetsFound;
    public int totalTargets;
    public float coverageEfficiency;
    public float averageTargetDetectionTime;
    public float communicationEfficiency;
    public float coordinationScore;
    public int totalSteps;
    public float totalReward;
    public float successRate;
    
    // Additional fields for comprehensive evaluation
    public int seed = 0;
    public int episode = 0;
    
    public float GetCompletionRate() => totalTargets > 0 ? (float)targetsFound / totalTargets : 0f;
    public float GetEfficiencyScore() => GetCompletionRate() / UnityEngine.Mathf.Max(episodeTime, 0.1f);
}
