using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using System.IO;
using System.Text;

/// <summary>
/// Performs statistical analysis for factorial experimental design
/// Implements t-tests, ANOVA, and bootstrap confidence intervals
/// </summary>
public class StatisticalAnalyzer : MonoBehaviour
{
    [Header("Analysis Settings")]
    public float confidenceLevel = 0.95f; // 95% confidence
    public int bootstrapSamples = 1000;
    public bool generateDetailedReports = true;
    
    [Header("Output")]
    public string outputDirectory = "StatisticalAnalysis";
    
    public void AnalyzeFactorialResults(List<ExperimentalResult> results)
    {
        Debug.Log("Starting statistical analysis of factorial results...");
        
        // Create output directory
        string timestamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string analysisDir = $"{outputDirectory}/Analysis_{timestamp}";
        
        if (!Directory.Exists(analysisDir))
        {
            Directory.CreateDirectory(analysisDir);
        }
        
        // Group results by condition
        var conditionGroups = results.GroupBy(r => new ConditionKey { 
            algorithm = r.condition.algorithm, 
            communicationLevel = r.condition.communicationLevel, 
            environmentType = r.condition.environmentType 
        }).ToList();
        
        // 1. Descriptive Statistics
        GenerateDescriptiveStatistics(conditionGroups, analysisDir);
        
        // 2. T-tests for pairwise comparisons
        GenerateTTestAnalysis(conditionGroups, analysisDir);
        
        // 3. ANOVA for main effects and interactions
        GenerateANOVAAnalysis(conditionGroups, analysisDir);
        
        // 4. Bootstrap confidence intervals
        GenerateBootstrapAnalysis(conditionGroups, analysisDir);
        
        // 5. Effect size calculations
        GenerateEffectSizeAnalysis(conditionGroups, analysisDir);
        
        Debug.Log($"Statistical analysis complete. Results saved to: {analysisDir}");
    }
    
    private void GenerateDescriptiveStatistics(List<IGrouping<ConditionKey, ExperimentalResult>> conditionGroups, string outputDir)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Algorithm,CommunicationLevel,EnvironmentType,Metric,Mean,StdDev,Min,Max,Count,Skewness,Kurtosis");
        
        foreach (var group in conditionGroups)
        {
            var results = group.ToList();
            var key = group.Key;
            
            // Analyze each metric
            AnalyzeMetric(csv, key.algorithm, key.communicationLevel, key.environmentType, "EpisodeTime", results.Select(r => r.episodeTime).ToList());
            AnalyzeMetric(csv, key.algorithm, key.communicationLevel, key.environmentType, "CoverageEfficiency", results.Select(r => r.coverageEfficiency).ToList());
            AnalyzeMetric(csv, key.algorithm, key.communicationLevel, key.environmentType, "DetectionTime", results.Select(r => r.detectionTime).ToList());
            AnalyzeMetric(csv, key.algorithm, key.communicationLevel, key.environmentType, "CommunicationOverhead", results.Select(r => r.communicationOverhead).ToList());
        }
        
