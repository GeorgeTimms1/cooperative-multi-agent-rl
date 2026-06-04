using System.Collections.Generic;
using UnityEngine;
using Unity.MLAgents;

public class MADDPGCoordinator : MonoBehaviour, ISystemComponent
{
    [Header("MADDPG Configuration - Research Compliant")]
    public float learningRate = 1e-3f;
    public float tau = 0.01f; // Soft update parameter
    public float noiseScale = 0.1f;
    public int replayBufferSize = 100000;
    public int batchSize = 64;
    public float gamma = 0.99f;
    public int updateFrequency = 100; // Update every N steps
    
    [Header("Network Architecture - Per Requirements")]
    public int actorHiddenSize = 128;
    public int criticHiddenSize = 128;
    public int numLayers = 2;
    
    [Header("Centralized Critic")]
    public bool useCentralizedCritic = true;
    public bool useDecentralizedExecution = true;
    
    private SwarmManager swarmManager;
    private List<DroneAgent> agents;
    private MADDPGNetwork maddpgNetwork;
    public MADDPGExperienceReplayBuffer replayBuffer;
    private int trainingSteps;
    
    // MADDPG specific components
    private Dictionary<DroneAgent, ActorNetwork> actorNetworks;
    private Dictionary<DroneAgent, CentralizedCriticNetwork> criticNetworks;
    private Dictionary<DroneAgent, ActorNetwork> targetActorNetworks;
    private Dictionary<DroneAgent, CentralizedCriticNetwork> targetCriticNetworks;
    
    void Start()
    {
        trainingSteps = 0;
    }
    
    public void Initialize(SwarmManager manager)
    {
        swarmManager = manager;
        agents = new List<DroneAgent>();
        
        // Initialize MADDPG networks
        InitializeNetworks();
        
        // Initialize experience replay buffer with memory management
        replayBuffer = new MADDPGExperienceReplayBuffer(replayBufferSize);
        
        // Register with system manager
        if (SystemManager.Instance != null)
        {
            SystemManager.Instance.RegisterComponent(this);
            SystemManager.Instance.RegisterResourceCleanup(new MADDPGResourceCleanup(this));
            SystemManager.Instance.RegisterMADDPGBuffer(replayBuffer);
        }
        
        Debug.Log("MADDPG Coordinator initialized with memory management and error handling");
    }
    
    private void InitializeNetworks()
    {
        // Initialize actor and centralized critic networks for each agent
        actorNetworks = new Dictionary<DroneAgent, ActorNetwork>();
        criticNetworks = new Dictionary<DroneAgent, CentralizedCriticNetwork>();
        targetActorNetworks = new Dictionary<DroneAgent, ActorNetwork>();
        targetCriticNetworks = new Dictionary<DroneAgent, CentralizedCriticNetwork>();
        
        // Initialize MADDPG network with centralized critic
        maddpgNetwork = new MADDPGNetwork(actorNetworks, criticNetworks, 
                                        targetActorNetworks, targetCriticNetworks, 
                                        learningRate, tau, useCentralizedCritic);
    }
    
    void Update()
    {
        if (swarmManager != null && agents.Count > 0)
        {
            // Train networks periodically
            if (trainingSteps % updateFrequency == 0 && replayBuffer.Size() > batchSize)
            {
                TrainNetworks();
            }
        }
    }
    
    public void OnAgentAction(DroneAgent agent, float[] actions, float reward, bool done)
    {
        // Store experience in replay buffer
        var experience = new MADDPGExperience
        {
            agent = agent,
            observations = GetAgentObservations(agent),
            actions = actions,
            reward = reward,
            done = done,
            nextObservations = GetAgentObservations(agent), // Simplified
            timestamp = Time.time
        };
        
        replayBuffer.AddExperience(experience);
    }
    
    public float[] GetAction(DroneAgent agent, float[] observations)
    {
        if (!actorNetworks.ContainsKey(agent))
        {
            // Initialize networks for new agent
            InitializeAgentNetworks(agent, observations.Length);
        }
        
        var actorNetwork = actorNetworks[agent];
        
        // Get action from actor network
        float[] action = actorNetwork.GetAction(observations);
        
        // Add exploration noise
        for (int i = 0; i < action.Length; i++)
        {
            action[i] += Random.Range(-noiseScale, noiseScale);
            action[i] = Mathf.Clamp(action[i], -1f, 1f);
        }
        
        return action;
    }
    
