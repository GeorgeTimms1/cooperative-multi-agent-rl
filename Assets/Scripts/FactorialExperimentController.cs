using UnityEngine;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Clean factorial experiment controller
/// Manages 3×3×2 factorial design: Algorithm × Communication × Environment
/// Uses UnifiedResultsManager for all results output
/// </summary>
public class FactorialExperimentController : MonoBehaviour
{
    [Header("Experiment Configuration")]
    [Tooltip("Enable factorial experiment mode")]
    public bool enableFactorialExperiment = true;
    
    [Tooltip("Number of episodes per experimental condition")]
    public int episodesPerCondition = 30;
    
    [Tooltip("Number of random seeds to test")]
    public int numberOfSeeds = 10;
    
    [Header("Factorial Design")]
    [Tooltip("Algorithms to test")]
    public AlgorithmType[] algorithms = { AlgorithmType.QMIX, AlgorithmType.MADDPG, AlgorithmType.AStar };
    
    [Tooltip("Communication levels to test (packet loss probability)")]
    public float[] communicationLevels = { 0f, 0.25f, 0.5f };
    
    [Tooltip("Environment types to test")]
    public EnvironmentType[] environmentTypes = { EnvironmentType.Static, EnvironmentType.Dynamic };
    
    [Header("References")]
    [Tooltip("Swarm manager reference")]
    public SwarmManager swarmManager;
    
    [Tooltip("Algorithm manager reference")]
    public AlgorithmManager algorithmManager;
    
    [Tooltip("Results manager (leave null to auto-find)")]
    public SimpleResultsManager resultsManager;
    
    [Header("Status (Read-Only)")]
    [SerializeField] private bool experimentRunning = false;
    [SerializeField] private int currentConditionIndex = 0;
    [SerializeField] private int currentSeed = 0;
    [SerializeField] private int currentEpisode = 0;
    [SerializeField] private int totalConditions = 0;
    [SerializeField] private string currentProgress = "";
    
    // Experiment state
    private List<ExperimentCondition> conditions = new List<ExperimentCondition>();
    private ExperimentCondition currentCondition;
    private int globalEpisodeNumber = 0;
    
    // Public accessors for UI and other systems
    public int CurrentConditionIndex => currentConditionIndex;
    public int CurrentSeed => currentSeed;
    public int CurrentEpisode => currentEpisode;
    public List<ExperimentCondition> AllConditions => conditions;
    
    #region Unity Lifecycle
    
    private void Start()
    {
        Debug.Log("[FactorialExperiment] ►►► Start() called");
        Debug.Log($"[FactorialExperiment] enableFactorialExperiment = {enableFactorialExperiment}");
        
        InitializeReferences();
        
        if (enableFactorialExperiment)
        {
            Debug.Log("[FactorialExperiment] Auto-starting experiment...");
            InitializeExperiment();
        }
        else
        {
            Debug.LogWarning("[FactorialExperiment] ✗ Factorial experiment is DISABLED in Inspector!");
            Debug.LogWarning("  → Enable 'enableFactorialExperiment' checkbox to auto-start");
        }
    }
    
    private void InitializeReferences()
    {
        Debug.Log("[FactorialExperiment] Initializing references...");
        
        // Find references if not set
        if (swarmManager == null)
        {
            swarmManager = FindFirstObjectByType<SwarmManager>();
            Debug.Log($"[FactorialExperiment] SwarmManager: {(swarmManager != null ? "✓ Found" : "✗ Not found")}");
        }
        
        if (algorithmManager == null)
        {
            algorithmManager = FindFirstObjectByType<AlgorithmManager>();
            Debug.Log($"[FactorialExperiment] AlgorithmManager: {(algorithmManager != null ? "✓ Found" : "✗ Not found")}");
        }
        
        if (resultsManager == null)
        {
            resultsManager = SimpleResultsManager.Instance;
            Debug.Log($"[FactorialExperiment] SimpleResultsManager.Instance: {(resultsManager != null ? "✓ Found" : "✗ NULL")}");
        }
        
        // Validate - only show errors for missing components
        if (swarmManager == null)
            Debug.LogError("[FactorialExperiment] ✗ CRITICAL: SwarmManager not found in scene!");
        
        if (algorithmManager == null)
            Debug.LogError("[FactorialExperiment] ✗ CRITICAL: AlgorithmManager not found in scene!");
        
        if (resultsManager == null)
            Debug.LogError("[FactorialExperiment] ✗ CRITICAL: SimpleResultsManager not found in scene!");
        
        // Summary
        bool allFound = swarmManager != null && algorithmManager != null && resultsManager != null;
        if (allFound)
        {
            Debug.Log("[FactorialExperiment] ✓✓✓ All references initialized successfully!");
        }
        else
        {
            Debug.LogError("[FactorialExperiment] ✗✗✗ Missing required components! Experiment will NOT start.");
        }
    }
    
