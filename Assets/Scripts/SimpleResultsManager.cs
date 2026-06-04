using UnityEngine;
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

/// <summary>
/// Simplified, robust results management system
/// - Writes after EVERY episode (no data loss)
/// - Single CSV file (easy to analyze)
/// - Clear error messages
/// - No complex auto-save/metadata overhead
/// </summary>
public class SimpleResultsManager : MonoBehaviour
{
    [Header("Configuration")]
    public string resultsFolder = "results";
    public string experimentName = "experiment";
    
    [Header("Status")]
    [SerializeField] private string currentFile = "";
    [SerializeField] private int episodesRecorded = 0;
    [SerializeField] private bool isReady = false;
    
    // Singleton
    public static SimpleResultsManager Instance { get; private set; }
    
    // File paths
    private string csvPath;
    private string logPath;
    private StreamWriter csvWriter;
    private StreamWriter logWriter;
    private bool fileOpen = false;
    
    #region Unity Lifecycle
    
    void Awake()
    {
        // Singleton pattern
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }
    
    void OnApplicationQuit()
    {
        CloseFiles();
    }
    
    void OnDestroy()
    {
        if (Instance == this)
        {
            CloseFiles();
            Instance = null;
        }
    }
    
    #endregion
    
    #region Public API
    
    /// <summary>
    /// Start a new experiment - creates files immediately
    /// </summary>
    public bool StartExperiment(string customName = null)
    {
        try
        {
            // Use custom name if provided
            if (!string.IsNullOrEmpty(customName))
                experimentName = customName;
            
            // Create results directory
            if (!Directory.Exists(resultsFolder))
            {
                Directory.CreateDirectory(resultsFolder);
                Debug.Log($"[Results] Created directory: {resultsFolder}");
            }
            
            // Create timestamped filename
            string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string baseFileName = $"{experimentName}_{timestamp}";
            
            csvPath = Path.Combine(resultsFolder, $"{baseFileName}.csv");
            logPath = Path.Combine(resultsFolder, $"{baseFileName}.log");
            currentFile = csvPath;
            
            // Open CSV file and write header
            csvWriter = new StreamWriter(csvPath, false);
            csvWriter.WriteLine("Timestamp,Algorithm,Episode,Seed,CommLevel,Environment,EpisodeTime,TargetsFound,TotalTargets,SuccessRate,TotalReward,CoverageEfficiency,DetectionTime,CommOverhead");
            csvWriter.Flush(); // Flush header immediately
            
            // Open log file
            logWriter = new StreamWriter(logPath, false);
            WriteLog("=== EXPERIMENT STARTED ===");
            WriteLog($"Experiment: {experimentName}");
            WriteLog($"Started: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            WriteLog($"CSV: {csvPath}");
            
            fileOpen = true;
            isReady = true;
            episodesRecorded = 0;
            
            Debug.Log($"[Results] ✓ Experiment started: {experimentName}");
            Debug.Log($"[Results] ✓ Writing to: {csvPath}");
            
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"[Results] ✗ Failed to start experiment: {ex.Message}");
            isReady = false;
            return false;
        }
    }
    
    /// <summary>
    /// Record an episode - writes immediately to disk
    /// </summary>
    public void RecordEpisode(
        string algorithm,
        int episode,
        int seed,
        float commLevel,
        string environment,
        float episodeTime,
        int targetsFound,
        int totalTargets,
        float totalReward,
        float coverageEfficiency = 0f,
        float detectionTime = 0f,
        float commOverhead = 0f)
    {
        Debug.Log($"[Results] RecordEpisode called: isReady={isReady}, fileOpen={fileOpen}, csvWriter={csvWriter != null}");
        
        if (!isReady)
        {
            Debug.LogError("[Results] ✗ Cannot record - not ready! Did you call StartExperiment()?");
            return;
        }
        
        if (!fileOpen)
        {
            Debug.LogError("[Results] ✗ Cannot record - files not open!");
            return;
        }
        
        if (csvWriter == null)
        {
            Debug.LogError("[Results] ✗ Cannot record - CSV writer is null!");
            return;
        }
        
        try
        {
            // Calculate success rate
            float successRate = totalTargets > 0 ? (float)targetsFound / totalTargets : 0f;
            
            // Write CSV row
            string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            csvWriter.WriteLine($"{timestamp},{algorithm},{episode},{seed},{commLevel:F2},{environment},{episodeTime:F2},{targetsFound},{totalTargets},{successRate:F4},{totalReward:F2},{coverageEfficiency:F4},{detectionTime:F2},{commOverhead:F4}");
            
            csvWriter.Flush();
            
            episodesRecorded++;
            
            Debug.Log($"[Results] ✓ Episode recorded! Total: {episodesRecorded}");
            
            // Log every 10 episodes to avoid spam
            if (episodesRecorded % 10 == 0)
            {
                Debug.Log($"[Results] ═══ {episodesRecorded} episodes recorded ═══");
                WriteLog($"Progress: {episodesRecorded} episodes recorded");
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[Results] ✗ Failed to record episode: {ex.Message}");
            Debug.LogError($"Stack trace: {ex.StackTrace}");
        }
    }
    
    /// <summary>
    /// End experiment and close files
    /// </summary>
    public void EndExperiment()
    {
        if (!isReady)
        {
            Debug.LogWarning("[Results] No active experiment to end");
            return;
        }
        
        WriteLog("=== EXPERIMENT ENDED ===");
        WriteLog($"Ended: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        WriteLog($"Total episodes: {episodesRecorded}");
        
        Debug.Log($"[Results] ✓ Experiment complete!");
        Debug.Log($"[Results] ✓ {episodesRecorded} episodes saved to: {csvPath}");
        
        CloseFiles();
    }
    
    /// <summary>
    /// Get current status
    /// </summary>
    public string GetStatus()
    {
        if (!isReady)
            return "Not started";
        
        return $"{episodesRecorded} episodes recorded";
    }
    
    /// <summary>
    /// Check if ready to record
    /// </summary>
    public bool IsReady()
    {
        return isReady && fileOpen;
    }
    
    #endregion
    
    #region Private Methods
    
    private void WriteLog(string message)
    {
        if (logWriter != null)
        {
            logWriter.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}");
            logWriter.Flush();
        }
    }
    
    private void CloseFiles()
    {
        if (csvWriter != null)
        {
            csvWriter.Flush();
            csvWriter.Close();
            csvWriter = null;
        }
        
        if (logWriter != null)
        {
            logWriter.Flush();
            logWriter.Close();
            logWriter = null;
        }
        
        fileOpen = false;
        isReady = false;
    }
    
    #endregion
    
    #region Context Menu (Testing)
    
    [ContextMenu("Test - Start Experiment")]
    private void TestStart()
    {
        StartExperiment("test_experiment");
    }
    
    [ContextMenu("Test - Record Episode")]
    private void TestRecord()
    {
        RecordEpisode("QMIX", 1, 0, 0.0f, "Static", 45.5f, 5, 5, 100f, 0.95f, 12.3f, 0.05f);
        Debug.Log("Test episode recorded");
    }
    
    [ContextMenu("Test - End Experiment")]
    private void TestEnd()
    {
        EndExperiment();
    }
    
    [ContextMenu("Show Status")]
    private void ShowStatus()
    {
        Debug.Log($"Status: {GetStatus()}");
        Debug.Log($"Ready: {IsReady()}");
        Debug.Log($"File: {currentFile}");
    }
    
    #endregion
}

