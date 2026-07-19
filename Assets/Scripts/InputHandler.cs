using System;
using UnityEngine;

// Input abstraction layer.
// Reads raw keyboard input and translates it into directional intentions.
// Gameplay scripts subscribe to these events and never read UnityEngine.Input directly.
//
// Mobile migration = rewrite the Update body of THIS script only (swipe detection
// via Input.GetTouch Began/Ended + delta threshold), firing the exact same events.
// PlayerController stays untouched. That is the "one-script rewrite".
public class InputHandler : MonoBehaviour
{
    public event Action OnMoveLeft;
    public event Action OnMoveRight;
    public event Action OnJump;
    public event Action OnDrift;

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
            OnMoveLeft?.Invoke();

        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
            OnMoveRight?.Invoke();

        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
            OnJump?.Invoke();

        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
            OnDrift?.Invoke();
    }
}