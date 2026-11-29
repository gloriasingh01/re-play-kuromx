using UnityEngine;

public class DominoProtocolManager : MonoBehaviour
{
    public enum ShotChoice { CasualDanda, RiskApple }

    [Header("Scene References")]
    public GilliLauncher gilliLauncher;
    public Transform gilliTransform;

    [Header("Gilli-Danda Rules (Dandas Only)")]
    public int turnsPerPlayer = 2;
    public int maxExtraChancesPerTurn = 2;
    public int applesInRowForInstantWin = 3;
    public float targetWinDandas = 500f;
    public float appleMissPenaltyDandas = 10f;
    public float appleHitBonusDandas = 15f;
    public float appleCatchRadius = 0.22f;
    public float metersPerDanda = 0.75f;
    public bool showStartPopup = true;
    public bool reopenStartSelectionOnRestart = true;

    [Header("Pop-Up Durations")]
    public float missedPopupDuration = 1.4f;
    public float casualBannerDuration = 2.1f;
    public float turnSwitchPopupDuration = 1.7f;
    public float appleHitPopupDuration = 1.85f;

    [Header("Optional Vintage Font")]
    public Font customFont;

    [HideInInspector] public bool isStartPopupOpen = true;

    private ShotChoice currentChoice = ShotChoice.RiskApple;
    private TreeAppleTarget[] cachedApples;

    private string p1Name = "Player 1";
    private string p2Name = "Player 2";

    private bool matchStarted = false;
    private int currentPlayer = 1;
    private int currentTurn = 1;
    private int extraChancesQueued = 0;
    private int extraChancesUsed = 0;
    private int appleStreak = 0;
    private int instantWinner = 0;

    private float p1TotalDandas = 0f;
    private float p2TotalDandas = 0f;

    private Vector3 shotStartPos;
    private bool trackingShot = false;
    private bool hitAppleThisShot = false;
    private bool shotResolved = false;

    private bool isMatchOver = false;

    private bool showMissedPopup = false;
    private float missedPopupTimer = 0f;

    private bool showCasualBannerPopup = false;
    private float casualBannerTimer = 0f;

    private bool showTurnSwitchPopup = false;
    private float turnSwitchPopupTimer = 0f;
    private string turnSwitchTitle = "PLAYER 1'S TURN!";
    private string turnSwitchSubtitle = "Turn 1/2 • Hit the apples on the RIGHT side!";

    private bool showAppleHitPopup = false;
    private float appleHitPopupTimer = 0f;
    private string appleHitTitle = "HIT AN APPLE!";
    private string appleHitSubtitle = "Hit 2 more on the RIGHT to win!";

    private float startPopupTimer = 0f;
    private float winnerPopupTimer = 0f;

    private string statusBanner = "Make your selections, then press PLAY to start.";

    private Texture2D cardBgTex;
    private Texture2D cardSelectedTex;
    private Texture2D sageTex;
    private Texture2D brassTex;
    private Texture2D creamRuleTex;
    private Texture2D dimTex;
    private Texture2D ctaBgTex;
    private Texture2D ctaHoverTex;

    void Awake()
    {
        if (gilliLauncher == null)
        {
            gilliLauncher = FindAnyObjectByType<GilliLauncher>();
        }
        if (gilliTransform == null && gilliLauncher != null)
        {
            gilliTransform = gilliLauncher.transform;
        }
    }

    void Start()
    {
        StartNewMatch(showStartPopup);
    }

