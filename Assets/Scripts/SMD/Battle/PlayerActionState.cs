using UnityEngine;

/// <summary>
/// 方向 B + B-UI-1 玩家决策态：
/// 底部 ~114 px 扁平招式直选栏激活；玩家可直接连点招式（每次进攻原地翻转打击条）、
/// 使用剑心洞察 2.0 / 应急净水、或开启架招/闪反姿态并结束回合进入敌方行动。
/// </summary>
public class PlayerActionState : BattleState
{
    public PlayerActionState(BattleManager manager) : base(manager) { }

    public override void Enter()
    {
        Debug.Log("<color=#F2C14E>[PlayerActionState] 等待玩家单手直选出招...</color>");

        if (battleManager.playerEntity.currentBasicLife <= 0 || battleManager.enemyEntity.currentBasicLife <= 0)
        {
            battleManager.ChangeState(new BattleEndState(battleManager));
            return;
        }

        // 刷新敌方意图（若本回合玩家先放了眩晕/紧张/破绽等副招，明牌数值实时同步）
        battleManager.RefreshCurrentEnemyIntentDisplay();
        battleManager.UpdateHyperSenseUI();
        if (battleManager.battleHUDV2 != null) battleManager.battleHUDV2.RefreshAll();

        // 若处于跨回合蓄力锁定，自动执行锁定招式
        if (battleManager.playerEntity.lockedNextTurnSkill != null)
        {
            SkillSlot locked = battleManager.playerEntity.lockedNextTurnSkill;
            battleManager.playerEntity.lockedNextTurnSkill = null;
            battleManager.StartCoroutine(DelayAutoCastLocked(locked));
            return;
        }

        if (battleManager.flatActionBarUI != null)
        {
            battleManager.flatActionBarUI.ShowDecisionBar(battleManager);
        }
        else if (battleManager.actionPanelUI != null)
        {
            // 兜底：若 T3 尚未在旧场景拖绑 FlatActionBarUI，回退使用旧 ActionPanelUI
            battleManager.actionPanelUI.ShowPanel();
        }
    }

    private System.Collections.IEnumerator DelayAutoCastLocked(SkillSlot locked)
    {
        yield return null;
        battleManager.ExecutePlayerSkillV2(locked, isAutoCast: true);
    }

    public override void Exit()
    {
        if (battleManager.flatActionBarUI != null)
        {
            battleManager.flatActionBarUI.HideDecisionBar();
        }
    }
}
