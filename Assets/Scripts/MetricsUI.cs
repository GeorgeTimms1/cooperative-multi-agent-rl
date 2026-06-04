using UnityEngine;
using TMPro;
using System.Collections.Generic;

public class MetricsUI : MonoBehaviour
{
    [Header("UI References")]
    public TextMeshProUGUI metricsText;
    public TextMeshProUGUI algorithmText;
    public TextMeshProUGUI episodeText;
    public TextMeshProUGUI statsText;
    
    [Header("Update Settings")]
    public float updateInterval = 0.5f;
    
    [Header("Display Controls")]
    public bool showCurrentEpisode = true;
    public bool showEpisodeTime = true;
    public bool showFactorialProgress = true;
    public bool showPerformanceStats = true;
    public bool showSuccessMetrics = true;
    public bool showRewardBreakdown = true;
    public bool showAgentPositions = false;
    public bool showAgentCount = false;
    public bool showAlgorithmInfo = false;
    public bool showAlgorithmConfig = false;
    public bool showEnvironmentSettings = false;
    public bool showPacketLossStats = false;
    public bool showAgentDropoutStats = false;
    public bool showSessionInfo = false;
    public bool showEpisodeProgress = false;
    public bool showTimeoutProgress = false;
    public bool showSystemInfo = false;
    public bool showIndividualAgentRewards = false;
    public bool showRewardComponents = false;
    public bool showRewardRate = false;
    public bool showRewardHistory = false;
    
    [Header("References")]
    public SwarmManager swarmManager;
    public AlgorithmManager algorithmManager;
    
    [Header("Quick UI Modes")]
    public bool minimalMode = true;
    
    private float lastUpdateTime;
    private int totalEpisodes = 0;
    private float sessionStartTime;
    private List<float> recentRewards = new List<float>();
    private List<float> episodeDurations = new List<float>();
    
    private int totalPacketsSent = 0;
    private int totalPacketsDropped = 0;
    private int currentEpisodePacketsSent = 0;
    private int currentEpisodePacketsDropped = 0;
    
    private float lastRewardUpdateTime = 0f;
    private float lastTotalReward = 0f;
    private float currentRewardRate = 0f;
    private List<float> rewardHistory = new List<float>();
    private Dictionary<string, float> rewardComponents = new Dictionary<string, float>();
    private Dictionary<string, float> agentRewards = new Dictionary<string, float>();
    
    void Start()
    {
        if (swarmManager == null)
            swarmManager = FindFirstObjectByType<SwarmManager>();
            
        if (algorithmManager == null)
            algorithmManager = FindFirstObjectByType<AlgorithmManager>();
            
        sessionStartTime = Time.time;
        
        if (metricsText != null) metricsText.text = "Initializing...";
        if (algorithmText != null) algorithmText.text = "Loading Algorithm...";
        if (episodeText != null) episodeText.text = "Episode: Starting...";
        if (statsText != null) statsText.text = "Stats: Initializing...";
    }
    
    void Update()
    {
        if (Time.time - lastUpdateTime >= updateInterval)
        {
            UpdateUI();
            lastUpdateTime = Time.time;
        }
    }
    
    void UpdateUI()
    {
        if (swarmManager == null) return;
        
        UpdateMetricsDisplay();
        UpdateAlgorithmDisplay();
        UpdateEpisodeDisplay();
        UpdateStatsDisplay();
        UpdateRewardTracking();
    }
    
