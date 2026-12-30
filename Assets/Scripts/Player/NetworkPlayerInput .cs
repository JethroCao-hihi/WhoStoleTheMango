using Fusion;
using UnityEngine;

/// <summary>
/// Shared network input for Thief and Orchard Owner.
/// Role-specific actions are validated by State Authority.
/// </summary>
public enum PlayerInputButton
{
    Interact = 0,       // E: interact, carry or bind depending on role/state
    Harvest = 1,        // F: Thief harvest
    Sprint = 2,         // Shift: hold to sprint
    Jump = 3,           // Space: Thief long jump
    Crouch = 4,         // Ctrl: Thief crouch
    DropMango = 5,      // Q: Thief drops mango
    Rescue = 6,         // R: hold to rescue a captured teammate
    DebugGiveMango = 7, // G: Editor-only testing

    GardenTrap = 8,     // 1: Owner trap
    GardenDog = 9,      // 2: Owner dog
    GardenSlipper = 10, // 3: Owner slipper
    GardenDogPing = 11  // Middle Mouse: Ping location for dog to inspect
}

public struct NetworkPlayerInput : INetworkInput
{
    public Vector2 Move;
    public NetworkButtons Buttons;
    public float CameraYaw;
    public Vector3 DogPingPosition;
}