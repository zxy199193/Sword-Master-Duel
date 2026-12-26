using UnityEngine;
using UnityEngine.UI;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// 物理惯性打击条管理器（M1 升级版）：
/// 完整保留 0~100 物理往返 + 匀减速刹车公式，新增：
/// 1) 5A 规则：进攻模式常规无限时，仅【急躁】等特殊情形启用倒计时；
/// 2) 2A 防守截招模式（Intercept）：1.5s~2.0s 短窗 + 稳挡区/完美截招区双层判定；
/// 3) 剑心洞察 2.0 视觉提示与 L1 四色系废土配色。
/// </summary>
public class HitBarManager : MonoBehaviour
{
    [Header("UI References")]
    public GameObject backgroundMask;
    public RectTransform baseBarRect;
    public RectTransform sliderRect;
    public Button slashButton;
    public Text countdownText;

    public Text titleText;
    public SkillItemUI skillInfoUI;

    [Header("Stats Texts")]
    public Text speedText;
    public Text slowdownText;

    [Header("Defense Modifiers")]
    public GameObject defenseDamageNode;
    public Text defenseDamageText;
    public GameObject hitWidthAmendNode;
    public Text hitWidthAmendText;

    [Header("Hit Section Generator")]
    public GameObject sectionPrefab;
    public Transform sectionsRoot;

    [Header("M1 双模式与 5A/2A 扩展 UI (可选，详见 UI_Contract_M1)")]
    public GameObject countdownRoot;
    public Image countdownFillImage;
    public Text slashButtonLabel;
    public Text modeBannerText;
    public GameObject attackBarFrame;
    public GameObject interceptBarFrame;
    public GameObject hyperSenseOverlayEffect;

    private float aiPerfectTarget;
    private float aiReactionTimeError;
    private int aiTargetBounces = 0;
    private int aiCurrentBounces = 0;

    // ==========================================
    // 运行时状态 (Runtime State)
    // ==========================================
    private enum HitBarState { Idle, Moving, Stopping, Finished }
    private HitBarState currentState = HitBarState.Idle;
    private HitBarMode currentMode = HitBarMode.Attack;

    private HitBarConfig currentConfig;
    private InterceptBarConfig currentInterceptConfig;
    private float currentSliderPos;
    private float currentSpeed;
    private float timeRemaining;
    private float initialTimeLimit;
    private bool hasTimeLimit;
    private int moveDirection = 1;

    private int targetHitCount;
    private int currentHitCount;
    private readonly List<HitSection?> accumulatedHits = new List<HitSection?>();
    private Action<List<HitSection?>, bool> onHitComplete;
    private Action<InterceptResult> onInterceptComplete;

    private bool isAIPlay = false;
    private BattleEntity currentCaster;

    private float currentSmokeAlpha = 30f;
    private bool smokeFadingDown = true;

    private BattleManager battleManager;

    private void Awake()
    {
        battleManager = FindObjectOfType<BattleManager>();
        if (slashButton != null)
        {
            slashButton.onClick.RemoveAllListeners();
            slashButton.onClick.AddListener(OnSlashClicked);
        }
    }

