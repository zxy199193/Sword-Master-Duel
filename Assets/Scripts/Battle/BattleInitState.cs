using UnityEngine;
using static GlobalBattleRules;

/// <summary>
/// 战斗初始化状态（修复基线隐患 #1）：
/// 唯一负责实体初始化、开局状态/问心削弱应用、UI 绑定、护臂显隐同步，绝不重复 Initialize，
/// 且开局体力初始化不再提前扣减 1 回合开局 Buff 时长。
/// </summary>
public class BattleInitState : BattleState
{
    public BattleInitState(BattleManager manager) : base(manager) { }

    public override void Enter()
    {
        Debug.Log("[BattleInitState] 战斗初始化开始（单次干净初始化）...");

        if (battleManager.playerEntity == null || battleManager.enemyEntity == null) return;

        battleManager.currentTurnNumber = 0;
        battleManager.ResetHitStop();
        battleManager.ClearAllPopups();

        // 1. 单次实体初始化
        battleManager.playerEntity.SetBattleManager(battleManager);
        battleManager.enemyEntity.SetBattleManager(battleManager);
        battleManager.playerEntity.Initialize(battleManager.pendingPlayerRoleData != null ? battleManager.pendingPlayerRoleData : battleManager.playerEntity.roleData, true);
        battleManager.enemyEntity.Initialize(battleManager.pendingEnemyRoleData != null ? battleManager.pendingEnemyRoleData : battleManager.enemyEntity.roleData, false);

        // 1.5 M6-v1.19 关卡轻雾带显隐（STG-01 开启，STG-02 关闭）与哈得三友跨关动态缩放
        battleManager.ApplyStageMistVisibility(battleManager.pendingEnableStageMist);
        battleManager.enemyEntity.ApplyStageOrderDynamicScaling(battleManager.pendingStageOrder);
        // P1-Batch3 #19：严格在 ApplyStageOrderDynamicScaling 之后执行步 3 进阶恶战缩放，防止被重置为 0 / 1f
        if (battleManager.isPendingEliteCombat)
        {
            battleManager.enemyEntity.ApplyEliteCombatScaling();
        }

        // 2. 应用战前营地/据点 Buff（不触发 TickStatuses，避免提前扣回合）
        if (GameManager.Instance != null && GameManager.Instance.playerProfile != null)
        {
            var profile = GameManager.Instance.playerProfile;
            if (profile.hasFeastBuff)
            {
                battleManager.playerEntity.AddStatus(StatusType.Recover, 99, null, true);
                battleManager.playerEntity.AddStatus(StatusType.Drunk, 99, null, true);
            }
            if (profile.hasCampfireFocusBuff)
            {
                battleManager.playerEntity.AddStatus(StatusType.Focus, 3, null, true);
                profile.hasCampfireFocusBuff = false;
                Debug.Log("[BattleInitState] 应用营地饮水调息效果：开局获得 3 回合【集中】！");
            }
        }

        // 3. 问心成功削弱钩子（BS-02A / BS-03A）
        if (battleManager.isPendingInquiryWeakened)
        {
            battleManager.enemyEntity.ApplyInquiryWeakening();
        }

        // 4. 战初遗物/装备效果
        battleManager.TriggerEquipEffects(battleManager.playerEntity, EquipTriggerTiming.OnBattleStart, null);
        battleManager.TriggerEquipEffects(battleManager.enemyEntity, EquipTriggerTiming.OnBattleStart, null);

        // 5. 初始化剑心洞察次数
        battleManager.InitHyperSense();

        // 6. UI 与视觉表现绑定（RoleInfoUI.BindEntity 内已解绑旧事件）
        if (battleManager.playerInfoUI != null) battleManager.playerInfoUI.BindEntity(battleManager.playerEntity);
        if (battleManager.enemyInfoUI != null) battleManager.enemyInfoUI.BindEntity(battleManager.enemyEntity);
        if (battleManager.battleHUDV2 != null) battleManager.battleHUDV2.BindBattle(battleManager);
        if (battleManager.playerVisualController != null) battleManager.playerVisualController.BindEntity(battleManager.playerEntity);
        if (battleManager.bossVfxController != null) battleManager.bossVfxController.ConfigureForRole(battleManager.enemyEntity.roleData);
        BountyEliteVfxController eliteVfx = battleManager.bountyEliteVfxController != null
            ? battleManager.bountyEliteVfxController
            : battleManager.enemyEntity.GetComponentInChildren<BountyEliteVfxController>(true);
        if (eliteVfx != null) eliteVfx.ConfigureForRole(battleManager.enemyEntity.roleData);
        battleManager.playerEntity.ResetJuiceVisuals(true);
        battleManager.enemyEntity.ResetJuiceVisuals(true);
        if (battleManager.enemyIntentUI != null) battleManager.enemyIntentUI.BindEnemyVisual(battleManager.enemyEntity);

        // 7. 依据模式进入方向 B+2A 新回合循环 或 兼容旧模式
        if (battleManager.useFusionModeV2)
        {
            battleManager.ChangeState(new TurnStartState(battleManager));
        }
        else
        {
            // 旧模式开局补一次体力（不推进状态时长）
            battleManager.playerEntity.RecoverTurnStartResources(tickStatuses: false, showPopups: true);
            battleManager.enemyEntity.RecoverTurnStartResources(tickStatuses: false, showPopups: true);
            battleManager.ChangeState(new PreparationState(battleManager));
        }
    }
}
