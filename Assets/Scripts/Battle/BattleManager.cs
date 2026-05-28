using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static GlobalBattleRules;

public class BattleManager : MonoBehaviour
{
    [Header("Core Systems & Entities")]
    public HitBarManager hitBarManager;
    public BattleEntity playerEntity;
    public BattleEntity enemyEntity;

    [Header("UI References")]
    public ActionPanelUI actionPanelUI;
    public RoleInfoUI playerInfoUI;
    public RoleInfoUI enemyInfoUI;

    [Header("Battle Tutorial Panel (New)")]
    public GameObject battleTutorialPanel;
    public UnityEngine.UI.Button closeTutorialBtn;
    public UnityEngine.UI.Button openTutorialBtn;

    [Header("End Game Popups")]
    public GameObject gameVictoryPanel;
    public GameObject gameDefeatPanel;
    public UnityEngine.UI.Button victoryMainMenuBtn;
    public UnityEngine.UI.Button defeatMainMenuBtn;

    private void Start()
    {
        if (victoryMainMenuBtn != null)
            victoryMainMenuBtn.onClick.AddListener(OnEndGameReturnToMainMenu);
        if (defeatMainMenuBtn != null)
            defeatMainMenuBtn.onClick.AddListener(OnEndGameReturnToMainMenu);

        if (closeTutorialBtn != null)
            closeTutorialBtn.onClick.AddListener(CloseTutorialPanel);
        if (openTutorialBtn != null)
            openTutorialBtn.onClick.AddListener(OpenTutorialPanel);

        FindHyperSenseUIElements();
    }

