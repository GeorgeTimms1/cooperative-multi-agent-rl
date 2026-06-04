using System.Collections;
using System.Collections.Generic;
using Unity.MLAgents;
using UnityEngine;

public class SwarmManager : MonoBehaviour, ISystemComponent
{
	[Header("Scene References")]
	public CityBuilder cityBuilder;
	public GameObject dronePrefab;

	[Header("Swarm Settings")]
	public int numAgents = 4;
	public Vector3 spawnCenter = Vector3.zero;
	public float spawnRadius = 10f;
	
	[Header("Algorithm Support")]
	public AlgorithmType currentAlgorithmMode = AlgorithmType.QMIX;
	public AlgorithmManager algorithmManager;
	
	[Header("Experiment Support")]
	public FactorialExperimentController experimentController;

	[Header("Bounds")]
	public float boundaryPadding = 0.5f;
	public float areaHeight = 10f;
	public float maxDroneHeight = 8f;
	public float minDroneHeight = 1f;
	
	[Header("Boundary Buffer Zones")]
	public float boundaryBufferZone = 3f;
	public bool enableBoundaryBuffers = true;
	public float wallAvoidanceForce = 5f;

	[Header("Communication Model")]
	[Range(0f, 0.8f)] public float packetLossProbability = 0.0f;
	[Range(0f, 1f)] public float agentDropoutProbability = 0.05f;
	
	[Header("Factorial Design Support")]
	public float[] factorialCommunicationLevels = { 0.0f, 0.25f, 0.5f };
	public int currentCommunicationLevelIndex = 0;
	
	[Header("Episode Settings")]
	public float episodeTimeout = 180f;
	
	[Header("Performance Optimization")]
	public bool enableEventDrivenUpdates = true;
	public bool enableCachedSensors = true;
	public bool enableObjectPooling = true;
	public float targetCheckInterval = 0.1f;

	private readonly List<DroneAgent> agents = new List<DroneAgent>();
	private readonly HashSet<DroneAgent> droppedAgents = new HashSet<DroneAgent>();
	private int targetsFound = 0;
	private int totalTargets = 0;
	private float episodeStartTime;
	private bool episodeEnding = false;
	
	private int totalSteps = 0;
	private float totalReward = 0f;
	private float episodeStartTimeForMetrics;
	
	private MetricsUI metricsUI;
	
	private float lastRebuildTime = 0f;
	private const float minRebuildInterval = 1f;
	private bool rebuildScheduled = false;

	private bool isInitializing = true;
	
	private CachedSensorSystem sensorSystem;
	private EventDrivenSystem eventSystem;
	private float lastTargetCheck = 0f;
	
	private void Start()
	{
		InitializeOptimizationSystems();
		InitializeSystemManagement();
		
		if (algorithmManager == null)
		{
			algorithmManager = FindFirstObjectByType<AlgorithmManager>();
		}
		
		metricsUI = FindFirstObjectByType<MetricsUI>();
		
		lastRebuildTime = Time.time - minRebuildInterval - 1f;
		
		StartCoroutine(InitializeSystemSequence());
	}
	
	private void InitializeOptimizationSystems()
	{
		if (enableCachedSensors)
		{
			sensorSystem = CachedSensorSystem.Instance;
		}
		
		if (enableEventDrivenUpdates)
		{
			eventSystem = EventDrivenSystem.Instance;
			if (eventSystem != null)
			{
				eventSystem.Subscribe(EventType.AgentMoved, OnAgentMoved);
				eventSystem.Subscribe(EventType.TargetFound, OnTargetFound);
				eventSystem.Subscribe(EventType.EpisodeComplete, OnEpisodeComplete);
			}
		}
	}
	
	private void InitializeSystemManagement()
	{
		if (SystemManager.Instance != null)
		{
			SystemManager.Instance.RegisterComponent(this);
			SystemManager.Instance.RegisterResourceCleanup(new SwarmManagerResourceCleanup(this));
		}
	}
	
	private System.Collections.IEnumerator InitializeSystemSequence()
	{
		lastRebuildTime = 0f;
		RebuildCityInternal();
		
		yield return null;
		yield return null;
		
		SpawnAgents();
		
		episodeStartTime = Time.time;
		episodeStartTimeForMetrics = Time.time;
		
		isInitializing = false;
	}