    #endregion
    
    #region Experiment Control
    
    /// <summary>
    /// Initialize the factorial experimental design
    /// </summary>
    private void InitializeExperiment()
    {
        Debug.Log("═══════════════════════════════════════════");
        Debug.Log("  FACTORIAL EXPERIMENT INITIALIZATION");
        Debug.Log("═══════════════════════════════════════════");
        
        // Generate all experimental conditions
        GenerateConditions();
        
        // Calculate totals
        totalConditions = conditions.Count;
        int totalEpisodes = totalConditions * episodesPerCondition * numberOfSeeds;
        
        Debug.Log($"Factorial Design: {algorithms.Length} × {communicationLevels.Length} × {environmentTypes.Length}");
        Debug.Log($"Total Conditions: {totalConditions}");
        Debug.Log($"Episodes per Condition: {episodesPerCondition}");
        Debug.Log($"Random Seeds: {numberOfSeeds}");
        Debug.Log($"TOTAL EPISODES: {totalEpisodes}");
        Debug.Log("═══════════════════════════════════════════");
        
        // Start the experiment
        StartExperiment();
    }
    
    /// <summary>
    /// Generate all experimental conditions (factorial combinations)
    /// </summary>
    private void GenerateConditions()
    {
        conditions.Clear();
        int conditionId = 0;
        
        foreach (var algorithm in algorithms)
        {
            foreach (var commLevel in communicationLevels)
            {
                foreach (var envType in environmentTypes)
                {
                    conditions.Add(new ExperimentCondition
                    {
                        id = conditionId++,
                        algorithm = algorithm,
                        communicationLevel = commLevel,
                        environmentType = envType
                    });
                }
            }
        }
        
        Debug.Log($"[FactorialExperiment] Generated {conditions.Count} experimental conditions");
    }
    
    /// <summary>
    /// Start the factorial experiment
    /// </summary>
    public void StartExperiment()
    {
        if (experimentRunning)
        {
            Debug.LogWarning("[FactorialExperiment] Experiment already running!");
            return;
        }
        
        if (resultsManager == null)
        {
            Debug.LogError("[FactorialExperiment] ✗ Cannot start experiment - no results manager!");
            Debug.LogError("  → Add SimpleResultsManager component to scene");
            return;
        }
        
        Debug.Log("[FactorialExperiment] Starting results manager...");
        
        // Start the experiment in results manager
        bool resultsStarted = resultsManager.StartExperiment("factorial_experiment");
        
        if (!resultsStarted)
        {
            Debug.LogError("[FactorialExperiment] ✗ Failed to start results manager! Check console for errors.");
            return;
        }
        
        Debug.Log("[FactorialExperiment] ✓ Results manager started successfully");
        
        // Reset state
        currentConditionIndex = 0;
        currentSeed = 0;
        currentEpisode = 0;
        globalEpisodeNumber = 0;
        experimentRunning = true;
        
        Debug.Log("[FactorialExperiment] ✓ Experiment started!");
        Debug.Log($"[FactorialExperiment] Ready to record episodes (experimentRunning={experimentRunning})");
        
        // Load first condition
        LoadNextCondition();
    }
    