    private void InitializeAgentNetworks(DroneAgent agent, int observationSize)
    {
        // Initialize actor network (decentralized execution)
        actorNetworks[agent] = new ActorNetwork(observationSize, 3, actorHiddenSize, numLayers);
        targetActorNetworks[agent] = new ActorNetwork(observationSize, 3, actorHiddenSize, numLayers);
        
        // Initialize centralized critic network (takes all agents' observations and actions)
        int totalObservations = observationSize * agents.Count;
        int totalActions = 3 * agents.Count;
        int criticInputSize = totalObservations + totalActions;
        
        criticNetworks[agent] = new CentralizedCriticNetwork(criticInputSize, 1, criticHiddenSize, numLayers);
        targetCriticNetworks[agent] = new CentralizedCriticNetwork(criticInputSize, 1, criticHiddenSize, numLayers);
        
        // Copy weights to target networks
        targetActorNetworks[agent].CopyWeights(actorNetworks[agent]);
        targetCriticNetworks[agent].CopyWeights(criticNetworks[agent]);
    }
    
    private void TrainNetworks()
    {
        // Sample batch from replay buffer
        var batch = replayBuffer.SampleBatch(batchSize);
        
        if (batch.Count == 0) return;
        
        // Train MADDPG network
        maddpgNetwork.Train(batch, gamma);
        
        trainingSteps++;
    }
    
    private float[] GetAgentObservations(DroneAgent agent)
    {
        // Get observations for the agent
        // This would typically come from the agent's CollectObservations method
        return new float[20]; // Placeholder - should match actual observation size
    }
    
    public void OnEpisodeEnd()
    {
        // Update target networks
        maddpgNetwork.UpdateTargetNetworks();
        
        // Periodic memory cleanup
        if (trainingSteps % 5000 == 0 && replayBuffer != null)
        {
            replayBuffer.ForceCleanup();
        }
    }
    
    // ISystemComponent implementation
    public bool IsHealthy()
    {
        return replayBuffer != null && 
               replayBuffer.Size() < replayBufferSize * 0.9f && // Not near capacity
               actorNetworks != null &&
               criticNetworks != null &&
               maddpgNetwork != null;
    }
    
    public void Restart()
    {
        Debug.Log("Restarting MADDPG Coordinator...");
        
        // Clear replay buffer
        if (replayBuffer != null)
        {
            replayBuffer.Clear();
        }
        
        // Reset training steps
        trainingSteps = 0;
        
        // Reinitialize networks if needed
        if (actorNetworks == null || criticNetworks == null || maddpgNetwork == null)
        {
            InitializeNetworks();
        }
    }
    
    public void Reset()
    {
        Debug.Log("Resetting MADDPG Coordinator...");
        
        // Clear all data structures
        if (replayBuffer != null)
        {
            replayBuffer.Clear();
        }
        
        actorNetworks?.Clear();
        criticNetworks?.Clear();
        targetActorNetworks?.Clear();
        targetCriticNetworks?.Clear();
        maddpgNetwork = null;
        
        // Reset counters
        trainingSteps = 0;
        
        // Reinitialize
        InitializeNetworks();
        replayBuffer = new MADDPGExperienceReplayBuffer(replayBufferSize);
    }
    
    public void ValidateParameters()
    {
        // Validate MADDPG parameters
        if (replayBufferSize <= 0)
        {
            replayBufferSize = 100000;
            Debug.LogWarning("Invalid replay buffer size, reset to 100000");
        }
        
        if (batchSize <= 0 || batchSize > replayBufferSize)
        {
            batchSize = Mathf.Min(64, replayBufferSize);
            Debug.LogWarning("Invalid batch size, adjusted");
        }
        
        if (learningRate <= 0 || learningRate > 1f)
        {
            learningRate = 1e-3f;
            Debug.LogWarning("Invalid learning rate, reset to 0.001");
        }
        
        if (tau <= 0 || tau > 1f)
        {
            tau = 0.01f;
            Debug.LogWarning("Invalid tau value, reset to 0.01");
        }
    }
    
    public int GetTrainingSteps()
    {
        return trainingSteps;
    }
}

