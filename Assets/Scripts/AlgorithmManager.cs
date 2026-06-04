using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Unity.MLAgents;
using System.IO;
using System.Text;

public class AlgorithmManager : MonoBehaviour
{
    [Header("Algorithm Configuration")]
    public AlgorithmType currentAlgorithm = AlgorithmType.QMIX;
    public AlgorithmConfig[] algorithmConfigs;
    
    [Header("Factorial Design Support")]
    public FactorialExperimentController factorialController;
    
    [Header("Performance Tracking")]
    public bool enablePerformanceTracking = true;
    public float evaluationInterval = 10f;
    
    [Header("Report Generation")]
    public bool generateReports = true;
    public bool generateCSVReports = true;
    public bool generateJSONReports = true;
    public bool generateVisualizationData = true;
    public string reportDirectory = "EvaluationReports";
    
    [Header("References")]
    public SwarmManager swarmManager;
    
    private List<PerformanceMetrics> performanceHistory = new List<PerformanceMetrics>();
    private PerformanceMetrics currentMetrics;
    private float lastEvaluationTime;
    private int currentEvaluationEpisode;
    
    private QMIXCoordinator qmixCoordinator;
    private MADDPGCoordinator maddpgCoordinator;
    
    void Start()
    {
        InitializeAlgorithmConfigs();
        InitializeAlgorithmComponents();
        SetupCurrentAlgorithm();
        
        if (enablePerformanceTracking)
        {
            currentMetrics = new PerformanceMetrics();
            currentMetrics.algorithmType = currentAlgorithm;
        }
        
        // Create report directory
        if (generateReports)
        {
            CreateReportDirectory();
        }
        
        Debug.Log($"AlgorithmManager initialized with {algorithmConfigs.Length} algorithms");
        
        // Initialize factorial design coordination
        Debug.Log("FACTORIAL DESIGN MODE ENABLED");
        Debug.Log("AlgorithmManager will coordinate with FactorialExperimentController");
        if (factorialController == null)
        {
            factorialController = FindFirstObjectByType<FactorialExperimentController>();
        }
    }
    
    void Update()
    {
        if (enablePerformanceTracking && Time.time - lastEvaluationTime > evaluationInterval)
        {
            UpdatePerformanceMetrics();
            lastEvaluationTime = Time.time;
        }
    }
    
    private void InitializeAlgorithmConfigs()
    {
        algorithmConfigs = new AlgorithmConfig[4];
        
        algorithmConfigs[0] = new AlgorithmConfig
        {
            algorithmType = AlgorithmType.QMIX,
            configPath = "config/qmix.yaml",
            isCentralized = false,
            requiresCommunication = true,
            communicationRange = 50f,
            maxSteps = 1000000,
            learningRate = 1e-3f
        };
        
        // QMIX Configuration (qmix.yaml) - Centralized variant
        algorithmConfigs[1] = new AlgorithmConfig
        {
            algorithmType = AlgorithmType.QMIX,
            configPath = "config/qmix.yaml",
            isCentralized = true,
            requiresCommunication = true,
            communicationRange = 50f,
            maxSteps = 1000000,
            learningRate = 1e-3f,
            mixingNetworkSize = 32,
            epsilonStart = 1.0f,
            epsilonEnd = 0.05f,
            epsilonDecaySteps = 100000
        };
        
        // MADDPG Configuration (maddpg.yaml)
        algorithmConfigs[2] = new AlgorithmConfig
        {
            algorithmType = AlgorithmType.MADDPG,
            configPath = "config/maddpg.yaml",
            isCentralized = false,
            requiresCommunication = true,
            communicationRange = 50f,
            maxSteps = 1000000,
            learningRate = 1e-3f,
            tau = 0.01f,
            noiseScale = 0.1f,
            replayBufferSize = 100000
        };
        
        // A* Configuration (astar.yaml)
        algorithmConfigs[3] = new AlgorithmConfig
        {
            algorithmType = AlgorithmType.AStar,
            configPath = "config/astar.yaml",
            isCentralized = true, // A* is centralized by nature
            requiresCommunication = false,
            communicationRange = 10f, // Same as RL sensor range
            maxSteps = 100000,
            learningRate = 1e-3f,
            pathfindingUpdateInterval = 0.5f, // Same as RL update rate
            useDynamicReplanning = true,
            replanningThreshold = 2.0f
        };
        
        Debug.Log($"Initialized {algorithmConfigs.Length} algorithm configurations");
    }