    void UpdateMetricsDisplay()
    {
        if (metricsText == null) return;
        
        string metricsInfo = "";
        
        if (showCurrentEpisode)
        {
            int targetsFound = swarmManager.GetTargetsFound();
            int totalTargets = swarmManager.GetTotalTargets();
            float episodeTime = Time.time - swarmManager.GetEpisodeStartTime();
            
            metricsInfo += $"<color=#B0B0B0><b>EPISODE</b></color>\n";
            metricsInfo += $"Targets: <color=#FFFFFF>{targetsFound}/{totalTargets}</color>\n";
            
            if (showEpisodeTime)
                metricsInfo += $"Time: <color=#E8E8E8>{episodeTime:F1}s</color>\n";
                
            metricsInfo += "\n";
        }
        
        if (showAgentPositions)
        {
            var agents = swarmManager.GetActiveAgents();
            if (agents.Count > 0)
            {
                metricsInfo += $"<color=#B0B0B0><b>AGENT STATUS</b></color>\n";
                for (int i = 0; i < agents.Count && i < 4; i++)
                {
                    if (agents[i] != null)
                    {
                        string agentName = agents[i].name;
                        Vector3 pos = agents[i].transform.position;
                        metricsInfo += $"Agent {i+1}: <color=#E8E8E8>({pos.x:F1}, {pos.y:F1}, {pos.z:F1})</color>\n";
                    }
                }
                metricsInfo += "\n";
            }
        }
        
        if (showPacketLossStats)
        {
            metricsInfo += $"<color=#B0B0B0><b>PACKET STATISTICS</b></color>\n";
            
            float currentEpisodeLossRate = currentEpisodePacketsSent > 0 ? 
                (float)currentEpisodePacketsDropped / currentEpisodePacketsSent * 100f : 0f;
            
            float overallLossRate = totalPacketsSent > 0 ? 
                (float)totalPacketsDropped / totalPacketsSent * 100f : 0f;
            
            metricsInfo += $"Episode Loss: <color=#F44336>{currentEpisodeLossRate:F1}%</color> ";
            metricsInfo += $"({currentEpisodePacketsDropped}/{currentEpisodePacketsSent})\n";
            metricsInfo += $"Overall Loss: <color=#F44336>{overallLossRate:F1}%</color> ";
            metricsInfo += $"({totalPacketsDropped}/{totalPacketsSent})\n";
            metricsInfo += $"Expected Loss: <color=#FF9800>{swarmManager.GetPacketLossProbability()*100:F1}%</color>\n\n";
        }
        
        metricsText.text = metricsInfo;
    }
    
    void UpdateAlgorithmDisplay()
    {
        if (algorithmText == null) return;
        
        string algorithmInfo = "";
        
        if (showAlgorithmInfo)
        {
            if (algorithmManager != null)
            {
                algorithmInfo += $"<color=#B0B0B0><b>ALGORITHM</b></color>\n";
                algorithmInfo += $"Current: <color=#FFFFFF>{swarmManager.currentAlgorithmMode}</color>\n";
                algorithmInfo += $"Status: <color=#E8E8E8>Factorial Design</color>\n";
                algorithmInfo += $"Mode: <color=#E8E8E8>3×3×2 Experimental</color>\n\n";
                
                if (showFactorialProgress)
                {
                    var factorialProgress = GetFactorialProgress();
                    if (factorialProgress != null)
                    {
                        algorithmInfo += $"<color=#B0B0B0><b>EXPERIMENT</b></color>\n";
                        algorithmInfo += $"Condition: <color=#2196F3>{factorialProgress.currentCondition}/{factorialProgress.totalConditions}</color>\n";
                        algorithmInfo += $"Algorithm: <color=#2196F3>{factorialProgress.currentAlgorithm}</color>\n";
                        algorithmInfo += $"Seed: <color=#2196F3>{factorialProgress.currentSeed}/{factorialProgress.totalSeeds}</color>\n";
                        algorithmInfo += $"Episode: <color=#2196F3>{factorialProgress.currentEpisode}/{factorialProgress.episodesPerCondition}</color>\n\n";
                    }
                }
                
                if (showAlgorithmConfig)
                {
                    var config = GetCurrentAlgorithmConfig();
                    if (config != null)
                    {
                        algorithmInfo += $"<color=#B0B0B0><b>CONFIG</b></color>\n";
                        algorithmInfo += $"Centralized: <color=#E8E8E8>{(config.isCentralized ? "Yes" : "No")}</color>\n";
                        algorithmInfo += $"Communication: <color=#E8E8E8>{(config.requiresCommunication ? "Yes" : "No")}</color>\n";
                        algorithmInfo += $"Max Steps: <color=#E8E8E8>{config.maxSteps/1000:F0}k</color>\n\n";
                    }
                }
            }
            else
            {
                algorithmInfo += $"<color=#B0B0B0><b>ALGORITHM</b></color>\n";
                algorithmInfo += $"Type: <color=#FFFFFF>{swarmManager.currentAlgorithmMode}</color>\n";
                algorithmInfo += $"Status: <color=#FF9800>No Manager</color>\n\n";
            }
        }
        
        // Environment settings
        if (showEnvironmentSettings)
        {
            algorithmInfo += $"<color=#B0B0B0><b>ENVIRONMENT</b></color>\n";
            
            if (showPacketLossStats)
                algorithmInfo += $"Packet Loss: <color=#E8E8E8>{swarmManager.GetPacketLossProbability()*100:F1}%</color>\n";
                
            if (showAgentDropoutStats)
                algorithmInfo += $"Agent Dropout: <color=#E8E8E8>{swarmManager.GetAgentDropoutProbability()*100:F1}%</color>\n";
                
            algorithmInfo += $"Search Area: <color=#E8E8E8>{swarmManager.GetSearchAreaSize():F0}m²</color>\n";
        }
        
        algorithmText.text = algorithmInfo;
    }
    
