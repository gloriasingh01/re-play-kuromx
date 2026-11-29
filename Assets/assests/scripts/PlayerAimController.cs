using UnityEngine;

public class PlayerAimController : MonoBehaviour
{
    [Header("Optional Keyboard Fine-Tune")]
    public bool allowKeyboardNudge = true;
    public float nudgeSpeed = 45f;
    public float maxYawAngle = 75f;

    private float currentYaw = 0f;
    private Quaternion initialLocalRotation;

    void Start()
    {
        initialLocalRotation = transform.localRotation;
        currentYaw = NormalizeAngle(transform.localEulerAngles.y);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.R))
        {
            currentYaw = 0f;
            transform.localRotation = initialLocalRotation;
            return;
        }

        // Sync yaw if GilliLauncher rotates PlayerPivot during Right-Click aiming
        if (Input.GetMouseButton(1))
        {
            currentYaw = NormalizeAngle(transform.localEulerAngles.y);
            return;
        }

        // Optional A/D or Left/Right fine-tune when not holding Right-Click
        if (allowKeyboardNudge)
        {
            float turn = Input.GetAxis("Horizontal");
            if (Mathf.Abs(turn) > 0.01f)
            {
                currentYaw = Mathf.Clamp(
                    currentYaw + turn * nudgeSpeed * Time.deltaTime,
                    -maxYawAngle,
                    maxYawAngle
                );
                transform.localRotation = initialLocalRotation * Quaternion.Euler(0f, currentYaw, 0f);
            }
        }
    }

    private float NormalizeAngle(float angle)
    {
        if (angle > 180f) angle -= 360f;
        return angle;
    }
}