	private void SpawnAgents()
	{
		ClearAgents();
		for (int i = 0; i < numAgents; i++)
		{
			Vector3 offset = Random.insideUnitSphere * spawnRadius;
			offset.y = 0f;
			float spawnHeight = Random.Range(minDroneHeight + 1f, maxDroneHeight - 1f);
			Vector3 pos = spawnCenter + offset + Vector3.up * spawnHeight;
			Quaternion rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

			GameObject go;
			if (dronePrefab != null)
			{
				go = Instantiate(dronePrefab, pos, rot, transform);
			}
			else
			{
				go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
				go.transform.SetPositionAndRotation(pos, rot);
				go.transform.SetParent(transform);
				var mr = go.GetComponent<MeshRenderer>();
				if (mr) mr.material.color = Color.cyan;
			}

			var agent = go.GetComponent<DroneAgent>();
			if (agent == null) agent = go.AddComponent<DroneAgent>();
			agent.swarmManager = this;
			agent.teamId = 0;
			var dr = go.GetComponent<Unity.MLAgents.DecisionRequester>();
			if (dr == null)
			{
				dr = go.AddComponent<Unity.MLAgents.DecisionRequester>();
				dr.DecisionPeriod = 5;
				dr.TakeActionsBetweenDecisions = true;
			}
			agents.Add(agent);
		}
	}

	public void ClearAgents()
	{
		foreach (var a in agents)
		{
			if (a != null) Destroy(a.gameObject);
		}
		agents.Clear();
		droppedAgents.Clear();
	}

	public void ResetAgent(DroneAgent agent)
	{
		Vector3 offset = Random.insideUnitSphere * spawnRadius;
		offset.y = 0f;
		float spawnHeight = Random.Range(minDroneHeight + 1f, maxDroneHeight - 1f);
		agent.transform.position = spawnCenter + offset + Vector3.up * spawnHeight;
		agent.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
	}

	public List<Vector3> GetBeaconsForAgent(DroneAgent requester)
	{
		var positions = cityBuilder != null ? cityBuilder.GetTargetPositions() : new List<Vector3>();
		var result = new List<Vector3>(positions.Count);
		
		float currentPacketLoss = factorialCommunicationLevels[currentCommunicationLevelIndex];
		bool trackPackets = metricsUI != null;
			
		foreach (var p in positions)
		{
			if (trackPackets)
				metricsUI.OnPacketSent();
				
			if (Random.value < currentPacketLoss)
			{
				if (trackPackets)
					metricsUI.OnPacketDropped();
				continue;
			}
			result.Add(p);
		}
		return result;
	}

	public void NotifyTargetFound(Target target, DroneAgent finder)
	{
		int currentFound = CountFoundTargets();
		float progressiveBonus = currentFound * 50f;
		
		float teamReward = 50f + progressiveBonus;
		
		foreach (var agent in agents)
		{
			if (agent == null) continue;
			agent.AddReward(teamReward);
		}
		
		totalReward += teamReward * agents.Count;
		
		if (metricsUI != null)
		{
			metricsUI.OnRewardComponent($"Team Target Found #{currentFound}", teamReward * agents.Count);
		}
	}
	
	public void OnTargetFound(Target target)
	{
		if (totalTargets == 0)
		{
			CountTotalTargets();
		}
		
		int actualFoundTargets = CountFoundTargets();
		targetsFound = actualFoundTargets;
		
		if (!episodeEnding && totalTargets > 0 && targetsFound >= totalTargets)
		{
			episodeEnding = true;
			OnAllTargetsFound();
		}
		else if (totalTargets == 0)
		{
			Debug.LogWarning("Cannot verify all targets found - total target count is 0. Waiting for proper count...");
		}
	}
	