    void UpdateEpisodeDisplay()
    {
        if (episodeText == null) return;
        
        string episodeInfo = "";
        
        if (showSessionInfo)
        {
            // Session info
            float sessionTime = Time.time - sessionStartTime;
            int sessionHours = Mathf.FloorToInt(sessionTime / 3600f);
            int sessionMinutes = Mathf.FloorToInt((sessionTime % 3600f) / 60f);
            
            episodeInfo += $"<color=#B0B0B0><b>SESSION INFO</b></color>\n";
            episodeInfo += $"Episodes: <color=#FFFFFF>{totalEpisodes}</color>\n";
            episodeInfo += $"Session Time: <color=#E8E8E8>{sessionHours:D2}:{sessionMinutes:D2}</color>\n";
            episodeInfo += $"Avg Episode: <color=#E8E8E8>{GetAverageEpisodeDuration():F1}s</color>\n\n";
        }
        
        if (showEpisodeProgress)
        {
            // Current episode detailed info
            float currentEpisodeTime = Time.time - swarmManager.GetEpisodeStartTime();
            float timeoutRemaining = swarmManager.episodeTimeout - currentEpisodeTime;
            
            episodeInfo += $"<color=#B0B0B0><b>EPISODE PROGRESS</b></color>\n";
            episodeInfo += $"Current: <color=#2196F3>#{totalEpisodes + 1}</color>\n";
            episodeInfo += $"Duration: <color=#E8E8E8>{currentEpisodeTime:F1}s</color>\n";
            episodeInfo += $"Timeout: <color=#FF9800>{timeoutRemaining:F0}s</color>\n";
            
            // Add factorial design progress if available
            if (showFactorialProgress)
            {
                var factorialProgress = GetFactorialProgress();
                if (factorialProgress != null)
                {
                    episodeInfo += $"\n<color=#B0B0B0><b>FACTORIAL PROGRESS</b></color>\n";
                    episodeInfo += $"Condition: <color=#2196F3>{factorialProgress.currentCondition}/{factorialProgress.totalConditions}</color>\n";
                    episodeInfo += $"Seed: <color=#2196F3>{factorialProgress.currentSeed}/{factorialProgress.totalSeeds}</color>\n";
                    episodeInfo += $"Episode: <color=#2196F3>{factorialProgress.currentEpisode}/{factorialProgress.episodesPerCondition}</color>\n";
                }
            }
            
            // Progress bar for episode timeout
            if (showTimeoutProgress)
            {
                float timeoutProgress = currentEpisodeTime / swarmManager.episodeTimeout;
                string progressBar = CreateProgressBar(timeoutProgress, 10);
                episodeInfo += $"Progress: <color=#4CAF50>{progressBar}</color> {timeoutProgress*100:F0}%\n";
            }
        }
        
        episodeText.text = episodeInfo;
    }
    
    void UpdateStatsDisplay()
    {
        if (statsText == null) return;
        
        string statsInfo = "";
        
        if (showPerformanceStats)
        {
            statsInfo += $"<color=#B0B0B0><b>PERFORMANCE</b></color>\n";
            statsInfo += $"Steps: <color=#E8E8E8>{swarmManager.GetTotalSteps()}</color>\n";
            statsInfo += $"Total: <color=#4CAF50>{swarmManager.GetTotalReward():F1}</color>\n\n";
        }
        
        if (showRewardBreakdown)
        {
            statsInfo += $"<color=#B0B0B0><b>REWARDS</b></color>\n";
            statsInfo += $"Episode: <color=#4CAF50>{swarmManager.GetTotalReward():F2}</color>\n";
            statsInfo += $"Avg: <color=#4CAF50>{GetAverageReward():F2}</color>\n\n";
        }
        
        if (showSuccessMetrics)
        {
            float successRate = GetSuccessRate();
            statsInfo += $"<color=#B0B0B0><b>SUCCESS</b></color>\n";
            statsInfo += $"Rate: <color=#4CAF50>{successRate:F1}%</color>\n";
            statsInfo += $"Best: <color=#4CAF50>{GetBestEpisodeDuration():F1}s</color>\n\n";
        }
        
        if (showSystemInfo)
        {
            statsInfo += $"<color=#B0B0B0><b>SYSTEM</b></color>\n";
            statsInfo += $"FPS: <color=#E8E8E8>{1f/Time.unscaledDeltaTime:F0}</color>\n";
            statsInfo += $"Memory: <color=#E8E8E8>{System.GC.GetTotalMemory(false) / 1024 / 1024:F0}MB</color>\n";
        }
        
        statsText.text = statsInfo;
    }
    
