using System.Collections;
using UnityEngine;

public class TreeAppleTarget : MonoBehaviour
{
    [Header("Balanced Hit Range")]
    [Min(1f)] public float hitRadiusMultiplier = 1.65f;
    public float minimumWorldRadius = 0.90f;
    public bool useTriggerForExpandedHit = true;

    [Header("Apple Active Behavior")]
    public bool disableOnHit = false;
    public float respawnDelay = 1.5f;
    public float hitFlashDuration = 0.25f;
    public float knockImpulse = 2.0f;

    [Header("Optional Visual / Knock")]
    public Transform visualMesh;
    public Color hitFlashColor = new Color(1f, 0.85f, 0.2f);

    private Collider targetCollider;
    private SphereCollider expandedSphere;
    private Renderer targetRenderer;
    private Rigidbody rb;
    private Color originalColor;
    private bool hasOriginalColor = false;
    private bool isBusy = false;
    private Coroutine flashRoutine;

    public float EffectiveHitRadius
    {
        get
        {
            if (expandedSphere != null && expandedSphere.enabled)
            {
                float maxScale = Mathf.Max(0.01f, Mathf.Max(transform.lossyScale.x, Mathf.Max(transform.lossyScale.y, transform.lossyScale.z)));
                return expandedSphere.radius * maxScale;
            }
            if (targetCollider is SphereCollider sc && sc.enabled)
            {
                float maxScale = Mathf.Max(0.01f, Mathf.Max(transform.lossyScale.x, Mathf.Max(transform.lossyScale.y, transform.lossyScale.z)));
                return sc.radius * maxScale;
            }
            return minimumWorldRadius;
        }
    }

    void Awake()
    {
        targetCollider = GetComponent<Collider>();
        if (targetCollider != null && !targetCollider.enabled)
        {
            targetCollider.enabled = true;
        }

        ConfigureExpandedHitRange();

        rb = GetComponent<Rigidbody>();

        targetRenderer = visualMesh != null
            ? visualMesh.GetComponentInChildren<Renderer>()
            : GetComponentInChildren<Renderer>();

        if (targetRenderer != null && targetRenderer.material != null && targetRenderer.material.HasProperty("_Color"))
        {
            originalColor = targetRenderer.material.color;
            hasOriginalColor = true;
        }
    }

    private void ConfigureExpandedHitRange()
    {
        float scaleFactor = Mathf.Max(0.01f, Mathf.Max(transform.lossyScale.x, Mathf.Max(transform.lossyScale.y, transform.lossyScale.z)));
        float baseRadius = 0.35f;

        if (targetCollider is SphereCollider existingSphere)
        {
            existingSphere.radius = Mathf.Max(existingSphere.radius * hitRadiusMultiplier, minimumWorldRadius / scaleFactor);
            if (useTriggerForExpandedHit) existingSphere.isTrigger = true;
            return;
        }

        if (targetCollider != null)
        {
            baseRadius = Mathf.Max(targetCollider.bounds.extents.magnitude * 0.65f, 0.25f);
        }

        float desiredWorldRadius = Mathf.Max(baseRadius * hitRadiusMultiplier, minimumWorldRadius);
        expandedSphere = gameObject.AddComponent<SphereCollider>();
        expandedSphere.isTrigger = useTriggerForExpandedHit;
        expandedSphere.radius = desiredWorldRadius / scaleFactor;
    }

    private bool IsGilli(GameObject otherObj)
    {
        if (otherObj == null) return false;
        if (otherObj.GetComponent<GilliLauncher>() != null) return true;
        return otherObj.name.ToLower().Contains("gilli");
    }

    public void TriggerExternalHit(Vector3 hitPoint)
    {
        if (isBusy) return;
        HandleAppleHit(gameObject, hitPoint, bypassGilliCheck: true);
    }

    private void HandleAppleHit(GameObject gilliObj, Vector3 hitPoint, bool bypassGilliCheck = false)
    {
        if (isBusy) return;
        if (!bypassGilliCheck && !IsGilli(gilliObj)) return;

        if (rb != null && !rb.isKinematic)
        {
            Vector3 pushDir = (transform.position - hitPoint).normalized + Vector3.up * 0.4f;
            rb.AddForce(pushDir.normalized * knockImpulse, ForceMode.Impulse);
        }

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
        }
        flashRoutine = StartCoroutine(FlashAndOptionallyHideRoutine());
    }

    private IEnumerator FlashAndOptionallyHideRoutine()
    {
        isBusy = true;

        if (targetRenderer != null && targetRenderer.material != null && targetRenderer.material.HasProperty("_Color"))
        {
            targetRenderer.material.color = hitFlashColor;
        }

        if (disableOnHit)
        {
            yield return new WaitForSeconds(Mathf.Min(hitFlashDuration, 0.12f));
            SetAppleActive(false);

            if (respawnDelay > 0f)
            {
                yield return new WaitForSeconds(respawnDelay);
                RespawnApple();
            }
            else
            {
                isBusy = false;
            }
        }
        else
        {
            yield return new WaitForSeconds(hitFlashDuration);
            RestoreColor();
            isBusy = false;
        }
    }

    private void RestoreColor()
    {
        if (hasOriginalColor && targetRenderer != null && targetRenderer.material != null && targetRenderer.material.HasProperty("_Color"))
        {
            targetRenderer.material.color = originalColor;
        }
    }

    private void SetAppleActive(bool active)
    {
        if (targetCollider != null) targetCollider.enabled = active;
        if (expandedSphere != null) expandedSphere.enabled = active;
        if (visualMesh != null)
        {
            visualMesh.gameObject.SetActive(active);
        }
        else if (targetRenderer != null)
        {
            targetRenderer.enabled = active;
        }
    }

    public void RespawnApple()
    {
        RestoreColor();
        SetAppleActive(true);
        isBusy = false;
    }

    void OnTriggerEnter(Collider other)
    {
        HandleAppleHit(other.gameObject, other.ClosestPoint(transform.position));
    }

    void OnCollisionEnter(Collision collision)
    {
        Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
        HandleAppleHit(collision.gameObject, point);
    }
}