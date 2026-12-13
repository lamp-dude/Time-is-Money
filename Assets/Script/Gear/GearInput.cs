using UnityEngine.InputSystem;
using UnityEngine;
using System;

public class GearInput : MonoBehaviour
{
    [SerializeField] public float acceleration = 100f;
    [SerializeField] public float deceleration = 100f;
    [SerializeField] public float maxSpeed = 360f;

    public float angularVelocity = 0f;

    void FixedUpdate()
    {
        if (PuzzleManager.Phil == null || PuzzleManager.Phil.submitted || Keyboard.current == null)
        {
            angularVelocity = 0;
            return;
        }
        if (Keyboard.current.eKey.isPressed)
        {
            angularVelocity += acceleration * Time.deltaTime;
        }
        else if (Keyboard.current.qKey.isPressed)
        {
            angularVelocity -= acceleration * Time.deltaTime;
        }
        else if (Math.Abs(angularVelocity) > 1)
        {
            angularVelocity = Mathf.MoveTowards(angularVelocity, 0, deceleration * Time.deltaTime);
        }
        else if (Math.Abs(angularVelocity) <= 1 && angularVelocity != 0)
        {
            angularVelocity = 0;
        }

        angularVelocity = Mathf.Clamp(angularVelocity, -maxSpeed, maxSpeed);
        transform.Rotate(0f, angularVelocity * Time.deltaTime, 0f);

    }
}