    [ContextMenu("Switch to Minimal UI")]
    public void SwitchToMinimalUI()
    {
        minimalMode = true;
        
        showCurrentEpisode = true;
        showEpisodeTime = true;
        showFactorialProgress = true;
        showPerformanceStats = true;
        showSuccessMetrics = true;
        showRewardBreakdown = true;
        
        showAgentPositions = false;
        showAgentCount = false;
        showAlgorithmInfo = false;
        showAlgorithmConfig = false;
        showEnvironmentSettings = false;
        showPacketLossStats = false;
        showAgentDropoutStats = false;
        showSessionInfo = false;
        showEpisodeProgress = false;
        showTimeoutProgress = false;
        showSystemInfo = false;
        showIndividualAgentRewards = false;
        showRewardComponents = false;
        showRewardRate = false;
        showRewardHistory = false;
    }
    
    [ContextMenu("Switch to Detailed UI")]
    public void SwitchToDetailedUI()
    {
        minimalMode = false;
        
        showCurrentEpisode = true;
        showAgentPositions = false;
        showAgentCount = true;
        showEpisodeTime = true;
        showAlgorithmInfo = true;
        showFactorialProgress = true;
        showAlgorithmConfig = true;
        showEnvironmentSettings = true;
        showPacketLossStats = true;
        showAgentDropoutStats = true;
        showSessionInfo = true;
        showEpisodeProgress = true;
        showTimeoutProgress = true;
        showPerformanceStats = true;
        showSuccessMetrics = true;
        showSystemInfo = true;
        showRewardBreakdown = true;
        showIndividualAgentRewards = false;
        showRewardComponents = true;
        showRewardRate = true;
        showRewardHistory = true;
    }
    
    void UpdateRewardTracking()
    {
        if (swarmManager == null) return;
        
        float currentTime = Time.time;
        float currentTotalReward = swarmManager.GetTotalReward();
        
        if (lastRewardUpdateTime > 0f)
        {
            float timeDelta = currentTime - lastRewardUpdateTime;
            float rewardDelta = currentTotalReward - lastTotalReward;
            if (timeDelta > 0f)
            {
                currentRewardRate = rewardDelta / timeDelta;
            }
        }
        
        if (rewardHistory.Count >= 50)
            rewardHistory.RemoveAt(0);
        rewardHistory.Add(currentTotalReward);
        
        if (showIndividualAgentRewards)
        {
            var agents = swarmManager.GetActiveAgents();
            agentRewards.Clear();
            foreach (var agent in agents)
            {
                if (agent != null)
                {
                    agentRewards[agent.name] = agent.GetCumulativeReward();
                }
            }
        }
        
        lastRewardUpdateTime = currentTime;
        lastTotalReward = currentTotalReward;
    }
    
    public void OnEpisodeComplete(float episodeDuration, float totalReward, bool successful)
    {
        totalEpisodes++;
        
        if (episodeDurations.Count >= 10)
            episodeDurations.RemoveAt(0);
        episodeDurations.Add(episodeDuration);
        
        if (recentRewards.Count >= 10)
            recentRewards.RemoveAt(0);
        recentRewards.Add(totalReward);
        
        currentEpisodePacketsSent = 0;
        currentEpisodePacketsDropped = 0;
        
        lastRewardUpdateTime = 0f;
        lastTotalReward = 0f;
        currentRewardRate = 0f;
        rewardHistory.Clear();
        agentRewards.Clear();
    }
    
    public void OnPacketSent()
    {
        totalPacketsSent++;
        currentEpisodePacketsSent++;
    }
    
    public void OnPacketDropped()
    {
        totalPacketsDropped++;
        currentEpisodePacketsDropped++;
    }
    
    public float GetCurrentEpisodePacketLossRate()
    {
        return currentEpisodePacketsSent > 0 ? (float)currentEpisodePacketsDropped / currentEpisodePacketsSent : 0f;
    }
    
