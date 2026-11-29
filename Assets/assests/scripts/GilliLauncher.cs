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
    public bool useOwnStartPopup = false;
    public bool reopenStartSelectionOnRestart = true;

    [Header("Right-Click Power Pop-Up")]
    public bool showRightClickPowerPopup = true;
    public bool keepPowerPopupThroughoutMatch = true;
    public float rightClickPowerPopupDuration = 4.8f;

    [Header("Ready Position Relative to Camera Look")]
    public bool followCameraWhenReady = true;
    public Vector3 readyOffsetFromCamera = new Vector3(-0.18f, -0.35f, 1.05f);
    public Vector3 readyRotationOffset = new Vector3(90f, 0f, 0f);
    public float readyFollowSmoothness = 22f;

    [Header("Launch Force & Angle Variations")]
    public float minLaunchForce = 2.0f;
    public float maxLaunchForce = 7.5f;
    public float chargeSpeed = 0.72f;
    [Range(0.06f, 0.85f)] public float baseLoft = 0.38f;
    [Range(0.25f, 1.35f)] public float highLobLoft = 1.05f;
    [Range(0.4f, 1.4f)] public float highLobForceScale = 0.78f;
    public float angleAdjustSpeed = 0.65f;
    public float highLobLoftAdjustSpeed = 0.24f;
    [Range(0.1f, 1f)] public float highLobChargeSpeedScale = 0.72f;
    public float gilliMass = 0.45f;

    [Header("Mouse & Touch Aim Adjustment")]
    public bool enableMouseAimAdjust = true;
    public bool requireMouseButtonForMouseAim = true;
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
    public float appleCatchRadius = 0.22f;
    public float appleMagnetPullRadius = 0.22f;
    public float appleMagnetPullForce = 0f;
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
    [Range(0f, 1f)] public float strikeVariationAmount = 0.45f;
    public float sideCurveStrength = 1.4f;

    [Header("Ground Lock Behavior")]
    public bool freezeImmediatelyOnGroundTouch = true;

    [Header("Trajectory Arc Preview")]
    public int arcSegments = 12;
    public float arcTimeStep = 0.025f;
    public float arcWidth = 0.025f;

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
    private DominoProtocolManager protocolManager;
    private TreeAppleTarget[] cachedAppleTargets;
    private float nextAppleCacheRefreshTime = 0f;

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

    private float nextShotForceModifier = 1f;
    private float nextShotSpinModifier = 1f;
    private float activeSpeedBoostModifier = 1f;
    private bool nextShotLocksLowSkimmer = false;
    private int extraChancesGrantQueuedThisShot = 0;
    private int extraChancesUsedThisTurn = 0;
    private int consecutiveApplesHit = 0;
    private int instantWinPlayer = 0;
    private string dominoBannerText = "APPLE MODE: Hit the apples on the RIGHT side • 3 in a row = WIN";

    private bool showMissedPopup = false;
    private float missedPopupStartTime = -1f;
    private string missedPopupDetail = "-10 Dandas Penalty • Hit the apples on the RIGHT side";

    private bool showPowerTipPopup = false;
    private float powerTipStartTime = -1f;

    private string player1Name = "Player 1";
    private string player2Name = "Player 2";

    private bool matchStarted = false;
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

    private Texture2D hudOuterFrameTex;
    private Texture2D hudInnerBorderTex;
    private Texture2D hudCardBgTex;
    private Texture2D hudFillTex;
    private Texture2D hudDimTex;
    private Texture2D hudSelectedCardTex;
    private Font cachedHudFont;

    private GUIStyle cachedLeftLabelStyle;
    private GUIStyle cachedCenterLabelStyle;
    private GUIStyle cachedRightLabelStyle;

    private bool HasActiveExternalManager()
    {
        if (protocolManager == null)
        {
            protocolManager = Object.FindAnyObjectByType<DominoProtocolManager>();
        }
        return protocolManager != null && protocolManager.isActiveAndEnabled;
    }

    private bool IsWaitingOnExternalStartPopup()
    {
        return HasActiveExternalManager() && protocolManager.isStartPopupOpen;
    }

    public void HandleExternalRestart(bool openSelectionPopup)
    {
        bool openOwnPopup = openSelectionPopup && !HasActiveExternalManager();
        StartFreshMatch(openOwnPopup, beginTurnImmediately: !openOwnPopup && !HasActiveExternalManager());
    }

    private void TriggerRestartFromEndScreen()
    {
        if (HasActiveExternalManager())
        {
            protocolManager.RestartMatchFromPlayAgain();
            return;
        }

        bool openOwnPopup = reopenStartSelectionOnRestart;
        StartFreshMatch(openOwnPopup, beginTurnImmediately: !openOwnPopup);
    }

    private void TriggerRightClickPowerPopup()
    {
        if (!showRightClickPowerPopup) return;
        showPowerTipPopup = true;
        powerTipStartTime = Time.unscaledTime;
    }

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
        if (!enableDominoProtocol) return;
        showMissedPopup = true;
        missedPopupStartTime = Time.unscaledTime;
        missedPopupDetail = $"-{appleMissPenaltyDandas:F0} Dandas • Hit apples on the RIGHT (+{dandasEarned:F1})";
    }

    private void BeginMatchOver()
    {
        if (isMatchOver) return;
        isMatchOver = true;
        isAiming = false;
        showMissedPopup = false;
        showPowerTipPopup = false;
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

    private bool IsChargePressedDown()
    {
        if (Input.GetMouseButtonDown(1)) return true;
        if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
        {
            Vector2 pos = Input.GetTouch(0).position;
            if (pos.x < 450f && pos.y > Screen.height - 440f) return false;
            return true;
        }
        return false;
    }

    private bool IsChargeHeld()
    {
        if (Input.GetMouseButton(1)) return true;
        if (Input.touchCount > 0)
        {
            TouchPhase p = Input.GetTouch(0).phase;
            return p == TouchPhase.Moved || p == TouchPhase.Stationary;
        }
        return false;
    }

    private bool IsChargeReleased()
    {
        if (Input.GetMouseButtonUp(1)) return true;
        if (Input.touchCount > 0)
        {
            TouchPhase p = Input.GetTouch(0).phase;
            return p == TouchPhase.Ended || p == TouchPhase.Canceled;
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
        protocolManager = Object.FindAnyObjectByType<DominoProtocolManager>();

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

        bool waitingForManager = HasActiveExternalManager() && protocolManager.showStartPopup;
        bool openOwnPopup = useOwnStartPopup && showStartPopup && !waitingForManager;
        StartFreshMatch(openOwnPopup, beginTurnImmediately: !waitingForManager && !openOwnPopup);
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

        if (IsWaitingOnExternalStartPopup())
        {
            matchStarted = false;
            showPowerTipPopup = false;
            return;
        }

        if (!matchStarted && !isPopupOpen && !isMatchOver)
        {
            matchStarted = true;
            currentPlayer = 1;
            currentChance = 1;
            ResetGilliForNextShot();
            TriggerRightClickPowerPopup();
        }

        if (showMissedPopup && Time.unscaledTime - missedPopupStartTime >= missedPopupDuration)
        {
            showMissedPopup = false;
        }

        if (showRightClickPowerPopup && matchStarted && !isPopupOpen && !isMatchOver)
        {
            if (keepPowerPopupThroughoutMatch)
            {
                showPowerTipPopup = true;
            }
            else if (Time.unscaledTime - powerTipStartTime >= rightClickPowerPopupDuration)
            {
                showPowerTipPopup = false;
            }
        }
        else if (!matchStarted || isPopupOpen || isMatchOver)
        {
            showPowerTipPopup = false;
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
                TriggerRestartFromEndScreen();
            }
            else
            {
                AdvanceChanceOrTurn();
            }
            return;
        }

        if (isMatchOver || !matchStarted) return;

        if (!isLaunched)
        {
            HandleShotStyleAndAngleInputs();
            UpdateAimDirectionFromView();

            if (IsChargePressedDown())
            {
                isAiming = true;
                currentPower = 0f;
                if (aimLine != null) aimLine.enabled = true;
                UpdateTrajectoryArcVisual();
            }

            if (isAiming && IsChargeHeld())
            {
                float activeChargeSpeed = (currentStyle == ShotStyle.HighLob
                    ? chargeSpeed * highLobChargeSpeedScale
                    : chargeSpeed) * activeSpeedBoostModifier;
                currentPower = Mathf.MoveTowards(currentPower, 1f, activeChargeSpeed * Time.deltaTime);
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

            if (isAiming && IsChargeReleased())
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
        matchStarted = true;
        currentPlayer = 1;
        currentChance = 1;
        isAiming = false;
        currentPower = 0f;
        if (aimLine != null) aimLine.enabled = false;
        ResetGilliForNextShot();
        TriggerRightClickPowerPopup();
    }

    private bool IsAppleOrTreeTargetCollider(Collider col)
    {
        if (!enableDominoProtocol || col == null) return false;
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

    private TreeAppleTarget[] GetCachedAppleTargets()
    {
        if (cachedAppleTargets == null || Time.unscaledTime >= nextAppleCacheRefreshTime)
        {
            cachedAppleTargets = Object.FindObjectsByType<TreeAppleTarget>();
            nextAppleCacheRefreshTime = Time.unscaledTime + 1.5f;
        }
        return cachedAppleTargets;
    }

    private void CheckNearbyAppleTargetsDuringFlight()
    {
        if (!enableDominoProtocol || !isLaunched || isSettled || hitAppleThisShot) return;

        TreeAppleTarget[] apples = GetCachedAppleTargets();
        if (apples == null) return;

        float catchR = Mathf.Max(0.15f, appleCatchRadius);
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
            else if (pullR > catchR && appleMagnetPullForce > 0.01f && dist <= pullR && dist > 0.01f && !rb.isKinematic)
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

        nextShotForceModifier = treeExtraShotForceScale * activeSpeedBoostModifier;
        nextShotSpinModifier = treeExtraShotSpinBoost;
        nextShotLocksLowSkimmer = false;

        dominoBannerText = $"APPLE {consecutiveApplesHit}/{requiredStreak}! Hit more on the RIGHT ({targetLabel})";
    }

    private void EvaluateDominoChain(float rawDandas, Collider hitCollider)
    {
        if (hasEvaluatedDominoForShot) return;
        hasEvaluatedDominoForShot = true;

        if (!enableDominoProtocol)
        {
            activeShotMultiplier = 1f;
            nextShotForceModifier = 1f;
            nextShotSpinModifier = 1f;
            nextShotLocksLowSkimmer = false;
            lockedDandas = Mathf.Min(maxDandaPerShot, Mathf.Max(0f, rawDandas));
            dominoBannerText = $"CASUAL DANDA: +{lockedDandas:F1} Dandas banked!";
            return;
        }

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
            nextShotForceModifier = hazardNextForcePenalty;
            nextShotSpinModifier = 1f;
            nextShotLocksLowSkimmer = true;
        }
        else if (hitBonusCollider || rawDandas >= effectiveStreakFloor || (currentStyle == ShotStyle.HighLob && rawDandas >= effectiveStreakFloor * 0.75f))
        {
            activeShotMultiplier = hotStreakDandaMultiplier;
            nextShotForceModifier = hotStreakNextForceBonus;
            nextShotSpinModifier = 1f;
            nextShotLocksLowSkimmer = false;
        }
        else
        {
            activeShotMultiplier = 1f;
            nextShotForceModifier = 1f;
            nextShotSpinModifier = 1f;
            nextShotLocksLowSkimmer = false;
        }

        dominoBannerText = $"MISSED! Hit apples on the RIGHT • -{appleMissPenaltyDandas:F0} Dandas";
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

        bool allowLookAround = enableMouseAimAdjust &&
            (!requireMouseButtonForMouseAim || Input.GetMouseButton(0));

        if (allowLookAround)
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

        if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Moved)
        {
            Vector2 delta = Input.GetTouch(0).deltaPosition;
            aimYawOffset = Mathf.Clamp(aimYawOffset + delta.x * 0.12f, -maxAimYawOffset, maxAimYawOffset);
            currentLoft = Mathf.Clamp(currentLoft + delta.y * 0.0025f, minLoftAngle, maxLoftAngle);
            changedAngle = true;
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
        if (!matchStarted || isPopupOpen || isMatchOver) return;

        if (!isLaunched && followCameraWhenReady && activeCam != null)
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

        if (!enableDominoProtocol)
        {
            return baseShotDandas;
        }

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

        if (enableDominoProtocol && !hitAppleThisShot)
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

    private void StartFreshMatch(bool openPopup, bool beginTurnImmediately)
    {
        matchStarted = beginTurnImmediately;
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
        showPowerTipPopup = false;
        currentShotBanked = false;
        isMatchOver = false;
        winnerPopupOpenTime = -1f;
        isPopupOpen = openPopup;
        p1TotalDandas = 0f;
        p2TotalDandas = 0f;
        nextShotForceModifier = 1f;
        nextShotSpinModifier = 1f;
        nextShotLocksLowSkimmer = false;
        dominoBannerText = $"APPLE MODE: Hit apples on the RIGHT side • {Mathf.Max(3, applesInRowForInstantWin)} in a row = WIN";
        ResetGilliForNextShot();

        if (matchStarted && !isPopupOpen)
        {
            TriggerRightClickPowerPopup();
        }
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

        if (rb != null)
        {
            rb.linearDamping = airLinearDamping;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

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

    private GUIStyle GetStyledLabel(int fontSize, TextAnchor alignment, bool wrap = false)
    {
        GUIStyle style;
        if (alignment == TextAnchor.MiddleCenter)
        {
            if (cachedCenterLabelStyle == null) cachedCenterLabelStyle = new GUIStyle(GUI.skin.label);
            style = cachedCenterLabelStyle;
        }
        else if (alignment == TextAnchor.MiddleRight)
        {
            if (cachedRightLabelStyle == null) cachedRightLabelStyle = new GUIStyle(GUI.skin.label);
            style = cachedRightLabelStyle;
        }
        else
        {
            if (cachedLeftLabelStyle == null) cachedLeftLabelStyle = new GUIStyle(GUI.skin.label);
            style = cachedLeftLabelStyle;
        }

        if (cachedHudFont != null) style.font = cachedHudFont;
        style.fontSize = fontSize;
        style.fontStyle = FontStyle.Bold;
        style.alignment = alignment;
        style.wordWrap = wrap;
        return style;
    }

    private void EnsureVintageHudResources()
    {
        if (hudOuterFrameTex == null) hudOuterFrameTex = MakeFlatTexture(new Color(0.54f, 0.72f, 0.50f, 0.96f));
        if (hudInnerBorderTex == null) hudInnerBorderTex = MakeFlatTexture(new Color(0.86f, 0.67f, 0.34f, 0.90f));
        if (hudCardBgTex == null) hudCardBgTex = MakeFlatTexture(new Color(0.18f, 0.10f, 0.07f, 0.94f));
        if (hudFillTex == null) hudFillTex = MakeFlatTexture(Color.white);
        if (hudDimTex == null) hudDimTex = MakeFlatTexture(new Color(0.06f, 0.03f, 0.02f, 0.56f));
        if (hudSelectedCardTex == null) hudSelectedCardTex = MakeFlatTexture(new Color(0.24f, 0.22f, 0.13f, 0.98f));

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

    private void DrawRightClickPowerPopup(float scale)
    {
        if (!showRightClickPowerPopup || !matchStarted || isPopupOpen || isMatchOver) return;

        float logicalW = Screen.width / scale;
        float logicalH = Screen.height / scale;

        float w = Mathf.Min(540f, logicalW - 32f);
        float h = 84f;
        float x = (logicalW - w) * 0.5f;
        float y = logicalH - h - 22f;

        Color tipAccent = new Color(0.96f, 0.78f, 0.36f);

        GUI.color = tipAccent;
        GUI.DrawTexture(new Rect(x - 3f, y - 3f, w + 6f, h + 6f), hudFillTex);
        GUI.color = Color.white;

        GUI.DrawTexture(new Rect(x - 1.5f, y - 1.5f, w + 3f, h + 3f), hudInnerBorderTex);
        GUI.DrawTexture(new Rect(x, y, w, h), hudCardBgTex);

        DrawShadowedLabel(
            new Rect(x + 14f, y + 10f, w - 28f, 30f),
            "LONG PRESS RIGHT CLICK FOR MORE POWER",
            GetStyledLabel(18, TextAnchor.MiddleCenter, wrap: true),
            tipAccent
        );

        DrawShadowedLabel(
            new Rect(x + 14f, y + 42f, w - 28f, 28f),
            "Apple Mode: Hit apples on the RIGHT • Hold Left-Click to look around",
            GetStyledLabel(13, TextAnchor.MiddleCenter, wrap: true),
            new Color(0.66f, 0.90f, 0.70f)
        );
    }

    private void DrawMissedShotPopup(float scale)
    {
        if (!enableDominoProtocol) return;

        float logicalW = Screen.width / scale;
        float logicalH = Screen.height / scale;

        float w = 500f;
        float h = 104f;
        float x = (logicalW - w) * 0.5f;
        float y = logicalH * 0.22f;

        Color missAccent = new Color(0.96f, 0.45f, 0.28f);

        GUI.color = missAccent;
        GUI.DrawTexture(new Rect(x - 3.5f, y - 3.5f, w + 7f, h + 7f), hudFillTex);
        GUI.color = Color.white;

        GUI.DrawTexture(new Rect(x - 1.5f, y - 1.5f, w + 3f, h + 3f), hudInnerBorderTex);
        GUI.DrawTexture(new Rect(x, y, w, h), hudCardBgTex);

        DrawShadowedLabel(
            new Rect(x + 12f, y + 10f, w - 24f, 38f),
            "MISSED!",
            GetStyledLabel(29, TextAnchor.MiddleCenter),
            missAccent
        );

        DrawShadowedLabel(
            new Rect(x + 12f, y + 52f, w - 24f, 32f),
            missedPopupDetail,
            GetStyledLabel(15, TextAnchor.MiddleCenter, wrap: true),
            new Color(0.99f, 0.93f, 0.78f)
        );
    }

    private void DrawStartMatchPopup(float scale)
    {
        float logicalW = Screen.width / scale;
        float logicalH = Screen.height / scale;

        GUI.DrawTexture(new Rect(0f, 0f, logicalW, logicalH), hudDimTex);

        float pw = Mathf.Min(740f, logicalW - 40f);
        float ph = Mathf.Min(445f, logicalH - 40f);
        float px = (logicalW - pw) * 0.5f;
        float py = (logicalH - ph) * 0.5f;

        GUI.DrawTexture(new Rect(px - 4f, py - 4f, pw + 8f, ph + 8f), hudOuterFrameTex);
        GUI.DrawTexture(new Rect(px - 2f, py - 2f, pw + 4f, ph + 4f), hudInnerBorderTex);
        GUI.DrawTexture(new Rect(px, py, pw, ph), hudCardBgTex);

        GUI.color = new Color(0.62f, 0.82f, 0.56f, 0.65f);
        GUI.DrawTexture(new Rect(px + 16f, py + 12f, pw - 32f, 2f), hudFillTex);
        GUI.DrawTexture(new Rect(px + 16f, py + ph - 14f, pw - 32f, 2f), hudFillTex);
        GUI.color = Color.white;

        DrawShadowedLabel(
            new Rect(px + 20f, py + 20f, pw - 40f, 34f),
            "COURTYARD GILLI-DANDA",
            GetStyledLabel(25, TextAnchor.MiddleCenter),
            new Color(0.99f, 0.92f, 0.74f)
        );

        int maxTurns = Mathf.Max(1, chancesPerTurn);
        int reqApples = Mathf.Max(3, applesInRowForInstantWin);
        DrawShadowedLabel(
            new Rect(px + 24f, py + 58f, pw - 48f, 48f),
            $"Race to {targetWinDandas:F0} Dandas ({maxTurns} turns each). Hit {reqApples} apples on the RIGHT in a row to WIN!\nMiss an apple = -{appleMissPenaltyDandas:F0} Dandas + normal Danda distance.",
            GetStyledLabel(15, TextAnchor.MiddleCenter, wrap: true),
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
                tagline = "Hit apples on the RIGHT\nfor +1 chance & speed",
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

            DrawShadowedLabel(
                new Rect(cx + 8f, cardY + 14f, cardW - 16f, 28f),
                $"{m.keyBadge} {m.title}",
                GetStyledLabel(18, TextAnchor.MiddleCenter),
                m.accent
            );

            DrawShadowedLabel(
                new Rect(cx + 8f, cardY + 50f, cardW - 16f, 60f),
                m.tagline,
                GetStyledLabel(15, TextAnchor.MiddleCenter, wrap: true),
                new Color(0.96f, 0.90f, 0.76f)
            );

            DrawShadowedLabel(
                new Rect(cx + 8f, cardY + cardH - 28f, cardW - 16f, 24f),
                selected ? "★ CHOSEN ★" : "Click or Press Key",
                GetStyledLabel(13, TextAnchor.MiddleCenter),
                selected ? new Color(0.62f, 0.92f, 0.68f) : new Color(0.76f, 0.69f, 0.56f)
            );
        }

        float btnW = Mathf.Min(340f, pw - 48f);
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

        DrawShadowedLabel(
            btnRect,
            "START MATCH  [ENTER / SPACE]",
            GetStyledLabel(19, TextAnchor.MiddleCenter),
            new Color(0.98f, 0.95f, 0.84f)
        );
    }

    private void DrawWinnerPopup(float scale, float p1Accumulated, float p2Accumulated)
    {
        float logicalW = Screen.width / scale;
        float logicalH = Screen.height / scale;

        GUI.DrawTexture(new Rect(0f, 0f, logicalW, logicalH), hudDimTex);

        float pw = Mathf.Min(660f, logicalW - 40f);
        float ph = Mathf.Min(365f, logicalH - 40f);
        float px = (logicalW - pw) * 0.5f;
        float py = (logicalH - ph) * 0.5f;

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
            bannerTitle = $"WINNER! — {winName.ToUpper()}";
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
            bannerTitle = $"WINNER! — {winName.ToUpper()}";
            subReason = $"Reached {winDandas:F1} Dandas (Goal: {targetWinDandas:F0})";
            accentColor = new Color(0.54f, 0.88f, 0.64f);
        }

        GUI.color = accentColor;
        GUI.DrawTexture(new Rect(px - 5f, py - 5f, pw + 10f, ph + 10f), hudFillTex);
        GUI.color = Color.white;

        GUI.DrawTexture(new Rect(px - 2f, py - 2f, pw + 4f, ph + 4f), hudInnerBorderTex);
        GUI.DrawTexture(new Rect(px, py, pw, ph), hudCardBgTex);

        GUI.color = accentColor;
        GUI.DrawTexture(new Rect(px + 18f, py + 12f, pw - 36f, 3f), hudFillTex);
        GUI.color = Color.white;

        DrawShadowedLabel(
            new Rect(px + 20f, py + 22f, pw - 40f, 24f),
            crownBadge,
            GetStyledLabel(15, TextAnchor.MiddleCenter),
            new Color(0.96f, 0.82f, 0.42f)
        );

        DrawShadowedLabel(
            new Rect(px + 20f, py + 50f, pw - 40f, 44f),
            bannerTitle,
            GetStyledLabel(32, TextAnchor.MiddleCenter),
            accentColor
        );

        DrawShadowedLabel(
            new Rect(px + 24f, py + 98f, pw - 48f, 28f),
            subReason,
            GetStyledLabel(16, TextAnchor.MiddleCenter, wrap: true),
            new Color(0.98f, 0.92f, 0.78f)
        );

        float scoreCardY = py + 142f;
        float cardW = (pw - 76f) * 0.5f;
        float cardH = 84f;

        bool p1Won = (instantWinPlayer == 1) || (instantWinPlayer == 0 && p1Accumulated > p2Accumulated + 0.005f);
        bool p2Won = (instantWinPlayer == 2) || (instantWinPlayer == 0 && p2Accumulated > p2Accumulated + 0.005f);

        Rect leftCard = new Rect(px + 28f, scoreCardY, cardW, cardH);
        Rect rightCard = new Rect(px + 48f + cardW, scoreCardY, cardW, cardH);

        GUI.color = p1Won ? accentColor : new Color(0.62f, 0.82f, 0.56f, 0.45f);
        GUI.DrawTexture(new Rect(leftCard.x - 2f, leftCard.y - 2f, leftCard.width + 4f, leftCard.height + 4f), hudFillTex);
        GUI.color = p2Won ? accentColor : new Color(0.62f, 0.82f, 0.56f, 0.45f);
        GUI.DrawTexture(new Rect(rightCard.x - 2f, rightCard.y - 2f, rightCard.width + 4f, rightCard.height + 4f), hudFillTex);
        GUI.color = Color.white;

        GUI.DrawTexture(leftCard, p1Won ? hudSelectedCardTex : hudCardBgTex);
        GUI.DrawTexture(rightCard, p2Won ? hudSelectedCardTex : hudCardBgTex);

        GUIStyle pCardStyle = GetStyledLabel(18, TextAnchor.MiddleCenter);
        DrawShadowedLabel(new Rect(leftCard.x + 8f, leftCard.y + 8f, leftCard.width - 16f, 26f), p1Won ? $"★ {p1Label}" : p1Label, pCardStyle, new Color(0.96f, 0.78f, 0.36f));
        DrawShadowedLabel(new Rect(leftCard.x + 8f, leftCard.y + 40f, leftCard.width - 16f, 32f), $"{p1Accumulated:F1} Dandas", pCardStyle, Color.white);

        DrawShadowedLabel(new Rect(rightCard.x + 8f, rightCard.y + 8f, rightCard.width - 16f, 26f), p2Won ? $"★ {p2Label}" : p2Label, pCardStyle, new Color(0.54f, 0.84f, 0.62f));
        DrawShadowedLabel(new Rect(rightCard.x + 8f, rightCard.y + 40f, rightCard.width - 16f, 32f), $"{p2Accumulated:F1} Dandas", pCardStyle, Color.white);

        float btnW = Mathf.Min(320f, pw - 48f);
        float btnH = 48f;
        float btnX = px + (pw - btnW) * 0.5f;
        float btnY = py + ph - 72f;
        Rect btnRect = new Rect(btnX, btnY, btnW, btnH);

        GUI.color = new Color(0.54f, 0.84f, 0.62f, 0.95f);
        GUI.DrawTexture(new Rect(btnX - 2f, btnY - 2f, btnW + 4f, btnH + 4f), hudFillTex);
        GUI.color = new Color(0.16f, 0.28f, 0.18f, 0.98f);
        GUI.DrawTexture(btnRect, hudFillTex);
        GUI.color = Color.white;

        if (GUI.Button(btnRect, GUIContent.none, GUIStyle.none))
        {
            TriggerRestartFromEndScreen();
        }

        DrawShadowedLabel(
            btnRect,
            "PLAY AGAIN  [R]",
            GetStyledLabel(19, TextAnchor.MiddleCenter),
            new Color(0.98f, 0.95f, 0.84f)
        );
    }

    void OnGUI()
    {
        EnsureVintageHudResources();

        float scale = Mathf.Clamp(Screen.height / 860f, 1.0f, 1.35f);
        Matrix4x4 prevMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

        float x = 18f;
        float y = 18f;
        float w = 430f;
        float h = 388f;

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

        string statusLine = !matchStarted
            ? "SELECTING"
            : (!isLaunched
                ? (isAiming ? "AIMING" : "READY")
                : (isSettled ? "LOCKED" : "IN FLIGHT"));
        string bonusTag = extraChancesGrantQueuedThisShot > 0 ? " +1 TURN" : "";

        float innerX = x + 18f;
        float innerW = w - 36f;

        GUIStyle left17 = GetStyledLabel(17, TextAnchor.MiddleLeft, wrap: false);
        GUIStyle left14 = GetStyledLabel(14, TextAnchor.MiddleLeft, wrap: false);
        GUIStyle left12Wrap = GetStyledLabel(12, TextAnchor.MiddleLeft, wrap: true);
        GUIStyle left13 = GetStyledLabel(13, TextAnchor.MiddleLeft, wrap: false);

        DrawShadowedLabel(
            new Rect(innerX, y + 10f, innerW, 24f),
            $"{activePlayerLabel} • T{currentChance}/{maxTurns}{bonusTag} ({statusLine})",
            left17,
            new Color(0.99f, 0.92f, 0.74f)
        );

        string sign = shotDandaDelta >= 0f ? "+" : "";
        DrawShadowedLabel(
            new Rect(innerX, y + 35f, innerW, 22f),
            $"Shot: {sign}{shotDandaDelta:F1} Dandas  •  Apples: {consecutiveApplesHit}/{reqApples}",
            left14,
            new Color(0.98f, 0.84f, 0.44f)
        );

        DrawShadowedLabel(
            new Rect(innerX, y + 57f, innerW, 22f),
            $"{p1Label}: {p1Accumulated:F1}   |   {p2Label}: {p2Accumulated:F1}",
            left14,
            new Color(0.66f, 0.90f, 0.70f)
        );

        DrawShadowedLabel(
            new Rect(innerX, y + 79f, innerW, 22f),
            $"Goal: {targetWinDandas:F0} Dandas",
            left14,
            new Color(0.88f, 0.80f, 0.64f)
        );

        string styleName = currentStyle == ShotStyle.LowSkimmer
            ? "Low Skimmer"
            : (currentStyle == ShotStyle.HighLob ? "High Lob" : "Standard Drive");

        DrawShadowedLabel(
            new Rect(innerX, y + 104f, innerW, 22f),
            $"{styleName}  •  Loft {(currentLoft * 100f):F0}%",
            left14,
            styleAccent
        );

        float barX = innerX;
        float barY = y + 130f;
        float barW = innerW - 64f;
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

        DrawShadowedLabel(
            new Rect(barX + barW + 6f, barY - 2f, 58f, 22f),
            $"{(currentPower * 100f):F0}%",
            GetStyledLabel(15, TextAnchor.MiddleRight),
            new Color(0.99f, 0.92f, 0.74f)
        );

        DrawShadowedLabel(
            new Rect(innerX, y + 154f, innerW, 42f),
            dominoBannerText,
            left12Wrap,
            new Color(0.95f, 0.85f, 0.58f)
        );

        GUI.color = new Color(0.62f, 0.82f, 0.56f, 0.45f);
        GUI.DrawTexture(new Rect(innerX, y + 202f, innerW, 1.5f), hudFillTex);
        GUI.color = Color.white;

        string rPrompt = isMatchOver
            ? "[R] New Match / Reset"
            : (extraChancesGrantQueuedThisShot > 0
                ? "[R] Reset / Extra Turn"
                : (currentChance < maxTurns ? $"[R] Reset / Turn {currentChance + 1}/{maxTurns}" : "[R] Reset / Switch Player"));

        DrawShadowedLabel(new Rect(innerX, y + 210f, innerW, 22f), "Hold Left-Click: Look Around", left13, new Color(0.92f, 0.85f, 0.70f));
        DrawShadowedLabel(new Rect(innerX, y + 232f, innerW, 22f), "Hold Right-Click: Charge & Shoot", left13, new Color(0.92f, 0.85f, 0.70f));
        DrawShadowedLabel(new Rect(innerX, y + 254f, innerW, 22f), "1/2/3 or Scroll: Shot Style • W/S: Loft", left13, new Color(0.92f, 0.85f, 0.70f));
        DrawShadowedLabel(new Rect(innerX, y + 276f, innerW, 22f), "Touch Drag: Aim • Tap/Hold: Charge", left13, new Color(0.92f, 0.85f, 0.70f));
        DrawShadowedLabel(new Rect(innerX, y + 304f, innerW, 24f), rPrompt, left13, new Color(0.66f, 0.90f, 0.70f));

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
        else if (showPowerTipPopup)
        {
            DrawRightClickPowerPopup(scale);
        }

        GUI.matrix = prevMatrix;
    }
}