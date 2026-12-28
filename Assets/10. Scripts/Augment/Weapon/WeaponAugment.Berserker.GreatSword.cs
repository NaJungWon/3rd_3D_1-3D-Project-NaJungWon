using UnityEngine;

namespace PROJECT3D
{
    // 광전사 대검 : 앞쪽을 X자로 크게 벤다 (조준 / 둘레 배치는 부모 Slash 그대로)
    //  - 판정은 앞쪽 직육면체 한 번, X자는 이펙트 (프리팹)
    //  - 공격 간격은 표의 공속으로 고정. 플레이어 공속이 오른 만큼은 일부만 데미지로 바뀐다
    //  - 진화(3차) : 같은 X자 베기가 더 크고 세진다 (범위는 표의 AttackRange) + 흡혈 (체력이 낮을수록 많이)
    public class BerserkerGreatSword : Slash
    {
        [Header("대검 설정")]
        [SerializeField] private float attackSpeedToDamage = 0.5f; // 공속 증가분 중 데미지로 바뀌는 비율 (공속 +20% → 데미지 +10%)

        [Header("3차 : 강화된 X자 베기")]
        [SerializeField] private SummonHit evolvedSlashPrefab;         // 3차 이펙트가 들어간 베기 (없으면 2차 것 그대로)
        [SerializeField] private float     evolvedDamageRatio = 1.6f;  // 3차 데미지 배율

        [Header("3차 : 흡혈 (실제로 깎은 체력 기준)")]
        [SerializeField] private float lifeSteal       = 0.02f; // 체력이 가득일 때
        [SerializeField] private float lowHpLifeSteal  = 0.04f; // 체력이 낮을 때
        [SerializeField] [Range(0f, 1f)] private float lowHpRate = 0.3f; // 체력이 이 비율 이하면 최대 흡혈

        #region 내부 설정

        protected override void Attack()
        {
            SummonHit prefab = isArousal && evolvedSlashPrefab != null ? evolvedSlashPrefab : slashPrefab;
            SlashAround(prefab, GetTargetOrForwardDirection(), GetSwordDamage(), GetLifeSteal());
        }

        // 공격 간격 고정 : 플레이어 공속을 곱하지 않는다
        protected override float GetWeaponAttackSpeed()
        {
            return AttackStat.AttackSpeed;
        }

        private int GetSwordDamage()
        {
            float bonus = (GetAttackSpeedRate() - 1f) * attackSpeedToDamage;
            float evolvedRatio = isArousal ? evolvedDamageRatio : 1f;
            return Mathf.RoundToInt(GetDamage() * Mathf.Max(0.1f, 1f + bonus) * evolvedRatio);
        }

        private float GetLifeSteal()
        {
            Player player = Owner as Player;
            if (isArousal == false || player == null) return 0f;
            return Mathf.Lerp(lifeSteal, lowHpLifeSteal, player.GetLostHpRate(lowHpRate));
        }

        #endregion
    }
}