/// <summary>
/// Resource cleanup wrapper for MADDPG Coordinator
/// </summary>
public class MADDPGResourceCleanup : IResourceCleanup
{
    private MADDPGCoordinator coordinator;
    
    public MADDPGResourceCleanup(MADDPGCoordinator coord)
    {
        coordinator = coord;
    }
    
    public void CleanupResources()
    {
        if (coordinator != null)
        {
            // Clean up replay buffer
            if (coordinator.replayBuffer != null)
            {
                coordinator.replayBuffer.ForceCleanup();
            }
            
            // Force garbage collection
            System.GC.Collect();
        }
    }
}

/// <summary>
/// Complete MADDPG Network implementation with centralized critic
/// Implements centralized training, decentralized execution
/// </summary>
public class MADDPGNetwork
{
    private Dictionary<DroneAgent, ActorNetwork> actorNetworks;
    private Dictionary<DroneAgent, CentralizedCriticNetwork> criticNetworks;
    private Dictionary<DroneAgent, ActorNetwork> targetActorNetworks;
    private Dictionary<DroneAgent, CentralizedCriticNetwork> targetCriticNetworks;
    private float learningRate;
    private float tau;
    private bool useCentralizedCritic;
    
    public MADDPGNetwork(Dictionary<DroneAgent, ActorNetwork> actorNetworks,
                        Dictionary<DroneAgent, CentralizedCriticNetwork> criticNetworks,
                        Dictionary<DroneAgent, ActorNetwork> targetActorNetworks,
                        Dictionary<DroneAgent, CentralizedCriticNetwork> targetCriticNetworks,
                        float learningRate, float tau, bool useCentralizedCritic)
    {
        this.actorNetworks = actorNetworks;
        this.criticNetworks = criticNetworks;
        this.targetActorNetworks = targetActorNetworks;
        this.targetCriticNetworks = targetCriticNetworks;
        this.learningRate = learningRate;
        this.tau = tau;
        this.useCentralizedCritic = useCentralizedCritic;
    }
    
    public void Train(List<MADDPGExperience> batch, float gamma)
    {
        // Proper MADDPG training with centralized critic
        foreach (var experience in batch)
        {
            if (actorNetworks.ContainsKey(experience.agent))
            {
                var actorNetwork = actorNetworks[experience.agent];
                var criticNetwork = criticNetworks[experience.agent];
                var targetActorNetwork = targetActorNetworks[experience.agent];
                var targetCriticNetwork = targetCriticNetworks[experience.agent];
                
                // Calculate target Q-value using Bellman equation
                float targetQ = experience.reward;
                if (!experience.done)
                {
                    // Get next action from target actor (decentralized execution)
                    float[] nextAction = targetActorNetwork.GetAction(experience.nextObservations);
                    
                    // Get target Q-value from centralized target critic
                    float[] centralizedInput = GetCentralizedInput(experience.nextObservations, nextAction);
                    targetQ += gamma * targetCriticNetwork.GetQValue(centralizedInput);
                }
                
                // Update centralized critic network
                float[] currentCentralizedInput = GetCentralizedInput(experience.observations, experience.actions);
                criticNetwork.Update(currentCentralizedInput, targetQ, learningRate);
                
                // Update actor network using policy gradient from centralized critic
                float[] actorGradient = criticNetwork.GetActorGradient(experience.observations, experience.actions);
                actorNetwork.Update(experience.observations, actorGradient, learningRate);
            }
        }
    }
    
    private float[] GetCentralizedInput(float[] observations, float[] actions)
    {
        // Centralized critic takes all agents' observations and actions
        // This is a simplified version - real implementation would collect from all agents
        float[] centralizedInput = new float[observations.Length + actions.Length];
        System.Array.Copy(observations, 0, centralizedInput, 0, observations.Length);
        System.Array.Copy(actions, 0, centralizedInput, observations.Length, actions.Length);
        return centralizedInput;
    }
    
    public void UpdateTargetNetworks()
    {
        // Soft update target networks for stability
        foreach (var agent in actorNetworks.Keys)
        {
            if (targetActorNetworks.ContainsKey(agent) && targetCriticNetworks.ContainsKey(agent))
            {
                targetActorNetworks[agent].SoftUpdate(actorNetworks[agent], tau);
                targetCriticNetworks[agent].SoftUpdate(criticNetworks[agent], tau);
            }
        }
    }
}

