using UnityEngine;
using static GlobalBattleRules;

/// <summary>
/// 方向 B + 2A 回合初状态：
/// 1) 回合计数推进与资源恢复；
/// 2) 结算回合初伤害类状态（赤锈侵蚀/中毒）；
/// 3) AI 预决策本回合动作并向 UI 推送全明牌意图 + Boss 蓄力 VFX 信号；
/// 4) 流转至 PlayerActionState。
/// </summary>
public class TurnStartState : BattleState
{
    public TurnStartState(BattleManager manager) : base(manager) { }

    public override void Enter()
    {
        battleManager.currentTurnNumber++;
        Debug.Log($"<color=#F2C14E>========== [TurnStartState] 第 {battleManager.currentTurnNumber} 回合开始 ==========</color>");

        battleManager.playerEntity.ResetTurnData();
        battleManager.enemyEntity.ResetTurnData();
        battleManager.currentPlayerSkill = null;
        battleManager.currentPlayerSubSkill = null;

        // 第 1 回合开局玩家体力已在 StartCombatNode 补满；第 2 回合起按被动回复体力与 HP（不在这里扣状态回合，留待回合末统一扣）
        if (battleManager.currentTurnNumber > 1)
        {
            battleManager.playerEntity.RecoverTurnStartResources(tickStatuses: false, showPopups: true);
            battleManager.enemyEntity.RecoverTurnStartResources(tickStatuses: false, showPopups: false);
        }

        // 回合初持续伤害状态（赤锈侵蚀 / 中毒）
        battleManager.playerEntity.ProcessTurnStartDamageStatuses(battleManager);
        battleManager.enemyEntity.ProcessTurnStartDamageStatuses(battleManager);

        if (battleManager.playerEntity.currentBasicLife <= 0 || battleManager.enemyEntity.currentBasicLife <= 0)
        {
            battleManager.ChangeState(new BattleEndState(battleManager));
            return;
        }

        battleManager.TriggerEquipEffects(battleManager.playerEntity, EquipTriggerTiming.OnTurnStart, null);
        battleManager.TriggerEquipEffects(battleManager.enemyEntity, EquipTriggerTiming.OnTurnStart, null);

        // AI 预决策并向全战场推送明牌意图（含 Boss 蓄力进度与独立 VFX 驱动）
        battleManager.DecideEnemyActionAndBuildIntent();
        // M-02: 若敌方预决策为 Defend / Dodge，回合初立即生效本回合减伤与区间修正
        battleManager.ApplyEnemyTurnStartDefensiveIntent();
        battleManager.UpdateHyperSenseUI();
        if (battleManager.battleHUDV2 != null) battleManager.battleHUDV2.RefreshAll();

        battleManager.ChangeState(new PlayerActionState(battleManager));
    }
}
