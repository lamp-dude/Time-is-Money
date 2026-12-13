using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class MovableGear : MonoBehaviour
{
    [SerializeField] private int moveSpeed;
    [SerializeField] private float horizontalRange;
    [SerializeField] private float verticalRange;
    [SerializeField] private bool blockOnMesh = false;

    private Dictionary<Gear, int> touchingGears = new();
    private Dictionary<Gear, float> contactDistances = new();

    private Vector3 origin;

    void Start()
    {
        origin = transform.position;
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        Vector3 direction = Vector3.zero;

        if (Math.Abs(transform.position.x - origin.x) < 0.2f)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed)
                direction.z += 1;

            if (kb.sKey.isPressed || kb.downArrowKey.isPressed)
                direction.z -= 1;
        }

        if (Math.Abs(transform.position.z - origin.z) < 0.2f)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)
                direction.x -= 1;

            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed)
                direction.x += 1;
        }

        Vector3 loc = transform.position
            + direction.normalized * moveSpeed * Time.deltaTime;

        loc.x = Math.Clamp(loc.x, -horizontalRange, horizontalRange);
        loc.z = Math.Clamp(loc.z, -verticalRange, verticalRange);

        if (blockOnMesh)
        {
            foreach (Gear gear in touchingGears.Keys)
            {
                if (gear == null) continue;

                float currentDistance = Vector3.Distance(
                    transform.position, gear.transform.position);

                float nextDistance = Vector3.Distance(
                    loc, gear.transform.position);

                if (nextDistance < currentDistance &&
                    nextDistance < contactDistances[gear] - 0.05f)
                    return;
            }
        }

        transform.position = loc;
    }

    void OnTriggerEnter(Collider other)
    {
        Gear gear = other.GetComponentInParent<Gear>();

        if (gear == null) return;

        if (!touchingGears.ContainsKey(gear))
        {
            touchingGears[gear] = 0;

            contactDistances[gear] = Vector3.Distance(
                transform.position, gear.transform.position);
        }

        touchingGears[gear]++;
        gear.enabled = true;
    }

    void OnTriggerExit(Collider other)
    {
        Gear gear = other.GetComponentInParent<Gear>();

        if (gear == null || !touchingGears.ContainsKey(gear))
            return;

        touchingGears[gear]--;

        if (touchingGears[gear] <= 0)
        {
            gear.enabled = false;
            touchingGears.Remove(gear);
            contactDistances.Remove(gear);
        }
    }
}