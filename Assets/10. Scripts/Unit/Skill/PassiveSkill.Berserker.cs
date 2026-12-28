using UnityEngine;

namespace PROJECT3D
{
    // 광전사 패시브 : 처치 회복(회복량 = 공격력 비율) + 체력이 낮을수록 공격력 증가
    //  - 10마리 처치 / 쿨타임은 부모(KillHealPassive) 그대로
    //  - 공격력 증가는 PlayerStatHandler의 패시브 % 칸에 넣는다 → 무기 / E / Q 전부 적용
    public class BerserkerPassive : KillHealPassive
    {
        [Header("광전사 설정")]
        [SerializeField] private float healDamageRatio = 1.5f; // 처치 회복량 = 공격력 × 이 값
        [SerializeField] private float maxDamagePercent = 50f; // 체력이 가장 낮을 때 공격력 증가 %
        [SerializeField] private float evolvedDamagePercent = 75f; // 3차 진화 후 최대 %
        [SerializeField] [Range(0f, 1f)] private float fullPowerHpRate = 0.3f; // 체력이 이 비율 이하면 최대

        private int currentPercent; // 지금 넣어 둔 공격력 증가 % (바뀔 때만 다시 계산)

        #region UnityMethod

        protected override void Update()
        {
            base.Update(); // 처치 회복 쿨타임

            float maxPercent = IsEvolved ? evolvedDamagePercent : maxDamagePercent;
            int percent = Mathf.RoundToInt(maxPercent * Owner.GetLostHpRate(fullPowerHpRate));
            if (percent != currentPercent) SetDamagePercent(percent);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (Owner != null && currentPercent != 0) SetDamagePercent(0); // 패시브가 바뀌면 되돌린다
        }

        #endregion

        #region 내부 설정

        private void SetDamagePercent(int percent)
        {
            currentPercent = percent;

            StatClass total = new StatClass();
            total.Damage = percent;
            Owner.StatHandler.SetPercentStat(total);
        }

        protected override int GetHealAmount()
        {
            return Mathf.Max(1, Mathf.RoundToInt(Owner.Stat.unitStat.Damage * healDamageRatio));
        }

        #endregion
    }
}
