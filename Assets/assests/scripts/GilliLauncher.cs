using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class GilliLauncher : MonoBehaviour
{
    public enum ShotStyle { LowSkimmer, StandardDrive, HighLob }
    public enum DominoOutcomeState { None, TreeBonusChance, StreetHazard, CleanStreet, HotStreak }

    [Header("Match & Turn Rules (Dandas Only)")]
    public int chancesPerTurn = 2;
    public int maxExtraChancesPerTurn = 2;
    public float targetWinDandas = 500f;
    public float maxDandaPerShot = 85f;
    public float appleHitBonusDandas = 15f;
    public float appleMissPenaltyDandas = 10f;
    public bool showStartPopup = true;

    [Header("Ready Position Relative to Camera Look")]
    public bool followCameraWhenReady = true;
    public Vector3 readyOffsetFromCamera = new Vector3(-0.18f, -0.35f, 1.05f);
    public Vector3 readyRotationOffset = new Vector3(90f, 0f, 0f);
    public float readyFollowSmoothness = 22f;

    [Header("Launch Force & Angle Variations")]
    public float minLaunchForce = 2.0f;
    public float maxLaunchForce = 7.5f;
    public float chargeSpeed = 1.25f;
    [Range(0.06f, 0.85f)] public float baseLoft = 0.38f;
    [Range(0.25f, 1.35f)] public float highLobLoft = 1.05f;
    [Range(0.4f, 1.4f)] public float highLobForceScale = 0.78f;
    public float angleAdjustSpeed = 0.65f;
    public float highLobLoftAdjustSpeed = 0.24f;
    [Range(0.1f, 1f)] public float highLobChargeSpeedScale = 0.65f;
    public float gilliMass = 0.45f;

    [Header("Mouse Aim Adjustment")]
    public bool enableMouseAimAdjust = true;
    public bool requireMouseButtonForMouseAim = false;
    public bool showPreviewArcWhileSteering = true;
    public float mouseAimYawSensitivity = 18f;
    public float mouseAimLoftSensitivity = 0.42f;
    [Range(0.1f, 1f)] public float highLobMouseLoftScale = 0.75f;
    public float maxAimYawOffset = 45f;
    [Range(0.06f, 1.35f)] public float minLoftAngle = 0.08f;
    [Range(0.06f, 1.35f)] public float maxLoftAngle = 1.35f;

    [Header("Domino Protocol (Apple Streak + Speed Boost)")]
    public bool enableDominoProtocol = true;
    public int applesInRowForInstantWin = 3;
    public float appleCatchRadius = 0.55f;
    public float appleMagnetPullRadius = 0.85f;
    public float appleMagnetPullForce = 4f;
    public float appleSpeedBoostMultiplier = 1.25f;
    public float appleFlightSpeedBoost = 1.35f;
    public float treeTargetDandaMultiplier = 1.25f;
    public float treeExtraShotForceScale = 1.12f;
    public float treeExtraShotSpinBoost = 1.35f;
    public float hazardMaxDandas = 3.5f;
    public float hotStreakMinDandas = 9.0f;
    public float hazardDandaMultiplier = 0.65f;
    public float hotStreakDandaMultiplier = 1.30f;
    public float hazardNextForcePenalty = 0.82f;
    public float hotStreakNextForceBonus = 1.15f;

    [Header("Missed Shot Pop-Up")]
    public float missedPopupDuration = 1.45f;

    [Header("Natural Strike & Bounce Variations")]
    public float flickSpinStrength = 14f;
    [Range(0f, 1f)] public float strikeVariationAmount = 0.35f;
    public float sideCurveStrength = 1.4f;

    [Header("Ground Lock Behavior")]
    public bool freezeImmediatelyOnGroundTouch = true;

    [Header("Trajectory Arc Preview")]
    public int arcSegments = 28;
    public float arcTimeStep = 0.055f;
    public float arcWidth = 0.05f;

    [Header("Ground Settling")]
    public float airLinearDamping = 0.12f;
    public float groundLinearDamping = 3.2f;
    public float groundAngularDamping = 4.0f;
    public float settleSpeedThreshold = 0.25f;
    public float settleHoldTime = 0.35f;

    [Header("Vintage HUD Styling & Fonts")]
    public Font customVintageFont;

    private struct ModeCardInfo
    {
        public ShotStyle style;
        public string keyBadge;
        public string title;
        public string tagline;
        public Color accent;
    }

    private const float METERS_PER_DANDA = 0.75f;

    private Rigidbody rb;
    private Transform playerPivot;
    private Camera activeCam;
    private LineRenderer aimLine;

    private Vector3 initialWorldPos;
    private Quaternion initialWorldRot;
    private Vector3 launchOriginPos;
    private Vector3 aimDirection = Vector3.forward;
    private float aimYawOffset = 0f;

    private ShotStyle currentStyle = ShotStyle.StandardDrive;
    private float currentLoft = 0.38f;
    private float currentPower = 0f;
    private float lowSpeedTimer = 0f;
    private float activeSideSpin = 0f;
    private float lockedDandas = 0f;
    private float activeShotMultiplier = 1f;
    private bool hasRecordedGroundTouch = false;
    private bool hasEvaluatedDominoForShot = false;
    private bool hitAppleThisShot = false;
    private bool currentShotBanked = false;

    private DominoOutcomeState pendingNextShotState = DominoOutcomeState.None;
    private float nextShotForceModifier = 1f;
    private float nextShotSpinModifier = 1f;
    private float activeSpeedBoostModifier = 1f;
    private bool nextShotLocksLowSkimmer = false;
    private int extraChancesGrantQueuedThisShot = 0;
    private int extraChancesUsedThisTurn = 0;
    private int consecutiveApplesHit = 0;
    private int instantWinPlayer = 0;
    private string dominoBannerText = "DOMINO READY: Risk apples for +1 chance & speed • 3 in a row = WIN";

    private bool showMissedPopup = false;
    private float missedPopupStartTime = -1f;
    private string missedPopupDetail = "-10 Dandas Penalty • Normal Danda distance counted";

    private string player1Name = "Player 1";
    private string player2Name = "Player 2";

    private bool isAiming = false;
    private bool isLaunched = false;
    private bool isSettled = false;
    private bool isPopupOpen = false;

    private int currentPlayer = 1;
    private int currentChance = 1;
    private bool p1CompletedTurnCycle = false;
    private bool p2CompletedTurnCycle = false;
    private bool isMatchOver = false;
    private float winnerPopupOpenTime = -1f;

    private float p1TotalDandas = 0f;
    private float p2TotalDandas = 0f;

    // Terracotta & Sage Courtyard Palette
    private Texture2D hudOuterFrameTex;
    private Texture2D hudInnerBorderTex;
    private Texture2D hudCardBgTex;
    private Texture2D hudFillTex;
    private Texture2D hudDimTex;
    private Texture2D hudSelectedCardTex;
    private Texture2D hudInputBgTex;
    private Font cachedHudFont;

    private string GetPlayerName(int playerIndex)
    {
        string raw = playerIndex == 1 ? player1Name : player2Name;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return playerIndex == 1 ? "Player 1" : "Player 2";
        }
        return raw.Trim();
    }

    private void SanitizePlayerNames()
    {
        player1Name = GetPlayerName(1);
        player2Name = GetPlayerName(2);
    }

    private void TriggerMissedPopup(float dandasEarned)
    {
        showMissedPopup = true;
        missedPopupStartTime = Time.unscaledTime;
        missedPopupDetail = $"-{appleMissPenaltyDandas:F0} Dandas Penalty • +{dandasEarned:F1} Dandas Counted";
    }

    private void BeginMatchOver()
    {
        if (isMatchOver) return;
        isMatchOver = true;
        isAiming = false;
        showMissedPopup = false;
        winnerPopupOpenTime = Time.unscaledTime;
        if (aimLine != null) aimLine.enabled = false;
    }

    private bool CheckTargetWinAfterFullTurnCycle()
    {
        if (!p1CompletedTurnCycle || !p2CompletedTurnCycle) return false;
        float goal = Mathf.Max(1f, targetWinDandas);
        if (p1TotalDandas >= goal || p2TotalDandas >= goal)
        {
            BeginMatchOver();
            return true;
        }
        return false;
    }

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.mass = gilliMass;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.linearDamping = airLinearDamping;
        rb.angularDamping = groundAngularDamping;

        initialWorldPos = transform.position;
        initialWorldRot = transform.rotation;
        launchOriginPos = initialWorldPos;
        currentLoft = baseLoft;

        activeCam = ResolveCamera();

        if (activeCam != null)
        {
            Quaternion camYawRot = GetCameraYawRotation();
            Vector3 delta = transform.position - activeCam.transform.position;
            if (delta.sqrMagnitude > 0.001f && delta.magnitude < 5f)
            {
                readyOffsetFromCamera = Quaternion.Inverse(camYawRot) * delta;
            }
        }

        GameObject pivotObj = GameObject.Find("PlayerPivot");
        if (pivotObj != null) playerPivot = pivotObj.transform;

        SetupAimLine();
        StartFreshMatch(showStartPopup);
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

    private Quaternion GetCameraYawRotation()
    {
        if (activeCam == null) return Quaternion.identity;
        return Quaternion.Euler(0f, activeCam.transform.eulerAngles.y, 0f);
    }

    void SetupAimLine()
    {
        aimLine = GetComponent<LineRenderer>();
        if (aimLine == null)
        {
            aimLine = gameObject.AddComponent<LineRenderer>();
        }

        aimLine.positionCount = arcSegments;
        aimLine.startWidth = arcWidth;
        aimLine.endWidth = arcWidth * 0.65f;
        aimLine.useWorldSpace = true;

        Shader spriteShader = Shader.Find("Sprites/Default");
        if (spriteShader != null)
        {
            aimLine.material = new Material(spriteShader);
        }

        aimLine.startColor = Color.yellow;
        aimLine.endColor = new Color(1f, 0.85f, 0.1f, 0.95f);
        aimLine.enabled = false;
    }

    void Update()
    {
        if (activeCam == null) activeCam = ResolveCamera();

        if (showMissedPopup && Time.unscaledTime - missedPopupStartTime >= missedPopupDuration)
        {
            showMissedPopup = false;
        }

        if (isPopupOpen)
        {
            if (GUIUtility.keyboardControl == 0)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) SetShotStyle(ShotStyle.LowSkimmer);
                if (Input.GetKeyDown(KeyCode.Alpha2)) SetShotStyle(ShotStyle.StandardDrive);
                if (Input.GetKeyDown(KeyCode.Alpha3)) SetShotStyle(ShotStyle.HighLob);
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
                {
                    CloseStartPopup();
                }
            }
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                GUIUtility.keyboardControl = 0;
                CloseStartPopup();
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.R))
        {
            if (isMatchOver)
            {
                // Do NOT reopen the start choice popup after winning
                StartFreshMatch(false);
            }
            else
            {
                AdvanceChanceOrTurn();
            }
            return;
        }

        if (isMatchOver) return;

        if (!isLaunched)
        {
            HandleShotStyleAndAngleInputs();
            UpdateAimDirectionFromView();

            if (Input.GetMouseButtonDown(1))
            {
                isAiming = true;
                currentPower = 0f;
                if (aimLine != null) aimLine.enabled = true;
                UpdateTrajectoryArcVisual();
            }

            if (isAiming && Input.GetMouseButton(1))
            {
                float activeChargeSpeed = (currentStyle == ShotStyle.HighLob
                    ? chargeSpeed * highLobChargeSpeedScale
                    : chargeSpeed) * activeSpeedBoostModifier;
                currentPower = Mathf.PingPong(currentPower + activeChargeSpeed * Time.deltaTime, 1f);
                UpdateTrajectoryArcVisual();
            }
            else if (showPreviewArcWhileSteering && aimLine != null)
            {
                UpdateTrajectoryArcVisual();
            }
            else if (!isAiming && aimLine != null && aimLine.enabled)
            {
                aimLine.enabled = false;
            }

            if (isAiming && Input.GetMouseButtonUp(1))
            {
                LaunchGilli();
            }
        }
        else if (!isSettled && !rb.isKinematic)
        {
            CheckNearbyAppleTargetsDuringFlight();
            if (isMatchOver) return;

            if (Mathf.Abs(activeSideSpin) > 0.01f)
            {
                Vector3 sideForce = Vector3.Cross(Vector3.up, aimDirection) * (activeSideSpin * sideCurveStrength);
                rb.AddForce(sideForce, ForceMode.Force);
            }

            if (rb.linearVelocity.magnitude < settleSpeedThreshold)
            {
                lowSpeedTimer += Time.deltaTime;
                if (lowSpeedTimer >= settleHoldTime)
                {
                    LockGilliInPlace(ComputeRawDandas());
                }
            }
            else
            {
                lowSpeedTimer = 0f;
            }
        }
    }

    private void CloseStartPopup()
    {
        SanitizePlayerNames();
        GUIUtility.keyboardControl = 0;
        isPopupOpen = false;
        isAiming = false;
        currentPower = 0f;
        if (aimLine != null) aimLine.enabled = false;
    }

    private bool IsAppleOrTreeTargetCollider(Collider col)
    {
        if (col == null) return false;
        string lower = col.gameObject.name.ToLower();
        bool hasNameMatch = lower.Contains("apple") || lower.Contains("tree") ||
                            lower.Contains("target") || lower.Contains("fruit") ||
                            lower.Contains("bell") || lower.Contains("lantern");
        bool hasTagMatch = false;
        try
        {
            hasTagMatch = col.CompareTag("Apple") || col.CompareTag("TreeTarget");
        }
        catch (UnityException)
        {
            hasTagMatch = false;
        }
        return hasNameMatch || hasTagMatch;
    }

    private void CheckNearbyAppleTargetsDuringFlight()
    {
        if (!enableDominoProtocol || !isLaunched || isSettled || hitAppleThisShot) return;

        TreeAppleTarget[] apples = Object.FindObjectsByType<TreeAppleTarget>(FindObjectsSortMode.None);
        float catchR = Mathf.Max(0.25f, appleCatchRadius);
        float pullR = Mathf.Max(catchR, appleMagnetPullRadius);

        for (int i = 0; i < apples.Length; i++)
        {
            TreeAppleTarget apple = apples[i];
            if (apple == null || !apple.gameObject.activeInHierarchy) continue;

            Vector3 targetPos = apple.transform.position;
            Collider col = apple.GetComponentInChildren<Collider>();
            if (col != null)
            {
                targetPos = col.bounds.center;
            }

            Vector3 toTarget = targetPos - transform.position;
            float dist = toTarget.magnitude;

            if (dist <= catchR)
            {
                apple.TriggerExternalHit(transform.position);
                RegisterAppleTargetHit(col != null ? col : apple.GetComponent<Collider>());
                return;
            }
            else if (pullR > catchR && dist <= pullR && dist > 0.01f && !rb.isKinematic)
            {
                rb.AddForce(toTarget.normalized * appleMagnetPullForce * Time.deltaTime, ForceMode.Acceleration);
            }
        }
    }

    private void TriggerInstantAppleStreakWin()
    {
        lockedDandas = Mathf.Max(lockedDandas, ComputeRawDandas() * activeShotMultiplier);
        BankCurrentShotDandas();
        instantWinPlayer = currentPlayer;
        extraChancesGrantQueuedThisShot = 0;
        dominoBannerText = $"DOMINO WIN: {GetPlayerName(currentPlayer)} hit {consecutiveApplesHit} apples in a row!";
        BeginMatchOver();
    }

    private void RegisterAppleTargetHit(Collider targetCol)
    {
        if (!enableDominoProtocol || !isLaunched || isSettled || hitAppleThisShot) return;

        hitAppleThisShot = true;
        showMissedPopup = false;
        consecutiveApplesHit++;
        activeShotMultiplier = Mathf.Max(activeShotMultiplier, treeTargetDandaMultiplier);
        activeSpeedBoostModifier = Mathf.Max(activeSpeedBoostModifier, appleSpeedBoostMultiplier);

        if (rb != null && !rb.isKinematic && rb.linearVelocity.sqrMagnitude > 0.01f)
        {
            rb.linearVelocity *= Mathf.Max(1f, appleFlightSpeedBoost);
        }

        string targetLabel = targetCol != null ? targetCol.gameObject.name : "Apple";
        int requiredStreak = Mathf.Max(3, applesInRowForInstantWin);

        if (consecutiveApplesHit >= requiredStreak)
        {
            TriggerInstantAppleStreakWin();
            return;
        }

        bool canGrantExtra = extraChancesUsedThisTurn + extraChancesGrantQueuedThisShot < Mathf.Max(0, maxExtraChancesPerTurn);
        if (canGrantExtra)
        {
            extraChancesGrantQueuedThisShot++;
        }

        pendingNextShotState = DominoOutcomeState.TreeBonusChance;
        nextShotForceModifier = treeExtraShotForceScale * activeSpeedBoostModifier;
        nextShotSpinModifier = treeExtraShotSpinBoost;
        nextShotLocksLowSkimmer = false;

        dominoBannerText = $"APPLE {consecutiveApplesHit}/{requiredStreak}! +1 Turn & Speed ({targetLabel})";
    }

    private void EvaluateDominoChain(float rawDandas, Collider hitCollider)
    {
        if (!enableDominoProtocol || hasEvaluatedDominoForShot) return;
        hasEvaluatedDominoForShot = true;

        if (hitAppleThisShot)
        {
            lockedDandas = Mathf.Min(maxDandaPerShot, Mathf.Max(0f, rawDandas * activeShotMultiplier));
            return;
        }

        consecutiveApplesHit = 0;
        activeSpeedBoostModifier = 1f;

        bool hitHazardCollider = hitCollider != null &&
            (hitCollider.name.ToLower().Contains("hazard") || hitCollider.name.ToLower().Contains("gutter") || hitCollider.CompareTag("Hazard"));
        bool hitBonusCollider = hitCollider != null &&
            (hitCollider.name.ToLower().Contains("bonus") || hitCollider.name.ToLower().Contains("streak") || hitCollider.CompareTag("Bonus"));

        float myDandas = currentPlayer == 1 ? p1TotalDandas : p2TotalDandas;
        float oppDandas = currentPlayer == 1 ? p2TotalDandas : p1TotalDandas;
        bool isTrailing = myDandas < oppDandas - 5f;

        float effectiveHazardCap = isTrailing ? hazardMaxDandas * 0.8f : hazardMaxDandas;
        float effectiveStreakFloor = isTrailing ? hotStreakMinDandas * 0.9f : hotStreakMinDandas;

        if (hitHazardCollider || (currentStyle == ShotStyle.LowSkimmer && rawDandas <= effectiveHazardCap))
        {
            activeShotMultiplier = hazardDandaMultiplier;
            pendingNextShotState = DominoOutcomeState.StreetHazard;
            nextShotForceModifier = hazardNextForcePenalty;
            nextShotSpinModifier = 1f;
            nextShotLocksLowSkimmer = true;
            dominoBannerText = $"MISSED APPLE! -{appleMissPenaltyDandas:F0} Dandas + normal distance";
        }
        else if (hitBonusCollider || rawDandas >= effectiveStreakFloor || (currentStyle == ShotStyle.HighLob && rawDandas >= effectiveStreakFloor * 0.75f))
        {
            activeShotMultiplier = hotStreakDandaMultiplier;
            pendingNextShotState = DominoOutcomeState.HotStreak;
            nextShotForceModifier = hotStreakNextForceBonus;
            nextShotSpinModifier = 1f;
            nextShotLocksLowSkimmer = false;
            dominoBannerText = $"MISSED APPLE! -{appleMissPenaltyDandas:F0} Dandas + normal distance";
        }
        else
        {
            activeShotMultiplier = 1f;
            pendingNextShotState = DominoOutcomeState.CleanStreet;
            nextShotForceModifier = 1f;
            nextShotSpinModifier = 1f;
            nextShotLocksLowSkimmer = false;
            dominoBannerText = $"MISSED APPLE! -{appleMissPenaltyDandas:F0} Dandas + normal distance";
        }

        lockedDandas = Mathf.Min(maxDandaPerShot, Mathf.Max(0f, rawDandas * activeShotMultiplier));
    }

    private void LockGilliInPlace(float recordedRawDandas)
    {
        if (isSettled) return;

        EvaluateDominoChain(recordedRawDandas, null);
        if (isMatchOver) return;

        lockedDandas = Mathf.Min(maxDandaPerShot, Mathf.Max(0f, recordedRawDandas * activeShotMultiplier));
        hasRecordedGroundTouch = true;
        isSettled = true;
        activeSideSpin = 0f;
        lowSpeedTimer = 0f;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;

        BankCurrentShotDandas();
        CheckTargetWinAfterFullTurnCycle();
    }

    void HandleShotStyleAndAngleInputs()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1)) TrySelectShotStyle(ShotStyle.LowSkimmer);
        if (Input.GetKeyDown(KeyCode.Alpha2)) TrySelectShotStyle(ShotStyle.StandardDrive);
        if (Input.GetKeyDown(KeyCode.Alpha3)) TrySelectShotStyle(ShotStyle.HighLob);

        float scroll = Input.mouseScrollDelta.y;
        if (scroll > 0.05f)
        {
            int next = ((int)currentStyle + 1) % 3;
            TrySelectShotStyle((ShotStyle)next);
        }
        else if (scroll < -0.05f)
        {
            int prev = ((int)currentStyle + 2) % 3;
            TrySelectShotStyle((ShotStyle)prev);
        }

        bool changedAngle = false;

        float verticalInput = 0f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) verticalInput += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) verticalInput -= 1f;

        if (Mathf.Abs(verticalInput) > 0.01f)
        {
            float activeAngleSpeed = (currentStyle == ShotStyle.HighLob ? highLobLoftAdjustSpeed : angleAdjustSpeed) * activeSpeedBoostModifier;
            currentLoft = Mathf.Clamp(currentLoft + verticalInput * activeAngleSpeed * Time.deltaTime, minLoftAngle, maxLoftAngle);
            changedAngle = true;
        }

        bool allowMouseAim = enableMouseAimAdjust &&
            (!requireMouseButtonForMouseAim || Input.GetMouseButton(0) || Input.GetMouseButton(1));

        if (allowMouseAim)
        {
            float mouseX = Input.GetAxis("Mouse X");
            float mouseY = Input.GetAxis("Mouse Y");

            if (Mathf.Abs(mouseX) > 0.001f)
            {
                aimYawOffset = Mathf.Clamp(
                    aimYawOffset + mouseX * mouseAimYawSensitivity * activeSpeedBoostModifier * Time.deltaTime * 10f,
                    -maxAimYawOffset,
                    maxAimYawOffset
                );
                changedAngle = true;
            }

            if (Mathf.Abs(mouseY) > 0.001f)
            {
                float loftScale = (currentStyle == ShotStyle.HighLob ? highLobMouseLoftScale : 1f) * activeSpeedBoostModifier;
                currentLoft = Mathf.Clamp(
                    currentLoft + mouseY * mouseAimLoftSensitivity * loftScale * Time.deltaTime * 10f,
                    minLoftAngle,
                    maxLoftAngle
                );
                changedAngle = true;
            }
        }

        if (changedAngle && (isAiming || showPreviewArcWhileSteering))
        {
            UpdateTrajectoryArcVisual();
        }
    }

    private void TrySelectShotStyle(ShotStyle style)
    {
        if (style == ShotStyle.LowSkimmer && nextShotLocksLowSkimmer)
        {
            dominoBannerText = "Low Skimmer locked after Hazard! Pick [2] or [3]";
            return;
        }
        SetShotStyle(style);
    }

    void SetShotStyle(ShotStyle style)
    {
        currentStyle = style;
        aimYawOffset = 0f;

        switch (style)
        {
            case ShotStyle.LowSkimmer:
                currentLoft = Mathf.Clamp(0.20f, minLoftAngle, maxLoftAngle);
                break;
            case ShotStyle.StandardDrive:
                currentLoft = Mathf.Clamp(baseLoft, minLoftAngle, maxLoftAngle);
                break;
            case ShotStyle.HighLob:
                currentLoft = Mathf.Clamp(highLobLoft, minLoftAngle, maxLoftAngle);
                break;
        }

        if (isAiming || showPreviewArcWhileSteering) UpdateTrajectoryArcVisual();
    }

    void LateUpdate()
    {
        if (!isLaunched && !isMatchOver && followCameraWhenReady && activeCam != null)
        {
            Quaternion camYawRot = GetCameraYawRotation();
            Vector3 desiredPos = activeCam.transform.position + (camYawRot * readyOffsetFromCamera);
            Quaternion desiredRot = camYawRot * Quaternion.Euler(readyRotationOffset);

            float t = 1f - Mathf.Exp(-readyFollowSmoothness * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, desiredPos, t);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, t);
        }
    }

    void UpdateAimDirectionFromView()
    {
        if (activeCam == null) return;

        Vector3 camForwardFlat = activeCam.transform.forward;
        camForwardFlat.y = 0f;
        if (camForwardFlat.sqrMagnitude < 0.001f) camForwardFlat = Vector3.forward;
        camForwardFlat.Normalize();

        aimDirection = (Quaternion.Euler(0f, aimYawOffset, 0f) * camForwardFlat).normalized;

        if (playerPivot != null && aimDirection.sqrMagnitude > 0.001f)
        {
            playerPivot.rotation = Quaternion.LookRotation(aimDirection, Vector3.up);
        }
    }

    float GetEffectiveForce(float powerNormalized)
    {
        float styleForceScale = currentStyle == ShotStyle.HighLob ? highLobForceScale :
                                (currentStyle == ShotStyle.LowSkimmer ? 1.05f : 1.0f);
        float dominoMod = enableDominoProtocol ? nextShotForceModifier : 1f;
        return Mathf.Lerp(minLaunchForce, maxLaunchForce, powerNormalized) * styleForceScale * dominoMod;
    }

    Vector3 ComputeInitialVelocity(float powerNormalized)
    {
        Vector3 launchDir = (aimDirection + Vector3.up * currentLoft).normalized;
        float previewPower = isAiming ? powerNormalized : Mathf.Max(0.55f, powerNormalized);
        float impulse = GetEffectiveForce(previewPower);
        float mass = Mathf.Max(0.05f, gilliMass);
        return launchDir * (impulse / mass);
    }

    void UpdateTrajectoryArcVisual()
    {
        if (aimLine == null) return;

        aimLine.enabled = true;
        aimLine.positionCount = arcSegments;
        aimLine.startWidth = arcWidth;
        aimLine.endWidth = arcWidth * 0.65f;

        Color arcColor = currentStyle == ShotStyle.HighLob
            ? new Color(0.42f, 0.84f, 0.64f)
            : (currentStyle == ShotStyle.LowSkimmer ? new Color(0.95f, 0.48f, 0.24f) : new Color(0.98f, 0.80f, 0.34f));
        aimLine.startColor = arcColor;
        aimLine.endColor = new Color(arcColor.r, arcColor.g, arcColor.b, 0.9f);

        Vector3 origin = transform.position;
        Vector3 v0 = ComputeInitialVelocity(currentPower);
        Vector3 gravity = Physics.gravity;

        for (int i = 0; i < arcSegments; i++)
        {
            float t = i * arcTimeStep;
            Vector3 point = origin + v0 * t + 0.5f * gravity * (t * t);
            aimLine.SetPosition(i, point);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (!isLaunched || isSettled || rb.isKinematic) return;
        if (IsAppleOrTreeTargetCollider(other))
        {
            RegisterAppleTargetHit(other);
        }
    }

    void OnCollisionEnter(Collision collision)
    {
        if (!isLaunched || isSettled || rb.isKinematic) return;

        if (IsAppleOrTreeTargetCollider(collision.collider))
        {
            RegisterAppleTargetHit(collision.collider);
            return;
        }

        string otherName = collision.gameObject.name.ToLower();
        if (otherName.Contains("danda") || otherName.Contains("hand"))
        {
            return;
        }

        if (!hasRecordedGroundTouch)
        {
            float rawDandas = ComputeRawDandas();
            EvaluateDominoChain(rawDandas, collision.collider);
            if (isMatchOver) return;

            hasRecordedGroundTouch = true;

            if (freezeImmediatelyOnGroundTouch)
            {
                LockGilliInPlace(rawDandas);
                return;
            }
        }

        float speed = rb.linearVelocity.magnitude;
        if (speed > 1.2f && strikeVariationAmount > 0f)
        {
            Vector3 sideJitter = Vector3.Cross(Vector3.up, aimDirection) * Random.Range(-0.45f, 0.45f) * strikeVariationAmount;
            float tipHop = (currentStyle == ShotStyle.LowSkimmer) ? Random.Range(0.15f, 0.55f) : Random.Range(0f, 0.25f);
            rb.AddForce((sideJitter + Vector3.up * tipHop) * strikeVariationAmount, ForceMode.Impulse);
        }
    }

    void OnCollisionStay(Collision collision)
    {
        if (!isLaunched || isSettled || rb.isKinematic) return;

        float styleGroundDamping = currentStyle == ShotStyle.LowSkimmer
            ? groundLinearDamping * 0.72f
            : (currentStyle == ShotStyle.HighLob ? groundLinearDamping * 1.35f : groundLinearDamping);

        rb.linearDamping = styleGroundDamping;
        rb.angularDamping = groundAngularDamping;
    }

    void OnCollisionExit(Collision collision)
    {
        if (!isLaunched || isSettled || rb.isKinematic) return;

        rb.linearDamping = airLinearDamping;
    }

    void LaunchGilli()
    {
        isAiming = false;
        isLaunched = true;
        isSettled = false;
        hasRecordedGroundTouch = false;
        hasEvaluatedDominoForShot = false;
        hitAppleThisShot = false;
        currentShotBanked = false;
        extraChancesGrantQueuedThisShot = 0;
        activeShotMultiplier = 1f;
        lockedDandas = 0f;
        lowSpeedTimer = 0f;

        if (aimLine != null) aimLine.enabled = false;

        UpdateAimDirectionFromView();
        launchOriginPos = transform.position;

        float loftJitter = Random.Range(-0.03f, 0.03f) * strikeVariationAmount;
        float yawJitter = Random.Range(-3.5f, 3.5f) * strikeVariationAmount;
        Vector3 variedAimDir = Quaternion.Euler(0f, yawJitter, 0f) * aimDirection;
        Vector3 launchDir = (variedAimDir + Vector3.up * Mathf.Max(0.05f, currentLoft + loftJitter)).normalized;

        float force = GetEffectiveForce(currentPower) * Random.Range(1f - 0.06f * strikeVariationAmount, 1f + 0.06f * strikeVariationAmount);
        float spinScale = enableDominoProtocol ? nextShotSpinModifier : 1f;

        rb.mass = gilliMass;
        rb.isKinematic = false;
        rb.linearDamping = airLinearDamping;
        rb.angularDamping = groundAngularDamping;

        rb.AddForce(launchDir * force, ForceMode.Impulse);

        activeSideSpin = Random.Range(-1f, 1f) * strikeVariationAmount * spinScale;
        Vector3 endOverEndAxis = Vector3.Cross(Vector3.up, variedAimDir).normalized;
        Vector3 wobbleTorque = (endOverEndAxis * flickSpinStrength * spinScale) +
                               (Vector3.up * activeSideSpin * 5f) +
                               (variedAimDir * Random.Range(-3f, 3f) * strikeVariationAmount);
        rb.AddTorque(wobbleTorque, ForceMode.Impulse);

        nextShotForceModifier = 1f;
        nextShotSpinModifier = 1f;
        nextShotLocksLowSkimmer = false;
    }

    private float ComputeCurrentShotDandaDelta(out float baseShotDandas)
    {
        baseShotDandas = Mathf.Min(maxDandaPerShot, GetCurrentShotDandas());
        if (!isLaunched) return 0f;

        if (hitAppleThisShot)
        {
            return baseShotDandas + appleHitBonusDandas;
        }

        return baseShotDandas - appleMissPenaltyDandas;
    }

    private void BankCurrentShotDandas()
    {
        if (currentShotBanked || !isLaunched) return;
        currentShotBanked = true;

        float baseDandas;
        float delta = ComputeCurrentShotDandaDelta(out baseDandas);

        if (!hitAppleThisShot)
        {
            TriggerMissedPopup(baseDandas);
        }

        if (currentPlayer == 1)
        {
            p1TotalDandas = Mathf.Max(0f, p1TotalDandas + delta);
        }
        else
        {
            p2TotalDandas = Mathf.Max(0f, p2TotalDandas + delta);
        }
    }

    private void StartFreshMatch(bool openPopup)
    {
        currentPlayer = 1;
        currentChance = 1;
        p1CompletedTurnCycle = false;
        p2CompletedTurnCycle = false;
        extraChancesUsedThisTurn = 0;
        extraChancesGrantQueuedThisShot = 0;
        consecutiveApplesHit = 0;
        instantWinPlayer = 0;
        activeSpeedBoostModifier = 1f;
        showMissedPopup = false;
        currentShotBanked = false;
        isMatchOver = false;
        winnerPopupOpenTime = -1f;
        isPopupOpen = openPopup;
        p1TotalDandas = 0f;
        p2TotalDandas = 0f;
        pendingNextShotState = DominoOutcomeState.None;
        nextShotForceModifier = 1f;
        nextShotSpinModifier = 1f;
        nextShotLocksLowSkimmer = false;
        dominoBannerText = $"DOMINO READY: Risk apples for +1 chance & speed • {Mathf.Max(3, applesInRowForInstantWin)} in a row = WIN";
        ResetGilliForNextShot();
    }

    private void AdvanceChanceOrTurn()
    {
        if (isMatchOver) return;

        if (isLaunched && !currentShotBanked)
        {
            if (!hasEvaluatedDominoForShot)
            {
                EvaluateDominoChain(ComputeRawDandas(), null);
                if (isMatchOver) return;
            }
            BankCurrentShotDandas();
            if (CheckTargetWinAfterFullTurnCycle()) return;
        }

        if (!hitAppleThisShot)
        {
            consecutiveApplesHit = 0;
            activeSpeedBoostModifier = 1f;
        }

        if (extraChancesGrantQueuedThisShot > 0)
        {
            extraChancesGrantQueuedThisShot--;
            extraChancesUsedThisTurn++;
            ResetGilliForNextShot();
            return;
        }

        int maxTurns = Mathf.Max(1, chancesPerTurn);

        if (currentChance < maxTurns)
        {
            currentChance++;
            extraChancesUsedThisTurn = 0;
            ResetGilliForNextShot();
        }
        else
        {
            if (currentPlayer == 1)
            {
                p1CompletedTurnCycle = true;
                currentPlayer = 2;
            }
            else
            {
                p2CompletedTurnCycle = true;
                currentPlayer = 1;
            }

            if (CheckTargetWinAfterFullTurnCycle()) return;

            currentChance = 1;
            extraChancesUsedThisTurn = 0;
            consecutiveApplesHit = 0;
            activeSpeedBoostModifier = 1f;
            ResetGilliForNextShot();
        }
    }

    private void ResetGilliForNextShot()
    {
        isAiming = false;
        isLaunched = false;
        isSettled = false;
        hasRecordedGroundTouch = false;
        hasEvaluatedDominoForShot = false;
        hitAppleThisShot = false;
        currentShotBanked = false;
        activeShotMultiplier = 1f;
        lockedDandas = 0f;
        lowSpeedTimer = 0f;
        currentPower = 0f;
        activeSideSpin = 0f;
        aimYawOffset = 0f;

        if (currentStyle == ShotStyle.LowSkimmer && nextShotLocksLowSkimmer)
        {
            SetShotStyle(ShotStyle.StandardDrive);
        }

        if (aimLine != null) aimLine.enabled = false;

        rb.linearDamping = airLinearDamping;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;

        if (followCameraWhenReady && activeCam != null)
        {
            Quaternion camYawRot = GetCameraYawRotation();
            transform.position = activeCam.transform.position + (camYawRot * readyOffsetFromCamera);
            transform.rotation = camYawRot * Quaternion.Euler(readyRotationOffset);
        }
        else
        {
            transform.position = initialWorldPos;
            transform.rotation = initialWorldRot;
        }

        launchOriginPos = transform.position;
    }

    float ComputeRawDandas()
    {
        Vector3 flatStart = new Vector3(launchOriginPos.x, 0f, launchOriginPos.z);
        Vector3 flatEnd = new Vector3(transform.position.x, 0f, transform.position.z);
        return Mathf.Min(maxDandaPerShot, Vector3.Distance(flatStart, flatEnd) / METERS_PER_DANDA);
    }

    float GetCurrentShotDandas()
    {
        if (!isLaunched) return 0f;
        if (hasRecordedGroundTouch || isSettled) return Mathf.Min(maxDandaPerShot, lockedDandas);
        return Mathf.Min(maxDandaPerShot, ComputeRawDandas() * activeShotMultiplier);
    }

    float GetLiveAccumulatedTotal(int playerIndex)
    {
        float banked = (playerIndex == 1) ? p1TotalDandas : p2TotalDandas;
        if (!isMatchOver && currentPlayer == playerIndex && isLaunched && !currentShotBanked)
        {
            float baseDandas;
            return Mathf.Max(0f, banked + ComputeCurrentShotDandaDelta(out baseDandas));
        }
        return banked;
    }

    private Texture2D MakeFlatTexture(Color color)
    {
        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, color);
        tex.Apply();
        return tex;
    }

    private Font ResolveHudFont()
    {
        if (customVintageFont != null) return customVintageFont;
        if (GUI.skin != null && GUI.skin.font != null) return GUI.skin.font;

        Font osFont = Font.CreateDynamicFontFromOSFont("Georgia", 18);
        if (osFont != null) return osFont;

        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private void EnsureVintageHudResources()
    {
        // Sunlit Terracotta & Sage Courtyard Palette
        if (hudOuterFrameTex == null) hudOuterFrameTex = MakeFlatTexture(new Color(0.54f, 0.72f, 0.50f, 0.96f));
        if (hudInnerBorderTex == null) hudInnerBorderTex = MakeFlatTexture(new Color(0.86f, 0.67f, 0.34f, 0.90f));
        if (hudCardBgTex == null) hudCardBgTex = MakeFlatTexture(new Color(0.18f, 0.10f, 0.07f, 0.94f));
        if (hudFillTex == null) hudFillTex = MakeFlatTexture(Color.white);
        if (hudDimTex == null) hudDimTex = MakeFlatTexture(new Color(0.06f, 0.03f, 0.02f, 0.56f));
        if (hudSelectedCardTex == null) hudSelectedCardTex = MakeFlatTexture(new Color(0.24f, 0.22f, 0.13f, 0.98f));
        if (hudInputBgTex == null) hudInputBgTex = MakeFlatTexture(new Color(0.11f, 0.06f, 0.04f, 0.98f));

        if (cachedHudFont == null || customVintageFont != null)
        {
            cachedHudFont = ResolveHudFont();
        }
    }

    private void DrawShadowedLabel(Rect rect, string text, GUIStyle style, Color textColor)
    {
        Color prevColor = style.normal.textColor;

        style.normal.textColor = new Color(0.05f, 0.02f, 0.01f, 0.92f);
        GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, style);

        style.normal.textColor = textColor;
        GUI.Label(rect, text, style);

        style.normal.textColor = prevColor;
    }

    private void DrawMissedShotPopup(float scale)
    {
        float logicalW = Screen.width / scale;
        float logicalH = Screen.height / scale;

        float age = Mathf.Max(0f, Time.unscaledTime - missedPopupStartTime);
        float popT = Mathf.Clamp01(age / 0.18f);
        float shakeX = Mathf.Sin(age * 45f) * Mathf.Max(0f, 1f - age * 2.2f) * 6f;
        float popScale = Mathf.Lerp(0.84f, 1.0f, 1f - Mathf.Pow(1f - popT, 3f));

        float w = 500f * popScale;
        float h = 104f * popScale;
        float x = (logicalW - w) * 0.5f + shakeX;
        float y = logicalH * 0.20f;

        Color missAccent = new Color(0.96f, 0.45f, 0.28f);

        GUI.color = missAccent;
        GUI.DrawTexture(new Rect(x - 3.5f, y - 3.5f, w + 7f, h + 7f), hudFillTex);
        GUI.color = Color.white;

        GUI.DrawTexture(new Rect(x - 1.5f, y - 1.5f, w + 3f, h + 3f), hudInnerBorderTex);
        GUI.DrawTexture(new Rect(x, y, w, h), hudCardBgTex);

        GUIStyle missTitle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) missTitle.font = cachedHudFont;
        missTitle.fontSize = Mathf.RoundToInt(29 * popScale);
        missTitle.fontStyle = FontStyle.Bold;
        missTitle.alignment = TextAnchor.MiddleCenter;

        DrawShadowedLabel(
            new Rect(x + 12f, y + 10f * popScale, w - 24f, 38f * popScale),
            "MISSED!",
            missTitle,
            missAccent
        );

        GUIStyle missSub = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) missSub.font = cachedHudFont;
        missSub.fontSize = Mathf.RoundToInt(15 * popScale);
        missSub.fontStyle = FontStyle.Bold;
        missSub.alignment = TextAnchor.MiddleCenter;

        DrawShadowedLabel(
            new Rect(x + 12f, y + 52f * popScale, w - 24f, 32f * popScale),
            missedPopupDetail,
            missSub,
            new Color(0.99f, 0.93f, 0.78f)
        );
    }

    private void DrawStartMatchPopup(float scale)
    {
        float logicalW = Screen.width / scale;
        float logicalH = Screen.height / scale;

        GUI.DrawTexture(new Rect(0f, 0f, logicalW, logicalH), hudDimTex);

        float pw = 740f;
        float ph = 445f;
        float px = (logicalW - pw) * 0.5f;
        float py = (logicalH - ph) * 0.5f;

        GUI.DrawTexture(new Rect(px - 4f, py - 4f, pw + 8f, ph + 8f), hudOuterFrameTex);
        GUI.DrawTexture(new Rect(px - 2f, py - 2f, pw + 4f, ph + 4f), hudInnerBorderTex);
        GUI.DrawTexture(new Rect(px, py, pw, ph), hudCardBgTex);

        GUI.color = new Color(0.62f, 0.82f, 0.56f, 0.65f);
        GUI.DrawTexture(new Rect(px + 16f, py + 12f, pw - 32f, 2f), hudFillTex);
        GUI.DrawTexture(new Rect(px + 16f, py + ph - 14f, pw - 32f, 2f), hudFillTex);
        GUI.color = Color.white;

        GUIStyle headerStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) headerStyle.font = cachedHudFont;
        headerStyle.fontSize = 25;
        headerStyle.fontStyle = FontStyle.Bold;
        headerStyle.alignment = TextAnchor.MiddleCenter;

        DrawShadowedLabel(
            new Rect(px + 20f, py + 20f, pw - 40f, 34f),
            "COURTYARD GILLI-DANDA",
            headerStyle,
            new Color(0.99f, 0.92f, 0.74f)
        );

        GUIStyle hookStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) hookStyle.font = cachedHudFont;
        hookStyle.fontSize = 15;
        hookStyle.fontStyle = FontStyle.Bold;
        hookStyle.alignment = TextAnchor.MiddleCenter;

        int maxTurns = Mathf.Max(1, chancesPerTurn);
        int reqApples = Mathf.Max(3, applesInRowForInstantWin);
        DrawShadowedLabel(
            new Rect(px + 24f, py + 58f, pw - 48f, 48f),
            $"Race to {targetWinDandas:F0} Dandas ({maxTurns} turns each). Hit {reqApples} apples in a row to WIN!\nMiss an apple = -{appleMissPenaltyDandas:F0} Dandas + normal Danda distance.",
            hookStyle,
            new Color(0.92f, 0.85f, 0.68f)
        );

        ModeCardInfo[] modes = new[]
        {
            new ModeCardInfo
            {
                style = ShotStyle.LowSkimmer,
                keyBadge = "[1]",
                title = "Low Skimmer",
                tagline = "Fast ground drive\n(High miss risk)",
                accent = new Color(0.94f, 0.48f, 0.25f)
            },
            new ModeCardInfo
            {
                style = ShotStyle.StandardDrive,
                keyBadge = "[2]",
                title = "Standard Drive",
                tagline = "Balanced arc & steady\nDanda distance",
                accent = new Color(0.96f, 0.78f, 0.36f)
            },
            new ModeCardInfo
            {
                style = ShotStyle.HighLob,
                keyBadge = "[3]",
                title = "High Lob",
                tagline = "Aim toward apples\nfor +1 chance & speed",
                accent = new Color(0.54f, 0.84f, 0.62f)
            }
        };

        float cardGap = 16f;
        float cardW = (pw - 56f - cardGap * 2f) / 3f;
        float cardH = 162f;
        float cardY = py + 124f;

        for (int i = 0; i < modes.Length; i++)
        {
            ModeCardInfo m = modes[i];
            float cx = px + 28f + i * (cardW + cardGap);
            bool selected = (currentStyle == m.style);

            Rect cardRect = new Rect(cx, cardY, cardW, cardH);

            GUI.color = selected ? m.accent : new Color(0.62f, 0.82f, 0.56f, 0.40f);
            GUI.DrawTexture(new Rect(cx - 2f, cardY - 2f, cardW + 4f, cardH + 4f), hudFillTex);
            GUI.color = Color.white;

            GUI.DrawTexture(cardRect, selected ? hudSelectedCardTex : hudCardBgTex);

            GUI.color = m.accent;
            GUI.DrawTexture(new Rect(cx, cardY, cardW, 5f), hudFillTex);
            GUI.color = Color.white;

            if (GUI.Button(cardRect, GUIContent.none, GUIStyle.none))
            {
                SetShotStyle(m.style);
            }

            GUIStyle cardTitle = new GUIStyle(GUI.skin.label);
            if (cachedHudFont != null) cardTitle.font = cachedHudFont;
            cardTitle.fontSize = 18;
            cardTitle.fontStyle = FontStyle.Bold;
            cardTitle.alignment = TextAnchor.MiddleCenter;

            DrawShadowedLabel(
                new Rect(cx + 8f, cardY + 14f, cardW - 16f, 28f),
                $"{m.keyBadge} {m.title}",
                cardTitle,
                m.accent
            );

            GUIStyle cardDesc = new GUIStyle(GUI.skin.label);
            if (cachedHudFont != null) cardDesc.font = cachedHudFont;
            cardDesc.fontSize = 15;
            cardDesc.fontStyle = FontStyle.Bold;
            cardDesc.alignment = TextAnchor.MiddleCenter;

            DrawShadowedLabel(
                new Rect(cx + 8f, cardY + 50f, cardW - 16f, 60f),
                m.tagline,
                cardDesc,
                new Color(0.96f, 0.90f, 0.76f)
            );

            GUIStyle selBadge = new GUIStyle(GUI.skin.label);
            if (cachedHudFont != null) selBadge.font = cachedHudFont;
            selBadge.fontSize = 13;
            selBadge.fontStyle = FontStyle.Bold;
            selBadge.alignment = TextAnchor.MiddleCenter;

            DrawShadowedLabel(
                new Rect(cx + 8f, cardY + cardH - 28f, cardW - 16f, 24f),
                selected ? "★ CHOSEN ★" : "Click or Press Key",
                selBadge,
                selected ? new Color(0.62f, 0.92f, 0.68f) : new Color(0.76f, 0.69f, 0.56f)
            );
        }

        float btnW = 340f;
        float btnH = 50f;
        float btnX = px + (pw - btnW) * 0.5f;
        float btnY = py + ph - 74f;
        Rect btnRect = new Rect(btnX, btnY, btnW, btnH);

        GUI.color = new Color(0.54f, 0.84f, 0.62f, 0.95f);
        GUI.DrawTexture(new Rect(btnX - 2f, btnY - 2f, btnW + 4f, btnH + 4f), hudFillTex);
        GUI.color = new Color(0.16f, 0.28f, 0.18f, 0.98f);
        GUI.DrawTexture(btnRect, hudFillTex);
        GUI.color = Color.white;

        if (GUI.Button(btnRect, GUIContent.none, GUIStyle.none))
        {
            CloseStartPopup();
        }

        GUIStyle btnStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) btnStyle.font = cachedHudFont;
        btnStyle.fontSize = 19;
        btnStyle.fontStyle = FontStyle.Bold;
        btnStyle.alignment = TextAnchor.MiddleCenter;

        DrawShadowedLabel(
            btnRect,
            "START MATCH  [ENTER / SPACE]",
            btnStyle,
            new Color(0.98f, 0.95f, 0.84f)
        );
    }

    private void DrawWinnerPopup(float scale, float p1Accumulated, float p2Accumulated)
    {
        float logicalW = Screen.width / scale;
        float logicalH = Screen.height / scale;

        float elapsed = winnerPopupOpenTime >= 0f ? Mathf.Max(0f, Time.unscaledTime - winnerPopupOpenTime) : 1f;
        float popProgress = Mathf.Clamp01(elapsed / 0.28f);
        float easedPop = 1f - Mathf.Pow(1f - popProgress, 3f);
        float popScale = Mathf.Lerp(0.84f, 1.0f, easedPop);
        float bobOffset = Mathf.Sin(elapsed * 4.5f) * 4f;
        float shimmerPulse = 0.70f + 0.30f * Mathf.Sin(elapsed * 6f);

        GUI.DrawTexture(new Rect(0f, 0f, logicalW, logicalH), hudDimTex);

        float baseW = 660f;
        float baseH = 365f;
        float pw = baseW * popScale;
        float ph = baseH * popScale;
        float px = (logicalW - pw) * 0.5f;
        float py = (logicalH - ph) * 0.5f + bobOffset * 0.4f;

        string p1Label = GetPlayerName(1);
        string p2Label = GetPlayerName(2);
        int reqApples = Mathf.Max(3, applesInRowForInstantWin);

        string crownBadge;
        string bannerTitle;
        string subReason;
        Color accentColor;

        if (instantWinPlayer > 0)
        {
            string winName = GetPlayerName(instantWinPlayer);
            float winDandas = instantWinPlayer == 1 ? p1Accumulated : p2Accumulated;
            crownBadge = "✦  3-APPLE COURTYARD STREAK  ✦";
            bannerTitle = $"{winName.ToUpper()} WINS!";
            subReason = $"{reqApples} apples in a row ({winDandas:F1} Dandas)";
            accentColor = new Color(0.54f, 0.88f, 0.64f);
        }
        else if (Mathf.Abs(p1Accumulated - p2Accumulated) < 0.01f)
        {
            crownBadge = "✦  COURTYARD DRAW  ✦";
            bannerTitle = "IT'S A TIE!";
            subReason = $"Both finished at {p1Accumulated:F1} Dandas";
            accentColor = new Color(0.96f, 0.78f, 0.36f);
        }
        else
        {
            int winnerIdx = p1Accumulated > p2Accumulated ? 1 : 2;
            string winName = GetPlayerName(winnerIdx);
            float winDandas = Mathf.Max(p1Accumulated, p2Accumulated);
            crownBadge = "✦  COURTYARD CHAMPION  ✦";
            bannerTitle = $"{winName.ToUpper()} WINS!";
            subReason = $"Reached {winDandas:F1} Dandas (Goal: {targetWinDandas:F0})";
            accentColor = new Color(0.54f, 0.88f, 0.64f);
        }

        GUI.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.85f * shimmerPulse);
        GUI.DrawTexture(new Rect(px - 5f * popScale, py - 5f * popScale, pw + 10f * popScale, ph + 10f * popScale), hudFillTex);
        GUI.color = Color.white;

        GUI.DrawTexture(new Rect(px - 2f * popScale, py - 2f * popScale, pw + 4f * popScale, ph + 4f * popScale), hudInnerBorderTex);
        GUI.DrawTexture(new Rect(px, py, pw, ph), hudCardBgTex);

        GUI.color = accentColor;
        GUI.DrawTexture(new Rect(px + 18f * popScale, py + 12f * popScale, pw - 36f * popScale, 3f * popScale), hudFillTex);
        GUI.color = Color.white;

        GUIStyle badgeStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) badgeStyle.font = cachedHudFont;
        badgeStyle.fontSize = Mathf.RoundToInt(15 * popScale);
        badgeStyle.fontStyle = FontStyle.Bold;
        badgeStyle.alignment = TextAnchor.MiddleCenter;

        DrawShadowedLabel(
            new Rect(px + 20f * popScale, py + (22f + bobOffset * 0.4f) * popScale, pw - 40f * popScale, 24f * popScale),
            crownBadge,
            badgeStyle,
            new Color(0.96f, 0.82f, 0.42f)
        );

        GUIStyle winStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) winStyle.font = cachedHudFont;
        winStyle.fontSize = Mathf.RoundToInt(34 * popScale);
        winStyle.fontStyle = FontStyle.Bold;
        winStyle.alignment = TextAnchor.MiddleCenter;

        DrawShadowedLabel(
            new Rect(px + 20f * popScale, py + 50f * popScale, pw - 40f * popScale, 44f * popScale),
            bannerTitle,
            winStyle,
            accentColor
        );

        GUIStyle reasonStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) reasonStyle.font = cachedHudFont;
        reasonStyle.fontSize = Mathf.RoundToInt(16 * popScale);
        reasonStyle.fontStyle = FontStyle.Bold;
        reasonStyle.alignment = TextAnchor.MiddleCenter;

        DrawShadowedLabel(
            new Rect(px + 24f * popScale, py + 98f * popScale, pw - 48f * popScale, 28f * popScale),
            subReason,
            reasonStyle,
            new Color(0.98f, 0.92f, 0.78f)
        );

        float scoreCardY = py + 142f * popScale;
        float cardW = (pw - 76f * popScale) * 0.5f;
        float cardH = 84f * popScale;

        bool p1Won = (instantWinPlayer == 1) || (instantWinPlayer == 0 && p1Accumulated > p2Accumulated + 0.005f);
        bool p2Won = (instantWinPlayer == 2) || (instantWinPlayer == 0 && p2Accumulated > p1Accumulated + 0.005f);

        Rect leftCard = new Rect(px + 28f * popScale, scoreCardY, cardW, cardH);
        Rect rightCard = new Rect(px + 48f * popScale + cardW, scoreCardY, cardW, cardH);

        GUI.color = p1Won ? accentColor : new Color(0.62f, 0.82f, 0.56f, 0.45f);
        GUI.DrawTexture(new Rect(leftCard.x - 2f, leftCard.y - 2f, leftCard.width + 4f, leftCard.height + 4f), hudFillTex);
        GUI.color = p2Won ? accentColor : new Color(0.62f, 0.82f, 0.56f, 0.45f);
        GUI.DrawTexture(new Rect(rightCard.x - 2f, rightCard.y - 2f, rightCard.width + 4f, rightCard.height + 4f), hudFillTex);
        GUI.color = Color.white;

        GUI.DrawTexture(leftCard, p1Won ? hudSelectedCardTex : hudCardBgTex);
        GUI.DrawTexture(rightCard, p2Won ? hudSelectedCardTex : hudCardBgTex);

        GUIStyle pCardStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) pCardStyle.font = cachedHudFont;
        pCardStyle.fontSize = Mathf.RoundToInt(18 * popScale);
        pCardStyle.fontStyle = FontStyle.Bold;
        pCardStyle.alignment = TextAnchor.MiddleCenter;

        DrawShadowedLabel(
            new Rect(leftCard.x + 8f, leftCard.y + 8f * popScale, leftCard.width - 16f, 26f * popScale),
            p1Won ? $"★ {p1Label}" : p1Label,
            pCardStyle,
            new Color(0.96f, 0.78f, 0.36f)
        );
        DrawShadowedLabel(
            new Rect(leftCard.x + 8f, leftCard.y + 40f * popScale, leftCard.width - 16f, 32f * popScale),
            $"{p1Accumulated:F1} Dandas",
            pCardStyle,
            Color.white
        );

        DrawShadowedLabel(
            new Rect(rightCard.x + 8f, rightCard.y + 8f * popScale, rightCard.width - 16f, 26f * popScale),
            p2Won ? $"★ {p2Label}" : p2Label,
            pCardStyle,
            new Color(0.54f, 0.84f, 0.62f)
        );
        DrawShadowedLabel(
            new Rect(rightCard.x + 8f, rightCard.y + 40f * popScale, rightCard.width - 16f, 32f * popScale),
            $"{p2Accumulated:F1} Dandas",
            pCardStyle,
            Color.white
        );

        float btnW = 320f * popScale;
        float btnH = 48f * popScale;
        float btnX = px + (pw - btnW) * 0.5f;
        float btnY = py + ph - 72f * popScale;
        Rect btnRect = new Rect(btnX, btnY, btnW, btnH);

        GUI.color = new Color(0.54f, 0.84f, 0.62f, 0.95f);
        GUI.DrawTexture(new Rect(btnX - 2f, btnY - 2f, btnW + 4f, btnH + 4f), hudFillTex);
        GUI.color = new Color(0.16f, 0.28f, 0.18f, 0.98f);
        GUI.DrawTexture(btnRect, hudFillTex);
        GUI.color = Color.white;

        if (GUI.Button(btnRect, GUIContent.none, GUIStyle.none))
        {
            // Start fresh match immediately without reopening the start choice pop-up
            StartFreshMatch(false);
        }

        GUIStyle btnStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) btnStyle.font = cachedHudFont;
        btnStyle.fontSize = Mathf.RoundToInt(19 * popScale);
        btnStyle.fontStyle = FontStyle.Bold;
        btnStyle.alignment = TextAnchor.MiddleCenter;

        DrawShadowedLabel(
            btnRect,
            "PLAY AGAIN  [R]",
            btnStyle,
            new Color(0.98f, 0.95f, 0.84f)
        );
    }

    void OnGUI()
    {
        EnsureVintageHudResources();

        float scale = Mathf.Clamp(Screen.height / 860f, 1.0f, 1.35f);
        Matrix4x4 prevMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

        // Compact Vertical Top-Left HUD Card (leaves center & right open to aim and hit)
        float x = 18f;
        float y = 18f;
        float w = 310f;
        float h = 334f;

        GUI.DrawTexture(new Rect(x - 3f, y - 3f, w + 6f, h + 6f), hudOuterFrameTex);
        GUI.DrawTexture(new Rect(x - 1.5f, y - 1.5f, w + 3f, h + 3f), hudInnerBorderTex);
        GUI.DrawTexture(new Rect(x, y, w, h), hudCardBgTex);

        Color styleAccent = currentStyle == ShotStyle.HighLob
            ? new Color(0.54f, 0.84f, 0.62f, 1f)
            : (currentStyle == ShotStyle.LowSkimmer
                ? new Color(0.94f, 0.48f, 0.25f, 1f)
                : new Color(0.96f, 0.78f, 0.36f, 1f));

        GUI.color = styleAccent;
        GUI.DrawTexture(new Rect(x, y, 6f, h), hudFillTex);
        GUI.color = Color.white;

        int maxTurns = Mathf.Max(1, chancesPerTurn);
        int reqApples = Mathf.Max(3, applesInRowForInstantWin);
        float baseDandasPreview;
        float shotDandaDelta = (isLaunched && !currentShotBanked)
            ? ComputeCurrentShotDandaDelta(out baseDandasPreview)
            : 0f;
        float p1Accumulated = GetLiveAccumulatedTotal(1);
        float p2Accumulated = GetLiveAccumulatedTotal(2);
        string p1Label = GetPlayerName(1);
        string p2Label = GetPlayerName(2);
        string activePlayerLabel = GetPlayerName(currentPlayer);

        GUIStyle vHeader = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) vHeader.font = cachedHudFont;
        vHeader.fontSize = 18;
        vHeader.fontStyle = FontStyle.Bold;

        string statusLine = !isLaunched
            ? (isAiming ? "AIMING" : "READY")
            : (isSettled ? "LOCKED" : "IN FLIGHT");
        string bonusTag = extraChancesGrantQueuedThisShot > 0 ? " +1 TURN" : "";

        DrawShadowedLabel(
            new Rect(x + 16f, y + 12f, w - 28f, 26f),
            $"{activePlayerLabel} • T{currentChance}/{maxTurns}{bonusTag} ({statusLine})",
            vHeader,
            new Color(0.99f, 0.92f, 0.74f)
        );

        GUIStyle vRow = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) vRow.font = cachedHudFont;
        vRow.fontSize = 15;
        vRow.fontStyle = FontStyle.Bold;

        string sign = shotDandaDelta >= 0f ? "+" : "";
        DrawShadowedLabel(
            new Rect(x + 16f, y + 40f, w - 28f, 24f),
            $"Shot: {sign}{shotDandaDelta:F1} Dandas   •   Apples: {consecutiveApplesHit}/{reqApples}",
            vRow,
            new Color(0.98f, 0.84f, 0.44f)
        );

        DrawShadowedLabel(
            new Rect(x + 16f, y + 64f, w - 28f, 24f),
            $"{p1Label}: {p1Accumulated:F1}   |   {p2Label}: {p2Accumulated:F1}",
            vRow,
            new Color(0.66f, 0.90f, 0.70f)
        );

        DrawShadowedLabel(
            new Rect(x + 16f, y + 88f, w - 28f, 24f),
            $"Goal: {targetWinDandas:F0} Dandas",
            vRow,
            new Color(0.88f, 0.80f, 0.64f)
        );

        string styleName = currentStyle == ShotStyle.LowSkimmer
            ? "Low Skimmer"
            : (currentStyle == ShotStyle.HighLob ? "High Lob" : "Standard Drive");

        DrawShadowedLabel(
            new Rect(x + 16f, y + 116f, w - 28f, 24f),
            $"{styleName}  •  Loft {(currentLoft * 100f):F0}%",
            vRow,
            styleAccent
        );

        // Power Meter Row
        float barX = x + 16f;
        float barY = y + 144f;
        float barW = w - 84f;
        float barH = 18f;

        GUI.color = new Color(0.62f, 0.82f, 0.56f, 0.85f);
        GUI.DrawTexture(new Rect(barX - 1.5f, barY - 1.5f, barW + 3f, barH + 3f), hudFillTex);

        GUI.color = new Color(0.09f, 0.05f, 0.03f, 0.96f);
        GUI.DrawTexture(new Rect(barX, barY, barW, barH), hudFillTex);

        Color powerColor = Color.Lerp(
            new Color(0.62f, 0.84f, 0.54f),
            new Color(0.95f, 0.46f, 0.24f),
            currentPower
        );
        GUI.color = powerColor;
        GUI.DrawTexture(new Rect(barX, barY, barW * Mathf.Clamp01(currentPower), barH), hudFillTex);
        GUI.color = Color.white;

        GUIStyle pctStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) pctStyle.font = cachedHudFont;
        pctStyle.fontSize = 15;
        pctStyle.fontStyle = FontStyle.Bold;
        pctStyle.alignment = TextAnchor.MiddleRight;

        DrawShadowedLabel(
            new Rect(barX + barW + 6f, barY - 2f, 58f, 22f),
            $"{(currentPower * 100f):F0}%",
            pctStyle,
            new Color(0.99f, 0.92f, 0.74f)
        );

        GUIStyle vTip = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) vTip.font = cachedHudFont;
        vTip.fontSize = 13;
        vTip.fontStyle = FontStyle.Bold;

        DrawShadowedLabel(
            new Rect(x + 16f, y + 170f, w - 28f, 38f),
            dominoBannerText,
            vTip,
            new Color(0.95f, 0.85f, 0.58f)
        );

        GUI.color = new Color(0.62f, 0.82f, 0.56f, 0.45f);
        GUI.DrawTexture(new Rect(x + 16f, y + 214f, w - 32f, 1.5f), hudFillTex);
        GUI.color = Color.white;

        string rPrompt = isMatchOver
            ? "[R] New Match"
            : (extraChancesGrantQueuedThisShot > 0
                ? "[R] Extra Turn"
                : (currentChance < maxTurns ? $"[R] Turn {currentChance + 1}/{maxTurns}" : "[R] Switch Player"));

        DrawShadowedLabel(new Rect(x + 16f, y + 222f, w - 28f, 22f), "L-Drag: Look  •  Hold R-Click: Power", vTip, new Color(0.92f, 0.85f, 0.70f));
        DrawShadowedLabel(new Rect(x + 16f, y + 244f, w - 28f, 22f), "1/2/3 or Scroll: Shot Style", vTip, new Color(0.92f, 0.85f, 0.70f));
        DrawShadowedLabel(new Rect(x + 16f, y + 266f, w - 28f, 22f), "W/S or Up/Down: Loft Angle", vTip, new Color(0.92f, 0.85f, 0.70f));
        DrawShadowedLabel(new Rect(x + 16f, y + 288f, w - 28f, 22f), rPrompt, vTip, new Color(0.66f, 0.90f, 0.70f));

        if (isPopupOpen)
        {
            DrawStartMatchPopup(scale);
        }
        else if (isMatchOver)
        {
            DrawWinnerPopup(scale, p1Accumulated, p2Accumulated);
        }
        else if (showMissedPopup)
        {
            DrawMissedShotPopup(scale);
        }

        GUI.matrix = prevMatrix;
    }
}