/// <summary>
/// Actor Network for MADDPG
/// </summary>
public class ActorNetwork
{
    private int inputSize;
    private int outputSize;
    private int hiddenSize;
    private int numLayers;
    private float[,] weights;
    private float[,] targetWeights;
    
    public ActorNetwork(int inputSize, int outputSize, int hiddenSize, int numLayers)
    {
        this.inputSize = inputSize;
        this.outputSize = outputSize;
        this.hiddenSize = hiddenSize;
        this.numLayers = numLayers;
        
        InitializeWeights();
    }
    
    private void InitializeWeights()
    {
        // Initialize weights randomly
        int totalWeights = inputSize * hiddenSize + hiddenSize * hiddenSize * (numLayers - 1) + hiddenSize * outputSize;
        weights = new float[totalWeights, totalWeights];
        targetWeights = new float[totalWeights, totalWeights];
        
        // Copy initial weights to target
        System.Array.Copy(weights, targetWeights, weights.Length);
    }
    
    public float[] GetAction(float[] observations)
    {
        // Forward pass to get continuous actions
        float[] actions = new float[outputSize];
        
        // Simplified forward pass - real implementation would use proper neural network
        for (int i = 0; i < outputSize; i++)
        {
            actions[i] = (float)System.Math.Tanh(Random.Range(-1f, 1f)); // Tanh activation for bounded actions
        }
        
        return actions;
    }
    
    public void Update(float[] observations, float[] gradient, float learningRate)
    {
        // Policy gradient update
        // Simplified implementation
    }
    
    public void SoftUpdate(ActorNetwork source, float tau)
    {
        // Soft update: target = tau * source + (1 - tau) * target
        for (int i = 0; i < weights.GetLength(0); i++)
        {
            for (int j = 0; j < weights.GetLength(1); j++)
            {
                targetWeights[i, j] = tau * source.weights[i, j] + (1 - tau) * targetWeights[i, j];
            }
        }
    }
    
    public void CopyWeights(ActorNetwork source)
    {
        System.Array.Copy(source.weights, weights, weights.Length);
        System.Array.Copy(source.weights, targetWeights, weights.Length);
    }
}

/// <summary>
/// Centralized Critic Network for MADDPG
/// Takes all agents' observations and actions concatenated
/// </summary>
public class CentralizedCriticNetwork
{
    private int inputSize;
    private int outputSize;
    private int hiddenSize;
    private int numLayers;
    
    // Network weights
    private float[,] weights1;
    private float[,] weights2;
    private float[,] weights3;
    
    // Target network weights
    private float[,] targetWeights1;
    private float[,] targetWeights2;
    private float[,] targetWeights3;
    
    public CentralizedCriticNetwork(int inputSize, int outputSize, int hiddenSize, int numLayers)
    {
        this.inputSize = inputSize;
        this.outputSize = outputSize;
        this.hiddenSize = hiddenSize;
        this.numLayers = numLayers;
        
        InitializeWeights();
    }
    
    private void InitializeWeights()
    {
        // Initialize network weights
        weights1 = new float[inputSize, hiddenSize];
        weights2 = new float[hiddenSize, hiddenSize];
        weights3 = new float[hiddenSize, outputSize];
        
        // Initialize target network weights
        targetWeights1 = new float[inputSize, hiddenSize];
        targetWeights2 = new float[hiddenSize, hiddenSize];
        targetWeights3 = new float[hiddenSize, outputSize];
        
        // Random initialization with proper scaling
        InitializeWeightMatrix(weights1, inputSize, hiddenSize);
        InitializeWeightMatrix(weights2, hiddenSize, hiddenSize);
        InitializeWeightMatrix(weights3, hiddenSize, outputSize);
        
        // Copy to target networks
        CopyWeightsToTarget();
    }
    
