using System;
using UnityEngine;

// Input abstraction layer.
// Reads raw keyboard input and translates it into directional intentions.
// Gameplay scripts subscribe to these events and never read UnityEngine.Input directly.
//
// Mobile migration = rewrite the Update body of THIS script only (swipe detection
// via Input.GetTouch Began/Ended + delta threshold), firing the exact same events.
// PlayerController stays untouched. That is the "one-script rewrite".
//
// ADDITIVE (v0 mobile test): public Emit* methods let an external test script
// (TouchInputTester) raise the same intentions. Keyboard reading is unchanged.
// A C# event can only be invoked from inside its declaring class, hence these
// thin forwarders. Purely additive, trivial to remove after the test.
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

    // ----- Additive public triggers (used by external input sources) -----

    public void EmitMoveLeft() { OnMoveLeft?.Invoke(); }
    public void EmitMoveRight() { OnMoveRight?.Invoke(); }
    public void EmitJump() { OnJump?.Invoke(); }
    public void EmitDrift() { OnDrift?.Invoke(); }
}