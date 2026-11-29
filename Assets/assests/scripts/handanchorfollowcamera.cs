using UnityEngine;

public class HandAnchorFollowCamera : MonoBehaviour
{
    [Header("Hand Position Offset Relative to Camera")]
    public Vector3 handLocalOffset = new Vector3(0.35f, -0.32f, 0.65f);
    public float followSmoothness = 22f;

    [Header("Danda Swing Reaction (Right-Click Aim & Hit)")]
    public float windUpBackAngle = -35f;
    public float followThroughAngle = 45f;
    public float swingRecoverSpeed = 10f;

    private Camera targetCamera;
    private bool offsetCaptured = false;
    private float currentSwingPitch = 0f;
    private float targetSwingPitch = 0f;
    private float swingTimer = 0f;

    void Start()
    {
        targetCamera = ResolveCamera();
        CaptureInitialOffset();
    }

    private Camera ResolveCamera()
    {
        GameObject camObj = GameObject.Find("Camera");
        if (camObj != null)
        {
            Camera namedCam = camObj.GetComponent<Camera>();
            if (namedCam != null) return namedCam;
        }

        return Object.FindAnyObjectByType<Camera>();
    }

    private void CaptureInitialOffset()
    {
        if (targetCamera == null || offsetCaptured) return;

        Vector3 delta = transform.position - targetCamera.transform.position;
        if (delta.sqrMagnitude > 0.0001f && delta.magnitude < 5f)
        {
            handLocalOffset = targetCamera.transform.InverseTransformPoint(transform.position);
        }

        offsetCaptured = true;
    }

    void Update()
    {
        // Pull hand back slightly while charging Right-Click, swing forward on release
        if (Input.GetMouseButton(1))
        {
            targetSwingPitch = windUpBackAngle;
            swingTimer = 0f;
        }
        else if (Input.GetMouseButtonUp(1))
        {
            targetSwingPitch = followThroughAngle;
            swingTimer = 0.22f;
        }
        else if (swingTimer > 0f)
        {
            swingTimer -= Time.deltaTime;
        }
        else
        {
            targetSwingPitch = 0f;
        }

        currentSwingPitch = Mathf.Lerp(currentSwingPitch, targetSwingPitch, 1f - Mathf.Exp(-swingRecoverSpeed * Time.deltaTime));
    }

    void LateUpdate()
    {
        if (targetCamera == null)
        {
            targetCamera = ResolveCamera();
            CaptureInitialOffset();
            if (targetCamera == null) return;
        }

        Vector3 desiredPos = targetCamera.transform.TransformPoint(handLocalOffset);
        Quaternion desiredRot = targetCamera.transform.rotation * Quaternion.Euler(currentSwingPitch, 0f, 0f);

        float t = 1f - Mathf.Exp(-followSmoothness * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, desiredPos, t);
        transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, t);
    }
}