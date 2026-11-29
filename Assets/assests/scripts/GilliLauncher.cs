using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class GilliLauncher : MonoBehaviour
{
    public enum ShotStyle { LowSkimmer, StandardDrive, HighLob }

    [Header("Match & Turn Rules")]
    public int chancesPerTurn = 2;
    public int totalRoundsPerPlayer = 1;
    public bool showStartPopup = true;

    [Header("Ready Position Relative to Camera Look")]
    public bool followCameraWhenReady = true;
    public Vector3 readyOffsetFromCamera = new Vector3(-0.18f, -0.35f, 1.05f);
    public Vector3 readyRotationOffset = new Vector3(90f, 0f, 0f);
    public float readyFollowSmoothness = 22f;

    [Header("Launch Force & Angle Variations")]
    public float minLaunchForce = 3.0f;
    public float maxLaunchForce = 11.2f;
    public float chargeSpeed = 1.25f;
    [Range(0.06f, 0.85f)] public float baseLoft = 0.24f;
    [Range(0.25f, 1.35f)] public float highLobLoft = 0.92f;
    [Range(0.4f, 1.3f)] public float highLobForceScale = 0.85f;
    public float angleAdjustSpeed = 0.65f;
    public float highLobLoftAdjustSpeed = 0.16f;
    [Range(0.1f, 1f)] public float highLobChargeSpeedScale = 0.65f;
    public float gilliMass = 0.45f;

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

    private ShotStyle currentStyle = ShotStyle.StandardDrive;
    private float currentLoft = 0.24f;
    private float currentPower = 0f;
    private float lowSpeedTimer = 0f;
    private float activeSideSpin = 0f;
    private float lockedDandas = 0f;
    private bool hasRecordedGroundTouch = false;

    private bool isAiming = false;
    private bool isLaunched = false;
    private bool isSettled = false;
    private bool isPopupOpen = false;

    private int currentPlayer = 1;
    private int currentChance = 1;
    private int currentRound = 1;
    private bool isMatchOver = false;

    private float p1TotalDandas = 0f;
    private float p2TotalDandas = 0f;

    private Texture2D hudOuterFrameTex;
    private Texture2D hudInnerBorderTex;
    private Texture2D hudCardBgTex;
    private Texture2D hudFillTex;
    private Texture2D hudDimTex;
    private Texture2D hudSelectedCardTex;
    private Font cachedHudFont;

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

        if (isPopupOpen)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) SetShotStyle(ShotStyle.LowSkimmer);
            if (Input.GetKeyDown(KeyCode.Alpha2)) SetShotStyle(ShotStyle.StandardDrive);
            if (Input.GetKeyDown(KeyCode.Alpha3)) SetShotStyle(ShotStyle.HighLob);
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
            {
                CloseStartPopup();
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.R))
        {
            if (isMatchOver)
            {
                StartFreshMatch(showStartPopup);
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
            }

            if (isAiming && Input.GetMouseButton(1))
            {
                float activeChargeSpeed = currentStyle == ShotStyle.HighLob
                    ? chargeSpeed * highLobChargeSpeedScale
                    : chargeSpeed;
                currentPower = Mathf.PingPong(currentPower + activeChargeSpeed * Time.deltaTime, 1f);
                UpdateTrajectoryArcVisual();
            }

            if (isAiming && Input.GetMouseButtonUp(1))
            {
                LaunchGilli();
            }
        }
        else if (!isSettled && !rb.isKinematic)
        {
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
                    LockGilliInPlace(ComputeLiveDandas());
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
        isPopupOpen = false;
        isAiming = false;
        currentPower = 0f;
        if (aimLine != null) aimLine.enabled = false;
    }

    private void LockGilliInPlace(float recordedValue)
    {
        if (isSettled) return;

        lockedDandas = Mathf.Max(0f, recordedValue);
        hasRecordedGroundTouch = true;
        isSettled = true;
        activeSideSpin = 0f;
        lowSpeedTimer = 0f;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;

        int maxChances = Mathf.Max(1, chancesPerTurn);
        int maxRounds = Mathf.Max(1, totalRoundsPerPlayer);
        if (currentPlayer == 2 && currentChance >= maxChances && currentRound >= maxRounds)
        {
            BankCurrentShotPoints();
            isMatchOver = true;
        }
    }

    void HandleShotStyleAndAngleInputs()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1)) SetShotStyle(ShotStyle.LowSkimmer);
        if (Input.GetKeyDown(KeyCode.Alpha2)) SetShotStyle(ShotStyle.StandardDrive);
        if (Input.GetKeyDown(KeyCode.Alpha3)) SetShotStyle(ShotStyle.HighLob);

        float scroll = Input.mouseScrollDelta.y;
        if (scroll > 0.05f)
        {
            int next = ((int)currentStyle + 1) % 3;
            SetShotStyle((ShotStyle)next);
        }
        else if (scroll < -0.05f)
        {
            int prev = ((int)currentStyle + 2) % 3;
            SetShotStyle((ShotStyle)prev);
        }

        float verticalInput = 0f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) verticalInput += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) verticalInput -= 1f;

        if (Mathf.Abs(verticalInput) > 0.01f)
        {
            float activeAngleSpeed = currentStyle == ShotStyle.HighLob ? highLobLoftAdjustSpeed : angleAdjustSpeed;
            currentLoft = Mathf.Clamp(currentLoft + verticalInput * activeAngleSpeed * Time.deltaTime, 0.06f, 1.35f);
            if (isAiming) UpdateTrajectoryArcVisual();
        }
    }

    void SetShotStyle(ShotStyle style)
    {
        currentStyle = style;
        switch (style)
        {
            case ShotStyle.LowSkimmer:
                currentLoft = 0.11f;
                break;
            case ShotStyle.StandardDrive:
                currentLoft = 0.25f;
                break;
            case ShotStyle.HighLob:
                currentLoft = highLobLoft;
                break;
        }

        if (isAiming) UpdateTrajectoryArcVisual();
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

        aimDirection = camForwardFlat;

        if (playerPivot != null && aimDirection.sqrMagnitude > 0.001f)
        {
            playerPivot.rotation = Quaternion.LookRotation(aimDirection, Vector3.up);
        }
    }

    float GetEffectiveForce(float powerNormalized)
    {
        float styleForceScale = currentStyle == ShotStyle.HighLob ? highLobForceScale :
                                (currentStyle == ShotStyle.LowSkimmer ? 1.08f : 1.0f);
        return Mathf.Lerp(minLaunchForce, maxLaunchForce, powerNormalized) * styleForceScale;
    }

    Vector3 ComputeInitialVelocity(float powerNormalized)
    {
        Vector3 launchDir = (aimDirection + Vector3.up * currentLoft).normalized;
        float impulse = GetEffectiveForce(powerNormalized);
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
            ? new Color(0.32f, 0.85f, 0.88f)
            : (currentStyle == ShotStyle.LowSkimmer ? new Color(0.95f, 0.45f, 0.16f) : new Color(0.96f, 0.78f, 0.24f));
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

    void OnCollisionEnter(Collision collision)
    {
        if (!isLaunched || isSettled || rb.isKinematic) return;

        string otherName = collision.gameObject.name.ToLower();
        if (otherName.Contains("danda") || otherName.Contains("hand"))
        {
            return;
        }

        if (!hasRecordedGroundTouch)
        {
            lockedDandas = ComputeLiveDandas();
            hasRecordedGroundTouch = true;

            if (freezeImmediatelyOnGroundTouch)
            {
                LockGilliInPlace(lockedDandas);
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

        rb.mass = gilliMass;
        rb.isKinematic = false;
        rb.linearDamping = airLinearDamping;
        rb.angularDamping = groundAngularDamping;

        rb.AddForce(launchDir * force, ForceMode.Impulse);

        activeSideSpin = Random.Range(-1f, 1f) * strikeVariationAmount;
        Vector3 endOverEndAxis = Vector3.Cross(Vector3.up, variedAimDir).normalized;
        Vector3 wobbleTorque = (endOverEndAxis * flickSpinStrength) +
                               (Vector3.up * activeSideSpin * 5f) +
                               (variedAimDir * Random.Range(-3f, 3f) * strikeVariationAmount);
        rb.AddTorque(wobbleTorque, ForceMode.Impulse);
    }

    private void BankCurrentShotPoints()
    {
        float shotPoints = GetCurrentShotDandas();
        if (currentPlayer == 1)
        {
            p1TotalDandas += shotPoints;
        }
        else
        {
            p2TotalDandas += shotPoints;
        }
    }

    private void StartFreshMatch(bool openPopup)
    {
        currentPlayer = 1;
        currentChance = 1;
        currentRound = 1;
        isMatchOver = false;
        isPopupOpen = openPopup;
        p1TotalDandas = 0f;
        p2TotalDandas = 0f;
        ResetGilliForNextShot();
    }

    private void AdvanceChanceOrTurn()
    {
        BankCurrentShotPoints();

        int maxChances = Mathf.Max(1, chancesPerTurn);
        int maxRounds = Mathf.Max(1, totalRoundsPerPlayer);

        if (currentChance < maxChances)
        {
            currentChance++;
            ResetGilliForNextShot();
        }
        else if (currentPlayer == 1)
        {
            currentPlayer = 2;
            currentChance = 1;
            ResetGilliForNextShot();
        }
        else if (currentRound < maxRounds)
        {
            currentRound++;
            currentPlayer = 1;
            currentChance = 1;
            ResetGilliForNextShot();
        }
        else
        {
            isMatchOver = true;
            isAiming = false;
            if (aimLine != null) aimLine.enabled = false;
        }
    }

    private void ResetGilliForNextShot()
    {
        isAiming = false;
        isLaunched = false;
        isSettled = false;
        hasRecordedGroundTouch = false;
        lockedDandas = 0f;
        lowSpeedTimer = 0f;
        currentPower = 0f;
        activeSideSpin = 0f;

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

    float ComputeLiveDandas()
    {
        Vector3 flatStart = new Vector3(launchOriginPos.x, 0f, launchOriginPos.z);
        Vector3 flatEnd = new Vector3(transform.position.x, 0f, transform.position.z);
        return Vector3.Distance(flatStart, flatEnd) / METERS_PER_DANDA;
    }

    float GetCurrentShotDandas()
    {
        if (!isLaunched) return 0f;
        if (hasRecordedGroundTouch || isSettled) return lockedDandas;
        return ComputeLiveDandas();
    }

    float GetLiveAccumulatedTotal(int playerIndex)
    {
        float banked = (playerIndex == 1) ? p1TotalDandas : p2TotalDandas;
        if (!isMatchOver && currentPlayer == playerIndex)
        {
            return banked + GetCurrentShotDandas();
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

        Font osFont = Font.CreateDynamicFontFromOSFont("Arial", 18);
        if (osFont != null) return osFont;

        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private void EnsureVintageHudResources()
    {
        if (hudOuterFrameTex == null) hudOuterFrameTex = MakeFlatTexture(new Color(0.83f, 0.63f, 0.24f, 0.96f));
        if (hudInnerBorderTex == null) hudInnerBorderTex = MakeFlatTexture(new Color(0.24f, 0.14f, 0.08f, 0.95f));
        if (hudCardBgTex == null) hudCardBgTex = MakeFlatTexture(new Color(0.11f, 0.07f, 0.05f, 0.94f));
        if (hudFillTex == null) hudFillTex = MakeFlatTexture(Color.white);
        if (hudDimTex == null) hudDimTex = MakeFlatTexture(new Color(0.02f, 0.01f, 0.01f, 0.65f));
        if (hudSelectedCardTex == null) hudSelectedCardTex = MakeFlatTexture(new Color(0.24f, 0.15f, 0.07f, 0.98f));

        if (cachedHudFont == null || customVintageFont != null)
        {
            cachedHudFont = ResolveHudFont();
        }
    }

    private void DrawShadowedLabel(Rect rect, string text, GUIStyle style, Color textColor)
    {
        Color prevColor = style.normal.textColor;

        style.normal.textColor = new Color(0.03f, 0.01f, 0.01f, 0.90f);
        GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, style);

        style.normal.textColor = textColor;
        GUI.Label(rect, text, style);

        style.normal.textColor = prevColor;
    }

    private void DrawStartMatchPopup(float scale)
    {
        float logicalW = Screen.width / scale;
        float logicalH = Screen.height / scale;

        GUI.DrawTexture(new Rect(0f, 0f, logicalW, logicalH), hudDimTex);

        float pw = 760f;
        float ph = 420f;
        float px = (logicalW - pw) * 0.5f;
        float py = (logicalH - ph) * 0.5f;

        GUI.DrawTexture(new Rect(px - 5f, py - 5f, pw + 10f, ph + 10f), hudOuterFrameTex);
        GUI.DrawTexture(new Rect(px - 2.5f, py - 2.5f, pw + 5f, ph + 5f), hudInnerBorderTex);
        GUI.DrawTexture(new Rect(px, py, pw, ph), hudCardBgTex);

        GUI.color = new Color(0.83f, 0.63f, 0.24f, 0.55f);
        GUI.DrawTexture(new Rect(px + 14f, py + 12f, pw - 28f, 1.5f), hudFillTex);
        GUI.DrawTexture(new Rect(px + 14f, py + ph - 13f, pw - 28f, 1.5f), hudFillTex);
        GUI.color = Color.white;

        GUIStyle headerStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) headerStyle.font = cachedHudFont;
        headerStyle.fontSize = 26;
        headerStyle.fontStyle = FontStyle.Bold;
        headerStyle.alignment = TextAnchor.MiddleCenter;

        DrawShadowedLabel(
            new Rect(px + 20f, py + 22f, pw - 40f, 36f),
            "GULLI-DANDA: STREET SHOWDOWN",
            headerStyle,
            new Color(0.98f, 0.86f, 0.52f)
        );

        GUIStyle hookStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) hookStyle.font = cachedHudFont;
        hookStyle.fontSize = 18;
        hookStyle.fontStyle = FontStyle.Bold;
        hookStyle.alignment = TextAnchor.MiddleCenter;

        int maxChances = Mathf.Max(1, chancesPerTurn);
        DrawShadowedLabel(
            new Rect(px + 28f, py + 62f, pw - 56f, 54f),
            $"You get {maxChances} chances per player — most total Dandas wins!\nWanna RISK IT big or PLAY IT SAFE? Pick a mode below to kick off!",
            hookStyle,
            new Color(0.95f, 0.90f, 0.78f)
        );

        ModeCardInfo[] modes = new[]
        {
            new ModeCardInfo
            {
                style = ShotStyle.LowSkimmer,
                keyBadge = "[1]",
                title = "Low Skimmer",
                tagline = "Risk It: Fast & flat\nfor long ground skids",
                accent = new Color(0.88f, 0.36f, 0.20f)
            },
            new ModeCardInfo
            {
                style = ShotStyle.StandardDrive,
                keyBadge = "[2]",
                title = "Standard Drive",
                tagline = "Balanced Play: Steady\narc & reliable distance",
                accent = new Color(0.95f, 0.76f, 0.28f)
            },
            new ModeCardInfo
            {
                style = ShotStyle.HighLob,
                keyBadge = "[3]",
                title = "High Lob",
                tagline = "Play Safe / Tree Shot:\nHigh pop-up & steep arc",
                accent = new Color(0.45f, 0.82f, 0.78f)
            }
        };

        float cardGap = 16f;
        float cardW = (pw - 56f - cardGap * 2f) / 3f;
        float cardH = 162f;
        float cardY = py + 128f;

        for (int i = 0; i < modes.Length; i++)
        {
            ModeCardInfo m = modes[i];
            float cx = px + 28f + i * (cardW + cardGap);
            bool selected = (currentStyle == m.style);

            Rect cardRect = new Rect(cx, cardY, cardW, cardH);

            GUI.color = selected ? m.accent : new Color(0.83f, 0.63f, 0.24f, 0.45f);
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
                new Rect(cx + 8f, cardY + 50f, cardW - 16f, 64f),
                m.tagline,
                cardDesc,
                new Color(0.92f, 0.85f, 0.70f)
            );

            GUIStyle selBadge = new GUIStyle(GUI.skin.label);
            if (cachedHudFont != null) selBadge.font = cachedHudFont;
            selBadge.fontSize = 14;
            selBadge.fontStyle = FontStyle.Bold;
            selBadge.alignment = TextAnchor.MiddleCenter;

            DrawShadowedLabel(
                new Rect(cx + 8f, cardY + cardH - 30f, cardW - 16f, 24f),
                selected ? "★ SELECTED ★" : "Click or Press Key",
                selBadge,
                selected ? new Color(0.76f, 0.95f, 0.62f) : new Color(0.75f, 0.68f, 0.56f)
            );
        }

        float btnW = 340f;
        float btnH = 52f;
        float btnX = px + (pw - btnW) * 0.5f;
        float btnY = py + ph - 74f;
        Rect btnRect = new Rect(btnX, btnY, btnW, btnH);

        GUI.color = new Color(0.95f, 0.76f, 0.28f, 0.95f);
        GUI.DrawTexture(new Rect(btnX - 2f, btnY - 2f, btnW + 4f, btnH + 4f), hudFillTex);
        GUI.color = new Color(0.28f, 0.15f, 0.06f, 0.98f);
        GUI.DrawTexture(btnRect, hudFillTex);
        GUI.color = Color.white;

        if (GUI.Button(btnRect, GUIContent.none, GUIStyle.none))
        {
            CloseStartPopup();
        }

        GUIStyle btnStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) btnStyle.font = cachedHudFont;
        btnStyle.fontSize = 20;
        btnStyle.fontStyle = FontStyle.Bold;
        btnStyle.alignment = TextAnchor.MiddleCenter;

        DrawShadowedLabel(
            btnRect,
            "START MATCH  [ENTER / SPACE]",
            btnStyle,
            new Color(0.99f, 0.92f, 0.72f)
        );
    }

    void OnGUI()
    {
        EnsureVintageHudResources();

        float scale = Mathf.Clamp(Screen.height / 860f, 1.05f, 1.5f);
        Matrix4x4 prevMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

        float x = 22f;
        float y = 22f;
        float w = 860f;
        float h = 192f;

        GUI.DrawTexture(new Rect(x - 4f, y - 4f, w + 8f, h + 8f), hudOuterFrameTex);
        GUI.DrawTexture(new Rect(x - 2f, y - 2f, w + 4f, h + 4f), hudInnerBorderTex);
        GUI.DrawTexture(new Rect(x, y, w, h), hudCardBgTex);

        GUI.color = new Color(0.83f, 0.63f, 0.24f, 0.32f);
        GUI.DrawTexture(new Rect(x + 6f, y + 6f, w - 12f, 1f), hudFillTex);
        GUI.DrawTexture(new Rect(x + 6f, y + h - 7f, w - 12f, 1f), hudFillTex);
        GUI.color = Color.white;

        Color styleAccent = currentStyle == ShotStyle.HighLob
            ? new Color(0.45f, 0.82f, 0.78f, 1f)
            : (currentStyle == ShotStyle.LowSkimmer
                ? new Color(0.88f, 0.36f, 0.20f, 1f)
                : new Color(0.95f, 0.76f, 0.28f, 1f));

        GUI.color = styleAccent;
        GUI.DrawTexture(new Rect(x, y, 8f, h), hudFillTex);
        GUI.color = Color.white;

        int maxChances = Mathf.Max(1, chancesPerTurn);
        float shotDandas = GetCurrentShotDandas();
        float p1Accumulated = GetLiveAccumulatedTotal(1);
        float p2Accumulated = GetLiveAccumulatedTotal(2);

        GUIStyle titleStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) titleStyle.font = cachedHudFont;
        titleStyle.fontSize = 22;
        titleStyle.fontStyle = FontStyle.Bold;

        string headerText;
        Color headerColor = new Color(0.98f, 0.90f, 0.72f);

        if (isMatchOver)
        {
            if (Mathf.Abs(p1Accumulated - p2Accumulated) < 0.01f)
            {
                headerText = $"MATCH TIED!  ({p1Accumulated:F2} PTS EACH)";
            }
            else
            {
                int winner = (p1Accumulated > p2Accumulated) ? 1 : 2;
                float winScore = Mathf.Max(p1Accumulated, p2Accumulated);
                headerText = $"PLAYER {winner} WINS!  ({winScore:F2} PTS)";
                headerColor = new Color(0.45f, 0.95f, 0.62f);
            }
        }
        else
        {
            string stateLabel = !isLaunched
                ? (isAiming ? "AIMING" : "READY")
                : (isSettled ? "LOCKED" : "IN FLIGHT");

            headerText = $"P{currentPlayer} • CHANCE {currentChance}/{maxChances} ({stateLabel})  |  +{shotDandas:F2} PTS";
        }

        DrawShadowedLabel(
            new Rect(x + 22f, y + 12f, 515f, 32f),
            headerText,
            titleStyle,
            headerColor
        );

        GUIStyle totalStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) totalStyle.font = cachedHudFont;
        totalStyle.fontSize = 17;
        totalStyle.fontStyle = FontStyle.Bold;
        totalStyle.alignment = TextAnchor.MiddleRight;

        DrawShadowedLabel(
            new Rect(x + 510f, y + 14f, w - 530f, 30f),
            $"TOTAL  —  P1: {p1Accumulated:F2}  |  P2: {p2Accumulated:F2}",
            totalStyle,
            new Color(0.76f, 0.90f, 0.64f)
        );

        GUIStyle metaStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) metaStyle.font = cachedHudFont;
        metaStyle.fontSize = 18;
        metaStyle.fontStyle = FontStyle.Bold;

        string styleName = currentStyle == ShotStyle.LowSkimmer
            ? "Low Skimmer"
            : (currentStyle == ShotStyle.HighLob ? "High Lob" : "Standard Drive");

        DrawShadowedLabel(
            new Rect(x + 22f, y + 52f, 400f, 28f),
            $"Style: {styleName}   •   Loft: {(currentLoft * 100f):F0}%",
            metaStyle,
            styleAccent
        );

        float barX = x + 440f;
        float barY = y + 56f;
        float barW = 290f;
        float barH = 21f;

        GUI.color = new Color(0.83f, 0.63f, 0.24f, 0.85f);
        GUI.DrawTexture(new Rect(barX - 2f, barY - 2f, barW + 4f, barH + 4f), hudFillTex);

        GUI.color = new Color(0.06f, 0.03f, 0.02f, 0.95f);
        GUI.DrawTexture(new Rect(barX, barY, barW, barH), hudFillTex);

        Color powerColor = Color.Lerp(
            new Color(0.95f, 0.76f, 0.24f),
            new Color(0.84f, 0.22f, 0.16f),
            currentPower
        );
        GUI.color = powerColor;
        GUI.DrawTexture(new Rect(barX, barY, barW * Mathf.Clamp01(currentPower), barH), hudFillTex);
        GUI.color = Color.white;

        GUIStyle pctStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) pctStyle.font = cachedHudFont;
        pctStyle.fontSize = 17;
        pctStyle.fontStyle = FontStyle.Bold;
        pctStyle.alignment = TextAnchor.MiddleRight;

        DrawShadowedLabel(
            new Rect(barX + barW + 8f, barY - 3f, 76f, 26f),
            $"{(currentPower * 100f):F0}%",
            pctStyle,
            new Color(0.98f, 0.90f, 0.72f)
        );

        GUI.color = new Color(0.83f, 0.63f, 0.24f, 0.48f);
        GUI.DrawTexture(new Rect(x + 22f, y + 94f, w - 44f, 1.5f), hudFillTex);
        GUI.color = Color.white;

        GUIStyle controlsStyle = new GUIStyle(GUI.skin.label);
        if (cachedHudFont != null) controlsStyle.font = cachedHudFont;
        controlsStyle.fontSize = 17;
        controlsStyle.fontStyle = FontStyle.Bold;

        string rPrompt = isMatchOver
            ? "[R] New Match"
            : (currentChance < maxChances ? $"[R] Next Chance ({currentChance + 1}/{maxChances})" : "[R] Next Player");

        DrawShadowedLabel(
            new Rect(x + 22f, y + 104f, w - 44f, 28f),
            "[Left-Click Drag] Look Around   •   [Hold Right-Click] Charge   •   [Release] Strike Gilli",
            controlsStyle,
            new Color(0.94f, 0.87f, 0.73f)
        );

        DrawShadowedLabel(
            new Rect(x + 22f, y + 136f, w - 44f, 28f),
            $"[1 / 2 / 3 or Scroll] Shot Style   •   [W / S or Up / Down] Tilt Loft   •   {rPrompt}",
            controlsStyle,
            new Color(0.94f, 0.87f, 0.73f)
        );

        if (isPopupOpen)
        {
            DrawStartMatchPopup(scale);
        }

        GUI.matrix = prevMatrix;
    }
}