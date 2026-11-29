using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class GilliStrike : MonoBehaviour
{
    [Header("Strike Forces")]
    [Tooltip("Forward push strength when struck.")]
    public float strikeForce = 18f;

    [Tooltip("Upward pop strength when struck.")]
    public float upwardLift = 7f;

    [Header("Safety Floor (Optional)")]
    [Tooltip("Stops Gilli from falling infinitely into negative Y during early testing.")]
    public bool clampBelowFloor = true;
    public float minAllowedY = 0.25f;

    private Rigidbody rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        // Ensure standard dynamic physics and continuous collision detection
        rb.isKinematic = false;
        rb.useGravity = true;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.constraints = RigidbodyConstraints.None;
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            Strike();
        }
    }

    private void FixedUpdate()
    {
        if (clampBelowFloor && transform.position.y < minAllowedY)
        {
            Vector3 pos = transform.position;
            pos.y = minAllowedY;
            transform.position = pos;

            Vector3 vel = rb.linearVelocity;
            if (vel.y < 0f)
            {
                vel.y = 0f;
                rb.linearVelocity = vel;
            }
        }
    }

    public void Strike()
    {
        if (rb == null) return;

        // Flatten forward direction to XZ so pitch tilt never pushes Gilli straight down
        Vector3 flatForward = new Vector3(transform.forward.x, 0f, transform.forward.z);
        if (flatForward.sqrMagnitude < 0.001f)
        {
            flatForward = Vector3.forward;
        }
        flatForward.Normalize();

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        Vector3 impulse = (flatForward * strikeForce) + (Vector3.up * upwardLift);
        rb.AddForce(impulse, ForceMode.Impulse);

        Debug.Log("Gilli struck! Impulse: " + impulse);
    }
}