	private void OnAllTargetsFound()
	{
		float episodeDuration = Time.time - episodeStartTime;
		bool successful = true;
		
		float baseCompletionReward = 1000f;
		float timeBonus = Mathf.Clamp((episodeTimeout - episodeDuration) / episodeTimeout * 1000f, 0f, 1000f);
		float totalCompletionReward = baseCompletionReward + timeBonus;
		
		foreach (var agent in agents)
		{
			if (agent == null) continue;
			agent.AddReward(totalCompletionReward);
		}
		
		totalReward += totalCompletionReward * agents.Count;
		
		if (metricsUI != null)
		{
			metricsUI.OnRewardComponent($"Mission Complete (time: {episodeDuration:F1}s, bonus: {timeBonus:F0})", totalCompletionReward * agents.Count);
		}
		
		Debug.Log($"Mission complete! Duration: {episodeDuration:F1}s, Completion reward: {totalCompletionReward:F0} per agent (base: {baseCompletionReward}, time bonus: {timeBonus:F0})");
		
		if (metricsUI != null)
		{
			metricsUI.OnEpisodeComplete(episodeDuration, totalReward, successful);
		}
	
	if (algorithmManager != null)
	{
		algorithmManager.OnEpisodeComplete();
	}
	
	if (experimentController != null && experimentController.IsRunning())
	{
		experimentController.OnEpisodeComplete();
	}
		
		totalSteps = 0;
		totalReward = 0f;
		episodeStartTimeForMetrics = Time.time;
		
		foreach (var agent in agents)
		{
			if (agent == null) continue;
			agent.EndEpisode();
		}
		
		StartCoroutine(RebuildCityNextFrame());
	}
	
	private System.Collections.IEnumerator RebuildCityNextFrame()
	{
		yield return null;
		
		if (Time.time - lastRebuildTime < minRebuildInterval)
		{
			float waitTime = minRebuildInterval - (Time.time - lastRebuildTime) + 0.1f;
			Debug.Log($"Episode ended but rebuild too soon. Waiting {waitTime:F1}s...");
			yield return new WaitForSeconds(waitTime);
		}
		
		RebuildCity();
	}
	
	private void RebuildCity()
	{
		if (Time.time - lastRebuildTime < minRebuildInterval)
		{
			Debug.LogWarning($"Rebuild request too soon! Last rebuild was {Time.time - lastRebuildTime:F1}s ago. Minimum interval: {minRebuildInterval}s");
			if (!rebuildScheduled)
			{
				float delay = minRebuildInterval - (Time.time - lastRebuildTime) + 0.1f;
				Invoke(nameof(DelayedRebuildCity), delay);
				rebuildScheduled = true;
				Debug.Log($"Scheduling delayed rebuild in {delay:F1}s");
			}
			return;
		}
		
		RebuildCityInternal();
	}
	
	private void RebuildCityInternal()
	{
		lastRebuildTime = Time.time;
		rebuildScheduled = false;
		
		Debug.Log("Starting city rebuild...");
		
		targetsFound = 0;
		episodeEnding = false;
		episodeStartTime = Time.time;
		
		if (cityBuilder != null)
		{
			cityBuilder.BuildCity();
			CountTotalTargets();
		}
		else
		{
			Debug.LogError("CityBuilder reference is null! Cannot rebuild city.");
			return;
		}
		
		foreach (var agent in agents)
		{
			if (agent != null)
			{
				ResetAgent(agent);
			}
		}
		
		Debug.Log("City rebuild complete!");
	}
	
	private void DelayedRebuildCity()
	{
		Debug.Log("Executing delayed city rebuild...");
		RebuildCityInternal();
	}
	
	
	private void CountTotalTargets()
	{
		if (cityBuilder != null)
		{
			totalTargets = cityBuilder.numberOfTargets;
			Debug.Log($"Total targets to find: {totalTargets} (from CityBuilder config)");
		}
		else
		{
			var targets = FindObjectsByType<Target>(FindObjectsSortMode.None);
			totalTargets = targets.Length;
			Debug.LogWarning($"CityBuilder null - counted {totalTargets} targets in scene");
		}
		
		if (totalTargets == 0 && Time.time - lastRebuildTime > minRebuildInterval * 2)
		{
			Debug.LogWarning("No targets found after sufficient time! Rebuilding city...");
			RebuildCity();
		}
	}
	
	private int CountFoundTargets()
	{
		var targets = FindObjectsByType<Target>(FindObjectsSortMode.None);
		int foundCount = 0;
		
		foreach (var target in targets)
		{
			if (target != null && target.isFound)
			{
				foundCount++;
			}
		}
		
		return foundCount;
	}
	
	[ContextMenu("Manual City Rebuild")]
	public void ManualCityRebuild()
	{
		RebuildCity();
	}
	
	[ContextMenu("Reset Target Counter")]
	public void ResetTargetCounter()
	{
		targetsFound = 0;
		CountTotalTargets();
	}
	
