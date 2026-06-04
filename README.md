# Cooperative Multi-Agent Reinforcement Learning

> **IMPORTANT**: This project requires **TWO applications running simultaneously** - Unity AND PowerShell. Read the entire README before starting.

A Unity simulation framework for comparing multi-agent reinforcement learning algorithms in drone swarm scenarios. Implements QMIX, MADDPG, and A* algorithms with automated experimental design.

## Overview

This project trains AI drones to work together as a team using three different approaches:
- **QMIX** - Cooperative learning with value function factorization
- **MADDPG** - Multi-agent actor-critic with centralized training
- **A*** - Centralized pathfinding baseline for comparison

The AI learns by navigating through environments with obstacles and simulated communication challenges.

## What This Does

This project compares three different approaches to coordinating drone swarms:

- **QMIX**: Cooperative learning with value function factorisation
- **MADDPG**: Multi-agent actor-critic with centralised training
- **A***: Centralised pathfinding baseline

The system runs experiments across different conditions:
- **Algorithms**: QMIX, MADDPG, A*
- **Communication**: 0%, 25%, 50% packet loss

## Prerequisites

**Required Software:**
- Unity 2022.3 LTS - [Download Unity Hub](https://unity.com/download)
- PowerShell 5.1+ (included with Windows 10/11)

**System Requirements:**
- Windows 10/11 (64-bit)
- 8GB RAM minimum (16GB recommended)
- 5GB free disk space
- Graphics card supporting DirectX 11

**Pre-Installation Checklist:**
- [ ] Unity Hub installed and working
- [ ] At least 5GB free disk space
- [ ] 8GB+ RAM available

## Quick Start (5 Minutes)

### Step 1: Extract and Open Project
1. Extract the zip file to a simple location (e.g., `C:\Projects\`)
2. Open Unity Hub → "Open" → Navigate to project folder → "Open"
3. Wait for Unity to load (2-5 minutes)
4. **IMPORTANT**: Open the Main scene: `Assets` → `Scenes` → `Main.unity`

**Verification**: You should see a 3D scene with drones and obstacles

### Step 2: Run Training
**CRITICAL**: Both Unity AND PowerShell must run simultaneously.

**Part A - Start Unity Simulation:**
1. **Make sure the Main scene is open** (see Step 1)
2. In Unity, click the Play button 
3. Look for "Connected to Unity" in Unity Console
4. Keep Unity running

**Part B - Start Training:**
1. Open PowerShell and navigate to project folder:
   ```powershell
   cd "C:\path\to\Cooperative Multi-Agent Reinforcement Learning"
   ```
2. Activate the pre-installed environment:
   ```powershell
   .\venv310\Scripts\Activate.ps1
   ```
3. Run the factorial experiment:
   ```powershell
   .\scripts\run_experiment.ps1 -Config "config/drone.yaml"
   ```
   This runs all algorithms (QMIX, MADDPG, A*) across all conditions automatically.

### Step 3: Monitor Progress
- PowerShell: Shows training progress and metrics
- Unity: Shows 3D drone simulation
- Both must remain open until training completes

**Success indicators:**
- PowerShell shows "Connected to Unity"
- Unity shows moving drones
- PowerShell shows increasing reward values

## Running Experiments

**Main Command (Runs All Algorithms):**
```powershell
.\scripts\run_experiment.ps1 -Config "config/drone.yaml"
```
This automatically runs the complete factorial experiment with all three algorithms (QMIX, MADDPG, A*) across all communication and environment conditions.

**Analysis:**
```powershell
.\scripts\analyze_results.ps1
```

## Troubleshooting

### If Environment is Missing or Corrupted

**Recreate Python Environment:**
1. Open PowerShell as Administrator
2. Navigate to project folder:
   ```powershell
   cd "C:\path\to\Cooperative Multi-Agent Reinforcement Learning"
   ```
3. Remove old environment (if exists):
   ```powershell
   Remove-Item -Recurse -Force venv310
   ```
4. Create new virtual environment:
   ```powershell
   py -3.10 -m venv venv310
   ```
   (If this fails, try `python -m venv venv310`)
5. Activate environment:
   ```powershell
   .\venv310\Scripts\Activate.ps1
   ```
6. Install ML-Agents:
   ```powershell
   pip install mlagents
   ```
7. Test installation:
   ```powershell
   mlagents-learn --help
   ```

**Install Python (if missing):**
1. Download from [python.org](https://www.python.org/downloads/)
2. Check "Add Python to PATH" during installation
3. Test: `python --version` in Command Prompt

### Common Issues

**"ML-Agents not found" error:**
- Ensure you're in the project folder
- Activate environment: `.\venv310\Scripts\Activate.ps1`
- You should see `(venv310)` in your command prompt
- If environment is missing, follow "Recreate Python Environment" above

**Unity connection issues:**
- **Make sure the Main scene is open**: `Assets` → `Scenes` → `Main.unity`
- Unity must be running with Play button pressed
- Check Unity Console (Window → General → Console) for errors
- Look for "Connected to Unity" message in PowerShell
- Restart both Unity and PowerShell if needed

**"Execution Policy" error:**
- Open PowerShell as Administrator
- Run: `Set-ExecutionPolicy -ExecutionPolicy RemoteSigned -Scope CurrentUser`
- Type `Y` and press Enter

**Training stops unexpectedly:**
- Check Unity Console for error messages
- Ensure both Unity and PowerShell are still running
- Restart both applications and try again

**Out of memory errors:**
- Close other applications to free RAM
- Use headless mode: `.\scripts\run_experiment.ps1 -Config "config/drone.yaml" -NoGraphics`

**File not found errors:**
- Verify you're in the correct project folder
- Use a simple path like `C:\Projects\`
- Check for spaces or special characters in the path

### Diagnostic Checklist
- [ ] Unity Hub installed and project opened?
- [ ] **Main scene open?** (`Assets` → `Scenes` → `Main.unity`)
- [ ] Both Unity (with Play pressed) AND PowerShell running?
- [ ] In the correct project folder in PowerShell?
- [ ] Virtual environment activated? (See `(venv310)` in command line?)
- [ ] ML-Agents working? (`mlagents-learn --help`)

## Experimental Design

The system runs a 3×3×2 factorial experiment:
- **Algorithms**: QMIX, MADDPG, A*
- **Communication**: 0%, 25%, 50% packet loss
- **Environments**: Static and dynamic obstacles

### Performance Metrics
- Success rate, total reward, episode duration
- Learning stability and communication efficiency
- Automated validation (success > 30%, timeout < 70%)

## Configuration

### Environment Settings
- Episode timeout: 180 seconds
- 4 drones per swarm
- 10m spawn radius, 1-8m flight altitude
- 12-raycast obstacle detection

### Algorithm Parameters
- **QMIX**: 2-layer MLP (128→64→32→1), ε-greedy exploration
- **MADDPG**: Centralised critic, decentralised execution
- **A***: Global pathfinding with dynamic replanning

## Results

Results are saved to `results/experiment_YYYYMMDD_HHMMSS/` with:
- `results.csv`: Episode metrics
- `config.json`: Experimental configuration
- `logs/`: Training logs
- `models/`: Trained checkpoints

The analysis script provides performance metrics, comparative analysis, and validation reports.

## License

This project is licensed under the MIT License.

## Quick Reference

**Process Flow:**
1. Extract ZIP → Open Unity + Press Play → Run training command → Wait for completion

**Essential Commands:**
```powershell
# Activate pre-installed environment
.\venv310\Scripts\Activate.ps1

# Training (run with Unity playing)
.\scripts\run_experiment.ps1 -Config "config/drone.yaml"

# Analysis
.\scripts\analyze_results.ps1
```

**Timeline:**
- Setup: 5 minutes (extract + open Unity)
- Full factorial experiment: 6-8 hours (runs all algorithms automatically)

**Results:**
- Saved to `results/experiment_YYYYMMDD_HHMMSS/`
- Analyze with: `.\scripts\analyze_results.ps1`

## Support

For questions or issues:
- Review the troubleshooting section above
- Check the Unity console for error messages
- Ensure all prerequisites are properly installed
- Make sure both Unity and PowerShell are running simultaneously

---
