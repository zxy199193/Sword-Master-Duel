using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 敌方行动状态：配置并呼出由 AI 接管的打击条
/// </summary>
public class EnemyActionState : BattleState
{
    public EnemyActionState(BattleManager manager) : base(manager) { }

    public override void Enter()
    {
        Debug.Log("<color=red>[EnemyActionState] 敌方回合：发动攻击！</color>");
        battleManager.isPlayerAttacking = false;

        SkillSlot chosenSlot = battleManager.currentEnemySkill;
        if (chosenSlot == null || chosenSlot.skillData == null)
        {
            battleManager.ChangeState(new DamageSettleState(battleManager));
            return;
        }

        SkillData chosenSkill = chosenSlot.skillData;
        int level = chosenSlot.level;

        float widthModifier = battleManager.playerEntity.tempHitWidthModifier;
        HitBarConfig leveledConfig = chosenSkill.GetLeveledHitBarConfig(level);

        HitBarConfig finalConfig = new HitBarConfig
        {
            actionTime = leveledConfig.actionTime,
            sections = new HitSection[leveledConfig.sections.Length]
        };

        var widthModifiers = battleManager.enemyEntity.GetAllEquipEffects<GlobalBattleRules.ModifyHitSectionWidthEquipEffect>();
        bool isOnslaught = battleManager.enemyEntity.activeStatuses.ContainsKey(StatusType.Onslaught);

        for (int i = 0; i < finalConfig.sections.Length; i++)
        {
            HitSection original = leveledConfig.sections[i];
            SectionLevel targetLvl = original.level;
            if (isOnslaught && original.level != SectionLevel.Level99)
            {
                targetLvl = (SectionLevel)Mathf.Clamp((int)original.level + 1, 0, 6);
            }

            float equipWidthBonus = 0f;
            foreach(var mod in widthModifiers) {
                if (mod.targetLevel == targetLvl) equipWidthBonus += mod.extraWidth;
            }

            float axisPos = original.axisPosition;
            if (battleManager.enemyEntity.activeStatuses.ContainsKey(StatusType.Drunk))
            {
                axisPos = Mathf.Clamp(axisPos + UnityEngine.Random.Range(-50f, 50f), 0f, 100f);
            }

            finalConfig.sections[i] = new HitSection
            {
                level = targetLvl,
                axisPosition = axisPos,
                width = Mathf.Max(1f, original.width + widthModifier + equipWidthBonus)
            };
        }
        
        battleManager.hitBarManager.StartHitBar(finalConfig, chosenSkill.hitTimes, OnHitComplete, battleManager.enemyEntity, chosenSlot, true);
    }

    private void OnHitComplete(List<HitSection?> results, bool isTimeout)
    {
        battleManager.currentHitResults = results;
        battleManager.currentAttackTimeout = isTimeout;
        battleManager.ChangeState(new DamageSettleState(battleManager));
    }
}