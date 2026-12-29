using UnityEngine;

namespace PROJECT3D
{
    // 검투사 검방 : 앞을 한 번 벤다 (조준 / 둘레 배치는 부모 Slash 그대로)
    //  - 피해에 공격력과 방어력을 같이 쓴다 (계수는 인스펙터)
    //  - 진화(3차) : 방어력 계수가 커진다. 기본 피해와 범위는 증강 레벨 표(augmentLevels)
    public class GladiatorSwordShield : Slash
    {
        [Header("3차 : 강화된 베기")]
        [SerializeField] private SummonHit evolvedSlashPrefab;           // 3차 베기 (없으면 2차 것 그대로)
        [SerializeField] private float     evolvedDefenseRatio = 0.8f;   // 3차 방어력 계수

        protected override float DefenseRatio => isArousal ? evolvedDefenseRatio : defenseRatio;

        #region 내부 설정

        protected override void Attack()
        {
            SummonHit prefab = isArousal && evolvedSlashPrefab != null ? evolvedSlashPrefab : slashPrefab;
            SlashAround(prefab, GetTargetOrForwardDirection(), GetDamage());
        }

        #endregion
    }
}
