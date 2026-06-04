using System;

/// <summary>
/// Additional experiment type definitions
/// Core types (AlgorithmType, PerformanceMetrics, AlgorithmConfig) are in AlgorithmTypes.cs
/// </summary>

/// <summary>
/// Environment types for factorial experiments
/// </summary>
[Serializable]
public enum EnvironmentType
{
    Static,
    Dynamic
}

/// <summary>
/// Experimental result for factorial experiments and statistical analysis
/// </summary>
[Serializable]
public class ExperimentalResult
{
    public ExperimentCondition condition;
    public int seed;
    public int episode;
    public float episodeTime;
    public int targetsFound;
    public int totalTargets;
    public float coverageEfficiency;
    public float detectionTime;
    public float communicationOverhead;
    public float totalReward;
}

