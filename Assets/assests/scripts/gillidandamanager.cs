using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class GilliDandaGameManager : MonoBehaviour
{
    [Header("Scene References")]
    public Transform gulliOrigin;
    public Rigidbody gilliRb;
    public Transform playerPivot;
    public Transform dandaTransform;

    [Header("UI References (Optional)")]
    public TMP_Text statusText;
    public Slider powerSlider;

    [Header("Gameplay Tuning")]
    public float aimSpeed = 60f;
    public float maxAimAngle = 55f;
    public float minLaunchForce = 8f;
    public float maxLaunchForce = 28f;
    public float chargeSpeed = 1.4f;
    [Range(0.2f, 0.8f)] public float loftRatio = 0.45f;

    private const float METERS_PER_DANDA = 0.75f;

    private float currentYaw = 0f;
    private float currentPower = 0f;
    private bool isCharging = false;
    private bool isLaunched = false;
    private int currentPlayer = 1;
    private float p1BestDandas = 0f;
    private float p2BestDandas = 0f;

    void Start()
    {
        ResetTurn(false);
    }

    void Update()
    {
        // Press R at any time to reset for the next turn
        if (Input.GetKeyDown(KeyCode.R))
        {
            ResetTurn(true);
            return;
        }

        if (!isLaunched)
        {
            // Aim left/right with A/D or Left/Right arrows
            float turn = Input.GetAxis("Horizontal");
            currentYaw = Mathf.Clamp(currentYaw + turn * aimSpeed * Time.deltaTime, -maxAimAngle, maxAimAngle);
            if (playerPivot != null)
                playerPivot.rotation = Quaternion.Euler(0f, currentYaw, 0f);

            // Hold Space or Left Mouse Button to charge power
            if (Input.GetKey(KeyCode.Space) || Input.GetMouseButton(0))
            {
                isCharging = true;
                currentPower = Mathf.PingPong(currentPower + chargeSpeed * Time.deltaTime, 1f);
                if (powerSlider != null) powerSlider.value = currentPower;
            }

            // Release to strike the Gilli
            if (isCharging && (Input.GetKeyUp(KeyCode.Space) || Input.GetMouseButtonUp(0)))
            {
                LaunchGilli();
            }
        }

        UpdateUI();
    }

    void LaunchGilli()
    {
        isCharging = false;
        isLaunched = true;

        if (gilliRb != null)
        {
            gilliRb.isKinematic = false;
            Vector3 forwardDir = Quaternion.Euler(0f, currentYaw, 0f) * gulliOrigin.forward;
            Vector3 launchDir = (forwardDir + Vector3.up * loftRatio).normalized;
            float force = Mathf.Lerp(minLaunchForce, maxLaunchForce, currentPower);

            gilliRb.AddForce(launchDir * force, ForceMode.Impulse);
            gilliRb.AddTorque(Random.insideUnitSphere * 12f, ForceMode.Impulse);
        }
    }

    public void ResetTurn(bool switchPlayer)
    {
        if (switchPlayer)
        {
            float lastScore = GetCurrentDandas();
            if (currentPlayer == 1 && lastScore > p1BestDandas) p1BestDandas = lastScore;
            if (currentPlayer == 2 && lastScore > p2BestDandas) p2BestDandas = lastScore;
            currentPlayer = (currentPlayer == 1) ? 2 : 1;
        }

        isLaunched = false;
        isCharging = false;
        currentPower = 0f;
        if (powerSlider != null) powerSlider.value = 0f;

        if (gilliRb != null && gulliOrigin != null)
        {
            gilliRb.linearVelocity = Vector3.zero;
            gilliRb.angularVelocity = Vector3.zero;
            gilliRb.isKinematic = true;
            gilliRb.transform.position = gulliOrigin.position;
            gilliRb.transform.rotation = gulliOrigin.rotation * Quaternion.Euler(0f, 0f, 90f);
        }
    }

    float GetCurrentDandas()
    {
        if (gilliRb == null || gulliOrigin == null) return 0f;
        Vector3 flatStart = new Vector3(gulliOrigin.position.x, 0f, gulliOrigin.position.z);
        Vector3 flatEnd = new Vector3(gilliRb.transform.position.x, 0f, gilliRb.transform.position.z);
        return Vector3.Distance(flatStart, flatEnd) / METERS_PER_DANDA;
    }

    void UpdateUI()
    {
        if (statusText == null) return;
        float dandas = GetCurrentDandas();
        statusText.text = $"Player {currentPlayer} Turn | Distance: {dandas:F2} Dandas\n" +
                          $"Best — P1: {p1BestDandas:F2} | P2: {p2BestDandas:F2}\n" +
                          $"[A/D] Aim  [Hold Space/Click] Power  [R] Next Turn";
    }
}