    private void OnEndGameReturnToMainMenu()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ReturnToMainMenu();
        }
    }

    [Header("飘字挂点 (1) 通用 - Miss/Debuff等提示文字")]
    public Transform playerGeneralAnchor;
    public Transform enemyGeneralAnchor;
    [Header("飘字挂点 (2) 战斗伤害 - 随机偏移")]
    public Transform playerDamageAnchor;
    public Transform enemyDamageAnchor;
    [Header("飘字挂点 (3) 恢复信息（HP+体力合并，挂 VerticalLayoutGroup）")]
    public Transform playerRecoverAnchor;
    public Transform enemyRecoverAnchor;
    [Header("飘字挂点 (5) 行动信息")]
    public Transform playerActionInfoAnchor;
    public Transform enemyActionInfoAnchor;

    [Header("特效预制体 (Effect Prefabs)")]
    public GameObject hitEffectPrefab;
    [Tooltip("不同命中区间的特效，索引 0-6 对应 Level0-Level6。留空则使用上面的默认特效")]
    public GameObject[] leveledHitEffectPrefabs;
    public float hitEffectLifeTime = 0.5f;

    [Header("Broadcast UI (广播系统)")]
    public GameObject broadcastUIRoot;
    public UnityEngine.UI.Text broadcastText;

    [Header("VFX & Prefabs")]
    public GameObject actionInfoPrefab;
    public GameObject normalDamagePrefab; // 普通伤害 + Miss 飘字
    public GameObject critDamagePrefab;   // 暴击伤害飘字
    public GameObject infoPopupPrefab;    // 通用信息飘字（恢复、状态提示等）

    [Header("Hyper-Sense (超感应)")]
    public UnityEngine.UI.Button hyperSenseBtn;
    public UnityEngine.UI.Text hyperSenseCountText;
    public GameObject hyperSenseTipNode;
    public UnityEngine.UI.Text hyperSenseTipText;
    public GameObject hyperSenseVfxPrefab;
    public AudioClip hyperSenseSfx;

    [HideInInspector] public int currentHyperSenseCount = 0;

    // ==========================================
    // 运行时状态 (Runtime State)
    // ==========================================
    private BattleState currentState;

    [HideInInspector] public List<HitSection?> currentHitResults = new List<HitSection?>();
    [HideInInspector] public bool currentAttackTimeout;
    [HideInInspector] public bool isPlayerAttacking;

    // 全部改为接收 SkillSlot 包装盒
    [HideInInspector] public SkillSlot currentPlayerSkill;
    [HideInInspector] public SkillSlot currentPlayerSubSkill;
    [HideInInspector] public SkillSlot currentEnemySkill;
    [HideInInspector] public SkillSlot currentEnemySubSkill;
    [HideInInspector] public SkillSlot currentExecutingSkill;

    // ==========================================
    // 战斗序列追踪 (Queue Tracking)
    // ==========================================
    [HideInInspector] public bool isPlayerAttackResolved;
    [HideInInspector] public bool isEnemyAttackResolved;

    private void Update()
    {
        currentState?.Execute();
    }

    public void ChangeState(BattleState newState)
    {
        if (currentState != null) currentState.Exit();
        currentState = newState;
        Debug.Log($"<color=cyan>[BattleManager] 进入状态：{newState.GetType().Name}</color>");
        currentState.Enter();
    }

    public void OnPlayerSelectedAction() { }

    // 参数类型改为 SkillSlot
    public void OnPlayerActionConfirmed(SkillSlot mainSkill, SkillSlot subSkill, bool isAutoCast = false)
    {
        playerEntity.ResetTurnData();
        enemyEntity.ResetTurnData();

        currentPlayerSkill = mainSkill;
        currentPlayerSubSkill = subSkill;

        if (hyperSenseTipNode != null)
        {
            hyperSenseTipNode.SetActive(false);
        }

        // 更新敌人招式的连续使用次数
        if (enemyEntity.runtimeSkills != null && enemyEntity.runtimeSkills.Count > 0)
        {
            foreach (var slot in enemyEntity.runtimeSkills)
            {
                if (slot != null && (slot == currentEnemySkill || slot == currentEnemySubSkill))
                {
                    if (enemyEntity.skillConsecutiveUses.ContainsKey(slot))
                        enemyEntity.skillConsecutiveUses[slot]++;
                    else
                        enemyEntity.skillConsecutiveUses[slot] = 1;
                }
                else if (slot != null)
                {
                    enemyEntity.skillConsecutiveUses[slot] = 0;
                }
            }
        }

        string pMain = currentPlayerSkill != null ? currentPlayerSkill.skillData.skillName : "无";
        string pSub = currentPlayerSubSkill != null ? currentPlayerSubSkill.skillData.skillName : "无";
        string eMain = currentEnemySkill != null ? currentEnemySkill.skillData.skillName : "无";
        string eSub = currentEnemySubSkill != null ? currentEnemySubSkill.skillData.skillName : "无";

        Debug.Log($"<color=cyan>[Combat] 玩家: 主[{pMain}] 副[{pSub}] | 敌人: 主[{eMain}] 副[{eSub}]</color>");

        // 判定双方是否都选择了防御/闪避（这种情况下不消耗主技能体力）
        bool isBothDefensive = false;
        if (currentPlayerSkill != null && currentEnemySkill != null)
        {
            var pType = currentPlayerSkill.skillData.skillType;
            var eType = currentEnemySkill.skillData.skillType;
            bool pIsDef = (pType == SkillType.Defend || pType == SkillType.Dodge);
            bool eIsDef = (eType == SkillType.Defend || eType == SkillType.Dodge);
            if (pIsDef && eIsDef)
            {
                isBothDefensive = true;
                Debug.Log("<color=orange>[Combat] 双方均选择了防守，本轮主技能体力消耗豁免！</color>");
            }
        }

        // 动态获取费用并扣除体力
        if (currentPlayerSkill != null) 
        {
            int cost = isAutoCast ? 0 : (isBothDefensive ? 0 : GetActualSkillCost(playerEntity, currentPlayerSkill, currentPlayerSubSkill));
            playerEntity.ConsumeStamina(cost);
            if (currentPlayerSkill.skillData.skillType == SkillType.Attack)
            {
                playerEntity.hasUsedAttackSkillInThisBattle = true;
            }
        }
        if (currentPlayerSubSkill != null) 
        {
            playerEntity.ConsumeStamina(GetActualSkillCost(playerEntity, currentPlayerSubSkill));
            if (currentPlayerSubSkill.skillData.skillType == SkillType.Attack)
            {
                playerEntity.hasUsedAttackSkillInThisBattle = true;
            }
        }

        if (currentEnemySkill != null) 
        {
            int cost = isBothDefensive ? 0 : GetActualSkillCost(enemyEntity, currentEnemySkill, currentEnemySubSkill);
            enemyEntity.ConsumeStamina(cost);
            if (currentEnemySkill.skillData.skillType == SkillType.Attack)
            {
                enemyEntity.hasUsedAttackSkillInThisBattle = true;
            }
        }
        if (currentEnemySubSkill != null) 
        {
            enemyEntity.ConsumeStamina(GetActualSkillCost(enemyEntity, currentEnemySubSkill));
            if (currentEnemySubSkill.skillData.skillType == SkillType.Attack)
            {
                enemyEntity.hasUsedAttackSkillInThisBattle = true;
            }
        }
        // ==========================================
        // 钉刺的动作惩罚检测
        // ==========================================
        void ApplySpikesDamage(BattleEntity entity, SkillSlot skill)
        {
            if (skill != null && entity.activeStatuses.ContainsKey(StatusType.Spikes))
            {
                if (skill.skillData.skillType == SkillType.Attack || skill.skillData.skillType == SkillType.Dodge)
                {
                    bool hitLanded = entity.TakeDamage(5);
                    if (hitLanded)
                    {
                        SpawnGeneralPopup(entity.isPlayer, "<color=#8B0000>扎伤 -5</color>");
                        Debug.Log($"[场地魔法] {entity.roleData.roleName} 因为动作幅度过大，触发了钉刺，受到 5 点伤害！");
                    }
                }
            }
        }

        ApplySpikesDamage(playerEntity, currentPlayerSkill);
        ApplySpikesDamage(enemyEntity, currentEnemySkill);

        // 防御性拦截：如果有人按完技能直接被钉刺扎死了，立刻结束战斗
        if (playerEntity.currentBasicLife <= 0 || enemyEntity.currentBasicLife <= 0)
        {
            ChangeState(new BattleEndState(this));
            return;
        }

        // ==========================================
        ChangeState(new ActionBroadcastState(this));
    }


    private void ApplyNonAttackSkills(BattleEntity entity, SkillSlot slot)
    {
        if (slot == null || slot.skillData == null) return;

        if (slot.skillData.skillType == SkillType.Defend)
        {
            if (slot.skillData.skillName == "力竭" || slot.skillData.skillName == "空过" || slot.skillData.skillName == "力竭/空过")
            {
                entity.tempDamageReduction = 0;
                entity.tempHitWidthModifier = slot.skillData.GetHitAmend(slot.level);
            }
            else
            {
                int equipBonus = GetSkillTypeBonus(entity, SkillType.Defend);
                entity.tempDamageReduction = slot.skillData.GetBasicDefend(slot.level) + entity.GetFinalEndurance() / 4 + equipBonus;  // 每4点耐力 +1 基础减伤
                entity.tempHitWidthModifier = slot.skillData.GetHitAmend(slot.level);
            }
        }
        else if (slot.skillData.skillType == SkillType.Dodge)
        {
            // 如果有灵动状态，额外提供 6 点判定缩减！
            float agileBonus = entity.activeStatuses.ContainsKey(StatusType.Agile) ? 6f : 0f;
            float equipBonus = GetSkillTypeBonus(entity, SkillType.Dodge);
            entity.tempHitWidthModifier = slot.skillData.GetHitAmend(slot.level) - Mathf.FloorToInt(entity.GetFinalMentality() / 4f) * 3f - agileBonus - equipBonus;
        }

        // 触发闪避/防御技能自带的特效 (比如启动免疫状态)
        if (slot.skillData.effects != null && slot.skillData.effects.Count > 0)
        {
            BattleEntity target = (entity == playerEntity) ? enemyEntity : playerEntity;
            foreach (var effect in slot.skillData.effects)
            {
                if (effect != null)
                {
                    currentExecutingSkill = slot;
                    effect.Execute(entity, target, this, slot.level);
                    currentExecutingSkill = null;
                }
            }
        }
    }

    private void ExecuteSecondaryAction(BattleEntity user, BattleEntity target, SkillSlot slot)
    {
        if (slot == null || slot.skillData == null) return;

        if (slot.skillData.skillType == SkillType.Item)
        {
            if (slot.quantity <= 0) return;
            slot.quantity--;
            if (slot.sourceSlot != null)
            {
                slot.sourceSlot.quantity--;
                
                // 当已装备的道具持有数量为 0 时，自动卸下该道具
                if (slot.sourceSlot.quantity <= 0)
                {
                    if (GameManager.Instance != null && GameManager.Instance.playerProfile != null)
                    {
                        var profile = GameManager.Instance.playerProfile;
                        int idx = profile.equippedItems.IndexOf(slot.sourceSlot);
                        if (idx != -1)
                        {
                            profile.equippedItems[idx] = null;
                            Debug.Log($"<color=orange>[自动卸下] 道具 {slot.skillData.skillName} 的数量已为0，已自动从装备栏卸下。</color>");
                        }
                    }
                }
            }
        }

        if (slot.skillData.castEffectPrefab != null)
        {
            // applyToSelf 的技能特效显示在自己身上，否则显示在对方身上
            Transform effectTarget = IsSelfTargetSkill(slot.skillData) ? user.transform : target.transform;
            SpawnCastEffect(effectTarget, slot.skillData.castEffectPrefab, slot.skillData.castSoundEffect);
        }

        if (slot.skillData.effects != null && slot.skillData.effects.Count > 0)
        {
            foreach (var effect in slot.skillData.effects)
            {
                if (effect == null) continue;

                // 免疫拦截机制：如果是害人的特效，且目标处于后撤步的免疫状态，直接没收效果！
                if (effect.IsHarmfulToTarget() && target.isImmuneToSubSkills)
                {
                    SpawnGeneralPopup(target.isPlayer, "<color=#888888>免疫!</color>");
                    Debug.Log($"[战术拦截] {target.roleData.roleName} 通过后撤步免疫了 {slot.skillData.skillName} 的负面效果！");
                    continue;
                }

                currentExecutingSkill = slot;
                effect.Execute(user, target, this, slot.level);
                currentExecutingSkill = null;
            }
        }
    }

    public void SpawnDamagePopup(bool isPlayerTakingDamage, string textContent, int hitLevel)
    {
        // hitLevel 0 = Miss，1 = 普通，>= 2 = 暴击
        // Miss 和 普通伤害 共用 normalDamagePrefab，暴击单独用 critDamagePrefab
        GameObject prefabToSpawn = (hitLevel >= 2) ? critDamagePrefab : normalDamagePrefab;

        if (prefabToSpawn == null) return;

        Transform targetAnchor = isPlayerTakingDamage ? playerDamageAnchor : enemyDamageAnchor;
        if (targetAnchor == null) return;

        GameObject popupObj = Instantiate(prefabToSpawn, targetAnchor);
        float randomRadius = 50f;
        Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * randomRadius;
        popupObj.transform.localPosition = new Vector3(randomOffset.x, randomOffset.y, 0);

        DamagePopup popupScript = popupObj.GetComponent<DamagePopup>();
        if (popupScript != null) popupScript.Setup(textContent);
    }

    /// <summary>
    /// 恢复飘字：生命/体力恢复共用同一挂点，由挂点上的 VerticalLayoutGroup 自动排列
    /// isHp 参数保留以备将来区分样式，当前不影响挂点选择
    /// </summary>
    public void SpawnRecoverPopup(bool isPlayer, string textContent, bool isHp)
    {
        if (infoPopupPrefab == null) return;

        Transform targetAnchor = isPlayer ? playerRecoverAnchor : enemyRecoverAnchor;
        if (targetAnchor == null) return;

        GameObject popupObj = Instantiate(infoPopupPrefab, targetAnchor);
        popupObj.transform.localPosition = Vector3.zero;

        DamagePopup popupScript = popupObj.GetComponent<DamagePopup>();
        if (popupScript != null) popupScript.Setup(textContent);
    }

    /// <summary>
    /// 通用信息飘字：固定挂点，用于状态提示、防具损坏、扎伤等非伤害数值信息
    /// </summary>
    public void SpawnGeneralPopup(bool isPlayer, string textContent)
    {
        if (infoPopupPrefab == null) return;

        Transform targetAnchor = isPlayer ? playerGeneralAnchor : enemyGeneralAnchor;
        if (targetAnchor == null) return;

        GameObject popupObj = Instantiate(infoPopupPrefab, targetAnchor);
        popupObj.transform.localPosition = Vector3.zero;

        DamagePopup popupScript = popupObj.GetComponent<DamagePopup>();
        if (popupScript != null) popupScript.Setup(textContent);
    }

    // ==========================================
    // 行动信息工具方法
    // ==========================================

    /// <summary>
    /// 根据技能类型返回带颜色标签的技能名，用于行动信息文字
    /// </summary>
    private string GetSkillNameColored(SkillData skill)
    {
        if (skill == null) return "???";
        string colorHex = skill.skillType switch
        {
            SkillType.Attack  => "#FF4444",
            SkillType.Defend  => "#4499FF",
            SkillType.Dodge   => "#4499FF",
            SkillType.Special => "#44CC44",
            SkillType.Item    => "#CD853F",
            _                 => "#FFFFFF"
        };
        return $"<color={colorHex}>《{skill.skillName}》</color>";
    }

    /// <summary>
    /// 在指定挂点生成行动信息气泡（1s显示 + 0.5s淡出）
    /// </summary>
    private void SpawnActionInfo(Transform anchor, string text)
    {
        if (actionInfoPrefab == null || anchor == null) return;
        GameObject obj = Instantiate(actionInfoPrefab, anchor);
        obj.transform.localPosition = Vector3.zero;
        ActionInfoPopup popup = obj.GetComponent<ActionInfoPopup>();
        if (popup != null) popup.Setup(text);
    }

    /// <summary>
    /// 清理所有挂点下的残留飘字（战斗开始/结束时调用）
    /// </summary>
    public void ClearAllPopups()
    {
        Transform[] allAnchors = new Transform[]
        {
            playerGeneralAnchor,    enemyGeneralAnchor,
            playerDamageAnchor,     enemyDamageAnchor,
            playerRecoverAnchor,    enemyRecoverAnchor,
            playerActionInfoAnchor, enemyActionInfoAnchor,
        };

        foreach (var anchor in allAnchors)
        {
            if (anchor == null) continue;
            foreach (Transform child in anchor)
                GameObject.Destroy(child.gameObject);
        }
    }

    public void SpawnHitEffect(Transform characterRoot, SectionLevel? hitLevel = null)
    {
        GameObject effectPrefab = hitEffectPrefab;
        if (hitLevel.HasValue && leveledHitEffectPrefabs != null)
        {
            int levelInt = (int)hitLevel.Value;
            if (levelInt >= 0 && levelInt < leveledHitEffectPrefabs.Length && leveledHitEffectPrefabs[levelInt] != null)
            {
                effectPrefab = leveledHitEffectPrefabs[levelInt];
            }
        }

        if (effectPrefab == null || characterRoot == null) return;
        Transform spawnPoint = characterRoot.Find("Effect Point");
        if (spawnPoint == null) spawnPoint = characterRoot;
        GameObject effect = Instantiate(effectPrefab, spawnPoint);
        effect.transform.localPosition = Vector3.zero;
        Destroy(effect, hitEffectLifeTime);
    }

    public void SpawnCastEffect(Transform characterRoot, GameObject effectPrefab, AudioClip soundEffect = null)
    {
        if (effectPrefab == null || characterRoot == null) return;
        Transform spawnPoint = characterRoot.Find("Effect Point");
        if (spawnPoint == null) spawnPoint = characterRoot;
        GameObject effect = Instantiate(effectPrefab, spawnPoint);
        effect.transform.localPosition = Vector3.zero;

        // 播放技能音效（走 AudioManager 统一管理音量）
        if (soundEffect != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySFX(soundEffect);
        }

        // 根据 Animator 序列帧动画的实际时长来决定销毁时机，避免播放完后残留在最后一帧
        float destroyDelay = 2f; // 兜底默认值
        Animator anim = effect.GetComponentInChildren<Animator>();
        if (anim != null && anim.runtimeAnimatorController != null)
        {
            AnimationClip[] clips = anim.runtimeAnimatorController.animationClips;
            if (clips != null && clips.Length > 0)
            {
                float maxLength = 0f;
                foreach (var clip in clips)
                {
                    if (clip.length > maxLength) maxLength = clip.length;
                }
                destroyDelay = maxLength + 0.05f;
            }
        }
        Destroy(effect, destroyDelay);
    }

    // ==========================================
    // 获取技能最终的真实体力消耗 (支持向前预测与新状态)
    // ==========================================
    public int GetActualSkillCost(BattleEntity entity, SkillSlot slot, SkillSlot pairedSubSkill = null)
    {
        if (slot == null || slot.skillData == null) return 0;
        if (slot.skillData.skillName == "力竭" || slot.skillData.skillName == "空过" || slot.skillData.skillName == "力竭/空过")
        {
            return 0;
        }
        int cost = slot.skillData.GetStaminaCost(slot.level);

        bool hasAgile = entity.activeStatuses.ContainsKey(StatusType.Agile);
        bool hasExcited = entity.activeStatuses.ContainsKey(StatusType.Excited);
        bool hasOverdrawn = entity.activeStatuses.ContainsKey(StatusType.Overdrawn);
        bool hasUltInstinct = entity.activeStatuses.ContainsKey(StatusType.UltInstinct);

        // 前瞻预测（看这回合是不是要立刻上状态）
        if (pairedSubSkill != null && pairedSubSkill.skillData != null && pairedSubSkill.skillData.effects != null)
        {
            foreach (var effect in pairedSubSkill.skillData.effects)
            {
                if (effect is ApplyStatusEffect se && se.applyToSelf)
                {
                    if (se.statusType == StatusType.Agile) hasAgile = true;
                    if (se.statusType == StatusType.Excited) hasExcited = true;
                    if (se.statusType == StatusType.Overdrawn) hasOverdrawn = true;
                    if (se.statusType == StatusType.UltInstinct) hasUltInstinct = true;
                }
            }
        }

        // 透支状态绝对优先：招式不消耗体力
        if (hasOverdrawn) return 0;

        // 亢奋状态发威：所有招式体力消耗 + 1
        if (hasExcited) cost += 1;

        // 灵动状态发威：如果是闪避技能，体力消耗 -1
        if (slot.skillData.skillType == SkillType.Dodge && hasAgile)
        {
            cost = Mathf.Max(0, cost - 1);
        }

        // 极意状态发威：如果是攻击技能，体力消耗 -1
        if (slot.skillData.skillType == SkillType.Attack && hasUltInstinct)
        {
            cost = Mathf.Max(0, cost - 1);
        }

        // 装备效果：特殊招式减耗
        if (slot.skillData.skillType == SkillType.Special && entity.HasEquipEffect<GlobalBattleRules.ReduceSpecialSkillCostEquipEffect>(out var reduceCostEff))
        {
            cost = Mathf.Max(0, cost - reduceCostEff.costReduction);
        }

        // 装备效果：每场战斗第一个使用的攻击招式体力消耗 - 2
        if (slot.skillData.skillType == SkillType.Attack && !entity.hasUsedAttackSkillInThisBattle && entity.HasEquipEffect<GlobalBattleRules.FirstAttackSkillCostReductionEquipEffect>(out var firstAttackEff))
        {
            cost = Mathf.Max(0, cost - firstAttackEff.costReduction);
        }

        // 负重效果：仅对攻击/闪避招式生效，防御招式不受负重影响（仅玩家）
        var skillType = slot.skillData.skillType;
        bool isMainSkillType = (skillType == SkillType.Attack || skillType == SkillType.Dodge);
        if (isMainSkillType && entity.isPlayer)
        {
            var loadState = entity.GetEffectiveLoadState();
            switch (loadState)
            {
                case GlobalBattleRules.LoadWeightState.Light:   cost = Mathf.Max(0, cost - 1); break;
                case GlobalBattleRules.LoadWeightState.Heavy:   cost += 1; break;
                case GlobalBattleRules.LoadWeightState.Extreme: cost += 2; break;
                // Medium: 无修正
            }
        }

        // 压迫感状态：如果对方拥有压迫感，我方所有招式消耗体力 +2
        BattleEntity opponent = (entity == playerEntity) ? enemyEntity : playerEntity;
        if (opponent != null && opponent.activeStatuses.ContainsKey(StatusType.Oppression))
        {
            cost += 2;
        }

        return cost;
    }

    private SkillSlot SelectSkillByWeight(List<KeyValuePair<SkillSlot, int>> weightedSkills)
    {
        if (weightedSkills == null || weightedSkills.Count == 0) return null;

        int totalWeight = 0;
        foreach (var kvp in weightedSkills) totalWeight += kvp.Value;

        if (totalWeight <= 0) return null;

        int randomPoint = Random.Range(0, totalWeight);
        int currentSum = 0;

        foreach (var kvp in weightedSkills)
        {
            currentSum += kvp.Value;
            if (randomPoint < currentSum)
            {
                return kvp.Key;
            }
        }
        return weightedSkills[weightedSkills.Count - 1].Key;
    }

    public void ShowBroadcast(string msg)
    {
        if (broadcastUIRoot != null) broadcastUIRoot.SetActive(true);
        if (broadcastText != null) broadcastText.text = msg;
        Debug.Log($"<color=#FFD700>[广播] {msg}</color>");
    }

    public void HideBroadcast()
    {
        if (broadcastUIRoot != null) broadcastUIRoot.SetActive(false);
    }

    // 【判断这个副技能是给自己上的 Buff，还是给别人上的 Debuff/炸弹】
    private bool IsSelfTargetSkill(SkillData skill)
    {
        if (skill == null || skill.effects == null || skill.effects.Count == 0) return true; // 没效果默认安全
        foreach (var effect in skill.effects)
        {
            if (effect != null && effect.IsHarmfulToTarget()) return false; // 只要有一个害人的效果，就是敌对技能
        }
        return true;
    }

    public IEnumerator RoutineActionBroadcast()
    {
        bool pSubIsSelf = currentPlayerSubSkill != null && IsSelfTargetSkill(currentPlayerSubSkill.skillData);
        bool eSubIsSelf = currentEnemySubSkill != null && IsSelfTargetSkill(currentEnemySubSkill.skillData);

        // 阶段 A：双方自身目的恢复道具（同时显示）
        bool pHasSelfSub = currentPlayerSubSkill != null && pSubIsSelf;
        bool eHasSelfSub = currentEnemySubSkill != null && eSubIsSelf;
        if (pHasSelfSub || eHasSelfSub)
        {
            if (pHasSelfSub) SpawnActionInfo(playerActionInfoAnchor, $"使用{GetSkillNameColored(currentPlayerSubSkill.skillData)}");
            if (eHasSelfSub) SpawnActionInfo(enemyActionInfoAnchor,  $"使用{GetSkillNameColored(currentEnemySubSkill.skillData)}");
            yield return new WaitForSeconds(1f);
            if (pHasSelfSub) ExecuteSecondaryAction(playerEntity, enemyEntity, currentPlayerSubSkill);
            if (eHasSelfSub) ExecuteSecondaryAction(enemyEntity, playerEntity, currentEnemySubSkill);
            yield return new WaitForSeconds(0.5f);

            if (playerEntity.currentBasicLife <= 0 || enemyEntity.currentBasicLife <= 0)
            {
                ChangeState(new BattleEndState(this));
                yield break;
            }
        }

        // 阶段 B：双方防守/闪避主技能（同时显示）
        bool pDefends = currentPlayerSkill != null && currentPlayerSkill.skillData != null &&
                        (currentPlayerSkill.skillData.skillType == SkillType.Defend ||
                         currentPlayerSkill.skillData.skillType == SkillType.Dodge);
        bool eDefends = currentEnemySkill != null && currentEnemySkill.skillData != null &&
                        (currentEnemySkill.skillData.skillType == SkillType.Defend ||
                         currentEnemySkill.skillData.skillType == SkillType.Dodge);
        if (pDefends || eDefends)
        {
            if (pDefends)
            {
                if (currentPlayerSkill.skillData.skillName == "力竭" || currentPlayerSkill.skillData.skillName == "空过" || currentPlayerSkill.skillData.skillName == "力竭/空过")
                {
                    SpawnActionInfo(playerActionInfoAnchor, "<color=red>力竭，无法动弹</color>");
                }
                else
                {
                    SpawnActionInfo(playerActionInfoAnchor, $"使用{GetSkillNameColored(currentPlayerSkill.skillData)}");
                }
            }
            if (eDefends)
            {
                if (currentEnemySkill.skillData.skillName == "力竭" || currentEnemySkill.skillData.skillName == "空过" || currentEnemySkill.skillData.skillName == "力竭/空过")
                {
                    SpawnActionInfo(enemyActionInfoAnchor, "<color=red>力竭，无法动弹</color>");
                }
                else
                {
                    SpawnActionInfo(enemyActionInfoAnchor, $"使用{GetSkillNameColored(currentEnemySkill.skillData)}");
                }
            }
            yield return new WaitForSeconds(1f);
            if (pDefends) ApplyNonAttackSkills(playerEntity, currentPlayerSkill);
            if (eDefends) ApplyNonAttackSkills(enemyEntity,  currentEnemySkill);
            yield return new WaitForSeconds(0.5f);

            if (playerEntity.currentBasicLife <= 0 || enemyEntity.currentBasicLife <= 0)
            {
                ChangeState(new BattleEndState(this));
                yield break;
            }
        }

        // 阶段 C：双方有害副技能（同时显示）
        bool pHasHarmSub = currentPlayerSubSkill != null && !pSubIsSelf;
        bool eHasHarmSub = currentEnemySubSkill != null && !eSubIsSelf;
        if (pHasHarmSub || eHasHarmSub)
        {
            if (pHasHarmSub) SpawnActionInfo(playerActionInfoAnchor, $"使用{GetSkillNameColored(currentPlayerSubSkill.skillData)}");
            if (eHasHarmSub) SpawnActionInfo(enemyActionInfoAnchor,  $"使用{GetSkillNameColored(currentEnemySubSkill.skillData)}");
            yield return new WaitForSeconds(1f);
            if (pHasHarmSub) ExecuteSecondaryAction(playerEntity, enemyEntity, currentPlayerSubSkill);
            if (eHasHarmSub) ExecuteSecondaryAction(enemyEntity, playerEntity, currentEnemySubSkill);
            yield return new WaitForSeconds(0.5f);

            if (playerEntity.currentBasicLife <= 0 || enemyEntity.currentBasicLife <= 0)
            {
                ChangeState(new BattleEndState(this));
                yield break;
            }
        }

        isPlayerAttackResolved = false;
        isEnemyAttackResolved = false;

        // 阶段 D：双方攻击主技能信息展示（同时显示）
        bool pAttacks = currentPlayerSkill != null && currentPlayerSkill.skillData != null && currentPlayerSkill.skillData.skillType == SkillType.Attack;
        bool eAttacks = currentEnemySkill != null && currentEnemySkill.skillData != null && currentEnemySkill.skillData.skillType == SkillType.Attack;

        bool pIsChargingTurn1 = false;
        if (pAttacks) TryProcessChargeAttack(playerEntity, currentPlayerSkill, true, out pIsChargingTurn1);

        bool eIsChargingTurn1 = false;
        if (eAttacks) TryProcessChargeAttack(enemyEntity, currentEnemySkill, true, out eIsChargingTurn1);

        if (pAttacks || eAttacks)
        {
            if (pAttacks) 
            {
                if (pIsChargingTurn1) SpawnActionInfo(playerActionInfoAnchor, "<color=#FF8C00>正在蓄力...</color>");
                else SpawnActionInfo(playerActionInfoAnchor, $"发动{GetSkillNameColored(currentPlayerSkill.skillData)}");
            }
            if (eAttacks) 
            {
                if (eIsChargingTurn1) SpawnActionInfo(enemyActionInfoAnchor, "<color=#FF8C00>正在蓄力...</color>");
                else SpawnActionInfo(enemyActionInfoAnchor,  $"发动{GetSkillNameColored(currentEnemySkill.skillData)}");
            }
            yield return new WaitForSeconds(1.5f);
        }

        // 阶段 E：攻击判定阶段（由 ProceedNextAttack 驱动）
        ProceedNextAttack();
    }

    public void ProceedNextAttack()
    {
        if (playerEntity.currentBasicLife <= 0 || enemyEntity.currentBasicLife <= 0)
        {
            CheckBattleEndOrNextTurn();
            return;
        }

        if (!isPlayerAttackResolved && currentPlayerSkill != null && currentPlayerSkill.skillData != null && currentPlayerSkill.skillData.skillType == SkillType.Attack)
        {
            isPlayerAttackResolved = true;
            if (TryProcessChargeAttack(playerEntity, currentPlayerSkill, false, out bool isChargingNow) && isChargingNow)
            {
                // 第一回合蓄力，直接跳过攻击判定阶段
                ProceedNextAttack();
                return;
            }
            ChangeState(new HitBarActionState(this));
            return;
        }

        if (!isEnemyAttackResolved && currentEnemySkill != null && currentEnemySkill.skillData != null && currentEnemySkill.skillData.skillType == SkillType.Attack)
        {
            isEnemyAttackResolved = true;
            if (TryProcessChargeAttack(enemyEntity, currentEnemySkill, false, out bool isChargingNow) && isChargingNow)
            {
                // 第一回合蓄力，直接跳过攻击判定阶段
                ProceedNextAttack();
                return;
            }
            ChangeState(new EnemyActionState(this));
            return;
        }

        CheckBattleEndOrNextTurn();
    }

    private bool TryProcessChargeAttack(BattleEntity entity, SkillSlot skill, bool isCheckOnly, out bool isChargingNow)
    {
        isChargingNow = false;
        if (skill == null || skill.skillData == null || skill.skillData.effects == null) return false;

        ChargeAttackEffect chargeEffect = null;
        foreach (var effect in skill.skillData.effects)
        {
            if (effect is ChargeAttackEffect ce)
            {
                chargeEffect = ce;
                break;
            }
        }

        if (chargeEffect != null)
        {
            if (!entity.activeStatuses.ContainsKey(StatusType.Charging))
            {
                isChargingNow = true;
                if (!isCheckOnly)
                {
                    // 第一回合：进入蓄力状态（由于回合结束会立刻扣除1回合，因此给2回合寿命，确保下回合还在）
                    entity.AddStatus(StatusType.Charging, 2);
                    entity.lockedNextTurnSkill = skill;
                    
                    // 应用防御向宽度修正
                    int idx = Mathf.Clamp(skill.level - 1, 0, chargeEffect.defenseWidthModifiers.Length - 1);
                    float modifier = chargeEffect.defenseWidthModifiers.Length > 0 ? chargeEffect.defenseWidthModifiers[idx] : 0;
                    entity.tempHitWidthModifier += modifier;
                    
                    Debug.Log($"[{entity.roleData.roleName}] 开始蓄力！临时防御修正：{modifier}");
                }
                return true;
            }
            else
            {
                // 第二回合：执行真正的攻击，并在结算前清除蓄力状态
                if (!isCheckOnly)
                {
                    entity.activeStatuses.Remove(StatusType.Charging);
                    entity.OnStatusChanged?.Invoke();
                }
                return true;
            }
        }
        return false;
    }

    public void CheckBattleEndOrNextTurn()
    {
        HideBroadcast();
        if (playerEntity.currentBasicLife <= 0 || enemyEntity.currentBasicLife <= 0)
        {
            ChangeState(new BattleEndState(this));
            return;
        }
        Debug.Log("[Combat] 双方回合结束。");
        playerEntity.RecoverStamina();
        enemyEntity.RecoverStamina();

        // 再次检查是否有角色因为每回合开始/结束结算的负面状态（如中毒、诅咒等）死亡
        if (playerEntity.currentBasicLife <= 0 || enemyEntity.currentBasicLife <= 0)
        {
            ChangeState(new BattleEndState(this));
            return;
        }

        ChangeState(new PreparationState(this));
    }

    public void SetupNewBattle(RoleData playerData, RoleData enemyData)
    {
        playerEntity.Initialize(playerData, true);
        enemyEntity.Initialize(enemyData, false);
        playerInfoUI.BindEntity(playerEntity);
        enemyInfoUI.BindEntity(enemyEntity);
        CheckFirstTimeBattleTutorial();
        ChangeState(new BattleInitState(this));
    }

    public int TriggerEquipEffects(BattleEntity entity, EquipTriggerTiming timing, SectionLevel? hitLevel)
    {
        int totalMod = 0;
        List<EquipmentData> equips = entity.GetAllActiveEquips();
        
        foreach (var eq in equips)
        {
            totalMod += RunEquipEffect(entity, eq, timing, hitLevel);
        }
        return totalMod;
    }

    private int RunEquipEffect(BattleEntity wearer, EquipmentData equip, EquipTriggerTiming timing, SectionLevel? hitLevel)
    {
        if (equip == null || equip.equipEffects == null) return 0;
        int mod = 0;
        
        BattleEntity opponent = (wearer == playerEntity) ? enemyEntity : playerEntity;

        foreach (var effect in equip.equipEffects)
        {
            if (effect.triggerTiming == timing)
            {
                mod += effect.Execute(wearer, opponent, hitLevel, this);
            }
        }
        return mod;
    }

    public int GetSkillTypeBonus(BattleEntity entity, SkillType type)
    {
        if (!entity.isPlayer || GameManager.Instance == null) return 0;
        PlayerProfile profile = GameManager.Instance.playerProfile;

        int totalBonus = 0;
        System.Action<EquipmentData> checkEquip = (equip) =>
        {
            if (equip == null || equip.equipEffects == null) return;
            foreach (var effect in equip.equipEffects)
            {
                if (effect is GlobalBattleRules.SkillTypeModifierEquipEffect mod && mod.targetSkillType == type)
                    totalBonus += mod.bonusValue;
            }
        };

        checkEquip(profile.equippedWeapon);
        if (entity.currentExtraLife > 0)
        {
            checkEquip(profile.equippedArmor);
        }
        if (profile.equippedAccessories != null)
        {
            foreach (var acc in profile.equippedAccessories) checkEquip(acc);
        }

        return totalBonus;
    }

    private void CloseTutorialPanel()
    {
        if (battleTutorialPanel != null)
        {
            battleTutorialPanel.SetActive(false);
        }
        PlayerPrefs.SetInt("FirstTimeBattleTutorialShown", 1);
        PlayerPrefs.Save();
    }

    private void OpenTutorialPanel()
    {
        if (battleTutorialPanel != null)
        {
            battleTutorialPanel.SetActive(true);
        }
    }

    private void CheckFirstTimeBattleTutorial()
    {
        if (PlayerPrefs.GetInt("FirstTimeBattleTutorialShown", 0) == 0)
        {
            OpenTutorialPanel();
        }
        else
        {
            if (battleTutorialPanel != null)
            {
                battleTutorialPanel.SetActive(false);
            }
        }
    }

    // ==========================================
    // 超感应 (Hyper-Sense) 功能实现
    // ==========================================

    private void FindHyperSenseUIElements()
    {
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas != null)
        {
            Transform[] allTransforms = canvas.GetComponentsInChildren<Transform>(true);
            foreach (var t in allTransforms)
            {
                if (hyperSenseBtn == null && t.name == "HyperSenseBtn")
                    hyperSenseBtn = t.GetComponent<UnityEngine.UI.Button>();
                else if (hyperSenseCountText == null && t.name == "HyperSenseCountText")
                    hyperSenseCountText = t.GetComponent<UnityEngine.UI.Text>();
                else if (hyperSenseTipNode == null && t.name == "HyperSenseTipNode")
                    hyperSenseTipNode = t.gameObject;
                else if (hyperSenseTipText == null && t.name == "HyperSenseTipText")
                    hyperSenseTipText = t.GetComponent<UnityEngine.UI.Text>();
            }
        }

        if (hyperSenseBtn != null)
        {
            hyperSenseBtn.onClick.RemoveAllListeners();
            hyperSenseBtn.onClick.AddListener(UseHyperSense);
        }
    }

    public void InitHyperSense()
    {
        int maxCount = playerEntity != null ? playerEntity.GetFinalHyperSenseLimit() : 2;
        currentHyperSenseCount = maxCount;
        
        if (hyperSenseTipNode != null)
        {
            hyperSenseTipNode.SetActive(false);
        }
        
        UpdateHyperSenseUI();
    }

    public void RestoreHyperSense(int amount)
    {
        int maxCount = playerEntity != null ? playerEntity.GetFinalHyperSenseLimit() : 2;
        currentHyperSenseCount = Mathf.Min(maxCount, currentHyperSenseCount + amount);
        UpdateHyperSenseUI();
    }

    public void UpdateHyperSenseUI()
    {
        int maxCount = playerEntity != null ? playerEntity.GetFinalHyperSenseLimit() : 2;

        if (hyperSenseCountText != null)
        {
            hyperSenseCountText.text = $"{currentHyperSenseCount}/{maxCount}";
        }

        if (hyperSenseBtn != null)
        {
            hyperSenseBtn.interactable = (currentHyperSenseCount > 0);
        }
    }

    public void DecideEnemyAction()
    {
        currentEnemySkill = null;
        currentEnemySubSkill = null;

        // 检查敌人是否有跨回合锁定技能（如蓄力斩第二回合强制释放）
        if (enemyEntity.lockedNextTurnSkill != null)
        {
            currentEnemySkill = enemyEntity.lockedNextTurnSkill;
            enemyEntity.lockedNextTurnSkill = null;
            string enemyName = enemyEntity.roleData?.roleName ?? "未知";
            string skillName = currentEnemySkill.skillData?.skillName ?? "未知";
            Debug.Log($"<color=orange>[AI 锁定] {enemyName} 强制释放锁定技能：{skillName}</color>");
        }
        else if (enemyEntity.runtimeSkills != null && enemyEntity.runtimeSkills.Count > 0)
        {
            float hpPercentage = (float)enemyEntity.currentBasicLife / enemyEntity.GetFinalMaxLife();

            // 1. 扁平化阶段判定 (0: 100-75%, 1: 75-50%, 2: 50-25%, 3: 25-0%)
            int phaseIndex = 0;
            if (hpPercentage <= 0.25f) phaseIndex = 3;
            else if (hpPercentage <= 0.50f) phaseIndex = 2;
            else if (hpPercentage <= 0.75f) phaseIndex = 1;

            Debug.Log($"<color=#FFD700>[AI 决策] 血量 {hpPercentage:P0}，进入第 {phaseIndex + 1} 阶段</color>");

            var validMainSkills = new List<KeyValuePair<SkillSlot, int>>();
            var validSubSkills = new List<KeyValuePair<SkillSlot, int>>();

            // 2. 直接根据阶段索引读取权重
            foreach (var slot in enemyEntity.runtimeSkills)
            {
                if (slot == null || slot.skillData == null) continue;

                // 检查体力是否足够
                if (GetActualSkillCost(enemyEntity, slot) > enemyEntity.currentStamina) continue;

                // 麻痹判定：无法使用攻击 and 闪避招式
                if (enemyEntity.activeStatuses.ContainsKey(StatusType.Paralyzed) &&
                    (slot.skillData.skillType == SkillType.Attack || slot.skillData.skillType == SkillType.Dodge))
                {
                    continue;
                }

                // 猛攻判定：只能使用攻击招式，防御、闪避、特殊、道具等无法使用
                if (enemyEntity.activeStatuses.ContainsKey(StatusType.Onslaught) &&
                    slot.skillData.skillType != SkillType.Attack)
                {
                    continue;
                }

                // 从刚才缓存的字典里，直接拿对应阶段的真实权重
                int weight = 0;
                if (enemyEntity.runtimeSkillWeights != null && enemyEntity.runtimeSkillWeights.TryGetValue(slot, out int[] weights))
                {
                    if (weights != null && weights.Length > phaseIndex)
                    {
                        weight = weights[phaseIndex];
                    }
                }

                // 连续使用惩罚：每连续使用一次，下回合权重减半
                int consecutiveUses = 0;
                if (enemyEntity.skillConsecutiveUses != null)
                {
                    enemyEntity.skillConsecutiveUses.TryGetValue(slot, out consecutiveUses);
                }
                if (consecutiveUses > 0 && weight > 0)
                {
                    int originalWeight = weight;
                    for (int u = 0; u < consecutiveUses; u++)
                    {
                        weight /= 2;
                    }
                    if (weight < 1)
                    {
                        weight = 1; // 兜底最小权重为1，防止权重为0导致唯一可选技能无法释放
                    }
                    Debug.Log($"<color=orange>[AI 权重减损] 招式《{slot.skillData.skillName}》已连续使用 {consecutiveUses} 次，权重由 {originalWeight} 调整为 {weight}</color>");
                }

                // 只要权重 > 0 就放入候选池
                if (weight > 0)
                {
                    if (slot.skillData.skillType == SkillType.Attack || slot.skillData.skillType == SkillType.Defend || slot.skillData.skillType == SkillType.Dodge)
                    {
                        validMainSkills.Add(new KeyValuePair<SkillSlot, int>(slot, weight));
                    }
                    else if (slot.skillData.skillType == SkillType.Special || (slot.skillData.skillType == SkillType.Item && slot.quantity > 0))
                    {
                        // AI 优化：如果该特殊技能会给自己施加 Buff，且该 Buff 已经存在于身上，则不随机该技能
                        bool buffAlreadyActive = false;
                        if (slot.skillData.effects != null)
                        {
                            foreach (var effect in slot.skillData.effects)
                            {
                                if (effect is ApplyStatusEffect se && se.applyToSelf)
                                {
                                    if (enemyEntity.activeStatuses.ContainsKey(se.statusType))
                                    {
                                        buffAlreadyActive = true;
                                        break;
                                    }
                                }
                            }
                        }

                        if (!buffAlreadyActive)
                        {
                            validSubSkills.Add(new KeyValuePair<SkillSlot, int>(slot, weight));
                        }
                        else
                        {
                            Debug.Log($"<color=orange>[AI 优化] 跳过招式《{slot.skillData.skillName}》，因为自身已有该状态！</color>");
                        }
                    }
                }
            }

            // 3. 摇骰子决定出招
            currentEnemySkill = SelectSkillByWeight(validMainSkills);

            // 扣除主技能的预估费用，看看还剩多少体力放副技能
            int mainSkillCost = currentEnemySkill != null ? GetActualSkillCost(enemyEntity, currentEnemySkill) : 0;
            int remainingStamina = enemyEntity.currentStamina - mainSkillCost;

            // 从缓存中直接读取对应阶段的副技能概率
            float subProb = 0f;
            if (enemyEntity.runtimeSubSkillProbabilities != null && enemyEntity.runtimeSubSkillProbabilities.Length > phaseIndex)
            {
                subProb = enemyEntity.runtimeSubSkillProbabilities[phaseIndex];
            }

            if (Random.value < subProb && remainingStamina > 0 && validSubSkills.Count > 0)
            {
                // 最后再过滤一遍，确保加上主技能消耗后，体力还够放副技能
                validSubSkills.RemoveAll(kvp => GetActualSkillCost(enemyEntity, kvp.Key) > remainingStamina);
                currentEnemySubSkill = SelectSkillByWeight(validSubSkills);
            }
        }
    }

    private string GetSkillColorHex(SkillData skill)
    {
        if (skill == null) return "#FFFFFF";
        return skill.skillType switch
        {
            SkillType.Attack  => "#FF4444",
            SkillType.Defend  => "#4499FF",
            SkillType.Dodge   => "#4499FF",
            SkillType.Special => "#44CC44",
            SkillType.Item    => "#CD853F",
            _                 => "#FFFFFF"
        };
    }

    public void UseHyperSense()
    {
        if (currentHyperSenseCount <= 0) return;

        currentHyperSenseCount--;
        UpdateHyperSenseUI();

        // 1. 特效：在玩家角色身上播放（与特殊技能特效挂点一致）
        if (hyperSenseVfxPrefab != null && playerEntity != null)
        {
            Transform spawnPoint = playerEntity.transform.Find("Effect Point");
            if (spawnPoint == null) spawnPoint = playerEntity.transform;
            GameObject vfx = Instantiate(hyperSenseVfxPrefab, spawnPoint);
            vfx.transform.localPosition = Vector3.zero;
            Destroy(vfx, 2.0f);
        }

        // 2. 音效播放
        if (hyperSenseSfx != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySFX(hyperSenseSfx);
        }

        // 3. 显示提示面板与内容
        if (hyperSenseTipNode != null && hyperSenseTipText != null)
        {
            hyperSenseTipNode.SetActive(true);

            string actionStr = "";
            string mainSkillName = currentEnemySkill != null && currentEnemySkill.skillData != null ? currentEnemySkill.skillData.skillName : "";
            string subSkillName = currentEnemySubSkill != null && currentEnemySubSkill.skillData != null ? currentEnemySubSkill.skillData.skillName : "";

            string mainColor = currentEnemySkill != null && currentEnemySkill.skillData != null ? GetSkillColorHex(currentEnemySkill.skillData) : "#FFFFFF";
            string subColor = currentEnemySubSkill != null && currentEnemySubSkill.skillData != null ? GetSkillColorHex(currentEnemySubSkill.skillData) : "#FFFFFF";

            if (!string.IsNullOrEmpty(subSkillName) && !string.IsNullOrEmpty(mainSkillName))
            {
                actionStr = $"<color={subColor}>【{subSkillName}】</color>和<color={mainColor}>【{mainSkillName}】</color>";
            }
            else if (!string.IsNullOrEmpty(mainSkillName))
            {
                actionStr = $"<color={mainColor}>【{mainSkillName}】</color>";
            }
            else if (!string.IsNullOrEmpty(subSkillName))
            {
                actionStr = $"<color={subColor}>【{subSkillName}】</color>";
            }
            else
            {
                actionStr = "<color=#FFFFFF>【力竭/空过】</color>";
            }

            hyperSenseTipText.text = actionStr;
            RebuildHyperSenseTipLayout();
        }
    }

    private void RebuildHyperSenseTipLayout()
    {
        if (hyperSenseTipNode != null && gameObject.activeInHierarchy)
        {
            StartCoroutine(RebuildHyperSenseTipLayoutRoutine());
        }
    }

    private IEnumerator RebuildHyperSenseTipLayoutRoutine()
    {
        RebuildHyperSenseTipLayoutDirect();
        yield return null;
        RebuildHyperSenseTipLayoutDirect();
    }

    private void RebuildHyperSenseTipLayoutDirect()
    {
        if (hyperSenseTipNode == null) return;
        Canvas.ForceUpdateCanvases();
        
        UnityEngine.UI.LayoutGroup[] childLayouts = hyperSenseTipNode.GetComponentsInChildren<UnityEngine.UI.LayoutGroup>(true);
        for (int i = childLayouts.Length - 1; i >= 0; i--)
        {
            if (childLayouts[i] != null)
            {
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(childLayouts[i].GetComponent<RectTransform>());
            }
        }
        
        RectTransform rect = hyperSenseTipNode.GetComponent<RectTransform>();
        if (rect != null)
        {
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
        }
        
        Transform current = hyperSenseTipNode.transform.parent;
        while (current != null)
        {
            RectTransform pRect = current.GetComponent<RectTransform>();
            if (pRect != null)
            {
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(pRect);
            }
            current = current.parent;
        }
    }
}
