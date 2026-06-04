using System.Collections.Generic;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Sensors;
using UnityEngine;
using UnityEngine.InputSystem;

public class DroneAgent : Agent
{
	[Header("Movement Settings")]
	public float moveSpeed = 5f;
	public float turnSpeed = 120f;
	public float verticalSpeed = 3f;
	public float pitchSpeed = 90f;
	public float rollSpeed = 90f;
	
	[Header("Constraints")]
	public float maxPitchAngle = 30f;
	public float maxRollAngle = 30f;
	public float maxVerticalSpeed = 5f;

	[Header("Sensing Settings")]
	public int numRaycasts = 12;
	public float rayDistance = 10f;
	public LayerMask obstacleMask;
	
	[Header("Gap Detection")]
	public float gapDetectionRadius = 2f;
	public float minGapWidth = 3f;
	public float stuckDetectionTime = 2f;
	public float escapeForce = 8f;
	public bool enableGapAvoidance = true;

	[Header("Team Settings")]
	public int teamId = 0;
	public SwarmManager swarmManager;
	
	[Header("Algorithm Support")]
	public AlgorithmType currentAlgorithm = AlgorithmType.QMIX;



	private Rigidbody cachedRigidbody;
	
	private Vector3 lastPosition;
	private float stuckTimer = 0f;
	private bool isStuck = false;
	private Vector3 escapeDirection = Vector3.zero;
	private float lastStuckCheckTime = 0f;

	public override void Initialize()
	{
		cachedRigidbody = GetComponent<Rigidbody>();
		if (cachedRigidbody == null)
		{
			cachedRigidbody = gameObject.AddComponent<Rigidbody>();
			cachedRigidbody.useGravity = false;
			cachedRigidbody.constraints = RigidbodyConstraints.None;
		}
		
		var collider = GetComponent<Collider>();
		if (collider == null)
		{
			Debug.LogWarning($"Drone {name} has no collider! Adding one...");
			collider = gameObject.AddComponent<CapsuleCollider>();
		}
		
	}

	private void FixedUpdate()
	{
		EnforceBounds();
		ApplyBoundaryAvoidance();
		
		if (enableGapAvoidance)
		{
			CheckForStuckSituation();
			if (isStuck)
			{
				ApplyEscapeForce();
			}
		}
	}

	private void EnforceBounds()
	{
		if (swarmManager != null)
		{
			var bounds = swarmManager.GetAreaBounds();
			Vector3 pos = transform.position;
			bool outside = pos.x < bounds.min.x || pos.x > bounds.max.x || pos.z < bounds.min.z || pos.z > bounds.max.z;
			if (outside)
			{
				Vector3 center = bounds.center;
				Vector3 directionToCenter = (center - pos).normalized;
				
				cachedRigidbody.AddForce(directionToCenter * 2f, ForceMode.Force);
				
				cachedRigidbody.linearVelocity *= 0.8f;
				
				if (Vector3.Distance(pos, center) > bounds.size.magnitude)
				{
					pos.x = Mathf.Clamp(pos.x, bounds.min.x, bounds.max.x);
					pos.z = Mathf.Clamp(pos.z, bounds.min.z, bounds.max.z);
					pos.y = Mathf.Clamp(pos.y, bounds.min.y, bounds.max.y);
					transform.position = pos;
				}
				
				AddReward(-0.01f); // Reduced penalty for gentler boundary handling
				if (swarmManager != null) 
				{
					swarmManager.AddReward(-0.01f);
				}
			}
		}
	}

	public override void OnEpisodeBegin()
	{
		cachedRigidbody.linearVelocity = Vector3.zero;
		cachedRigidbody.angularVelocity = Vector3.zero;
		if (swarmManager != null)
		{
			swarmManager.ResetAgent(this);
		}
		
	}