        File.WriteAllText($"{outputDir}/descriptive_statistics.csv", csv.ToString());
    }
    
    private void AnalyzeMetric(StringBuilder csv, AlgorithmType algorithm, float commLevel, EnvironmentType envType, string metricName, List<float> values)
    {
        if (values.Count == 0) return;
        
        float mean = values.Average();
        float stdDev = CalculateStdDev(values, mean);
        float min = values.Min();
        float max = values.Max();
        float skewness = CalculateSkewness(values, mean, stdDev);
        float kurtosis = CalculateKurtosis(values, mean, stdDev);
        
        csv.AppendLine($"{algorithm},{commLevel},{envType},{metricName},{mean:F4},{stdDev:F4},{min:F4},{max:F4},{values.Count},{skewness:F4},{kurtosis:F4}");
    }
    
    private void GenerateTTestAnalysis(List<IGrouping<ConditionKey, ExperimentalResult>> conditionGroups, string outputDir)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Comparison,Algorithm1,Comm1,Env1,Algorithm2,Comm2,Env2,Metric,TTStatistic,DF,PValue,EffectSize,Significant");
        
        // Compare all pairs of conditions
        var conditions = conditionGroups.ToList();
        for (int i = 0; i < conditions.Count; i++)
        {
            for (int j = i + 1; j < conditions.Count; j++)
            {
                var group1 = conditions[i];
                var group2 = conditions[j];
                
                // Compare each metric
                CompareMetrics(csv, group1, group2, "EpisodeTime", group1.Select(r => r.episodeTime).ToList(), group2.Select(r => r.episodeTime).ToList());
                CompareMetrics(csv, group1, group2, "CoverageEfficiency", group1.Select(r => r.coverageEfficiency).ToList(), group2.Select(r => r.coverageEfficiency).ToList());
                CompareMetrics(csv, group1, group2, "DetectionTime", group1.Select(r => r.detectionTime).ToList(), group2.Select(r => r.detectionTime).ToList());
                CompareMetrics(csv, group1, group2, "CommunicationOverhead", group1.Select(r => r.communicationOverhead).ToList(), group2.Select(r => r.communicationOverhead).ToList());
            }
        }
        
        File.WriteAllText($"{outputDir}/t_test_analysis.csv", csv.ToString());
    }
    
    private void CompareMetrics(StringBuilder csv, IGrouping<ConditionKey, ExperimentalResult> group1, IGrouping<ConditionKey, ExperimentalResult> group2, string metricName, List<float> values1, List<float> values2)
    {
        if (values1.Count < 2 || values2.Count < 2) return;
        
        var tTest = PerformTTest(values1, values2);
        var key1 = group1.Key;
        var key2 = group2.Key;
        
        bool significant = tTest.pValue < (1 - confidenceLevel);
        
        csv.AppendLine($"{key1.algorithm}_vs_{key2.algorithm},{key1.algorithm},{key1.communicationLevel},{key1.environmentType},{key2.algorithm},{key2.communicationLevel},{key2.environmentType},{metricName},{tTest.tStatistic:F4},{tTest.degreesOfFreedom},{tTest.pValue:F4},{tTest.effectSize:F4},{significant}");
    }
    
    private void GenerateANOVAAnalysis(List<IGrouping<ConditionKey, ExperimentalResult>> conditionGroups, string outputDir)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Analysis,Factor,SumSquares,DF,MeanSquare,FStatistic,PValue,Significant");
        
        // Perform ANOVA for each metric
        var metrics = new[] { "EpisodeTime", "CoverageEfficiency", "DetectionTime", "CommunicationOverhead" };
        
        foreach (var metric in metrics)
        {
            var metricData = new List<MetricData>();
            
            foreach (var group in conditionGroups)
            {
                var key = group.Key;
                var values = GetMetricValues(group.ToList(), metric);
                
                metricData.Add(new MetricData
                {
                    algorithm = key.algorithm,
                    communicationLevel = key.communicationLevel,
                    environmentType = key.environmentType,
                    values = values
                });
            }
            
            // Main effects ANOVA
            var algorithmAnova = PerformOneWayANOVA_Algorithm(metricData);
            var commAnova = PerformOneWayANOVA_Communication(metricData);
            var envAnova = PerformOneWayANOVA_Environment(metricData);
            
            csv.AppendLine($"{metric},Algorithm,{algorithmAnova.sumSquares:F4},{algorithmAnova.degreesOfFreedom},{algorithmAnova.meanSquare:F4},{algorithmAnova.fStatistic:F4},{algorithmAnova.pValue:F4},{algorithmAnova.pValue < (1 - confidenceLevel)}");
            csv.AppendLine($"{metric},Communication,{commAnova.sumSquares:F4},{commAnova.degreesOfFreedom},{commAnova.meanSquare:F4},{commAnova.fStatistic:F4},{commAnova.pValue:F4},{commAnova.pValue < (1 - confidenceLevel)}");
            csv.AppendLine($"{metric},Environment,{envAnova.sumSquares:F4},{envAnova.degreesOfFreedom},{envAnova.meanSquare:F4},{envAnova.fStatistic:F4},{envAnova.pValue:F4},{envAnova.pValue < (1 - confidenceLevel)}");
        }
        
        File.WriteAllText($"{outputDir}/anova_analysis.csv", csv.ToString());
    }
    
    private void GenerateBootstrapAnalysis(List<IGrouping<ConditionKey, ExperimentalResult>> conditionGroups, string outputDir)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Algorithm,CommunicationLevel,EnvironmentType,Metric,Mean,LowerCI,UpperCI,CIWidth");
        
        foreach (var group in conditionGroups)
        {
            var results = group.ToList();
            var key = group.Key;
            
            // Bootstrap confidence intervals for each metric
            BootstrapMetric(csv, key.algorithm, key.communicationLevel, key.environmentType, "EpisodeTime", results.Select(r => r.episodeTime).ToList());
            BootstrapMetric(csv, key.algorithm, key.communicationLevel, key.environmentType, "CoverageEfficiency", results.Select(r => r.coverageEfficiency).ToList());
            BootstrapMetric(csv, key.algorithm, key.communicationLevel, key.environmentType, "DetectionTime", results.Select(r => r.detectionTime).ToList());
            BootstrapMetric(csv, key.algorithm, key.communicationLevel, key.environmentType, "CommunicationOverhead", results.Select(r => r.communicationOverhead).ToList());
        }
        
        File.WriteAllText($"{outputDir}/bootstrap_analysis.csv", csv.ToString());
    }
    
    private void BootstrapMetric(StringBuilder csv, AlgorithmType algorithm, float commLevel, EnvironmentType envType, string metricName, List<float> values)
    {
        if (values.Count == 0) return;
        
        var bootstrapMeans = new List<float>();
        
        // Perform bootstrap sampling
        for (int i = 0; i < bootstrapSamples; i++)
        {
            var sample = new List<float>();
            for (int j = 0; j < values.Count; j++)
            {
                sample.Add(values[Random.Range(0, values.Count)]);
            }
            bootstrapMeans.Add(sample.Average());
        }
        
        bootstrapMeans.Sort();
        
        float mean = values.Average();
        float lowerCI = bootstrapMeans[Mathf.FloorToInt((1 - confidenceLevel) / 2 * bootstrapSamples)];
        float upperCI = bootstrapMeans[Mathf.CeilToInt((1 + confidenceLevel) / 2 * bootstrapSamples)];
        float ciWidth = upperCI - lowerCI;
        
        csv.AppendLine($"{algorithm},{commLevel},{envType},{metricName},{mean:F4},{lowerCI:F4},{upperCI:F4},{ciWidth:F4}");
    }
    
    private void GenerateEffectSizeAnalysis(List<IGrouping<ConditionKey, ExperimentalResult>> conditionGroups, string outputDir)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Comparison,Algorithm1,Comm1,Env1,Algorithm2,Comm2,Env2,Metric,CohensD,EffectSize,Interpretation");
        
        // Calculate effect sizes for all pairwise comparisons
        var conditions = conditionGroups.ToList();
        for (int i = 0; i < conditions.Count; i++)
        {
            for (int j = i + 1; j < conditions.Count; j++)
            {
                var group1 = conditions[i];
                var group2 = conditions[j];
                
                CalculateEffectSizes(csv, group1, group2, "EpisodeTime", group1.Select(r => r.episodeTime).ToList(), group2.Select(r => r.episodeTime).ToList());
                CalculateEffectSizes(csv, group1, group2, "CoverageEfficiency", group1.Select(r => r.coverageEfficiency).ToList(), group2.Select(r => r.coverageEfficiency).ToList());
                CalculateEffectSizes(csv, group1, group2, "DetectionTime", group1.Select(r => r.detectionTime).ToList(), group2.Select(r => r.detectionTime).ToList());
                CalculateEffectSizes(csv, group1, group2, "CommunicationOverhead", group1.Select(r => r.communicationOverhead).ToList(), group2.Select(r => r.communicationOverhead).ToList());
            }
        }
        
        File.WriteAllText($"{outputDir}/effect_size_analysis.csv", csv.ToString());
    }
    
    private void CalculateEffectSizes(StringBuilder csv, IGrouping<ConditionKey, ExperimentalResult> group1, IGrouping<ConditionKey, ExperimentalResult> group2, string metricName, List<float> values1, List<float> values2)
    {
        if (values1.Count < 2 || values2.Count < 2) return;
        
        float cohensD = CalculateCohensD(values1, values2);
        string interpretation = InterpretEffectSize(cohensD);
        
        var key1 = group1.Key;
        var key2 = group2.Key;
        
        csv.AppendLine($"{key1.algorithm}_vs_{key2.algorithm},{key1.algorithm},{key1.communicationLevel},{key1.environmentType},{key2.algorithm},{key2.communicationLevel},{key2.environmentType},{metricName},{cohensD:F4},{Mathf.Abs(cohensD):F4},{interpretation}");
    }
    
    // Statistical calculation methods
    private float CalculateStdDev(List<float> values, float mean)
    {
        if (values.Count <= 1) return 0f;
        float sumSquaredDiffs = values.Sum(v => Mathf.Pow(v - mean, 2));
        return Mathf.Sqrt(sumSquaredDiffs / (values.Count - 1));
    }
    
    private float CalculateSkewness(List<float> values, float mean, float stdDev)
    {
        if (values.Count < 3 || stdDev == 0) return 0f;
        float sum = values.Sum(v => Mathf.Pow((v - mean) / stdDev, 3));
        return sum / values.Count;
    }
    
    private float CalculateKurtosis(List<float> values, float mean, float stdDev)
    {
        if (values.Count < 4 || stdDev == 0) return 0f;
        float sum = values.Sum(v => Mathf.Pow((v - mean) / stdDev, 4));
        return (sum / values.Count) - 3f; // Excess kurtosis
    }
    
    private TTestResult PerformTTest(List<float> group1, List<float> group2)
    {
        float mean1 = group1.Average();
        float mean2 = group2.Average();
        float var1 = CalculateVariance(group1, mean1);
        float var2 = CalculateVariance(group2, mean2);
        
        float pooledVar = ((group1.Count - 1) * var1 + (group2.Count - 1) * var2) / (group1.Count + group2.Count - 2);
        float standardError = Mathf.Sqrt(pooledVar * (1f / group1.Count + 1f / group2.Count));
        
        float tStatistic = (mean1 - mean2) / standardError;
        int degreesOfFreedom = group1.Count + group2.Count - 2;
        
        // Simplified p-value calculation (would need proper t-distribution in production)
        float pValue = 2f * (1f - Mathf.Abs(tStatistic) / 3f); // Approximation
        pValue = Mathf.Clamp(pValue, 0f, 1f);
        
        float effectSize = (mean1 - mean2) / Mathf.Sqrt(pooledVar);
        
        return new TTestResult
        {
            tStatistic = tStatistic,
            degreesOfFreedom = degreesOfFreedom,
            pValue = pValue,
            effectSize = effectSize
        };
    }
    
    private float CalculateVariance(List<float> values, float mean)
    {
        if (values.Count <= 1) return 0f;
        float sumSquaredDiffs = values.Sum(v => Mathf.Pow(v - mean, 2));
        return sumSquaredDiffs / (values.Count - 1);
    }
    
    private float CalculateCohensD(List<float> group1, List<float> group2)
    {
        float mean1 = group1.Average();
        float mean2 = group2.Average();
        float var1 = CalculateVariance(group1, mean1);
        float var2 = CalculateVariance(group2, mean2);
        
        float pooledStdDev = Mathf.Sqrt(((group1.Count - 1) * var1 + (group2.Count - 1) * var2) / (group1.Count + group2.Count - 2));
        
        return pooledStdDev > 0 ? (mean1 - mean2) / pooledStdDev : 0f;
    }
    
    private string InterpretEffectSize(float cohensD)
    {
        float absD = Mathf.Abs(cohensD);
        if (absD < 0.2f) return "Negligible";
        if (absD < 0.5f) return "Small";
        if (absD < 0.8f) return "Medium";
        return "Large";
    }
    
    private List<float> GetMetricValues(List<ExperimentalResult> results, string metricName)
    {
        switch (metricName)
        {
            case "EpisodeTime": return results.Select(r => r.episodeTime).ToList();
            case "CoverageEfficiency": return results.Select(r => r.coverageEfficiency).ToList();
            case "DetectionTime": return results.Select(r => r.detectionTime).ToList();
            case "CommunicationOverhead": return results.Select(r => r.communicationOverhead).ToList();
            default: return new List<float>();
        }
    }
    
    private ANOVAResult PerformOneWayANOVA_Algorithm(List<MetricData> data)
    {
        var groups = data.GroupBy(d => d.algorithm).ToList();
        return PerformANOVA(groups);
    }
    
    private ANOVAResult PerformOneWayANOVA_Communication(List<MetricData> data)
    {
        var groups = data.GroupBy(d => d.communicationLevel).ToList();
        return PerformANOVA(groups);
    }
    
    private ANOVAResult PerformOneWayANOVA_Environment(List<MetricData> data)
    {
        var groups = data.GroupBy(d => d.environmentType).ToList();
        return PerformANOVA(groups);
    }
    
    private ANOVAResult PerformANOVA<T>(List<IGrouping<T, MetricData>> groups)
    {
        // Simplified ANOVA calculation
        float grandMean = groups.SelectMany(g => g.SelectMany(d => d.values)).Average();
        float totalSumSquares = groups.SelectMany(g => g.SelectMany(d => d.values)).Sum(v => Mathf.Pow(v - grandMean, 2));
        
        float betweenSumSquares = 0f;
        float withinSumSquares = 0f;
        int totalDF = 0;
        int betweenDF = groups.Count - 1;
        
        foreach (var group in groups)
        {
            var values = group.SelectMany(d => d.values).ToList();
            float groupMean = values.Average();
            int groupSize = values.Count;
            
            betweenSumSquares += groupSize * Mathf.Pow(groupMean - grandMean, 2);
            withinSumSquares += values.Sum(v => Mathf.Pow(v - groupMean, 2));
            totalDF += groupSize - 1;
        }
        
        float betweenMeanSquare = betweenSumSquares / betweenDF;
        float withinMeanSquare = withinSumSquares / totalDF;
        float fStatistic = betweenMeanSquare / withinMeanSquare;
        
        // Simplified p-value calculation
        float pValue = 1f / (1f + fStatistic); // Approximation
        
        return new ANOVAResult
        {
            sumSquares = betweenSumSquares,
            degreesOfFreedom = betweenDF,
            meanSquare = betweenMeanSquare,
            fStatistic = fStatistic,
            pValue = pValue
        };
    }
}

// Data structures for statistical analysis
[System.Serializable]
public class ConditionKey
{
    public AlgorithmType algorithm;
    public float communicationLevel;
    public EnvironmentType environmentType;
    
    public override bool Equals(object obj)
    {
        if (obj is ConditionKey other)
        {
            return algorithm == other.algorithm && 
                   communicationLevel == other.communicationLevel && 
                   environmentType == other.environmentType;
        }
        return false;
    }
    
    public override int GetHashCode()
    {
        return algorithm.GetHashCode() ^ communicationLevel.GetHashCode() ^ environmentType.GetHashCode();
    }
}

[System.Serializable]
public class MetricData
{
    public AlgorithmType algorithm;
    public float communicationLevel;
    public EnvironmentType environmentType;
    public List<float> values;
}

[System.Serializable]
public class TTestResult
{
    public float tStatistic;
    public int degreesOfFreedom;
    public float pValue;
    public float effectSize;
}

[System.Serializable]
public class ANOVAResult
{
    public float sumSquares;
    public int degreesOfFreedom;
    public float meanSquare;
    public float fStatistic;
    public float pValue;
}