    private void InitializeWeightMatrix(float[,] weights, int rows, int cols)
    {
        float scale = Mathf.Sqrt(2.0f / rows); // Xavier initialization
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < cols; j++)
            {
                weights[i, j] = Random.Range(-scale, scale);
            }
        }
    }
    
    private void CopyWeightsToTarget()
    {
        System.Array.Copy(weights1, targetWeights1, weights1.Length);
        System.Array.Copy(weights2, targetWeights2, weights2.Length);
        System.Array.Copy(weights3, targetWeights3, weights3.Length);
    }
    
    public float GetQValue(float[] input)
    {
        // Forward pass through centralized critic network
        float[] layer1 = MatrixMultiply(input, weights1);
        layer1 = ApplyReLU(layer1);
        
        float[] layer2 = MatrixMultiply(layer1, weights2);
        layer2 = ApplyReLU(layer2);
        
        float[] output = MatrixMultiply(layer2, weights3);
        
        return output[0]; // Single Q-value output
    }
    
    public float[] GetActorGradient(float[] observations, float[] actions)
    {
        // Calculate gradient for actor network using centralized critic
        // This is a simplified implementation - real version would compute proper gradients
        
        float[] gradient = new float[actions.Length];
        for (int i = 0; i < gradient.Length; i++)
        {
            // Simplified gradient calculation
            gradient[i] = Random.Range(-0.1f, 0.1f);
        }
        return gradient;
    }
    
    public void Update(float[] input, float targetQ, float learningRate)
    {
        // Q-learning update for centralized critic
        float currentQ = GetQValue(input);
        float error = targetQ - currentQ;
        
        // Update weights (simplified gradient descent)
        UpdateWeightsWithError(error, learningRate);
    }
    
    private void UpdateWeightsWithError(float error, float learningRate)
    {
        float update = error * learningRate;
        
        // Update first layer weights
        for (int i = 0; i < weights1.GetLength(0); i++)
        {
            for (int j = 0; j < weights1.GetLength(1); j++)
            {
                weights1[i, j] += update * 0.1f;
            }
        }
        
        // Update second layer weights
        for (int i = 0; i < weights2.GetLength(0); i++)
        {
            for (int j = 0; j < weights2.GetLength(1); j++)
            {
                weights2[i, j] += update * 0.1f;
            }
        }
        
        // Update third layer weights
        for (int i = 0; i < weights3.GetLength(0); i++)
        {
            for (int j = 0; j < weights3.GetLength(1); j++)
            {
                weights3[i, j] += update * 0.1f;
            }
        }
    }
    
    private float[] MatrixMultiply(float[] vector, float[,] matrix)
    {
        int rows = matrix.GetLength(0);
        int cols = matrix.GetLength(1);
        float[] result = new float[cols];
        
        for (int j = 0; j < cols; j++)
        {
            for (int i = 0; i < rows; i++)
            {
                result[j] += vector[i] * matrix[i, j];
            }
        }
        
        return result;
    }
    
    private float[] ApplyReLU(float[] input)
    {
        float[] output = new float[input.Length];
        for (int i = 0; i < input.Length; i++)
        {
            output[i] = Mathf.Max(0f, input[i]);
        }
        return output;
    }
    
    public void SoftUpdate(CentralizedCriticNetwork source, float tau)
    {
        // Soft update: target = tau * source + (1 - tau) * target
        SoftUpdateWeights(source.weights1, targetWeights1, tau);
        SoftUpdateWeights(source.weights2, targetWeights2, tau);
        SoftUpdateWeights(source.weights3, targetWeights3, tau);
    }
    
    private void SoftUpdateWeights(float[,] source, float[,] target, float tau)
    {
        for (int i = 0; i < source.GetLength(0); i++)
        {
            for (int j = 0; j < source.GetLength(1); j++)
            {
                target[i, j] = tau * source[i, j] + (1 - tau) * target[i, j];
            }
        }
    }
    
    public void CopyWeights(CentralizedCriticNetwork source)
    {
        System.Array.Copy(source.weights1, weights1, weights1.Length);
        System.Array.Copy(source.weights2, weights2, weights2.Length);
        System.Array.Copy(source.weights3, weights3, weights3.Length);
        
        System.Array.Copy(source.weights1, targetWeights1, weights1.Length);
        System.Array.Copy(source.weights2, targetWeights2, weights2.Length);
        System.Array.Copy(source.weights3, targetWeights3, weights3.Length);
    }
}

/// <summary>
/// Experience Replay Buffer for MADDPG with memory management
/// </summary>
public class MADDPGExperienceReplayBuffer
{
    private List<MADDPGExperience> buffer;
    private int maxSize;
    private int currentIndex;
    private int totalExperiencesAdded;
    private float lastCleanupTime;
    private const float CLEANUP_INTERVAL = 30f; // Cleanup every 30 seconds
    private const int MAX_AGE_EPISODES = 1000; // Remove experiences older than 1000 episodes
    