    private void InitializeAlgorithmComponents()
    {
        // Initialize QMIX coordinator
        qmixCoordinator = gameObject.GetComponent<QMIXCoordinator>();
        if (qmixCoordinator == null)
        {
            qmixCoordinator = gameObject.AddComponent<QMIXCoordinator>();
        }
        
        // Initialize MADDPG coordinator
        maddpgCoordinator = gameObject.GetComponent<MADDPGCoordinator>();
        if (maddpgCoordinator == null)
        {
            maddpgCoordinator = gameObject.AddComponent<MADDPGCoordinator>();
        }
        
        
        // Initialize Constrained A* planner
        var constrainedPlanner = gameObject.GetComponent<ConstrainedAStarPlanner>();
        if (constrainedPlanner == null)
        {
            constrainedPlanner = gameObject.AddComponent<ConstrainedAStarPlanner>();
        }
        
        Debug.Log("Algorithm components initialized");
    }
    
    public void SetAlgorithm(AlgorithmType algorithmType)
    {
        if (currentAlgorithm == algorithmType) return;
        
        Debug.Log($"Switching algorithm from {currentAlgorithm} to {algorithmType}");
        
        // Deactivate current algorithm
        DeactivateCurrentAlgorithm();
        
        // Set new algorithm
        currentAlgorithm = algorithmType;
        
        // Setup new algorithm
        SetupCurrentAlgorithm();
        
        // Update metrics
        if (currentMetrics != null)
        {
            currentMetrics.algorithmType = currentAlgorithm;
        }
    }
    
    public AlgorithmType GetCurrentAlgorithm()
    {
        return currentAlgorithm;
    }
    
    private void SetupCurrentAlgorithm()
    {
        switch (currentAlgorithm)
        {
            case AlgorithmType.QMIX:
                SetupQMIX();
                break;
            case AlgorithmType.MADDPG:
                SetupMADDPG();
                break;
            case AlgorithmType.AStar:
                SetupAStar();
                break;
        }
    }
    
    
    private void SetupQMIX()
    {
        // Safely enable/disable coordinators with null checks
        if (qmixCoordinator != null)
        {
            qmixCoordinator.enabled = true;
        }
        
        if (maddpgCoordinator != null)
        {
            maddpgCoordinator.enabled = false;
        }
        
        var constrainedPlanner = gameObject.GetComponent<ConstrainedAStarPlanner>();
        if (constrainedPlanner != null)
        {
            constrainedPlanner.enabled = false;
        }
        
        // Configure swarm for QMIX
        if (swarmManager != null)
        {
            swarmManager.SetAlgorithmMode(AlgorithmType.QMIX);
        }
        
        // Initialize QMIX networks
        if (qmixCoordinator != null)
        {
            qmixCoordinator.Initialize(swarmManager);
        }
    }
    
    private void SetupMADDPG()
    {
        // Safely enable/disable coordinators with null checks
        if (qmixCoordinator != null)
        {
            qmixCoordinator.enabled = false;
        }
        
        if (maddpgCoordinator != null)
        {
            maddpgCoordinator.enabled = true;
        }
        
        var constrainedPlanner = gameObject.GetComponent<ConstrainedAStarPlanner>();
        if (constrainedPlanner != null)
        {
            constrainedPlanner.enabled = false;
        }
        
        // Configure swarm for MADDPG
        if (swarmManager != null)
        {
            swarmManager.SetAlgorithmMode(AlgorithmType.MADDPG);
        }
        
        // Initialize MADDPG networks
        if (maddpgCoordinator != null)
        {
            maddpgCoordinator.Initialize(swarmManager);
        }
    }
    