	[ContextMenu("Force City Rebuild")]
	public void ForceCityRebuild()
	{
		targetsFound = 0;
		RebuildCity();
	}
	
	[ContextMenu("Check Target Status")]
	public void CheckTargetStatus()
	{
		int actualFoundTargets = CountFoundTargets();
		
		if (actualFoundTargets >= totalTargets && totalTargets > 0)
		{
			OnAllTargetsFound();
		}
	}
	
	[ContextMenu("System Validation")]
	public void SystemValidation()
	{
		if (cityBuilder == null)
		{
			Debug.LogError("CityBuilder reference is null!");
		}
		
		var targets = FindObjectsByType<Target>(FindObjectsSortMode.None);
		Debug.Log($"Expected targets: {cityBuilder?.numberOfTargets ?? 0}, Actual: {targets.Length}");
		Debug.Log($"Agents: {agents.Count}/{numAgents}");
		
		bool systemHealthy = (cityBuilder != null) && (targets.Length > 0) && (agents.Count == numAgents);
		
		if (systemHealthy)
		{
			Debug.Log("System validation passed");
		}
		else
		{
			Debug.LogError("System validation failed");
		}
	}
	
	public void ResetAllTargets()
	{
		var targets = FindObjectsByType<Target>(FindObjectsSortMode.None);
		foreach (var target in targets)
		{
			if (target != null)
			{
				target.ResetToOriginal();
			}
		}
	}
	
	public void SetCommunicationLevel(float level)
	{
		float closestLevel = factorialCommunicationLevels[0];
		float minDiff = Mathf.Abs(level - closestLevel);
		
		for (int i = 1; i < factorialCommunicationLevels.Length; i++)
		{
			float diff = Mathf.Abs(level - factorialCommunicationLevels[i]);
			if (diff < minDiff)
			{
				minDiff = diff;
				closestLevel = factorialCommunicationLevels[i];
				currentCommunicationLevelIndex = i;
			}
		}
		
		packetLossProbability = closestLevel;
	}
	
	public float GetCurrentCommunicationLevel()
	{
		return factorialCommunicationLevels[currentCommunicationLevelIndex];
	}
	
	public bool IsEpisodeComplete()
	{
		return episodeEnding || (totalTargets > 0 && targetsFound >= totalTargets);
	}
	
	public float GetEpisodeTime()
	{
		return Time.time - episodeStartTime;
	}
	
	public void StartNewEpisode()
	{
		episodeEnding = false;
		targetsFound = 0;
		totalTargets = 0;
		episodeStartTime = Time.time;
		episodeStartTimeForMetrics = Time.time;
		totalSteps = 0;
		totalReward = 0f;
		
		// Reset all targets
		ResetAllTargets();
		
		// Rebuild city for new episode using coroutine to respect timing
		StartCoroutine(RebuildCityNextFrame());
	}
	
	// Enhanced episode state reset for factorial experiments
	public void ResetEpisodeState()
	{
		// Reset all episode-specific variables
		episodeEnding = false;
		targetsFound = 0;
		totalTargets = 0;
		totalSteps = 0;
		totalReward = 0f;
		
		// Reset agent states
		foreach (var agent in agents)
		{
			if (agent != null)
			{
				// Reset agent position and state without rebuilding
				ResetAgent(agent);
			}
		}
		
		// Clear dropped agents list
		droppedAgents.Clear();
		
		// Reset episode timing
		episodeStartTime = Time.time;
		episodeStartTimeForMetrics = Time.time;
		
		Debug.Log("Episode state reset complete");
	}

