using NGJ.Combat;
using UnityEngine;
namespace SlugWhitebox
{
    // 白盒负责输入和表现，NGJCombat 统一处理资源、攻击与伤害。
    public partial class SlugGame
    {
        [Header("战斗配置：步枪、狙击、霰弹、榴弹、火箭筒；界面名称读取配置")]
        public WeaponDefinition[] weaponDefinitions;
        [Tooltip("出战索引：0步枪、1狙击、2霰弹、3榴弹、4火箭筒。默认霰弹、火箭筒、步枪、狙击。")]
        public int[] weaponLoadout = { 2, 4, 0, 1 };

        public bool ConfigureLoadout(params int[] indices)
        {
            if (weaponDefinitions == null || indices == null || indices.Length < 1 || indices.Length > 4) return false;
            var used = new System.Collections.Generic.HashSet<int>();
            foreach (int index in indices)
                if (index < 0 || index >= weaponDefinitions.Length || !weaponDefinitions[index] || !used.Add(index)) return false;
            weaponLoadout = (int[])indices.Clone();
            if (weapons) SelectWeapon(indices[0]);
            return true;
        }

        public bool SelectWeaponSlot(int slot)
        {
            return weaponLoadout != null && slot >= 0 && slot < weaponLoadout.Length && SelectWeapon(weaponLoadout[slot]);
        }
        [Tooltip("嘶鸣、撼地、共鸣。")]
        public SkillDefinition[] glandSkills;
        [Tooltip("颤音虫、觅音虫、震音虫。")]
        public EnemyCombatant[] enemyPrefabs;
        [Tooltip("觅音虫外观变体，共用觅音虫定义；按出生顺序轮换。")]
        public EnemyCombatant[] miYinVariants;
        public PlayerCombatStats stats;
        public CombatWeaponController weapons;
        public SkillRunner runner;
        void InitializeCombat()
        {
            stats=player.GetComponent<PlayerCombatStats>();runner=player.GetComponent<SkillRunner>();weapons=player.GetComponent<CombatWeaponController>();
            CombatLayers.SetActorLayer(player.gameObject,CombatLayers.Player);
            weapons.hitMask=CombatLayers.PlayerAttackMask;
            weapons.Fired+=PresentWeaponShot;
            stats.HitReceived += hit => {damageUntil=Time.time+.3f;};
            stats.Died += () => {EndRun("生命耗尽");view.transform.localPosition=Vector3.up*.5f;};
            runner.CastStarted += definition => {Pulse(player.position+Vector3.up*.2f,8,Color.cyan,.5f);Play(skillSounds[Mathf.Clamp(skill,0,2)],.5f);};
        }
        void ClearEffects()
        {
            foreach(var effect in FindObjectsByType<CombatProjectile>(FindObjectsSortMode.None))Destroy(effect.gameObject);
            foreach(var effect in FindObjectsByType<CombatHitbox>(FindObjectsSortMode.None))Destroy(effect.gameObject);
        }
        void ResetNewCombat(){ClearEffects();stats.enabled=true;stats.ResetCombat();runner.ResetSkills();weapons.ResetWeapons();}
        void ExplainSkill(SkillDefinition ability)
        {
            if (!ability) return;
            float wait = runner.CooldownRemaining(ability);
            bool noise = ability.resource == ResourceType.Noise;
            float missing = ability.cost - (noise ? stats.Noise : stats.Glands);
            Message(stats.IsAbsorbing ? "共鸣吸收中" : stats.IsStunned ? "眩晕中" :
                wait > 0 ? $"冷却剩余 {Mathf.CeilToInt(wait)} 秒" :
                missing <= 0 ? "暂时无法释放" : noise ? $"再命中积攒 {Mathf.CeilToInt(missing)} 噪值" : "声腺不足，等待回复或拾取", 1.3f);
        }
        public bool CastWeaponSkill()
        {
            if(!Running)return false;
            if(weapons.equipped && !weapons.equipped.skill){Message("这把武器没有武器技能",1.5f);return false;}
            bool cast = weapons.TryWeaponSkill();
            if (cast) UsedWeaponSkill = true;
            else if (weapons.equipped) ExplainSkill(weapons.equipped.skill);
            return cast;
        }
    }
}