    private void Update()
    {
        if (currentState == HitBarState.Idle || currentState == HitBarState.Finished) return;

        // 5A 倒计时控制：仅在限时开启（急躁 / 2A截招 / 旧模式）时计时
        if (hasTimeLimit)
        {
            timeRemaining -= Time.deltaTime;
            if (countdownText != null) countdownText.text = Mathf.Max(0f, timeRemaining).ToString("F1") + "s";
            if (countdownFillImage != null && initialTimeLimit > 0f)
                countdownFillImage.fillAmount = Mathf.Clamp01(timeRemaining / initialTimeLimit);

            if (timeRemaining <= 0f)
            {
                if (currentMode == HitBarMode.Intercept) FinishIntercept(InterceptResult.MissOrTimeout);
                else FinishHit(true);
                return;
            }
        }

        if (currentState == HitBarState.Moving && isAIPlay && currentMode == HitBarMode.Attack)
        {
            ProcessAILogic();
        }

        // 仅在 Moving 状态刷新速度，保证 Stopping 刹车物理平滑，同时让眩晕噪点生效
        if (currentState == HitBarState.Moving)
        {
            currentSpeed = currentCaster != null
                ? currentCaster.GetFinalHitBarSpeed(GlobalBattleRules.globalHitBarBaseSpeed)
                : GlobalBattleRules.globalHitBarBaseSpeed;
        }

        if (currentState == HitBarState.Moving || currentState == HitBarState.Stopping)
        {
            currentSliderPos += currentSpeed * moveDirection * Time.deltaTime;

            if (currentSliderPos >= 100f)
            {
                currentSliderPos = 100f;
                moveDirection = -1;
                if (isAIPlay) aiCurrentBounces++;
            }
            else if (currentSliderPos <= 0f)
            {
                currentSliderPos = 0f;
                moveDirection = 1;
                if (isAIPlay) aiCurrentBounces++;
            }

            if (currentCaster != null &&
                currentCaster.activeStatuses.ContainsKey(StatusType.Smoked) &&
                !currentCaster.isHyperSenseActiveThisTurn)
            {
                float fadeSpeed = 15f;
                if (smokeFadingDown)
                {
                    currentSmokeAlpha -= fadeSpeed * Time.deltaTime;
                    if (currentSmokeAlpha <= 0f) { currentSmokeAlpha = 0f; smokeFadingDown = false; }
                }
                else
                {
                    currentSmokeAlpha += fadeSpeed * Time.deltaTime;
                    if (currentSmokeAlpha >= 30f) { currentSmokeAlpha = 30f; smokeFadingDown = true; }
                }
            }
        }

        if (currentState == HitBarState.Stopping)
        {
            float finalSlowdown = currentCaster != null
                ? currentCaster.GetFinalHitBarSlowdown(GlobalBattleRules.globalHitBarBaseSlowdown)
                : GlobalBattleRules.globalHitBarBaseSlowdown;

            currentSpeed = finalSlowdown > 0f ? currentSpeed - (finalSlowdown * Time.deltaTime) : 0f;

            if (currentSpeed <= 0f)
            {
                currentSpeed = 0f;
                if (currentMode == HitBarMode.Intercept) EvaluateInterceptResult();
                else EvaluateResult();
            }
        }

        float displaySpeed = currentCaster != null
            ? currentCaster.GetFinalHitBarSpeed(GlobalBattleRules.globalHitBarBaseSpeed)
            : GlobalBattleRules.globalHitBarBaseSpeed;
        if (speedText != null) speedText.text = Mathf.RoundToInt(displaySpeed).ToString();

        float currentSlowdown = currentCaster != null
            ? currentCaster.GetFinalHitBarSlowdown(GlobalBattleRules.globalHitBarBaseSlowdown)
            : GlobalBattleRules.globalHitBarBaseSlowdown;
        if (slowdownText != null) slowdownText.text = Mathf.RoundToInt(currentSlowdown).ToString();

        UpdateSliderUI();
    }

    // ==========================================
    // 模式 1：进攻物理打击条（5A 支持无超时）
    // ==========================================