    /// <summary>
    /// Load the next experimental condition
    /// </summary>
    private void LoadNextCondition()
    {
        if (currentConditionIndex >= conditions.Count)
        {
            CompleteExperiment();
            return;
        }
        
        currentCondition = conditions[currentConditionIndex];
        
        // Apply condition settings
        ApplyConditionSettings();
        
        // Log progress
        UpdateProgress();
        LogCurrentCondition();
    }
    
    /// <summary>
    /// Apply current condition settings to the environment
    /// </summary>
    private void ApplyConditionSettings()
    {
        // Set algorithm
        if (algorithmManager != null)
        {
            algorithmManager.SetAlgorithm(currentCondition.algorithm);
        }
        
        // Set communication level
        if (swarmManager != null)
        {
            swarmManager.SetCommunicationLevel(currentCondition.communicationLevel);
        }
        
        // Set environment type (if needed)
        // Can add environment configuration here
    }
    
    /// <summary>
    /// Called when an episode completes
    /// </summary>
    public void OnEpisodeComplete()
    {
        // Debug.Log($"[FactorialExperiment] ►►► OnEpisodeComplete called! experimentRunning={experimentRunning}");
        
        if (!experimentRunning)
        {
            Debug.LogWarning("[FactorialExperiment] ✗ Episode complete but experiment not running! Did you start the experiment?");
            return;
        }
        
        // Record episode results
        RecordCurrentEpisode();
        
        // Advance to next episode/condition
        currentEpisode++;
        globalEpisodeNumber++;
        
        // Debug.Log($"[FactorialExperiment] Episode {currentEpisode}/{episodesPerCondition}, Seed {currentSeed}/{numberOfSeeds}, Global #{globalEpisodeNumber}");
        
        if (currentEpisode >= episodesPerCondition)
        {
            currentEpisode = 0;
            currentSeed++;
            
            if (currentSeed >= numberOfSeeds)
            {
                currentSeed = 0;
                currentConditionIndex++;
                
                Debug.Log($"[FactorialExperiment] Condition {currentConditionIndex}/{totalConditions} complete");
            }
        }
        
        // Update progress for UI
        UpdateProgress();
        
        // Load next condition or complete experiment
        if (currentConditionIndex < conditions.Count)
        {
            LoadNextCondition();
        }
        else
        {
            CompleteExperiment();
        }
    }
    
    /// <summary>
    /// Record the current episode's results
    /// </summary>
    private void RecordCurrentEpisode()
    {
        // Debug.Log($"[FactorialExperiment] Recording episode {globalEpisodeNumber}...");
        
        if (resultsManager == null)
        {
            Debug.LogError("[FactorialExperiment] ✗ ResultsManager is NULL! Cannot record episode.");
            return;
        }
        
        if (swarmManager == null)
        {
            Debug.LogError("[FactorialExperiment] ✗ SwarmManager is NULL! Cannot record episode.");
            return;
        }
        
        if (!resultsManager.IsReady())
        {
            Debug.LogError("[FactorialExperiment] ✗ Results manager not ready! Call StartExperiment first.");
            return;
        }
        
        // Get metrics from swarm manager
        float episodeTime = swarmManager.GetEpisodeTime();
        int targetsFound = swarmManager.GetTargetsFound();
        int totalTargets = swarmManager.GetTotalTargets();
        float totalReward = swarmManager.GetTotalReward();
        
        // Debug.Log($"[FactorialExperiment] Metrics: time={episodeTime:F1}s, targets={targetsFound}/{totalTargets}, reward={totalReward:F1}");
        
        // Get algorithm metrics if available
        float coverageEfficiency = 0f;
        float detectionTime = 0f;
        float communicationOverhead = 0f;
        
        if (algorithmManager != null)
        {
            var metrics = algorithmManager.GetCurrentMetrics();
            if (metrics != null)
            {
                coverageEfficiency = metrics.coverageEfficiency;
                detectionTime = metrics.averageTargetDetectionTime;
                communicationOverhead = metrics.communicationEfficiency;
            }
        }
        
        // Record in results manager (simpler API)
        resultsManager.RecordEpisode(
            algorithm: currentCondition.algorithm.ToString(),
            episode: globalEpisodeNumber,
            seed: currentSeed,
            commLevel: currentCondition.communicationLevel,
            environment: currentCondition.environmentType.ToString(),
            episodeTime: episodeTime,
            targetsFound: targetsFound,
            totalTargets: totalTargets,
            totalReward: totalReward,
            coverageEfficiency: coverageEfficiency,
            detectionTime: detectionTime,
            commOverhead: communicationOverhead
        );
        
        // Debug.Log($"[FactorialExperiment] ✓ Episode {globalEpisodeNumber} recorded successfully!");
    }
    