	public override void CollectObservations(VectorSensor sensor)
	{
		sensor.AddObservation(transform.localPosition);
		sensor.AddObservation(transform.forward);
		sensor.AddObservation(cachedRigidbody.linearVelocity);
		var sensorSystem = CachedSensorSystem.Instance;
		if (sensorSystem != null)
		{
			var observations = sensorSystem.GetSensorObservations(transform.position, swarmManager);
			
			// Add cached raycast distances
			foreach (float distance in observations.raycastDistances)
			{
				sensor.AddObservation(distance);
			}
			
			List<Vector3> beacons = observations.visibleTargets;
			int maxBeacons = 5;
			for (int i = 0; i < maxBeacons; i++)
			{
				if (i < beacons.Count)
				{
					Vector3 rel = beacons[i] - transform.position;
					sensor.AddObservation(rel.normalized);
					sensor.AddObservation(Mathf.Clamp01(rel.magnitude / 50f));
				}
				else
				{
					sensor.AddObservation(Vector3.zero);
					sensor.AddObservation(0f);
				}
			}
		}
		else
		{
			for (int i = 0; i < numRaycasts; i++)
			{
				float angle = (360f / numRaycasts) * i;
				Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
				bool hit = Physics.Raycast(transform.position, dir, out RaycastHit hitInfo, rayDistance, obstacleMask);
				float normalizedDistance = hit ? hitInfo.distance / rayDistance : 1f;
				sensor.AddObservation(normalizedDistance);
			}
			
			List<Vector3> beacons = swarmManager != null ? swarmManager.GetBeaconsForAgent(this) : new List<Vector3>();
			int maxBeacons = 5;
			for (int i = 0; i < maxBeacons; i++)
			{
				if (i < beacons.Count)
				{
					Vector3 rel = beacons[i] - transform.position;
					sensor.AddObservation(rel.normalized);
					sensor.AddObservation(Mathf.Clamp01(rel.magnitude / 50f));
				}
				else
				{
					sensor.AddObservation(Vector3.zero);
					sensor.AddObservation(0f);
				}
			}
		}
	}