    public void StartHitBar(HitBarConfig config, int hitTimes, Action<List<HitSection?>, bool> onComplete,
                            BattleEntity caster, SkillSlot skillSlot, bool isAI = false)
    {
        if (battleManager == null) battleManager = FindObjectOfType<BattleManager>();
        currentMode = HitBarMode.Attack;
        currentConfig = config;
        onInterceptComplete = null;
        onHitComplete = onComplete;
        isAIPlay = isAI;
        currentCaster = caster;

        // 剑心洞察 2.0 屏蔽遮蔽雷区
        if (caster != null && caster.activeStatuses.ContainsKey(StatusType.Obscured) && !caster.isHyperSenseActiveThisTurn)
        {
            var sectionList = currentConfig.sections != null ? currentConfig.sections.ToList() : new List<HitSection>();
            sectionList.Add(new HitSection
            {
                level = SectionLevel.Level99,
                axisPosition = UnityEngine.Random.Range(15f, 85f),
                width = 30f
            });
            currentConfig.sections = sectionList.ToArray();
        }

        ClampSections(currentConfig.sections);

        targetHitCount = Mathf.Max(1, hitTimes);
        currentHitCount = 0;
        accumulatedHits.Clear();

        if (backgroundMask != null) backgroundMask.SetActive(true);
        if (attackBarFrame != null) attackBarFrame.SetActive(true);
        if (interceptBarFrame != null) interceptBarFrame.SetActive(false);
        if (slashButtonLabel != null) slashButtonLabel.text = "斩";
        if (titleText != null && caster != null && caster.roleData != null)
            titleText.text = $"{caster.roleData.roleName} 的攻击";

        bool hyperActive = caster != null && caster.isHyperSenseActiveThisTurn;
        if (hyperSenseOverlayEffect != null) hyperSenseOverlayEffect.SetActive(hyperActive);
        if (modeBannerText != null)
        {
            if (hyperActive) modeBannerText.text = "剑心洞察 · 慢放破绽";
            else if (caster != null && caster.activeStatuses.ContainsKey(StatusType.Impatient)) modeBannerText.text = "急躁 · 限时出刀!";
            else modeBannerText.text = skillSlot != null && skillSlot.skillData != null ? skillSlot.skillData.skillName : "出刀判定";
        }

        if (skillInfoUI != null && skillSlot != null && caster != null)
        {
            skillInfoUI.Init(skillSlot, caster, null, null, false, battleManager, hideButtons: true);
            if (skillInfoUI.miniHitBarRoot != null) skillInfoUI.miniHitBarRoot.SetActive(false);
        }

        if (slashButton != null) slashButton.gameObject.SetActive(!isAIPlay);

        RefreshDefenseModifierBadges(caster);

        // 5A 限时控制：actionTime <= 0 且非急躁 => 无限时
        float computedTime = currentCaster != null ? currentCaster.GetFinalActionTime(config.actionTime) : config.actionTime;
        hasTimeLimit = computedTime > 0.01f;
        initialTimeLimit = computedTime;
        timeRemaining = computedTime;

        if (countdownRoot != null) countdownRoot.SetActive(hasTimeLimit);
        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(hasTimeLimit);
            if (hasTimeLimit) countdownText.text = timeRemaining.ToString("F1") + "s";
        }
        if (countdownFillImage != null) countdownFillImage.fillAmount = 1f;

        gameObject.SetActive(true);
        CreateSectionsUI();
        ResetSliderForNextHit();

