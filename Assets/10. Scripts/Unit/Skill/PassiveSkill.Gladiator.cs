using UnityEngine;

namespace PROJECT3D
{
    // 검투사 패시브 : 방어력에 비례해 공격력 증가 + 보호막이 있는 동안 방어력 증가
    //  - 보호막으로 오른 방어력도 공격력 증가에 들어간다
    //  - 공격력은 패시브 % 칸, 방어력은 고정 상승치 칸에 넣는다 → 무기 / E / Q 전부 적용
    public class GladiatorPassive : PassiveSkill
    {
        [Header("방어력 비례 공격력")]
        [SerializeField] private float damagePercentPerDefense        = 0.5f;  // 방어력 1당 공격력 증가 %
        [SerializeField] private float evolvedDamagePercentPerDefense = 0.75f; // 3차 진화 후

        [Header("보호막 중 방어력")]
        [SerializeField] private int shieldDefense        = 20;
        [SerializeField] private int evolvedShieldDefense = 30; // 3차 진화 후

        [Header("보호막 모양")]
        [SerializeField] private Transform shieldVisualPrefab; // 새로 추가 : 보호막이 있는 동안 몸을 감싸는 이펙트 (없으면 생략)

        private Transform shieldVisual;

        // 지금 넣어 둔 값 (바뀔 때만 다시 계산)
        private int currentDefense;
        private int currentPercent;

        #region UnityMethod

        private void Update()
        {
            // 1. 보호막 중 방어력
            int defense = 0;
            if (Owner.Shield.HasShield) defense = IsEvolved ? evolvedShieldDefense : shieldDefense;
            if (defense != currentDefense) SetDefense(defense);

            // 2. 지금 방어력만큼 공격력
            float perDefense = IsEvolved ? evolvedDamagePercentPerDefense : damagePercentPerDefense;
            int percent = Mathf.RoundToInt(Mathf.Max(0, Owner.Stat.unitStat.Defense) * perDefense);
            if (percent != currentPercent) SetDamagePercent(percent);

            // 3. 새로 추가 : 보호막 모양
            ShowShield(Owner.Shield.HasShield);
        }

        // 패시브가 바뀌면 되돌린다
        private void OnDestroy()
        {
            if (shieldVisual != null) Destroy(shieldVisual.gameObject); // 새로 추가
            if (Owner == null) return;
            if (currentDefense != 0) SetDefense(0);
            if (currentPercent != 0) SetDamagePercent(0);
        }

        #endregion

        #region 내부 설정

        protected override void OnInit() { } // 매 프레임 확인하므로 연결할 이벤트가 없다

        // 새로 추가 : 처음 보호막을 얻을 때 만들어 두고 켜고 끈다
        private void ShowShield(bool isOn)
        {
            if (shieldVisualPrefab == null) return;
            if (shieldVisual == null)
            {
                if (isOn == false) return;
                shieldVisual = Instantiate(shieldVisualPrefab, Owner.HitCenter, Quaternion.identity, Owner.transform);
            }
            if (shieldVisual.gameObject.activeSelf != isOn) shieldVisual.gameObject.SetActive(isOn);
        }

        private void SetDefense(int defense)
        {
            currentDefense = defense;

            StatClass total = new StatClass();
            total.Defense = defense;
            Owner.StatHandler.SetSkillStat(total);
        }

        private void SetDamagePercent(int percent)
        {
            currentPercent = percent;

            StatClass total = new StatClass();
            total.Damage = percent;
            Owner.StatHandler.SetPercentStat(total);
        }

        #endregion
    }
}