	public override void OnActionReceived(ActionBuffers actions)
	{
		
		switch (currentAlgorithm)
		{
			case AlgorithmType.QMIX:
				HandleQMIXActions(actions);
				break;
			case AlgorithmType.MADDPG:
				HandleMADDPGActions(actions);
				break;
			case AlgorithmType.AStar:
				HandleAStarActions(actions);
				break;
		}
		
		if (swarmManager != null)
		{
			swarmManager.AddStep();
		}
	}
	
	
	private void HandleQMIXActions(ActionBuffers actions)
	{
		int moveAction = actions.DiscreteActions.Length > 0 ? actions.DiscreteActions[0] : 0;
		int strafeAction = actions.DiscreteActions.Length > 1 ? actions.DiscreteActions[1] : 0;
		int turnAction = actions.DiscreteActions.Length > 2 ? actions.DiscreteActions[2] : 0;
		int verticalAction = actions.DiscreteActions.Length > 3 ? actions.DiscreteActions[3] : 0;
		int pitchAction = actions.DiscreteActions.Length > 4 ? actions.DiscreteActions[4] : 0;
		int rollAction = actions.DiscreteActions.Length > 5 ? actions.DiscreteActions[5] : 0;

		// 6-DOF movement
		Vector3 move = Vector3.zero;
		if (moveAction == 1) move += transform.forward;
		else if (moveAction == 2) move -= transform.forward;

		if (strafeAction == 1) move -= transform.right;
		else if (strafeAction == 2) move += transform.right;

		if (verticalAction == 1) move += Vector3.up;
		else if (verticalAction == 2) move -= Vector3.up;

		cachedRigidbody.AddForce(move.normalized * moveSpeed, ForceMode.VelocityChange);

		// 6-DOF rotation
		if (turnAction == 1) transform.Rotate(Vector3.up, -turnSpeed * Time.fixedDeltaTime);
		else if (turnAction == 2) transform.Rotate(Vector3.up, turnSpeed * Time.fixedDeltaTime);

		if (pitchAction == 1) transform.Rotate(Vector3.right, -pitchSpeed * Time.fixedDeltaTime);
		else if (pitchAction == 2) transform.Rotate(Vector3.right, pitchSpeed * Time.fixedDeltaTime);

		if (rollAction == 1) transform.Rotate(Vector3.forward, -rollSpeed * Time.fixedDeltaTime);
		else if (rollAction == 2) transform.Rotate(Vector3.forward, rollSpeed * Time.fixedDeltaTime);

		// Apply 6-DOF constraints
		Apply6DOFConstraints();

		// QMIX uses team reward - individual actions contribute to global Q-value
		// NO time penalty - exploration is more important than speed
		
		float velocity = cachedRigidbody.linearVelocity.magnitude;
		float movementReward = Mathf.Clamp(velocity * 0.0005f, 0f, 0.005f); // Reward for moving
		AddReward(movementReward);
		if (swarmManager != null)
		{
			swarmManager.AddReward(movementReward);
		}
		
		if (swarmManager != null)
		{
			var beacons = swarmManager.GetBeaconsForAgent(this);
			if (beacons.Count > 0)
			{
				// Find closest target and reward proximity
				float minDistance = float.MaxValue;
				foreach (var beacon in beacons)
				{
					float dist = Vector3.Distance(transform.position, beacon);
					if (dist < minDistance) minDistance = dist;
				}
				// STRONG proximity gradient (5x stronger than before)
				float proximityReward = 0.05f / (minDistance + 1f);
				AddReward(proximityReward);
				swarmManager.AddReward(proximityReward);
				
				// Extra bonus for getting very close (within 5 units)
				if (minDistance < 5f)
				{
					float closenessBonus = (5f - minDistance) * 0.01f;
					AddReward(closenessBonus);
					swarmManager.AddReward(closenessBonus);
				}
			}
			else
			{
				// No beacons visible - reward exploring outward from spawn
				float distanceFromSpawn = Vector3.Distance(transform.position, swarmManager.spawnCenter);
				float explorationReward = Mathf.Clamp(distanceFromSpawn * 0.001f, 0f, 0.02f);
				AddReward(explorationReward);
				swarmManager.AddReward(explorationReward);
			}
		}
		
		// Reward coordination - agents should spread out
		if (swarmManager != null)
		{
			var otherAgents = swarmManager.GetActiveAgents();
			foreach (var other in otherAgents)
			{
				if (other != this && other != null)
				{
					float distance = Vector3.Distance(transform.position, other.transform.position);
					// Reward maintaining good spacing (not too close, not too far)
					float optimalDistance = 15f;
					float spacingReward = 1f - Mathf.Abs(distance - optimalDistance) / optimalDistance;
					float reward = Mathf.Max(0f, spacingReward) * 0.0005f; // Increased 5x
					AddReward(reward);
					if (swarmManager != null) 
					{
						swarmManager.AddReward(reward);
					}
				}
			}
		}
	}
	
