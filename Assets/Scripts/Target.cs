using UnityEngine;

public class Target : MonoBehaviour
{
    [Header("Target Settings")]
    // No respawn settings needed - city rebuilds when all targets found
    
    [Header("Visual Feedback")]
    public Color foundColor = Color.green;
    public Color normalColor = Color.red;
    
    public bool isFound { get; private set; }
    
    public void MarkAsFound()
    {
        isFound = true;
    }
    private Vector3 originalPosition;
    private Material originalMaterial;
    private MeshRenderer meshRenderer;
    private CityBuilder cityBuilder;
    
    void Start()
    {
        meshRenderer = GetComponent<MeshRenderer>();
        originalPosition = transform.position;
        if (meshRenderer != null)
        {
            originalMaterial = meshRenderer.material;
            meshRenderer.material.color = normalColor;
        }
        
        // Find CityBuilder for respawn positioning
        cityBuilder = FindFirstObjectByType<CityBuilder>();
    }
    
    void OnTriggerEnter(Collider other)
    {
        if (isFound) return; // Already found
        
        // Check if the collider belongs to a drone
        var droneAgent = other.GetComponent<DroneAgent>();
        if (droneAgent == null) return; // Not a drone, ignore
        
        Debug.Log($"Target {name} detected drone {droneAgent.name} at position {transform.position}");
        
        // Mark as found immediately
        isFound = true;
        
        // Visual feedback
        if (meshRenderer != null)
        {
            meshRenderer.material.color = foundColor;
        }
        
        // Immediately notify SwarmManager - this is the primary detection method
        var swarmManager = FindFirstObjectByType<SwarmManager>();
        if (swarmManager != null)
        {
            // Notify both for team rewards and progress tracking
            swarmManager.NotifyTargetFound(this, droneAgent);
            swarmManager.OnTargetFound(this);
        }
        else
        {
            Debug.LogError("SwarmManager not found! Cannot notify target found.");
        }
    }
    
    public void ResetToOriginal()
    {
        isFound = false;
        transform.position = originalPosition;
        if (meshRenderer != null)
        {
            meshRenderer.material.color = normalColor;
        }
    }
}
