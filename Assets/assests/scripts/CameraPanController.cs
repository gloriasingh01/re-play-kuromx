using UnityEngine;

public class CameraPanController : MonoBehaviour
{
    public float lookSensitivity = 0.35f;
    public float minPitch = -75f;
    public float maxPitch = 80f;

    private Vector3 lockedPosition;
    private float lockedRoll;
    private Vector3 lastMousePos;
    private bool isLooking = false;
    private bool initialized = false;
    private float yaw;
    private float pitch;

    void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        lockedPosition = transform.position;
        Vector3 angles = transform.eulerAngles;
        yaw = angles.y;
        pitch = NormalizeAngle(angles.x);
        lockedRoll = NormalizeAngle(angles.z);
    }

    void Start()
    {
        EnsureInitialized();
    }

    void Update()
    {
        EnsureInitialized();

        if (Input.GetMouseButtonDown(0))
        {
            isLooking = true;
            lastMousePos = Input.mousePosition;
        }
        else if (Input.GetMouseButtonUp(0))
        {
            isLooking = false;
        }

        if (isLooking && Input.GetMouseButton(0))
        {
            Vector3 currentMousePos = Input.mousePosition;
            Vector3 delta = currentMousePos - lastMousePos;
            lastMousePos = currentMousePos;

            yaw += delta.x * lookSensitivity;
            pitch -= delta.y * lookSensitivity;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }
    }

    void LateUpdate()
    {
        EnsureInitialized();
        transform.position = lockedPosition;
        transform.rotation = Quaternion.Euler(pitch, yaw, lockedRoll);
    }

    private float NormalizeAngle(float angle)
    {
        if (angle > 180f) angle -= 360f;
        return angle;
    }
}