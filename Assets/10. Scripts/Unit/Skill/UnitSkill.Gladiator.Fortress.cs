using UnityEngine;

namespace PROJECT3D
{
    // 검투사 Q : 정해진 시간 동안 보호막 + 몸을 따라다니는 주변 지속 피해
    //  - 시간이 끝나면 보호막과 범위가 같이 사라진다. 보호막이 먼저 다 깎여도 범위는 남는다
    //  - 쓰는 동안 이동 / 공격 / E 가능. 무적은 시전 모션 동안만
    public class GladiatorFortressSkill : UnitSkill
    {
        [Header("지속 설정")]
        [SerializeField] private float skillTime = 8f; // 보호막과 범위가 유지되는 시간 (지속시간 증가 적용)

        [Header("보호막 설정")]
        [SerializeField] private int   shieldAmount       = 100;
        [SerializeField] private float shieldDefenseRatio = 2f; // 방어력 계수

        [Header("주변 피해 설정")]
        [SerializeField] private SummonHit areaPrefab; // 몸을 따라다니는 범위 (판정 간격은 프리팹의 tickInterval)

        #region 외부 설정

        protected override void Use(Vector3 aimDirection)
        {
            Player player = Owner as Player;
            if (player == null) return;

            float time = skillTime * DurationRate;
            player.Shield.Add(name, shieldAmount + Mathf.RoundToInt(OwnerStat.Defense * shieldDefenseRatio), time);

            SummonHit area = FireHit(areaPrefab, Owner.HitCenter, Owner.transform.forward, GetDamage()) as SummonHit;
            if (area != null) area.SetDuration(time);
        }

        #endregion
    }
}