    private void SetupAStar()
    {
        // Safely enable/disable coordinators with null checks
        if (qmixCoordinator != null)
        {
            qmixCoordinator.enabled = false;
        }
        
        if (maddpgCoordinator != null)
        {
            maddpgCoordinator.enabled = false;
        }
        
        // Configure swarm for A*
        if (swarmManager != null)
        {
            swarmManager.SetAlgorithmMode(AlgorithmType.AStar);
        }
        
        // Initialize Constrained A* planner
        var constrainedPlanner = gameObject.GetComponent<ConstrainedAStarPlanner>();
        if (constrainedPlanner != null)
        {
            constrainedPlanner.enabled = true;
            constrainedPlanner.Initialize(swarmManager);
        }
    }
    
    private void DeactivateCurrentAlgorithm()
    {
        // Safely deactivate coordinators with null checks
        if (qmixCoordinator != null)
        {
            qmixCoordinator.enabled = false;
        }
        
        if (maddpgCoordinator != null)
        {
            maddpgCoordinator.enabled = false;
        }
        
        // Deactivate constrained A* planner
        var constrainedPlanner = gameObject.GetComponent<ConstrainedAStarPlanner>();
        if (constrainedPlanner != null)
        {
            constrainedPlanner.enabled = false;
        }
    }
    
    private void UpdatePerformanceMetrics()
    {
        if (currentMetrics == null || swarmManager == null) return;
        
        // Update current episode metrics
        currentMetrics.episodeTime = Time.time - swarmManager.GetEpisodeStartTime();
        currentMetrics.targetsFound = swarmManager.GetTargetsFound();
        currentMetrics.totalTargets = swarmManager.GetTotalTargets();
        currentMetrics.totalSteps = swarmManager.GetTotalSteps();
        currentMetrics.totalReward = swarmManager.GetTotalReward();
        
        // Calculate derived metrics
        currentMetrics.coverageEfficiency = CalculateCoverageEfficiency();
        currentMetrics.averageTargetDetectionTime = CalculateAverageDetectionTime();
        currentMetrics.communicationEfficiency = CalculateCommunicationEfficiency();
        currentMetrics.coordinationScore = CalculateCoordinationScore();
        currentMetrics.successRate = currentMetrics.GetCompletionRate();
    }
    
    private float CalculateCoverageEfficiency()
    {
        // Calculate how efficiently the swarm covers the search area
        if (swarmManager == null) return 0f;
        
        var agents = swarmManager.GetActiveAgents();
        if (agents.Count == 0) return 0f;
        
        float totalArea = swarmManager.GetSearchAreaSize();
        float coveredArea = 0f;
        
        // Simple coverage calculation based on agent positions
        foreach (var agent in agents)
        {
            if (agent != null)
            {
                // Each agent covers a circular area
                coveredArea += Mathf.PI * Mathf.Pow(agent.GetSensorRange(), 2);
            }
        }
        
        return Mathf.Min(coveredArea / totalArea, 1f);
    }
    
    private float CalculateAverageDetectionTime()
    {
        // Calculate average time to detect each target
        if (currentMetrics.targetsFound == 0) return 0f;
        
        return currentMetrics.episodeTime / currentMetrics.targetsFound;
    }
    
    private float CalculateCommunicationEfficiency()
    {
        // Calculate communication efficiency based on packet loss and coordination
        if (swarmManager == null) return 1f;
        
        float packetLoss = swarmManager.GetPacketLossProbability();
        float agentDropout = swarmManager.GetAgentDropoutProbability();
        
        // Efficiency decreases with communication issues
        return (1f - packetLoss) * (1f - agentDropout);
    }
    