    public float GetOverallPacketLossRate()
    {
        return totalPacketsSent > 0 ? (float)totalPacketsDropped / totalPacketsSent : 0f;
    }
    
    public int GetCurrentEpisodePacketsSent() => currentEpisodePacketsSent;
    public int GetCurrentEpisodePacketsDropped() => currentEpisodePacketsDropped;
    public int GetTotalPacketsSent() => totalPacketsSent;
    public int GetTotalPacketsDropped() => totalPacketsDropped;
    
    public void OnRewardComponent(string componentName, float rewardValue)
    {
        if (rewardComponents.ContainsKey(componentName))
            rewardComponents[componentName] += rewardValue;
        else
            rewardComponents[componentName] = rewardValue;
    }
    
    public float GetRewardRate() => currentRewardRate;
    public Dictionary<string, float> GetRewardComponents() => new Dictionary<string, float>(rewardComponents);
    public Dictionary<string, float> GetAgentRewards() => new Dictionary<string, float>(agentRewards);
    string CreateProgressBar(float progress, int length)
    {
        progress = Mathf.Clamp01(progress);
        int filledLength = Mathf.RoundToInt(progress * length);
        
        string bar = "[";
        for (int i = 0; i < length; i++)
        {
            if (i < filledLength)
                bar += "#";
            else
                bar += "-";
        }
        bar += "]";
        
        return bar;
    }
    
    float GetAverageEpisodeDuration()
    {
        if (episodeDurations.Count == 0) return 0f;
        
        float sum = 0f;
        foreach (float duration in episodeDurations)
            sum += duration;
            
        return sum / episodeDurations.Count;
    }
    
    float GetBestEpisodeDuration()
    {
        if (episodeDurations.Count == 0) return 0f;
        
        float best = float.MaxValue;
        foreach (float duration in episodeDurations)
            if (duration < best) best = duration;
            
        return best;
    }
    
    float GetAverageReward()
    {
        if (recentRewards.Count == 0) return 0f;
        
        float sum = 0f;
        foreach (float reward in recentRewards)
            sum += reward;
            
        return sum / recentRewards.Count;
    }
    
    float GetSuccessRate()
    {
        if (episodeDurations.Count == 0) return 0f;
        
        int successfulEpisodes = 0;
        foreach (float duration in episodeDurations)
        {
            if (duration < swarmManager.episodeTimeout * 0.6f)
                successfulEpisodes++;
        }
        
        return (float)successfulEpisodes / episodeDurations.Count * 100f;
    }
    
    private AlgorithmConfig GetCurrentAlgorithmConfig()
    {
        if (algorithmManager == null) return null;
        
        foreach (var config in algorithmManager.algorithmConfigs)
        {
            if (config.algorithmType == swarmManager.currentAlgorithmMode)
            {
                return config;
            }
        }
        return null;
    }
    
    private FactorialProgress GetFactorialProgress()
    {
        if (algorithmManager == null || algorithmManager.factorialController == null) return null;
        
        var factorialController = algorithmManager.factorialController;
        
        return new FactorialProgress
        {
            currentCondition = factorialController.CurrentConditionIndex + 1,
            totalConditions = factorialController.AllConditions.Count,
            currentAlgorithm = swarmManager.currentAlgorithmMode.ToString(),
            communicationLevel = swarmManager.GetCurrentCommunicationLevel(),
            environmentType = GetCurrentEnvironmentType(),
            currentSeed = factorialController.CurrentSeed + 1,
            totalSeeds = factorialController.numberOfSeeds,
            currentEpisode = factorialController.CurrentEpisode + 1,
            episodesPerCondition = factorialController.episodesPerCondition
        };
    }
    
    private string GetCurrentEnvironmentType()
    {
        var cityBuilder = FindFirstObjectByType<CityBuilder>();
        if (cityBuilder != null)
        {
            return cityBuilder.currentEnvironmentType.ToString();
        }
        return "Unknown";
    }
    
    [ContextMenu("Reset Statistics")]
    void ResetStatistics()
    {
        totalEpisodes = 0;
        sessionStartTime = Time.time;
        recentRewards.Clear();
        episodeDurations.Clear();
    }
}

[System.Serializable]
public class FactorialProgress
{
    public int currentCondition;
    public int totalConditions;
    public string currentAlgorithm;
    public float communicationLevel;
    public string environmentType;
    public int currentSeed;
    public int totalSeeds;
    public int currentEpisode;
    public int episodesPerCondition;
}