    /// <summary>
    /// Complete the experiment
    /// </summary>
    private void CompleteExperiment()
    {
        if (!experimentRunning)
            return;
        
        experimentRunning = false;
        
        Debug.Log("═══════════════════════════════════════════");
        Debug.Log("  FACTORIAL EXPERIMENT COMPLETE!");
        Debug.Log("═══════════════════════════════════════════");
        Debug.Log($"Total Episodes: {globalEpisodeNumber}");
        Debug.Log($"Conditions Tested: {totalConditions}");
        Debug.Log("═══════════════════════════════════════════");
        
        // End experiment in results manager
        if (resultsManager != null)
        {
            resultsManager.EndExperiment();
        }
    }
    
    #endregion
    
    #region Progress Tracking
    
    private void UpdateProgress()
    {
        int totalEpisodes = totalConditions * episodesPerCondition * numberOfSeeds;
        int completedEpisodes = (currentConditionIndex * episodesPerCondition * numberOfSeeds) +
                               (currentSeed * episodesPerCondition) + currentEpisode;
        
        float progressPercent = totalEpisodes > 0 ? (float)completedEpisodes / totalEpisodes * 100f : 0f;
        
        currentProgress = $"{progressPercent:F1}% ({completedEpisodes}/{totalEpisodes} episodes)";
    }
    
    private void LogCurrentCondition()
    {
        Debug.Log("───────────────────────────────────────────");
        Debug.Log($"Condition {currentConditionIndex + 1}/{totalConditions}");
        Debug.Log($"  Algorithm:      {currentCondition.algorithm}");
        Debug.Log($"  Communication:  {currentCondition.communicationLevel * 100}% packet loss");
        Debug.Log($"  Environment:    {currentCondition.environmentType}");
        Debug.Log($"  Seed:           {currentSeed + 1}/{numberOfSeeds}");
        Debug.Log($"  Episode:        {currentEpisode + 1}/{episodesPerCondition}");
        Debug.Log($"  Progress:       {currentProgress}");
        Debug.Log("───────────────────────────────────────────");
    }
    
    /// <summary>
    /// Get current experiment progress as a string
    /// </summary>
    public string GetProgress()
    {
        return currentProgress;
    }
    
    /// <summary>
    /// Check if experiment is currently running
    /// </summary>
    public bool IsRunning()
    {
        return experimentRunning;
    }
    
    #endregion
    
    #region Context Menu Commands
    
    [ContextMenu("Start Experiment")]
    private void MenuStartExperiment()
    {
        if (!enableFactorialExperiment)
        {
            Debug.LogWarning("Factorial experiment is disabled!");
            return;
        }
        
        InitializeExperiment();
    }
    
    [ContextMenu("Stop Experiment")]
    private void MenuStopExperiment()
    {
        if (experimentRunning)
        {
            Debug.Log("[FactorialExperiment] Stopping experiment...");
            CompleteExperiment();
        }
    }
    
    [ContextMenu("Show Progress")]
    private void MenuShowProgress()
    {
        UpdateProgress();
        Debug.Log($"Experiment Progress: {currentProgress}");
        Debug.Log($"Current Condition: {currentConditionIndex + 1}/{totalConditions}");
        Debug.Log($"Running: {experimentRunning}");
    }
    
    #endregion
}

/// <summary>
/// Represents a single experimental condition in the factorial design
/// </summary>
[System.Serializable]
public class ExperimentCondition
{
    public int id;
    public AlgorithmType algorithm;
    public float communicationLevel;
    public EnvironmentType environmentType;
}