    private float CalculateCoordinationScore()
    {
        // Calculate how well agents coordinate (avoid overlap, share information)
        if (swarmManager == null) return 0f;
        
        var agents = swarmManager.GetActiveAgents();
        if (agents.Count < 2) return 1f;
        
        float coordinationScore = 0f;
        int comparisons = 0;
        
        // Check for coordination between agent pairs
        for (int i = 0; i < agents.Count; i++)
        {
            for (int j = i + 1; j < agents.Count; j++)
            {
                if (agents[i] != null && agents[j] != null)
                {
                    float distance = Vector3.Distance(agents[i].transform.position, agents[j].transform.position);
                    float optimalDistance = 10f; // Optimal spacing between agents
                    
                    // Score based on how close to optimal distance
                    float distanceScore = 1f - Mathf.Abs(distance - optimalDistance) / optimalDistance;
                    coordinationScore += Mathf.Max(0f, distanceScore);
                    comparisons++;
                }
            }
        }
        
        return comparisons > 0 ? coordinationScore / comparisons : 0f;
    }
    
    public PerformanceMetrics GetCurrentMetrics()
    {
        return currentMetrics;
    }
    
    public List<PerformanceMetrics> GetPerformanceHistory()
    {
        return new List<PerformanceMetrics>(performanceHistory);
    }
    
    public void StartEvaluation()
    {
        currentEvaluationEpisode = 0;
        performanceHistory.Clear();
        Debug.Log($"Starting evaluation of {currentAlgorithm} algorithm");
    }
    
    public void OnEpisodeComplete()
    {
        if (enablePerformanceTracking && currentMetrics != null)
        {
            performanceHistory.Add(currentMetrics);
            currentEvaluationEpisode++;
            
            Debug.Log($"Episode complete | " +
                     $"{currentAlgorithm} | " +
                     $"Targets: {currentMetrics.targetsFound}/{currentMetrics.totalTargets} | " +
                     $"Time: {currentMetrics.episodeTime:F2}s | " +
                     $"Efficiency: {currentMetrics.GetEfficiencyScore():F3}");
            
            // FactorialExperimentController handles episode progression
            // This method just tracks performance metrics
            
            // Initialize metrics for next episode
            currentMetrics = new PerformanceMetrics();
            currentMetrics.algorithmType = currentAlgorithm;
        }
    }
    
    private void CreateReportDirectory()
    {
        if (!Directory.Exists(reportDirectory))
        {
            Directory.CreateDirectory(reportDirectory);
            Debug.Log($"Created report directory: {reportDirectory}");
        }
    }
    
    // Getters for SwarmManager integration
    public float GetPacketLossProbability()
    {
        return swarmManager != null ? swarmManager.GetPacketLossProbability() : 0f;
    }
    
    public float GetAgentDropoutProbability()
    {
        return swarmManager != null ? swarmManager.GetAgentDropoutProbability() : 0f;
    }
    
    public List<DroneAgent> GetActiveAgents()
    {
        return swarmManager != null ? swarmManager.GetActiveAgents() : new List<DroneAgent>();
    }
    
    public float GetSearchAreaSize()
    {
        return swarmManager != null ? swarmManager.GetSearchAreaSize() : 1000f;
    }
    
    public float GetEpisodeStartTime()
    {
        return swarmManager != null ? swarmManager.GetEpisodeStartTime() : Time.time;
    }
    
    public int GetTargetsFound()
    {
        return swarmManager != null ? swarmManager.GetTargetsFound() : 0;
    }
    
    public int GetTotalTargets()
    {
        return swarmManager != null ? swarmManager.GetTotalTargets() : 0;
    }
    
    public int GetTotalSteps()
    {
        return swarmManager != null ? swarmManager.GetTotalSteps() : 0;
    }
    
    public float GetTotalReward()
    {
        return swarmManager != null ? swarmManager.GetTotalReward() : 0f;
    }
}