	private void HandleMADDPGActions(ActionBuffers actions)
	{
		// MADDPG uses continuous actions for fine-grained 6-DOF control
		// Actions are in range [-1, 1] for all 6 degrees of freedom
		// Add bounds checking to prevent IndexOutOfRangeException
		float moveAction = actions.ContinuousActions.Length > 0 ? actions.ContinuousActions[0] : 0f; // -1 to 1 (forward/back)
		float strafeAction = actions.ContinuousActions.Length > 1 ? actions.ContinuousActions[1] : 0f; // -1 to 1 (left/right)
		float turnAction = actions.ContinuousActions.Length > 2 ? actions.ContinuousActions[2] : 0f; // -1 to 1 (yaw)
		float verticalAction = actions.ContinuousActions.Length > 3 ? actions.ContinuousActions[3] : 0f; // -1 to 1 (up/down)
		float pitchAction = actions.ContinuousActions.Length > 4 ? actions.ContinuousActions[4] : 0f; // -1 to 1 (pitch)
		float rollAction = actions.ContinuousActions.Length > 5 ? actions.ContinuousActions[5] : 0f; // -1 to 1 (roll)

		// 6-DOF movement with continuous control
		Vector3 move = Vector3.zero;
		move += transform.forward * moveAction;
		move += transform.right * strafeAction;
		move += Vector3.up * verticalAction;

		cachedRigidbody.AddForce(move.normalized * moveSpeed, ForceMode.VelocityChange);

		// 6-DOF rotation with continuous control
		transform.Rotate(Vector3.up, turnAction * turnSpeed * Time.fixedDeltaTime);
		transform.Rotate(Vector3.right, pitchAction * pitchSpeed * Time.fixedDeltaTime);
		transform.Rotate(Vector3.forward, rollAction * rollSpeed * Time.fixedDeltaTime);

		// Apply 6-DOF constraints
		Apply6DOFConstraints();

		// MADDPG-specific rewards: continuous control benefits from smoother rewards
		// NO time penalty - exploration is priority
		
		float velocity = cachedRigidbody.linearVelocity.magnitude;
		float movementReward = Mathf.Clamp(velocity * 0.0005f, 0f, 0.005f);
		AddReward(movementReward);
		if (swarmManager != null)
		{
			swarmManager.AddReward(movementReward);
		}
		
		// Minimal energy penalty for very jerky movements only
		float actionMagnitude = Mathf.Sqrt(moveAction * moveAction + strafeAction * strafeAction + 
		                                  turnAction * turnAction + verticalAction * verticalAction +
		                                  pitchAction * pitchAction + rollAction * rollAction);
		if (actionMagnitude > 4f) // Only penalize extreme actions
		{
			float energyPenalty = -(actionMagnitude - 4f) * 0.00001f;
			AddReward(energyPenalty);
			if (swarmManager != null)
			{
				swarmManager.AddReward(energyPenalty);
			}
		}
		
		if (swarmManager != null)
		{
			var beacons = swarmManager.GetBeaconsForAgent(this);
			if (beacons.Count > 0)
			{
				// Find closest target
				float minDistance = float.MaxValue;
				foreach (var beacon in beacons)
				{
					float dist = Vector3.Distance(transform.position, beacon);
					if (dist < minDistance) minDistance = dist;
				}
				// STRONG proximity gradient (matched to QMIX)
				float proximityReward = 0.05f / (minDistance + 1f);
				AddReward(proximityReward);
				swarmManager.AddReward(proximityReward);
				
				// Extra bonus for getting very close
				if (minDistance < 5f)
				{
					float closenessBonus = (5f - minDistance) * 0.01f;
					AddReward(closenessBonus);
					swarmManager.AddReward(closenessBonus);
				}
			}
			else
			{
				// No beacons visible - reward exploring outward
				float distanceFromSpawn = Vector3.Distance(transform.position, swarmManager.spawnCenter);
				float explorationReward = Mathf.Clamp(distanceFromSpawn * 0.001f, 0f, 0.02f);
				AddReward(explorationReward);
				swarmManager.AddReward(explorationReward);
			}
		}
	}
	