        currentSmokeAlpha = 30f;
        smokeFadingDown = true;
    }

    // ==========================================
    // 模式 2：2A 防守截招打击条（1.5s~2.0s 短窗双区）
    // ==========================================

    public void StartInterceptHitBar(InterceptBarConfig interceptConfig, BattleEntity defender, Action<InterceptResult> onComplete)
    {
        if (battleManager == null) battleManager = FindObjectOfType<BattleManager>();
        currentMode = HitBarMode.Intercept;
        currentInterceptConfig = interceptConfig;
        onHitComplete = null;
        onInterceptComplete = onComplete;
        isAIPlay = false;
        currentCaster = defender;

        targetHitCount = 1;
        currentHitCount = 0;

        if (backgroundMask != null) backgroundMask.SetActive(true);
        if (attackBarFrame != null) attackBarFrame.SetActive(false);
        if (interceptBarFrame != null) interceptBarFrame.SetActive(true);
        if (defenseDamageNode != null) defenseDamageNode.SetActive(false);
        if (hitWidthAmendNode != null) hitWidthAmendNode.SetActive(false);
        if (slashButton != null) slashButton.gameObject.SetActive(true);
        if (slashButtonLabel != null) slashButtonLabel.text = "截!";

        bool hyperActive = defender != null && defender.isHyperSenseActiveThisTurn;
        if (hyperSenseOverlayEffect != null) hyperSenseOverlayEffect.SetActive(hyperActive);

        string banner = !string.IsNullOrEmpty(interceptConfig.bannerLabel)
            ? interceptConfig.bannerLabel
            : (interceptConfig.isBossUltimate ? "必杀来袭 · 强制截招!" : "防守截招 · 看破出手!");
        if (titleText != null) titleText.text = banner;
        if (modeBannerText != null) modeBannerText.text = banner;

        hasTimeLimit = true;
        initialTimeLimit = Mathf.Max(0.6f, interceptConfig.windowDuration);
        timeRemaining = initialTimeLimit;

        if (countdownRoot != null) countdownRoot.SetActive(true);
        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(true);
            countdownText.text = timeRemaining.ToString("F1") + "s";
        }
        if (countdownFillImage != null) countdownFillImage.fillAmount = 1f;

        gameObject.SetActive(true);
        CreateInterceptSectionsUI(interceptConfig);
        ResetSliderForNextHit();

        currentSmokeAlpha = 30f;
        smokeFadingDown = true;

        Debug.Log($"<color=#F2C14E>[HitBarManager] 启动 2A 防守截招打击条：窗口 {initialTimeLimit:F2}s，稳挡宽 {interceptConfig.steadyWidth:F1}，完美宽 {interceptConfig.perfectWidth:F1}</color>");
    }

    private void RefreshDefenseModifierBadges(BattleEntity caster)
    {
        BattleEntity opponent = null;
        SkillSlot opponentSkill = null;
        if (battleManager != null)
        {
            opponent = (caster == battleManager.playerEntity) ? battleManager.enemyEntity : battleManager.playerEntity;
            if (opponent != null)
            {
                opponentSkill = (opponent == battleManager.playerEntity)
                    ? battleManager.currentPlayerSkill
                    : battleManager.currentEnemySkill;
            }
        }

        if (defenseDamageNode != null)
        {
            bool isDefending = opponent != null && opponent.tempDamageReduction > 0f;
            defenseDamageNode.SetActive(isDefending);
            if (isDefending && defenseDamageText != null)
            {
                int val = Mathf.RoundToInt(opponent.tempDamageReduction);
                defenseDamageText.text = val > 0 ? $"-{val}" : val.ToString();
            }
        }

        if (hitWidthAmendNode != null)
        {
            bool isDefOrDodge = opponentSkill != null && opponentSkill.skillData != null &&
                                (opponentSkill.skillData.skillType == SkillType.Defend || opponentSkill.skillData.skillType == SkillType.Dodge);
            hitWidthAmendNode.SetActive(isDefOrDodge);
            if (isDefOrDodge && opponent != null && hitWidthAmendText != null)
            {
                int val = Mathf.RoundToInt(opponent.tempHitWidthModifier);
                hitWidthAmendText.text = val > 0 ? $"+{val}" : val.ToString();
            }
        }
    }

    private void ClampSections(HitSection[] sections)
    {
        if (sections == null) return;
        for (int i = 0; i < sections.Length; i++)
        {
            HitSection sec = sections[i];
            float w = sec.width;
            if (w >= 100f)
            {
                w = 100f;
                sec.axisPosition = 50f;
            }
            else
            {
                float halfW = w / 2f;
                sec.axisPosition = Mathf.Clamp(sec.axisPosition, halfW, 100f - halfW);
            }
            sec.width = w;
            sections[i] = sec;
        }
    }

    private void ResetSliderForNextHit()
    {
        if (currentMode == HitBarMode.Intercept)
        {
            // 截招条固定从边缘滑向中心，给玩家可预判的截刀节奏
            bool startLeft = UnityEngine.Random.Range(0, 2) == 0;
            currentSliderPos = startLeft ? 5f : 95f;
            moveDirection = startLeft ? 1 : -1;
        }
        else
        {
            currentSliderPos = UnityEngine.Random.Range(0f, 100f);
            moveDirection = UnityEngine.Random.Range(0, 2) == 0 ? 1 : -1;
        }

        currentSpeed = currentCaster != null
            ? currentCaster.GetFinalHitBarSpeed(GlobalBattleRules.globalHitBarBaseSpeed)
            : GlobalBattleRules.globalHitBarBaseSpeed;

        currentState = HitBarState.Moving;
        if (slashButton != null) slashButton.interactable = true;

        if (isAIPlay && currentMode == HitBarMode.Attack && currentConfig.sections != null && currentConfig.sections.Length > 0)
        {
            var bestSection = currentConfig.sections.OrderByDescending(s => s.level).FirstOrDefault();
            aiPerfectTarget = bestSection.axisPosition;
            float tolerance = currentCaster != null ? currentCaster.currentAiReactionTolerance : 0.2f;
            aiReactionTimeError = UnityEngine.Random.Range(-tolerance, tolerance);
            aiCurrentBounces = 0;
            int maxBounces = (currentCaster != null && currentCaster.roleData != null) ? Mathf.Max(0, currentCaster.roleData.aiMaxBounces) : 3;
            aiTargetBounces = UnityEngine.Random.Range(0, maxBounces + 1);
        }
    }

    private void ProcessAILogic()
    {
        if (aiCurrentBounces < aiTargetBounces) return;
        float finalSlowdown = currentCaster != null
            ? currentCaster.GetFinalHitBarSlowdown(GlobalBattleRules.globalHitBarBaseSlowdown)
            : GlobalBattleRules.globalHitBarBaseSlowdown;

        float stopDistance = finalSlowdown > 0 ? (currentSpeed * currentSpeed) / (2f * finalSlowdown) : 0;
        float idealClickPos = aiPerfectTarget - (stopDistance * moveDirection) + (currentSpeed * aiReactionTimeError * moveDirection);

        if (idealClickPos < 0f || idealClickPos > 100f)
        {
            idealClickPos = aiPerfectTarget - (stopDistance * moveDirection) - (currentSpeed * aiReactionTimeError * moveDirection);
            idealClickPos = Mathf.Clamp(idealClickPos, 0f, 100f);
        }

        bool shouldClick = (moveDirection == 1 && currentSliderPos >= idealClickPos) ||
                           (moveDirection == -1 && currentSliderPos <= idealClickPos);
        if (shouldClick) OnSlashClicked();
    }

    public void OnSlashClicked()
    {
        if (currentState == HitBarState.Moving)
        {
            currentState = HitBarState.Stopping;
            if (slashButton != null) slashButton.interactable = false;
        }
    }

    private void EvaluateResult()
    {
        HitSection? bestHit = null;
        int highestLevel = -1;
        bool isObscuredHit = false;

        if (currentConfig.sections != null)
        {
            foreach (var section in currentConfig.sections)
            {
                float minBound = section.axisPosition - (section.width / 2f);
                float maxBound = section.axisPosition + (section.width / 2f);

                if (currentSliderPos >= minBound && currentSliderPos <= maxBound)
                {
                    if (section.level == SectionLevel.Level99)
                    {
                        isObscuredHit = true;
                    }
                    else
                    {
                        int levelValue = (int)section.level;
                        if (levelValue > highestLevel)
                        {
                            highestLevel = levelValue;
                            bestHit = section;
                        }
                    }
                }
            }
        }

        if (isObscuredHit)
        {
            bestHit = null;
            Debug.Log("[HitBarManager] 滑块落入遮蔽雷区，强制判为 Miss！");
        }

        accumulatedHits.Add(bestHit);
        currentHitCount++;

        if (currentHitCount >= targetHitCount) FinishHit(false);
        else ResetSliderForNextHit();
    }

    private void EvaluateInterceptResult()
    {
        float dist = Mathf.Abs(currentSliderPos - currentInterceptConfig.centerAxis);
        float perfectHalf = currentInterceptConfig.perfectWidth * 0.5f;
        float steadyHalf = currentInterceptConfig.steadyWidth * 0.5f;

        InterceptResult res;
        if (dist <= perfectHalf) res = InterceptResult.PerfectIntercept;
        else if (dist <= steadyHalf) res = InterceptResult.SteadyGuard;
        else res = InterceptResult.MissOrTimeout;

        Debug.Log($"<color=#F2C14E>[HitBarManager] 截招刹停位置={currentSliderPos:F1}，中轴={currentInterceptConfig.centerAxis:F1}，结果={res}</color>");
        FinishIntercept(res);
    }

    private void FinishHit(bool isTimeout)
    {
        CloseHitBarVisuals();
        var cb = onHitComplete;
        onHitComplete = null;
        cb?.Invoke(new List<HitSection?>(accumulatedHits), isTimeout);
    }

    private void FinishIntercept(InterceptResult result)
    {
        CloseHitBarVisuals();
        var cb = onInterceptComplete;
        onInterceptComplete = null;
        cb?.Invoke(result);
    }

    private void CloseHitBarVisuals()
    {
        currentState = HitBarState.Finished;
        if (backgroundMask != null) backgroundMask.SetActive(false);
        if (hyperSenseOverlayEffect != null) hyperSenseOverlayEffect.SetActive(false);
        gameObject.SetActive(false);

        if (slashButton != null) slashButton.interactable = true;
        ResetSliderAlpha();
    }

    private void ResetSliderAlpha()
    {
        if (sliderRect == null) return;
        var img = sliderRect.GetComponent<Image>() ?? sliderRect.GetComponentInChildren<Image>();
        if (img != null) img.color = new Color(img.color.r, img.color.g, img.color.b, 1f);
    }

    private void UpdateSliderUI()
    {
        if (sliderRect == null || baseBarRect == null) return;

        sliderRect.anchorMin = new Vector2(0.5f, sliderRect.anchorMin.y);
        sliderRect.anchorMax = new Vector2(0.5f, sliderRect.anchorMax.y);

        float width = baseBarRect.rect.width;
        float anchoredX = Mathf.Clamp((currentSliderPos / 100f) * width - (width / 2f), -width / 2f, width / 2f);
        sliderRect.anchoredPosition = new Vector2(anchoredX, sliderRect.anchoredPosition.y);

        var img = sliderRect.GetComponent<Image>() ?? sliderRect.GetComponentInChildren<Image>();
        if (img != null)
        {
            bool smoked = currentCaster != null &&
                          currentCaster.activeStatuses.ContainsKey(StatusType.Smoked) &&
                          !currentCaster.isHyperSenseActiveThisTurn;
            img.color = new Color(img.color.r, img.color.g, img.color.b, smoked ? currentSmokeAlpha / 255f : 1f);
        }
    }

    private void CreateSectionsUI()
    {
        if (sectionsRoot == null || sectionPrefab == null || baseBarRect == null) return;
        foreach (Transform child in sectionsRoot) Destroy(child.gameObject);
        if (currentConfig.sections == null) return;

        float totalWidth = baseBarRect.rect.width;
        var sortedSections = currentConfig.sections.OrderBy(s => s.level).ToList();

        foreach (var section in sortedSections)
        {
            SpawnSectionBar(section.axisPosition, section.width, GlobalBattleRules.GetSectionColor(section.level), totalWidth);
        }
    }

    private void CreateInterceptSectionsUI(InterceptBarConfig cfg)
    {
        if (sectionsRoot == null || sectionPrefab == null || baseBarRect == null) return;
        foreach (Transform child in sectionsRoot) Destroy(child.gameObject);

        float totalWidth = baseBarRect.rect.width;
        // 先画外围稳挡区（琥珀暖橘），再叠核心完美截招区（熔铜亮黄）
        SpawnSectionBar(cfg.centerAxis, Mathf.Clamp(cfg.steadyWidth, 2f, 100f), GlobalBattleRules.InterceptSteadyColor, totalWidth);
        SpawnSectionBar(cfg.centerAxis, Mathf.Clamp(cfg.perfectWidth, 2f, cfg.steadyWidth), GlobalBattleRules.InterceptPerfectColor, totalWidth);
    }

    private void SpawnSectionBar(float axisPos, float widthPct, Color color, float totalWidth)
    {
        GameObject go = Instantiate(sectionPrefab, sectionsRoot);
        RectTransform rt = go.GetComponent<RectTransform>();
        Image img = go.GetComponent<Image>();

        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);

        float elementWidth = (widthPct / 100f) * totalWidth;
        float anchoredX = (axisPos / 100f) * totalWidth - (totalWidth / 2f);
        rt.sizeDelta = new Vector2(elementWidth, 0f);
        rt.anchoredPosition = new Vector2(anchoredX, 0f);

        if (img != null) img.color = color;
    }
}