    private string GetPlayerName(int playerIdx)
    {
        string raw = playerIdx == 1 ? p1Name : p2Name;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return playerIdx == 1 ? "Player 1" : "Player 2";
        }
        return raw.Trim();
    }

    private string GetActivePlayerName() => GetPlayerName(currentPlayer);

    private void SyncApplesWithChoice()
    {
        if (cachedApples == null || cachedApples.Length == 0)
        {
            cachedApples = FindObjectsByType<TreeAppleTarget>(FindObjectsInactive.Include);
        }

        bool enableApples = (currentChoice == ShotChoice.RiskApple);

        for (int i = 0; i < cachedApples.Length; i++)
        {
            if (cachedApples[i] != null)
            {
                cachedApples[i].gameObject.SetActive(enableApples);
            }
        }

        if (gilliLauncher != null)
        {
            gilliLauncher.enableDominoProtocol = enableApples;
        }
    }

    private void TriggerCasualModePopup()
    {
        if (!matchStarted || isStartPopupOpen) return;
        showMissedPopup = false;
        showTurnSwitchPopup = false;
        showAppleHitPopup = false;
        showCasualBannerPopup = true;
        casualBannerTimer = casualBannerDuration;
    }

    private void TriggerTurnSwitchPopup(int playerIdx)
    {
        if (!matchStarted || isStartPopupOpen) return;
        showMissedPopup = false;
        showCasualBannerPopup = false;
        showAppleHitPopup = false;
        showTurnSwitchPopup = true;
        turnSwitchPopupTimer = turnSwitchPopupDuration;

        string pName = GetPlayerName(playerIdx);
        turnSwitchTitle = $"{pName.ToUpper()}'S TURN!";
        turnSwitchSubtitle = currentChoice == ShotChoice.CasualDanda
            ? $"Turn 1/{Mathf.Max(1, turnsPerPlayer)} • Throw as far as you can!"
            : $"Turn 1/{Mathf.Max(1, turnsPerPlayer)} • Hit the apples on the RIGHT side!";
    }

    private void TriggerAppleHitMilestonePopup(int currentStreak, int requiredStreak)
    {
        int remaining = Mathf.Max(1, requiredStreak - currentStreak);
        showMissedPopup = false;
        showCasualBannerPopup = false;
        showTurnSwitchPopup = false;
        showAppleHitPopup = true;
        appleHitPopupTimer = appleHitPopupDuration;

        appleHitTitle = "HIT AN APPLE!";
        appleHitSubtitle = remaining == 1
            ? "Hit 1 more on the RIGHT to win!"
            : $"Hit {remaining} more on the RIGHT to win!";
    }

    private void SelectShotChoice(ShotChoice choice, bool showPopupIfCasual)
    {
        currentChoice = choice;
        SyncApplesWithChoice();

        if (choice == ShotChoice.CasualDanda)
        {
            appleStreak = 0;
            extraChancesQueued = 0;
            statusBanner = "CASUAL DANDA: Apples disabled — throw as far as you can to win!";
            if (showPopupIfCasual && matchStarted && !isStartPopupOpen)
            {
                TriggerCasualModePopup();
            }
        }
        else
        {
            showCasualBannerPopup = false;
            statusBanner = "RISK APPLES: Hit the apples on the RIGHT side! +1 chance per hit, 3 in a row = WIN.";
        }
    }

    public void RestartMatchFromPlayAgain()
    {
        bool openStart = reopenStartSelectionOnRestart;
        StartNewMatch(openStart);

        if (gilliLauncher != null)
        {
            gilliLauncher.HandleExternalRestart(openStart);
        }
    }

    public void StartNewMatch(bool openStart)
    {
        matchStarted = !openStart;
        currentPlayer = 1;
        currentTurn = 1;
        extraChancesQueued = 0;
        extraChancesUsed = 0;
        appleStreak = 0;
        instantWinner = 0;
        p1TotalDandas = 0f;
        p2TotalDandas = 0f;

        trackingShot = false;
        hitAppleThisShot = false;
        shotResolved = false;
        showMissedPopup = false;
        showCasualBannerPopup = false;
        showTurnSwitchPopup = false;
        showAppleHitPopup = false;
        isMatchOver = false;
        isStartPopupOpen = openStart;
        startPopupTimer = 0f;
        winnerPopupTimer = 0f;

        if (gilliTransform != null)
        {
            Rigidbody rb = gilliTransform.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }
            shotStartPos = gilliTransform.position;
        }

        SyncApplesWithChoice();

        if (matchStarted)
        {
            TriggerTurnSwitchPopup(1);
            statusBanner = currentChoice == ShotChoice.RiskApple
                ? $"{GetPlayerName(1)} Turn 1/{Mathf.Max(1, turnsPerPlayer)} — Hit the apples on the RIGHT side!"
                : $"{GetPlayerName(1)} Turn 1/{Mathf.Max(1, turnsPerPlayer)} — Ready to strike!";
        }
        else
        {
            statusBanner = "Make your selections, then press PLAY to start.";
        }
    }

    void Update()
    {
        if (isStartPopupOpen)
        {
            startPopupTimer += Time.unscaledDeltaTime;
            if (GUIUtility.keyboardControl == 0)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) SelectShotChoice(ShotChoice.RiskApple, false);
                if (Input.GetKeyDown(KeyCode.Alpha2)) SelectShotChoice(ShotChoice.CasualDanda, false);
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

        if (showMissedPopup)
        {
            missedPopupTimer -= Time.unscaledDeltaTime;
            if (missedPopupTimer <= 0f) showMissedPopup = false;
        }

        if (showCasualBannerPopup)
        {
            casualBannerTimer -= Time.unscaledDeltaTime;
            if (casualBannerTimer <= 0f) showCasualBannerPopup = false;
        }

        if (showTurnSwitchPopup)
        {
            turnSwitchPopupTimer -= Time.unscaledDeltaTime;
            if (turnSwitchPopupTimer <= 0f) showTurnSwitchPopup = false;
        }

        if (showAppleHitPopup)
        {
            appleHitPopupTimer -= Time.unscaledDeltaTime;
            if (appleHitPopupTimer <= 0f) showAppleHitPopup = false;
        }

        if (isMatchOver)
        {
            winnerPopupTimer += Time.unscaledDeltaTime;
            if (Input.GetKeyDown(KeyCode.R))
            {
                RestartMatchFromPlayAgain();
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            SelectShotChoice(ShotChoice.RiskApple, false);
        }
        else if (Input.GetKeyDown(KeyCode.Alpha2))
        {
            SelectShotChoice(ShotChoice.CasualDanda, true);
        }

        if (gilliTransform == null) return;

        Rigidbody rb = gilliTransform.GetComponent<Rigidbody>();
        bool gilliMoving = rb != null && !rb.isKinematic && rb.linearVelocity.magnitude > 0.2f;

        if (!trackingShot && gilliMoving)
        {
            trackingShot = true;
            hitAppleThisShot = false;
            shotResolved = false;
            shotStartPos = gilliTransform.position;
            showTurnSwitchPopup = false;
            showCasualBannerPopup = false;
        }

        if (trackingShot && !shotResolved)
        {
            if (currentChoice == ShotChoice.RiskApple && !hitAppleThisShot)
            {
                CheckAppleProximityHit();
            }

            bool stopped = rb == null || rb.isKinematic || rb.linearVelocity.magnitude < 0.15f;
            if (stopped && (gilliLauncher == null || Input.GetKeyDown(KeyCode.R)))
            {
                ResolveCurrentShot();
            }
        }
        else if (!trackingShot && Input.GetKeyDown(KeyCode.R))
        {
            AdvanceTurn();
        }
    }

    private void CloseStartPopup()
    {
        p1Name = GetPlayerName(1);
        p2Name = GetPlayerName(2);
        GUIUtility.keyboardControl = 0;
        isStartPopupOpen = false;
        matchStarted = true;
        currentPlayer = 1;
        currentTurn = 1;

        if (gilliTransform != null)
        {
            shotStartPos = gilliTransform.position;
        }

        SyncApplesWithChoice();
        TriggerTurnSwitchPopup(1);
        statusBanner = currentChoice == ShotChoice.RiskApple
            ? $"{GetPlayerName(1)} Turn 1/{Mathf.Max(1, turnsPerPlayer)} — Hit the apples on the RIGHT side!"
            : $"{GetPlayerName(1)} Turn 1/{Mathf.Max(1, turnsPerPlayer)} — Ready to strike!";
    }

    private void CheckAppleProximityHit()
    {
        if (currentChoice != ShotChoice.RiskApple) return;

        TreeAppleTarget[] apples = FindObjectsByType<TreeAppleTarget>();
        float radius = Mathf.Max(0.15f, appleCatchRadius);

        for (int i = 0; i < apples.Length; i++)
        {
            TreeAppleTarget apple = apples[i];
            if (apple == null || !apple.gameObject.activeInHierarchy) continue;

            Collider col = apple.GetComponentInChildren<Collider>();
            Vector3 targetPos = col != null ? col.bounds.center : apple.transform.position;

            if (Vector3.Distance(gilliTransform.position, targetPos) <= radius)
            {
                apple.TriggerExternalHit(gilliTransform.position);
                RegisterAppleHit(apple.name);
                return;
            }
        }
    }

    public void RegisterAppleHit(string appleLabel = "Apple")
    {
        if (currentChoice != ShotChoice.RiskApple || isMatchOver || hitAppleThisShot) return;

        hitAppleThisShot = true;
        appleStreak++;
        float dandasEarned = ComputeShotDandas() + appleHitBonusDandas;
        AddDandasToPlayer(currentPlayer, dandasEarned);

        int reqStreak = Mathf.Max(3, applesInRowForInstantWin);
        if (appleStreak >= reqStreak)
        {
            instantWinner = currentPlayer;
            isMatchOver = true;
            showAppleHitPopup = false;
            winnerPopupTimer = 0f;
            statusBanner = $"WINNER! {GetActivePlayerName()} hit {reqStreak} apples in a row!";
            return;
        }

        if (extraChancesUsed + extraChancesQueued < Mathf.Max(0, maxExtraChancesPerTurn))
        {
            extraChancesQueued++;
        }

        TriggerAppleHitMilestonePopup(appleStreak, reqStreak);
        statusBanner = $"HIT AN APPLE! {appleHitSubtitle} (+{dandasEarned:F1} Dandas, +1 chance)";
    }

    private float ComputeShotDandas()
    {
        if (gilliTransform == null) return 0f;
        Vector3 a = new Vector3(shotStartPos.x, 0f, shotStartPos.z);
        Vector3 b = new Vector3(gilliTransform.position.x, 0f, gilliTransform.position.z);
        return Vector3.Distance(a, b) / Mathf.Max(0.1f, metersPerDanda);
    }

    private void AddDandasToPlayer(int playerIdx, float deltaDandas)
    {
        if (playerIdx == 1)
        {
            p1TotalDandas = Mathf.Max(0f, p1TotalDandas + deltaDandas);
        }
        else
        {
            p2TotalDandas = Mathf.Max(0f, p2TotalDandas + deltaDandas);
        }
    }

    public void ResolveCurrentShot()
    {
        if (shotResolved || isMatchOver) return;
        shotResolved = true;
        trackingShot = false;

        if (currentChoice == ShotChoice.CasualDanda)
        {
            float earned = ComputeShotDandas();
            AddDandasToPlayer(currentPlayer, earned);
            statusBanner = $"Casual Danda shot counted: +{earned:F1} Dandas.";
        }
        else if (!hitAppleThisShot)
        {
            appleStreak = 0;
            extraChancesQueued = 0;
            AddDandasToPlayer(currentPlayer, -appleMissPenaltyDandas);
            showMissedPopup = true;
            missedPopupTimer = missedPopupDuration;
            statusBanner = $"MISSED! Hit the apples on the RIGHT side • -{appleMissPenaltyDandas:F0} Dandas.";
        }

        if (p1TotalDandas >= targetWinDandas || p2TotalDandas >= targetWinDandas)
        {
            isMatchOver = true;
            winnerPopupTimer = 0f;
            return;
        }

        AdvanceTurn();
    }

    private void AdvanceTurn()
    {
        if (extraChancesQueued > 0)
        {
            extraChancesQueued--;
            extraChancesUsed++;
            statusBanner = currentChoice == ShotChoice.RiskApple
                ? $"{GetActivePlayerName()} takes extra chance — aim for the apples on the RIGHT!"
                : $"{GetActivePlayerName()} takes extra chance!";
            return;
        }

        extraChancesUsed = 0;
        if (currentTurn < Mathf.Max(1, turnsPerPlayer))
        {
            currentTurn++;
            statusBanner = currentChoice == ShotChoice.RiskApple
                ? $"{GetActivePlayerName()} — Turn {currentTurn}/{Mathf.Max(1, turnsPerPlayer)} • Hit apples on the RIGHT!"
                : $"{GetActivePlayerName()} — Turn {currentTurn}/{Mathf.Max(1, turnsPerPlayer)}";
        }
        else
        {
            currentPlayer = currentPlayer == 1 ? 2 : 1;
            currentTurn = 1;
            appleStreak = 0;
            TriggerTurnSwitchPopup(currentPlayer);
            statusBanner = currentChoice == ShotChoice.RiskApple
                ? $"{GetActivePlayerName()}'s Turn (1/{Mathf.Max(1, turnsPerPlayer)}) • Hit apples on the RIGHT!"
                : $"{GetActivePlayerName()}'s Turn (1/{Mathf.Max(1, turnsPerPlayer)})";
        }
    }

    private void EnsureTextures()
    {
        if (cardBgTex == null) cardBgTex = MakeTex(new Color(0.18f, 0.10f, 0.07f, 0.95f));
        if (cardSelectedTex == null) cardSelectedTex = MakeTex(new Color(0.24f, 0.22f, 0.13f, 0.98f));
        if (sageTex == null) sageTex = MakeTex(new Color(0.54f, 0.78f, 0.56f, 0.96f));
        if (brassTex == null) brassTex = MakeTex(new Color(0.88f, 0.70f, 0.36f, 0.96f));
        if (creamRuleTex == null) creamRuleTex = MakeTex(new Color(0.96f, 0.88f, 0.70f, 0.35f));
        if (dimTex == null) dimTex = MakeTex(new Color(0.05f, 0.03f, 0.02f, 0.56f));
        if (ctaBgTex == null) ctaBgTex = MakeTex(new Color(0.20f, 0.34f, 0.22f, 0.98f));
        if (ctaHoverTex == null) ctaHoverTex = MakeTex(new Color(0.27f, 0.44f, 0.29f, 1.0f));
    }

    private Texture2D MakeTex(Color col)
    {
        Texture2D t = new Texture2D(1, 1);
        t.SetPixel(0, 0, col);
        t.Apply();
        return t;
    }

    private void DrawVintageFrame(Rect rect, Color frameAccent, float thickness = 3f)
    {
        GUI.color = new Color(0f, 0f, 0f, 0.42f);
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y + 5f, rect.width, rect.height), brassTex);
        GUI.color = Color.white;

        GUI.color = frameAccent;
        GUI.DrawTexture(new Rect(rect.x - thickness, rect.y - thickness, rect.width + thickness * 2f, thickness), brassTex);
        GUI.DrawTexture(new Rect(rect.x - thickness, rect.y + rect.height, rect.width + thickness * 2f, thickness), brassTex);
        GUI.DrawTexture(new Rect(rect.x - thickness, rect.y, thickness, rect.height), brassTex);
        GUI.DrawTexture(new Rect(rect.x + rect.width, rect.y, thickness, rect.height), brassTex);
        GUI.color = Color.white;

        GUI.DrawTexture(rect, cardBgTex);

        Rect inner = new Rect(rect.x + 8f, rect.y + 8f, rect.width - 16f, rect.height - 16f);
        GUI.DrawTexture(new Rect(inner.x, inner.y, inner.width, 1f), creamRuleTex);
        GUI.DrawTexture(new Rect(inner.x, inner.y + inner.height, inner.width, 1f), creamRuleTex);
        GUI.DrawTexture(new Rect(inner.x, inner.y, 1f, inner.height), creamRuleTex);
        GUI.DrawTexture(new Rect(inner.x + inner.width, inner.y, 1f, inner.height), creamRuleTex);
    }

    private void DrawShadowLabel(Rect rect, string text, GUIStyle style, Color textColor)
    {
        Color prev = style.normal.textColor;
        style.normal.textColor = new Color(0.04f, 0.02f, 0.01f, 0.9f);
        GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, style);
        style.normal.textColor = textColor;
        GUI.Label(rect, text, style);
        style.normal.textColor = prev;
    }

    private GUIStyle MakeStyle(int size, TextAnchor align, FontStyle fStyle = FontStyle.Bold)
    {
        GUIStyle s = new GUIStyle(GUI.skin.label)
        {
            fontSize = size,
            alignment = align,
            fontStyle = fStyle
        };
        if (customFont != null) s.font = customFont;
        return s;
    }

    void OnGUI()
    {
        EnsureTextures();

        if (isStartPopupOpen)
        {
            DrawVintageChoicePopup();
            return;
        }

        if (isMatchOver)
        {
            DrawVintageWinnerPopup();
            return;
        }

        if (showAppleHitPopup)
        {
            DrawAppleHitMilestonePopup();
        }
        else if (showTurnSwitchPopup)
        {
            DrawTurnSwitchPopup();
        }
        else if (showCasualBannerPopup)
        {
            DrawCasualDistancePopup();
        }

        if (showMissedPopup)
        {
            DrawVintageMissedPopup();
        }
    }

    private void DrawVintageChoicePopup()
    {
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), dimTex);

        float popT = Mathf.Clamp01(startPopupTimer / 0.24f);
        float scale = Mathf.Lerp(0.90f, 1.0f, 1f - Mathf.Pow(1f - popT, 3f));

        float baseW = Mathf.Min(660f, Screen.width - 32f);
        float baseH = Mathf.Min(410f, Screen.height - 32f);
        float w = baseW * scale;
        float h = baseH * scale;
        float x = (Screen.width - w) * 0.5f;
        float y = (Screen.height - h) * 0.5f;

        Rect panel = new Rect(x, y, w, h);
        DrawVintageFrame(panel, new Color(0.56f, 0.80f, 0.58f), 3f);

        GUIStyle kicker = MakeStyle(Mathf.RoundToInt(13 * scale), TextAnchor.MiddleCenter);
        DrawShadowLabel(
            new Rect(x + 24f, y + 18f * scale, w - 48f, 20f * scale),
            "✦  COURTYARD GILLI-DANDA  ✦",
            kicker,
            new Color(0.88f, 0.70f, 0.36f)
        );

        GUIStyle title = MakeStyle(Mathf.RoundToInt(25 * scale), TextAnchor.MiddleCenter);
        DrawShadowLabel(
            new Rect(x + 24f, y + 38f * scale, w - 48f, 34f * scale),
            "CHOICE OF RISK",
            title,
            new Color(0.99f, 0.92f, 0.74f)
        );

        GUIStyle rules = MakeStyle(Mathf.RoundToInt(14 * scale), TextAnchor.MiddleCenter, FontStyle.Normal);
        DrawShadowLabel(
            new Rect(x + 32f, y + 74f * scale, w - 64f, 36f * scale),
            $"{turnsPerPlayer} turns each toward {targetWinDandas:F0} Dandas. Hit {applesInRowForInstantWin} apples on the RIGHT in a row to win!",
            rules,
            new Color(0.92f, 0.85f, 0.68f)
        );

        GUIStyle nameLbl = MakeStyle(Mathf.RoundToInt(14 * scale), TextAnchor.MiddleLeft);
        GUIStyle fieldStyle = new GUIStyle(GUI.skin.textField)
        {
            fontSize = Mathf.RoundToInt(14 * scale),
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(0.99f, 0.93f, 0.76f), background = cardBgTex },
            focused = { textColor = Color.white, background = cardSelectedTex },
            padding = new RectOffset(8, 8, 2, 2)
        };
        if (customFont != null) fieldStyle.font = customFont;

        float nameY = y + 116f * scale;
        float halfW = (w - 94f * scale) * 0.5f;

        DrawShadowLabel(new Rect(x + 38f * scale, nameY, 34f * scale, 28f * scale), "P1:", nameLbl, new Color(0.96f, 0.78f, 0.36f));
        Rect p1Rect = new Rect(x + 72f * scale, nameY, halfW - 34f * scale, 28f * scale);
        GUI.DrawTexture(new Rect(p1Rect.x - 1.5f, p1Rect.y - 1.5f, p1Rect.width + 3f, p1Rect.height + 3f), brassTex);
        p1Name = GUI.TextField(p1Rect, p1Name, 16, fieldStyle);

        float p2X = x + 56f * scale + halfW;
        DrawShadowLabel(new Rect(p2X, nameY, 34f * scale, 28f * scale), "P2:", nameLbl, new Color(0.56f, 0.84f, 0.62f));
        Rect p2Rect = new Rect(p2X + 34f * scale, nameY, halfW - 34f * scale, 28f * scale);
        GUI.DrawTexture(new Rect(p2Rect.x - 1.5f, p2Rect.y - 1.5f, p2Rect.width + 3f, p2Rect.height + 3f), sageTex);
        p2Name = GUI.TextField(p2Rect, p2Name, 16, fieldStyle);

        float gap = 18f * scale;
        float optW = (w - 76f * scale - gap) * 0.5f;
        float optH = 142f * scale;
        float optY = y + 158f * scale;

        Rect opt1 = new Rect(x + 38f * scale, optY, optW, optH);
        Rect opt2 = new Rect(x + 38f * scale + optW + gap, optY, optW, optH);

        DrawChoiceCard(
            opt1,
            scale,
            selected: currentChoice == ShotChoice.RiskApple,
            accent: new Color(0.95f, 0.68f, 0.25f),
            badge: "[1]  HIGH RISK",
            heading: "Risk Apples",
            line1: "Hit the apples on the RIGHT side!",
            line2: $"+1 chance/hit • {applesInRowForInstantWin} streak = WIN • Miss = -{appleMissPenaltyDandas:F0}",
            onClick: () => SelectShotChoice(ShotChoice.RiskApple, false)
        );

        DrawChoiceCard(
            opt2,
            scale,
            selected: currentChoice == ShotChoice.CasualDanda,
            accent: new Color(0.56f, 0.84f, 0.62f),
            badge: "[2]  APPLES OFF",
            heading: "Casual Danda",
            line1: "Apples disabled — pure distance",
            line2: "Throw as far as you can to win!",
            onClick: () => SelectShotChoice(ShotChoice.CasualDanda, false)
        );

        float btnW = Mathf.Min(280f * scale, w - 60f);
        float btnH = 46f * scale;
        Rect btnRect = new Rect(x + (w - btnW) * 0.5f, y + h - 66f * scale, btnW, btnH);

        bool hovered = btnRect.Contains(Event.current.mousePosition);
        GUI.DrawTexture(new Rect(btnRect.x - 2f, btnRect.y - 2f, btnRect.width + 4f, btnRect.height + 4f), sageTex);
        GUI.DrawTexture(btnRect, hovered ? ctaHoverTex : ctaBgTex);

        if (GUI.Button(btnRect, GUIContent.none, GUIStyle.none))
        {
            CloseStartPopup();
        }

        GUIStyle btnText = MakeStyle(Mathf.RoundToInt(17 * scale), TextAnchor.MiddleCenter);
        DrawShadowLabel(btnRect, "PLAY  [ENTER]", btnText, new Color(0.98f, 0.95f, 0.84f));
    }

    private void DrawChoiceCard(
        Rect rect,
        float scale,
        bool selected,
        Color accent,
        string badge,
        string heading,
        string line1,
        string line2,
        System.Action onClick)
    {
        float border = selected ? 3f : 1.5f;
        GUI.color = selected ? accent : new Color(0.88f, 0.70f, 0.36f, 0.45f);
        GUI.DrawTexture(new Rect(rect.x - border, rect.y - border, rect.width + border * 2f, rect.height + border * 2f), brassTex);
        GUI.color = Color.white;

        GUI.DrawTexture(rect, selected ? cardSelectedTex : cardBgTex);

        GUI.color = accent;
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 4f * scale), brassTex);
        GUI.color = Color.white;

        if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
        {
            onClick?.Invoke();
        }

        GUIStyle badgeStyle = MakeStyle(Mathf.RoundToInt(12 * scale), TextAnchor.MiddleCenter);
        DrawShadowLabel(new Rect(rect.x + 8f, rect.y + 10f * scale, rect.width - 16f, 20f * scale), badge, badgeStyle, accent);

        GUIStyle headStyle = MakeStyle(Mathf.RoundToInt(19 * scale), TextAnchor.MiddleCenter);
        DrawShadowLabel(new Rect(rect.x + 8f, rect.y + 32f * scale, rect.width - 16f, 28f * scale), heading, headStyle, new Color(0.99f, 0.93f, 0.76f));

        GUIStyle descStyle = MakeStyle(Mathf.RoundToInt(13 * scale), TextAnchor.MiddleCenter, FontStyle.Normal);
        DrawShadowLabel(new Rect(rect.x + 10f, rect.y + 66f * scale, rect.width - 20f, 22f * scale), line1, descStyle, new Color(0.92f, 0.84f, 0.66f));
        DrawShadowLabel(new Rect(rect.x + 10f, rect.y + 88f * scale, rect.width - 20f, 22f * scale), line2, descStyle, new Color(0.84f, 0.75f, 0.56f));

        if (selected)
        {
            GUIStyle selStyle = MakeStyle(Mathf.RoundToInt(12 * scale), TextAnchor.MiddleCenter);
            DrawShadowLabel(new Rect(rect.x + 8f, rect.y + rect.height - 22f * scale, rect.width - 16f, 18f * scale), "✓ CHOSEN", selStyle, accent);
        }
    }

    private void DrawAppleHitMilestonePopup()
    {
        float age = Mathf.Max(0f, appleHitPopupDuration - appleHitPopupTimer);
        float popScale = Mathf.Lerp(0.84f, 1.0f, 1f - Mathf.Pow(1f - Mathf.Clamp01(age / 0.18f), 3f));

        float w = Mathf.Min(500f, Screen.width - 32f) * popScale;
        float h = 112f * popScale;
        float x = (Screen.width - w) * 0.5f;
        float y = Screen.height * 0.22f;

        Color hitAccent = appleStreak >= Mathf.Max(3, applesInRowForInstantWin) - 1
            ? new Color(0.98f, 0.76f, 0.28f)
            : new Color(0.56f, 0.88f, 0.64f);

        DrawVintageFrame(new Rect(x, y, w, h), hitAccent, 3f);

        GUIStyle hTitle = MakeStyle(Mathf.RoundToInt(28 * popScale), TextAnchor.MiddleCenter);
        DrawShadowLabel(
            new Rect(x + 14f, y + 14f * popScale, w - 28f, 38f * popScale),
            appleHitTitle,
            hTitle,
            hitAccent
        );

        GUIStyle hSub = MakeStyle(Mathf.RoundToInt(18 * popScale), TextAnchor.MiddleCenter);
        DrawShadowLabel(
            new Rect(x + 14f, y + 54f * popScale, w - 28f, 34f * popScale),
            appleHitSubtitle,
            hSub,
            new Color(0.99f, 0.94f, 0.78f)
        );
    }

    private void DrawTurnSwitchPopup()
    {
        float age = Mathf.Max(0f, turnSwitchPopupDuration - turnSwitchPopupTimer);
        float popScale = Mathf.Lerp(0.85f, 1.0f, 1f - Mathf.Pow(1f - Mathf.Clamp01(age / 0.18f), 3f));

        float w = Mathf.Min(480f, Screen.width - 32f) * popScale;
        float h = 104f * popScale;
        float x = (Screen.width - w) * 0.5f;
        float y = Screen.height * 0.22f;

        Color accent = currentPlayer == 1 ? new Color(0.96f, 0.78f, 0.36f) : new Color(0.56f, 0.84f, 0.62f);
        DrawVintageFrame(new Rect(x, y, w, h), accent, 3f);

        GUIStyle tTitle = MakeStyle(Mathf.RoundToInt(27 * popScale), TextAnchor.MiddleCenter);
        DrawShadowLabel(
            new Rect(x + 14f, y + 14f * popScale, w - 28f, 38f * popScale),
            turnSwitchTitle,
            tTitle,
            accent
        );

        GUIStyle tSub = MakeStyle(Mathf.RoundToInt(15 * popScale), TextAnchor.MiddleCenter, FontStyle.Normal);
        DrawShadowLabel(
            new Rect(x + 14f, y + 54f * popScale, w - 28f, 28f * popScale),
            turnSwitchSubtitle,
            tSub,
            new Color(0.98f, 0.92f, 0.76f)
        );
    }

    private void DrawCasualDistancePopup()
    {
        float age = Mathf.Max(0f, casualBannerDuration - casualBannerTimer);
        float popScale = Mathf.Lerp(0.86f, 1.0f, 1f - Mathf.Pow(1f - Mathf.Clamp01(age / 0.18f), 3f));

        float w = Mathf.Min(540f, Screen.width - 32f) * popScale;
        float h = 104f * popScale;
        float x = (Screen.width - w) * 0.5f;
        float y = Screen.height * 0.22f;

        Color sageAccent = new Color(0.56f, 0.84f, 0.62f);
        DrawVintageFrame(new Rect(x, y, w, h), sageAccent, 3f);

        GUIStyle cTitle = MakeStyle(Mathf.RoundToInt(24 * popScale), TextAnchor.MiddleCenter);
        DrawShadowLabel(
            new Rect(x + 14f, y + 14f * popScale, w - 28f, 36f * popScale),
            "THROW AS FAR AS YOU CAN TO WIN!",
            cTitle,
            sageAccent
        );

        GUIStyle cSub = MakeStyle(Mathf.RoundToInt(14 * popScale), TextAnchor.MiddleCenter, FontStyle.Normal);
        DrawShadowLabel(
            new Rect(x + 14f, y + 54f * popScale, w - 28f, 28f * popScale),
            $"{GetActivePlayerName()} • Apples Disabled • Pure Distance in Dandas",
            cSub,
            new Color(0.98f, 0.92f, 0.76f)
        );
    }

    private void DrawVintageMissedPopup()
    {
        float age = Mathf.Max(0f, missedPopupDuration - missedPopupTimer);
        float popScale = Mathf.Lerp(0.86f, 1.0f, 1f - Mathf.Pow(1f - Mathf.Clamp01(age / 0.16f), 3f));
        float sway = Mathf.Sin(Time.unscaledTime * 36f) * 4f * Mathf.Clamp01(missedPopupTimer / 0.6f);

        float w = Mathf.Min(440f, Screen.width - 32f) * popScale;
        float h = 96f * popScale;
        float x = (Screen.width - w) * 0.5f + sway;
        float y = Screen.height * 0.22f;

        DrawVintageFrame(new Rect(x, y, w, h), new Color(0.95f, 0.42f, 0.28f), 2.5f);

        GUIStyle mTitle = MakeStyle(Mathf.RoundToInt(27 * popScale), TextAnchor.MiddleCenter);
        DrawShadowLabel(new Rect(x + 12f, y + 14f * popScale, w - 24f, 36f * popScale), "MISSED!", mTitle, new Color(0.98f, 0.45f, 0.30f));

        GUIStyle mSub = MakeStyle(Mathf.RoundToInt(14 * popScale), TextAnchor.MiddleCenter, FontStyle.Normal);
        DrawShadowLabel(
            new Rect(x + 12f, y + 52f * popScale, w - 24f, 28f * popScale),
            $"Aim for apples on the RIGHT  •  -{appleMissPenaltyDandas:F0} Dandas",
            mSub,
            new Color(0.95f, 0.87f, 0.68f)
        );
    }

    private void DrawVintageWinnerPopup()
    {
        float popScale = Mathf.Lerp(0.85f, 1.0f, 1f - Mathf.Pow(1f - Mathf.Clamp01(winnerPopupTimer / 0.25f), 3f));
        float bob = Mathf.Sin(winnerPopupTimer * 4.2f) * 4f;

        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), dimTex);

        float w = Mathf.Min(560f, Screen.width - 32f) * popScale;
        float h = Mathf.Min(295f, Screen.height - 32f) * popScale;
        float x = (Screen.width - w) * 0.5f;
        float y = (Screen.height - h) * 0.5f + bob * 0.35f;

        DrawVintageFrame(new Rect(x, y, w, h), new Color(0.55f, 0.88f, 0.65f), 3f);

        string p1Label = GetPlayerName(1);
        string p2Label = GetPlayerName(2);

        string winnerLabel = "WINNER!";
        string subtitle;
        if (instantWinner > 0)
        {
            winnerLabel = $"WINNER! — {GetPlayerName(instantWinner).ToUpper()}";
            subtitle = $"{applesInRowForInstantWin} Apples in a Row";
        }
        else if (Mathf.Abs(p1TotalDandas - p2TotalDandas) < 0.01f)
        {
            winnerLabel = "TIE GAME!";
            subtitle = $"Both at {p1TotalDandas:F1} Dandas";
        }
        else
        {
            int winIdx = p1TotalDandas > p2TotalDandas ? 1 : 2;
            winnerLabel = $"WINNER! — {GetPlayerName(winIdx).ToUpper()}";
            subtitle = $"{Mathf.Max(p1TotalDandas, p2TotalDandas):F1} Dandas";
        }

        GUIStyle crown = MakeStyle(Mathf.RoundToInt(13 * popScale), TextAnchor.MiddleCenter);
        DrawShadowLabel(new Rect(x + 20f, y + (22f + bob * 0.4f) * popScale, w - 40f, 20f * popScale), "✦  COURTYARD CHAMPION  ✦", crown, new Color(0.88f, 0.68f, 0.30f));

        GUIStyle winTitle = MakeStyle(Mathf.RoundToInt(30 * popScale), TextAnchor.MiddleCenter);
        DrawShadowLabel(new Rect(x + 20f, y + 44f * popScale, w - 40f, 42f * popScale), winnerLabel, winTitle, new Color(0.62f, 0.92f, 0.70f));

        GUIStyle winSub = MakeStyle(Mathf.RoundToInt(16 * popScale), TextAnchor.MiddleCenter);
        DrawShadowLabel(new Rect(x + 20f, y + 90f * popScale, w - 40f, 28f * popScale), subtitle, winSub, new Color(0.96f, 0.89f, 0.70f));
        DrawShadowLabel(
            new Rect(x + 20f, y + 124f * popScale, w - 40f, 26f * popScale),
            $"{p1Label}: {p1TotalDandas:F1} Dandas   •   {p2Label}: {p2TotalDandas:F1} Dandas",
            MakeStyle(Mathf.RoundToInt(14 * popScale), TextAnchor.MiddleCenter, FontStyle.Normal),
            new Color(0.86f, 0.77f, 0.58f)
        );

        float btnW = Mathf.Min(240f * popScale, w - 48f);
        float btnH = 42f * popScale;
        Rect btnRect = new Rect(x + (w - btnW) * 0.5f, y + h - 66f * popScale, btnW, btnH);

        GUI.DrawTexture(new Rect(btnRect.x - 2f, btnRect.y - 2f, btnRect.width + 4f, btnRect.height + 4f), sageTex);
        GUI.DrawTexture(btnRect, btnRect.Contains(Event.current.mousePosition) ? ctaHoverTex : ctaBgTex);

        if (GUI.Button(btnRect, GUIContent.none, GUIStyle.none))
        {
            RestartMatchFromPlayAgain();
        }

        DrawShadowLabel(btnRect, "PLAY AGAIN  [R]", MakeStyle(Mathf.RoundToInt(15 * popScale), TextAnchor.MiddleCenter), new Color(0.98f, 0.95f, 0.84f));
    }
}