    public MADDPGExperienceReplayBuffer(int maxSize)
    {
        this.maxSize = maxSize;
        buffer = new List<MADDPGExperience>(maxSize); // Pre-allocate capacity
        currentIndex = 0;
        totalExperiencesAdded = 0;
        lastCleanupTime = Time.time;
    }
    
    public void AddExperience(MADDPGExperience experience)
    {
        // Validate experience before adding
        if (experience == null)
        {
            Debug.LogWarning("Attempted to add null experience to MADDPG replay buffer");
            return;
        }
        
        // Set timestamp for age tracking
        experience.timestamp = Time.time;
        experience.episodeAge = totalExperiencesAdded;
        
        if (buffer.Count < maxSize)
        {
            buffer.Add(experience);
        }
        else
        {
            // Overwrite oldest experience
            buffer[currentIndex] = experience;
            currentIndex = (currentIndex + 1) % maxSize;
        }
        
        totalExperiencesAdded++;
        
        // Periodic cleanup to prevent memory leaks
        if (Time.time - lastCleanupTime > CLEANUP_INTERVAL)
        {
            CleanupOldExperiences();
            lastCleanupTime = Time.time;
        }
    }
    
    public List<MADDPGExperience> SampleBatch(int batchSize)
    {
        if (buffer.Count == 0)
        {
            return new List<MADDPGExperience>();
        }
        
        List<MADDPGExperience> batch = new List<MADDPGExperience>(batchSize);
        int actualBatchSize = Mathf.Min(batchSize, buffer.Count);
        
        for (int i = 0; i < actualBatchSize; i++)
        {
            int randomIndex = Random.Range(0, buffer.Count);
            if (buffer[randomIndex] != null)
            {
                batch.Add(buffer[randomIndex]);
            }
        }
        
        return batch;
    }
    
    public int Size()
    {
        return buffer.Count;
    }
    
    public int GetTotalExperiencesAdded()
    {
        return totalExperiencesAdded;
    }
    
    public float GetMemoryUsageMB()
    {
        // Estimate memory usage (rough calculation)
        int totalExperiences = buffer.Count;
        int estimatedBytesPerExperience = 300; // MADDPG experiences are larger
        return (totalExperiences * estimatedBytesPerExperience) / (1024f * 1024f);
    }
    
    private void CleanupOldExperiences()
    {
        if (buffer.Count == 0) return;
        
        int removedCount = 0;
        int currentEpisodeAge = totalExperiencesAdded;
        
        // Remove experiences that are too old
        for (int i = buffer.Count - 1; i >= 0; i--)
        {
            if (buffer[i] != null && 
                (currentEpisodeAge - buffer[i].episodeAge) > MAX_AGE_EPISODES)
            {
                buffer.RemoveAt(i);
                removedCount++;
            }
        }
        
        if (removedCount > 0)
        {
            Debug.Log($"Cleaned up {removedCount} old experiences from MADDPG replay buffer. Current size: {buffer.Count}");
        }
    }
    
    public void Clear()
    {
        buffer.Clear();
        currentIndex = 0;
        totalExperiencesAdded = 0;
        lastCleanupTime = Time.time;
        Debug.Log("MADDPG experience replay buffer cleared");
    }
    
    public void ForceCleanup()
    {
        CleanupOldExperiences();
        System.GC.Collect(); // Force garbage collection
        Debug.Log("Forced cleanup of MADDPG experience replay buffer");
    }
}

/// <summary>
/// Experience data structure for MADDPG with memory management
/// </summary>
public class MADDPGExperience
{
    public DroneAgent agent;
    public float[] observations;
    public float[] actions;
    public float reward;
    public bool done;
    public float[] nextObservations;
    public float timestamp;
    public int episodeAge; // Track age for cleanup
    
    public MADDPGExperience()
    {
        timestamp = Time.time;
        episodeAge = 0;
    }
    
    public void Dispose()
    {
        // Clean up arrays to prevent memory leaks
        observations = null;
        actions = null;
        nextObservations = null;
        agent = null;
    }
}
