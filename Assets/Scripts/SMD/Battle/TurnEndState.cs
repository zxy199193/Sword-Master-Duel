using UnityEngine;
using static GlobalBattleRules;

/// <summary>
/// 方向 B + 2A 回合末状态：
/// 统一结算双道反噬（心火过旺灼心、排汽锁闭递减）、灼烧烧甲、状态回合倒计与胜负判定。
/// </summary>
public class TurnEndState : BattleState
{
    public TurnEndState(BattleManager manager) : base(manager) { }

    public override void Enter()
    {
        Debug.Log($"[TurnEndState] 第 {battleManager.currentTurnNumber} 回合结束结算...");

        battleManager.TriggerEquipEffects(battleManager.playerEntity, EquipTriggerTiming.OnTurnEnd, null);
        battleManager.TriggerEquipEffects(battleManager.enemyEntity, EquipTriggerTiming.OnTurnEnd, null);

        // 双道回合末反噬与冷却
        battleManager.playerEntity.EvaluateDualPathTurnEnd(battleManager);

        // 状态递减与灼烧烧甲（跳过回合初已结算的赤锈/中毒）
        battleManager.playerEntity.TickStatuses(skipTurnStartDots: true);
        battleManager.enemyEntity.TickStatuses(skipTurnStartDots: true);

        if (battleManager.battleHUDV2 != null) battleManager.battleHUDV2.RefreshAll();

        if (battleManager.playerEntity.currentBasicLife <= 0 || battleManager.enemyEntity.currentBasicLife <= 0)
        {
            battleManager.ChangeState(new BattleEndState(battleManager));
            return;
        }

        battleManager.ChangeState(new TurnStartState(battleManager));
    }
}