	private void HandleAStarActions(ActionBuffers actions)
	{
		// Constrained A* actions - agent must follow path like RL algorithms
		// Get next waypoint from constrained A* planner
		var constrainedPlanner = FindFirstObjectByType<ConstrainedAStarPlanner>();
		if (constrainedPlanner != null)
		{
			Vector3 nextWaypoint = constrainedPlanner.GetNextWaypoint(this);
			Vector3 direction = (nextWaypoint - transform.position).normalized;
			
			// Move towards waypoint using same movement as RL agents
			if (Vector3.Distance(transform.position, nextWaypoint) > 1f)
			{
				cachedRigidbody.AddForce(direction * moveSpeed, ForceMode.VelocityChange);
				
				// Turn towards waypoint
				Vector3 lookDirection = direction;
				lookDirection.y = 0; // Keep level
				if (lookDirection.magnitude > 0.1f)
				{
					Quaternion targetRotation = Quaternion.LookRotation(lookDirection);
					transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * Time.fixedDeltaTime);
				}
			}
			else
			{
				// Reached waypoint, advance to next
				constrainedPlanner.AdvanceWaypoint(this);
			}
		}
		else
		{
			// Fallback to random movement if planner not found
			Vector3 randomMove = new Vector3(
				Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f)
			).normalized;
			cachedRigidbody.AddForce(randomMove * moveSpeed, ForceMode.VelocityChange);
		}
		
		// NO time penalty for A* - same as RL agents
		// Velocity reward for movement
		float velocity = cachedRigidbody.linearVelocity.magnitude;
		float movementReward = Mathf.Clamp(velocity * 0.0005f, 0f, 0.005f);
		AddReward(movementReward);
		if (swarmManager != null)
		{
			swarmManager.AddReward(movementReward);
		}
	}

	public override void Heuristic(in ActionBuffers actionsOut)
	{
		var da = actionsOut.DiscreteActions;
		var ca = actionsOut.ContinuousActions;
		
		// Initialize all actions to 0
		for (int i = 0; i < da.Length; i++) da[i] = 0;
		for (int i = 0; i < ca.Length; i++) ca[i] = 0f;
		
		var kb = Keyboard.current;
		if (kb == null) return;
		
		// 6-DOF discrete controls with bounds checking
		if (da.Length > 0)
		{
			if (kb.wKey.isPressed) da[0] = 1; // Forward
			else if (kb.sKey.isPressed) da[0] = 2; // Backward
		}
		
		if (da.Length > 1)
		{
			if (kb.aKey.isPressed) da[1] = 1; // Left
			else if (kb.dKey.isPressed) da[1] = 2; // Right
		}
		
		if (da.Length > 2)
		{
			if (kb.qKey.isPressed) da[2] = 1; // Turn left
			else if (kb.eKey.isPressed) da[2] = 2; // Turn right
		}
		
		if (da.Length > 3)
		{
			if (kb.spaceKey.isPressed) da[3] = 1; // Up
			else if (kb.leftShiftKey.isPressed) da[3] = 2; // Down
		}
		
		if (da.Length > 4)
		{
			if (kb.upArrowKey.isPressed) da[4] = 1; // Pitch up
			else if (kb.downArrowKey.isPressed) da[4] = 2; // Pitch down
		}
		
		if (da.Length > 5)
		{
			if (kb.leftArrowKey.isPressed) da[5] = 1; // Roll left
			else if (kb.rightArrowKey.isPressed) da[5] = 2; // Roll right
		}
		
		// 6-DOF continuous controls (for MADDPG) with bounds checking
		if (ca.Length > 0)
		{
			if (kb.wKey.isPressed) ca[0] = 1f; // Forward
			else if (kb.sKey.isPressed) ca[0] = -1f; // Backward
		}
		
		if (ca.Length > 1)
		{
			if (kb.aKey.isPressed) ca[1] = -1f; // Left
			else if (kb.dKey.isPressed) ca[1] = 1f; // Right
		}
		
		if (ca.Length > 2)
		{
			if (kb.qKey.isPressed) ca[2] = -1f; // Turn left
			else if (kb.eKey.isPressed) ca[2] = 1f; // Turn right
		}
		
		if (ca.Length > 3)
		{
			if (kb.spaceKey.isPressed) ca[3] = 1f; // Up
			else if (kb.leftShiftKey.isPressed) ca[3] = -1f; // Down
		}
		
		if (ca.Length > 4)
		{
			if (kb.upArrowKey.isPressed) ca[4] = 1f; // Pitch up
			else if (kb.downArrowKey.isPressed) ca[4] = -1f; // Pitch down
		}
		
		if (ca.Length > 5)
		{
			if (kb.leftArrowKey.isPressed) ca[5] = -1f; // Roll left
			else if (kb.rightArrowKey.isPressed) ca[5] = 1f; // Roll right
		}
	}
	
	/// <summary>
	/// Apply 6-DOF movement constraints to prevent unrealistic behavior
	/// </summary>
	private void Apply6DOFConstraints()
	{
		// Limit pitch angle
		Vector3 eulerAngles = transform.eulerAngles;
		if (eulerAngles.x > 180f) eulerAngles.x -= 360f;
		eulerAngles.x = Mathf.Clamp(eulerAngles.x, -maxPitchAngle, maxPitchAngle);
		
		// Limit roll angle
		if (eulerAngles.z > 180f) eulerAngles.z -= 360f;
		eulerAngles.z = Mathf.Clamp(eulerAngles.z, -maxRollAngle, maxRollAngle);
		
		transform.eulerAngles = eulerAngles;
		
		// Limit vertical speed
		Vector3 velocity = cachedRigidbody.linearVelocity;
		velocity.y = Mathf.Clamp(velocity.y, -maxVerticalSpeed, maxVerticalSpeed);
		cachedRigidbody.linearVelocity = velocity;
	}

	private void OnCollisionEnter(Collision collision)
	{
		if (((1 << collision.gameObject.layer) & obstacleMask) != 0)
		{
			// MINIMAL collision penalty - exploration is more important
			AddReward(-0.05f); // Very small penalty to not discourage exploration
			// Also update SwarmManager total reward
			if (swarmManager != null)
			{
				swarmManager.AddReward(-0.05f);
			}
		}
	}

	private void OnTriggerEnter(Collider other)
	{
		var target = other.GetComponent<Target>();
		if (target != null && !target.isFound)
		{
			// Debug.Log($"Drone {name} found target {target.name} at {target.transform.position}");
			
			// Give individual reward to the drone that found the target
			// INCREASED to provide strong positive reinforcement
			AddReward(100f); // Large reward for finding target (10x increase from 10f)
			
			// Also update SwarmManager total reward
			if (swarmManager != null)
			{
				swarmManager.AddReward(100f);
			}
			
			// This prevents double counting while still giving individual rewards
		}
		else if (target != null && target.isFound)
		{
			// Debug.Log($"Drone {name} touched already found target {target.name}");
		}
	}
	
	// Boundary avoidance methods
	private void ApplyBoundaryAvoidance()
	{
		if (swarmManager != null)
		{
			Vector3 avoidanceForce = swarmManager.GetBoundaryAvoidanceForce(transform.position);
			if (avoidanceForce != Vector3.zero)
			{
				// Check if we're in a potentially dangerous narrow gap near boundary
				if (IsInDangerousBoundaryGap())
				{
					// Apply stronger avoidance force for narrow gaps
					cachedRigidbody.AddForce(avoidanceForce * 1.5f, ForceMode.Force);
					
					// Add vertical component to help escape narrow horizontal gaps
					cachedRigidbody.AddForce(Vector3.up * 2f, ForceMode.Force);
					
					AddReward(-0.01f); // Higher penalty for dangerous boundary gaps
					if (swarmManager != null)
					{
						swarmManager.AddReward(-0.01f);
					}
				}
				else
				{
					// Normal boundary avoidance
					cachedRigidbody.AddForce(avoidanceForce, ForceMode.Force);
					
					AddReward(-0.005f);
					if (swarmManager != null)
					{
						swarmManager.AddReward(-0.005f);
					}
				}
			}
		}
	}
	
	private bool IsInDangerousBoundaryGap()
	{
		Vector3 agentPos = transform.position;
		
		// Check if we're close to a boundary
		if (swarmManager != null)
		{
			var bounds = swarmManager.GetAreaBounds();
			float distanceToLeft = agentPos.x - bounds.min.x;
			float distanceToRight = bounds.max.x - agentPos.x;
			float distanceToFront = agentPos.z - bounds.min.z;
			float distanceToBack = bounds.max.z - agentPos.z;
			
			float minDistanceToBoundary = Mathf.Min(distanceToLeft, distanceToRight, distanceToFront, distanceToBack);
			
			// If we're close to boundary, check for narrow gaps
			if (minDistanceToBoundary < 2f)
			{
				// Check for obstacles on both sides perpendicular to the boundary
				Vector3 boundaryDirection = GetBoundaryDirection(agentPos, bounds);
				Vector3 perpendicular = Vector3.Cross(boundaryDirection, Vector3.up).normalized;
				
				RaycastHit hit1, hit2;
				bool hitLeft = Physics.Raycast(agentPos, perpendicular, out hit1, 3f, obstacleMask);
				bool hitRight = Physics.Raycast(agentPos, -perpendicular, out hit2, 3f, obstacleMask);
				
				// If we have obstacles on both sides and we're close to boundary, it's a dangerous gap
				if (hitLeft && hitRight)
				{
					float gapWidth = hit1.distance + hit2.distance;
					return gapWidth < 4f; // Narrow gap threshold
				}
			}
		}
		
		return false;
	}
	
	private Vector3 GetBoundaryDirection(Vector3 position, Bounds bounds)
	{
		// Determine which boundary is closest
		float distanceToLeft = position.x - bounds.min.x;
		float distanceToRight = bounds.max.x - position.x;
		float distanceToFront = position.z - bounds.min.z;
		float distanceToBack = bounds.max.z - position.z;
		
		float minDistance = Mathf.Min(distanceToLeft, distanceToRight, distanceToFront, distanceToBack);
		
		if (minDistance == distanceToLeft) return Vector3.left;
		if (minDistance == distanceToRight) return Vector3.right;
		if (minDistance == distanceToFront) return Vector3.forward;
		return Vector3.back;
	}
	
	// Gap detection and stuck prevention methods
	private void CheckForStuckSituation()
	{
		// Only check periodically to avoid performance issues
		if (Time.time - lastStuckCheckTime < 0.1f) return;
		lastStuckCheckTime = Time.time;
		
		Vector3 currentPos = transform.position;
		float distanceMoved = Vector3.Distance(currentPos, lastPosition);
		
		// Check if agent is moving very slowly (potentially stuck)
		if (distanceMoved < 0.1f)
		{
			stuckTimer += Time.fixedDeltaTime;
			
			if (stuckTimer > stuckDetectionTime && !isStuck)
			{
				// Agent is stuck - analyze the situation
				AnalyzeStuckSituation();
			}
		}
		else
		{
			// Agent is moving normally
			stuckTimer = 0f;
			isStuck = false;
			escapeDirection = Vector3.zero;
		}
		
		lastPosition = currentPos;
	}
	
	private void AnalyzeStuckSituation()
	{
		Vector3 agentPos = transform.position;
		isStuck = true;
		
		// Detect narrow gaps using raycast analysis
		Vector3 bestEscapeDirection = FindBestEscapeDirection();
		
		if (bestEscapeDirection != Vector3.zero)
		{
			escapeDirection = bestEscapeDirection;
			// Debug.Log($"Drone {name} detected stuck situation, escape direction: {escapeDirection}");
		}
		else
		{
			escapeDirection = Vector3.up + Random.insideUnitSphere * 0.5f;
			escapeDirection.Normalize();
			// Debug.Log($"Drone {name} using fallback escape direction: {escapeDirection}");
		}
	}
	
	private Vector3 FindBestEscapeDirection()
	{
		Vector3 agentPos = transform.position;
		Vector3 bestDirection = Vector3.zero;
		float bestScore = float.MinValue;
		
		// Test multiple directions to find the best escape route
		int numDirections = 16; // More directions for better analysis
		for (int i = 0; i < numDirections; i++)
		{
			float angle = (360f / numDirections) * i;
			Vector3 direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
			
			float score = EvaluateEscapeDirection(direction);
			if (score > bestScore)
			{
				bestScore = score;
				bestDirection = direction;
			}
		}
		
		// Also test vertical escape (up/down)
		float upScore = EvaluateEscapeDirection(Vector3.up);
		float downScore = EvaluateEscapeDirection(Vector3.down);
		
		if (upScore > bestScore)
		{
			bestScore = upScore;
			bestDirection = Vector3.up;
		}
		else if (downScore > bestScore)
		{
			bestScore = downScore;
			bestDirection = Vector3.down;
		}
		
		return bestDirection;
	}
	
	private float EvaluateEscapeDirection(Vector3 direction)
	{
		Vector3 agentPos = transform.position;
		float score = 0f;
		
		// Check how far we can move in this direction before hitting obstacles
		RaycastHit hit;
		if (Physics.Raycast(agentPos, direction, out hit, gapDetectionRadius * 2f, obstacleMask))
		{
			// Hit an obstacle - score based on distance
			score = hit.distance;
		}
		else
		{
			// No obstacle in this direction - high score
			score = gapDetectionRadius * 2f;
		}
		
		// Bonus for directions that lead away from boundaries
		if (swarmManager != null)
		{
			var bounds = swarmManager.GetAreaBounds();
			Vector3 futurePos = agentPos + direction * gapDetectionRadius;
			
			// Check if this direction moves away from boundaries
			float distanceToCenter = Vector3.Distance(futurePos, bounds.center);
			float currentDistanceToCenter = Vector3.Distance(agentPos, bounds.center);
			
			if (distanceToCenter > currentDistanceToCenter)
			{
				score += 2f; // Bonus for moving away from boundaries
			}
			
			// Extra bonus for vertical escape when near boundaries (helps escape narrow horizontal gaps)
			if (direction.y != 0 && IsNearBoundary(agentPos, bounds))
			{
				score += 3f; // Strong bonus for vertical escape near boundaries
			}
		}
		
		// Penalty for directions that lead to narrow gaps
		if (IsDirectionLeadingToNarrowGap(direction))
		{
			score *= 0.3f; // Reduce score for narrow gap directions
		}
		
		return score;
	}
	
	private bool IsDirectionLeadingToNarrowGap(Vector3 direction)
	{
		Vector3 agentPos = transform.position;
		
		// Check for narrow passages by casting rays perpendicular to the direction
		Vector3 perpendicular1 = Vector3.Cross(direction, Vector3.up).normalized;
		Vector3 perpendicular2 = Vector3.Cross(direction, Vector3.right).normalized;
		
		// Check both perpendicular directions for obstacles
		RaycastHit hit1, hit2;
		bool hitLeft = Physics.Raycast(agentPos, perpendicular1, out hit1, minGapWidth, obstacleMask);
		bool hitRight = Physics.Raycast(agentPos, -perpendicular1, out hit2, minGapWidth, obstacleMask);
		
		// If we hit obstacles on both sides, it's a narrow gap
		if (hitLeft && hitRight)
		{
			float gapWidth = hit1.distance + hit2.distance;
			return gapWidth < minGapWidth;
		}
		
		return false;
	}
	
	private bool IsNearBoundary(Vector3 position, Bounds bounds)
	{
		float distanceToLeft = position.x - bounds.min.x;
		float distanceToRight = bounds.max.x - position.x;
		float distanceToFront = position.z - bounds.min.z;
		float distanceToBack = bounds.max.z - position.z;
		
		float minDistance = Mathf.Min(distanceToLeft, distanceToRight, distanceToFront, distanceToBack);
		return minDistance < 3f; // Near boundary threshold
	}
	
	private void ApplyEscapeForce()
	{
		if (escapeDirection != Vector3.zero)
		{
			// Apply escape force
			cachedRigidbody.AddForce(escapeDirection * escapeForce, ForceMode.Force);
			
			// Add small random component to help break out of local minima
			Vector3 randomComponent = Random.insideUnitSphere * 0.5f;
			cachedRigidbody.AddForce(randomComponent, ForceMode.Force);
			
			// Penalty for being stuck (encourages learning to avoid these situations)
			AddReward(-0.01f);
			if (swarmManager != null)
			{
				swarmManager.AddReward(-0.01f);
			}
		}
	}
	
	// Helper methods for algorithm support
	public void SetAlgorithm(AlgorithmType algorithm)
	{
		currentAlgorithm = algorithm;
	}
	
	public float GetSensorRange()
	{
		return rayDistance;
	}
	
	public void OnEpisodeEnd()
	{
		// Handle episode end for different algorithms
		switch (currentAlgorithm)
		{
			case AlgorithmType.QMIX:
				// QMIX-specific episode end handling
				break;
			case AlgorithmType.MADDPG:
				// MADDPG-specific episode end handling
				break;
			case AlgorithmType.AStar:
				// A* episode end handling
				break;
		}
	}
}


