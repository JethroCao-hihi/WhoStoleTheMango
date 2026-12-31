using UnityEngine;
using ThiefPlayer;

/// <summary>
/// Convenient alias / entry point for the player thief controller.
/// </summary>
public class thief : MonoBehaviour
{
    private ThiefPlayerController controller;

    private void Awake()
    {
        controller = GetComponent<ThiefPlayerController>();
        if (controller == null)
            controller = gameObject.AddComponent<ThiefPlayerController>();
    }
}
