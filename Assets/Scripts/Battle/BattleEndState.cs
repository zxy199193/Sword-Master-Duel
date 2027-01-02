using UnityEngine;
using static GlobalBattleRules;

/// <summary>
/// 战斗结束结算状态（支持 BS-02A / BS-03A 问心「服气收手」演出分支）
/// </summary>
public class BattleEndState : BattleState
{
    public BattleEndState(BattleManager manager) : base(manager) { }

    public override void Enter()
    {
        battleManager.ClearAllPopups();
        if (battleManager.flatActionBarUI != null) battleManager.flatActionBarUI.HideDecisionBar();
        if (battleManager.enemyIntentUI != null) battleManager.enemyIntentUI.Hide();

        bool isPlayerDead = battleManager.playerEntity.currentBasicLife <= 0;
        bool isEnemyDead = battleManager.enemyEntity.currentBasicLife <= 0;

        if (isEnemyDead)
        {
            battleManager.ClearEnemyCombatVisualVfx();
        }

        if (isPlayerDead && isEnemyDead)
        {
            Debug.Log("<color=#E88B2E>[BattleEnd] 双方力竭同归，算作败北倒回残年。</color>");
            battleManager.ShowBroadcast("两败俱伤");
            GameManager.Instance?.OnBattleResolution(false);
        }
        else if (isPlayerDead)
        {
            Debug.Log("<color=#D93829>[BattleEnd] 我方败北，倒回歇炭栈！</color>");
            battleManager.ShowBroadcast("败北");
            GameManager.Instance?.OnBattleResolution(false);
        }
        else
        {
            battleManager.TriggerEquipEffects(battleManager.playerEntity, EquipTriggerTiming.OnVictory, null);

            bool isInquirySurrender = battleManager.enemyEntity != null && battleManager.enemyEntity.isInquiryWeakened;
            if (isInquirySurrender)
            {
                Debug.Log("<color=#F2C14E>[BattleEnd] 问心切磋胜出，对手「服气收手」！</color>");
                battleManager.ShowBroadcast("服气收手");
                if (battleManager.bossVfxController != null) battleManager.bossVfxController.PlaySurrenderPose();
            }
            else
            {
                Debug.Log("<color=#F2C14E>[BattleEnd] 战斗胜利！</color>");
                battleManager.ShowBroadcast("胜出");
            }

            GameManager.Instance?.OnBattleResolution(true, isInquirySurrender);
        }
    }

    public override void Execute() { }
}