	private void FixedUpdate()
	{
		// Skip all updates during initialization
		if (isInitializing)
		{
			return;
		}
		
		// Simulate agent dropout by disabling some agents for a period
		foreach (var agent in agents)
		{
			if (agent == null) continue;
			if (droppedAgents.Contains(agent)) continue;
			if (Random.value < agentDropoutProbability * Time.fixedDeltaTime)
			{
				agent.gameObject.SetActive(false);
				droppedAgents.Add(agent);
				Invoke(nameof(ReactivateOneAgent), Random.Range(1f, 5f));
			}
		}
		
		// Check for episode timeout
		if (Time.time - episodeStartTime > episodeTimeout)
		{
			Debug.Log("Episode timeout reached! Ending episode...");
			
			// Calculate episode metrics for timeout
			float episodeDuration = Time.time - episodeStartTime;
			bool successful = false; // Timeout = failure
			
			// Notify MetricsUI about episode timeout
			if (metricsUI != null)
			{
				metricsUI.OnEpisodeComplete(episodeDuration, totalReward, successful);
			}
			
	// Notify AlgorithmManager about episode timeout
	if (algorithmManager != null)
	{
		algorithmManager.OnEpisodeComplete();
	}
	
	// Notify FactorialExperimentController about episode timeout
	if (experimentController != null && experimentController.IsRunning())
	{
		experimentController.OnEpisodeComplete();
	}
			
			// Reset performance tracking for next episode AFTER recording results
			totalSteps = 0;
			totalReward = 0f;
			episodeStartTimeForMetrics = Time.time;
			
			// Rebuild the city first
			RebuildCity();
			
			// Then end episodes
			foreach (var agent in agents)
			{
				if (agent != null)
				{
					agent.EndEpisode();
				}
			}
			return;
		}
		
		// Optimized target completion check
		if (enableEventDrivenUpdates && Time.time - lastTargetCheck >= targetCheckInterval)
		{
			CheckTargetCompletionOptimized();
			lastTargetCheck = Time.time;
		}
		else if (!enableEventDrivenUpdates && Time.frameCount % 10 == 0) // Fallback to original method
		{
			// Update total targets if still 0 (city rebuild completed but count not updated)
			if (totalTargets == 0)
			{
				CountTotalTargets(); // Use the proper counting method
			}
			
			int actualFoundTargets = CountFoundTargets();
			if (!episodeEnding && actualFoundTargets >= totalTargets && totalTargets > 0)
			{
				// Debug.Log("All targets found during periodic check! Ending episode immediately...");
				episodeEnding = true;
				OnAllTargetsFound();
				return; // Exit early to avoid other checks
			}
		}
		
		// Less frequent check to ensure we have targets - with rebuild protection
		if (Time.frameCount % 600 == 0) // Check every 600 frames (about 10 seconds)
		{
			var targets = FindObjectsByType<Target>(FindObjectsSortMode.None);
			if (targets.Length == 0 && Time.time - lastRebuildTime > minRebuildInterval * 5)
			{
				// Debug.LogWarning("No targets found during periodic check! Rebuilding city...");
				RebuildCity();
			}
		}
	}
	
	private void CheckTargetCompletionOptimized()
	{
		// Update total targets if still 0 (city rebuild completed but count not updated)
		if (totalTargets == 0)
		{
			CountTotalTargets(); // Use the proper counting method
		}
		
		int actualFoundTargets = CountFoundTargets();
		if (!episodeEnding && actualFoundTargets >= totalTargets && totalTargets > 0)
		{
			// Debug.Log("All targets found during optimized check! Ending episode immediately...");
			episodeEnding = true;
			OnAllTargetsFound();
		}
	}
	
	// Event handlers for optimization
	private void OnAgentMoved(SystemEvent systemEvent)
	{
		// Handle agent movement events
		if (systemEvent.data is AgentMovedEventData moveData)
		{
			// Update performance tracking
			totalSteps++;
		}
	}
	
	private void OnTargetFound(SystemEvent systemEvent)
	{
		// Handle target found events
		if (systemEvent.data is TargetFoundEventData targetData)
		{
			targetsFound++;
			totalReward += 1f; // Reward for finding target
		}
	}
	
	private void OnEpisodeComplete(SystemEvent systemEvent)
	{
		// Handle episode completion
		Debug.Log("Episode completed via event system");
	}

	private void ReactivateOneAgent()
	{
		foreach (var agent in droppedAgents)
		{
			if (agent == null) continue;
			agent.gameObject.SetActive(true);
		}
		droppedAgents.Clear();
	}

	public Bounds GetAreaBounds()
	{
		float size = cityBuilder != null ? cityBuilder.gridSize * cityBuilder.blockSize : spawnRadius * 2f;
		Vector3 center = cityBuilder != null ? cityBuilder.cityCenter : spawnCenter;
		
		// Use drone height limits instead of full area height
		float effectiveHeight = maxDroneHeight - minDroneHeight;
		float heightCenter = minDroneHeight + effectiveHeight * 0.5f;
		
		// Apply boundary buffer zones to prevent stuck scenarios
		float bufferZone = enableBoundaryBuffers ? boundaryBufferZone : 0f;
		float totalPadding = boundaryPadding + bufferZone;
		
		Vector3 half = new Vector3(size * 0.5f - totalPadding, effectiveHeight * 0.5f, size * 0.5f - totalPadding);
		return new Bounds(new Vector3(center.x, heightCenter, center.z), half * 2f);
	}
	
	public Bounds GetBufferZoneBounds()
	{
		// Get the outer bounds (including buffer zones) for boundary detection
		float size = cityBuilder != null ? cityBuilder.gridSize * cityBuilder.blockSize : spawnRadius * 2f;
		Vector3 center = cityBuilder != null ? cityBuilder.cityCenter : spawnCenter;
		
		float effectiveHeight = maxDroneHeight - minDroneHeight;
		float heightCenter = minDroneHeight + effectiveHeight * 0.5f;
		
		Vector3 half = new Vector3(size * 0.5f - boundaryPadding, effectiveHeight * 0.5f, size * 0.5f - boundaryPadding);
		return new Bounds(new Vector3(center.x, heightCenter, center.z), half * 2f);
	}
	
	public bool IsPositionInBounds(Vector3 position)
	{
		var bounds = GetAreaBounds();
		return bounds.Contains(position);
	}
	
	public bool IsInDangerousBoundaryZone(Vector3 position)
	{
		if (!enableBoundaryBuffers) return false;
		
		var bufferBounds = GetBufferZoneBounds();
		var safeBounds = GetAreaBounds();
		
		// Check if position is in buffer zone (between safe bounds and outer bounds)
		return bufferBounds.Contains(position) && !safeBounds.Contains(position);
	}
	
	public Vector3 GetBoundaryAvoidanceForce(Vector3 position)
	{
		if (!enableBoundaryBuffers) return Vector3.zero;
		
		var safeBounds = GetAreaBounds();
		Vector3 avoidanceForce = Vector3.zero;
		
		// Check distance to each boundary and apply avoidance force
		float distanceToLeft = position.x - safeBounds.min.x;
		float distanceToRight = safeBounds.max.x - position.x;
		float distanceToFront = position.z - safeBounds.min.z;
		float distanceToBack = safeBounds.max.z - position.z;
		
		// Apply forces to push away from boundaries
		if (distanceToLeft < boundaryBufferZone)
		{
			avoidanceForce.x += wallAvoidanceForce * (boundaryBufferZone - distanceToLeft) / boundaryBufferZone;
		}
		if (distanceToRight < boundaryBufferZone)
		{
			avoidanceForce.x -= wallAvoidanceForce * (boundaryBufferZone - distanceToRight) / boundaryBufferZone;
		}
		if (distanceToFront < boundaryBufferZone)
		{
			avoidanceForce.z += wallAvoidanceForce * (boundaryBufferZone - distanceToFront) / boundaryBufferZone;
		}
		if (distanceToBack < boundaryBufferZone)
		{
			avoidanceForce.z -= wallAvoidanceForce * (boundaryBufferZone - distanceToBack) / boundaryBufferZone;
		}
		
		return avoidanceForce;
	}
	
	// Algorithm support methods
	public void SetAlgorithmMode(AlgorithmType algorithmType)
	{
		currentAlgorithmMode = algorithmType;
		Debug.Log($"SwarmManager switched to {algorithmType} mode");
	}
	
	// Performance tracking methods
	public List<DroneAgent> GetActiveAgents()
	{
		return new List<DroneAgent>(agents);
	}
	
	public int GetTargetsFound()
	{
		return targetsFound;
	}
	
	public int GetTotalTargets()
	{
		return totalTargets;
	}
	
	public float GetEpisodeStartTime()
	{
		return episodeStartTime;
	}
	
	public int GetTotalSteps()
	{
		return totalSteps;
	}
	
	public float GetTotalReward()
	{
		return totalReward;
	}
	
	public float GetPacketLossProbability()
	{
		return packetLossProbability;
	}
	
	public float GetAgentDropoutProbability()
	{
		return agentDropoutProbability;
	}
	
	public float GetSearchAreaSize()
	{
		var bounds = GetAreaBounds();
		return bounds.size.x * bounds.size.z;
	}
	
	public void AddStep()
	{
		totalSteps++;
	}
	
	public void AddReward(float reward)
	{
		totalReward += reward;
	}
	
	public void OnEpisodeComplete()
	{
		// Notify AlgorithmManager about episode completion
		if (algorithmManager != null)
		{
			Debug.Log($"Notifying AlgorithmManager of episode completion");
			algorithmManager.OnEpisodeComplete();
		}
		else
		{
			Debug.LogWarning("AlgorithmManager not found - factorial experiment coordination won't work!");
		}
		
		// Notify FactorialExperimentController about episode completion
		if (experimentController != null && experimentController.IsRunning())
		{
			Debug.Log($"Notifying FactorialExperimentController of episode completion");
			experimentController.OnEpisodeComplete();
		}
		
		// Reset performance tracking
		totalSteps = 0;
		totalReward = 0f;
		episodeStartTimeForMetrics = Time.time;
	}
	
	public List<Vector3> GetTargetPositions()
	{
		if (cityBuilder != null)
		{
			return cityBuilder.GetTargetPositions();
		}
		return new List<Vector3>();
	}
	
	public void CheckRebuildStatus()
	{
		// Simple rebuild status check
		var targets = FindObjectsByType<Target>(FindObjectsSortMode.None);
		if (targets.Length == 0)
		{
			Debug.LogWarning("No targets found! Rebuilding city...");
			RebuildCity();
		}
		else
		{
			Debug.Log($"Rebuild status check: {targets.Length} targets found. Status: OK");
		}
	}
	
	// ISystemComponent implementation
	public bool IsHealthy()
	{
		// Check if all essential components are present and functioning
		bool agentsHealthy = agents != null && agents.Count > 0;
		bool cityBuilderHealthy = cityBuilder != null;
		bool algorithmManagerHealthy = algorithmManager != null;
		bool noExcessiveMemory = true;
		
		// Check memory usage
		if (SystemManager.Instance != null)
		{
			noExcessiveMemory = SystemManager.Instance.GetMemoryUsageMB() < 800f; // 800MB threshold
		}
		
		return agentsHealthy && cityBuilderHealthy && algorithmManagerHealthy && noExcessiveMemory;
	}
	
	public void Restart()
	{
		Debug.Log("Restarting SwarmManager...");
		
		// Clear agents and reset state
		ClearAgents();
		
		// Reset episode state
		ResetEpisodeState();
		
		// Rebuild city
		RebuildCity();
		
		// Respawn agents
		SpawnAgents();
	}
	
	public void Reset()
	{
		Debug.Log("Resetting SwarmManager...");
		
		// Clear all agents
		ClearAgents();
		
		// Reset all state variables
		targetsFound = 0;
		totalTargets = 0;
		episodeEnding = false;
		totalSteps = 0;
		totalReward = 0f;
		episodeStartTime = Time.time;
		episodeStartTimeForMetrics = Time.time;
		lastRebuildTime = 0f;
		rebuildScheduled = false;
		isInitializing = true;
		
		// Clear dropped agents
		droppedAgents.Clear();
		
		// Rebuild city
		RebuildCity();
		
		// Respawn agents
		SpawnAgents();
	}
	
	public void ValidateParameters()
	{
		// Validate SwarmManager parameters
		if (numAgents <= 0)
		{
			numAgents = 4;
			Debug.LogWarning("Invalid number of agents, reset to 4");
		}
		
		if (spawnRadius <= 0)
		{
			spawnRadius = 10f;
			Debug.LogWarning("Invalid spawn radius, reset to 10");
		}
		
		if (episodeTimeout <= 0)
		{
			episodeTimeout = 120f;
			Debug.LogWarning("Invalid episode timeout, reset to 120 seconds");
		}
		
		if (maxDroneHeight <= minDroneHeight)
		{
			maxDroneHeight = minDroneHeight + 5f;
			Debug.LogWarning("Invalid drone height limits, adjusted max height");
		}
	}
}

/// <summary>
/// Resource cleanup wrapper for SwarmManager
/// </summary>
public class SwarmManagerResourceCleanup : IResourceCleanup
{
	private SwarmManager swarmManager;
	
	public SwarmManagerResourceCleanup(SwarmManager manager)
	{
		swarmManager = manager;
	}
	
	public void CleanupResources()
	{
		if (swarmManager != null)
		{
			// Clean up agents
			swarmManager.ClearAgents();
			
			// Reset episode state
			swarmManager.ResetEpisodeState();
			
			// Force garbage collection
			System.GC.Collect();
		}
	}
}


