using UnityEngine;

namespace PROJECT3D
{
    // 검귀 패시브 : 무기 / E / Q로 벤 적에게 상흔을 쌓고, 디버프 걸린 적에게 치명타가 잘 터진다
    //  - 상흔 1개마다 방어력 · 이동 속도 감소 (최대 StatusHandler.MaxScar개)
    //  - 시간은 새로 쌓일 때마다 처음부터 센다. 주인의 지속시간 증가를 받는다
    //  - 치명타는 상흔이 아니라 디버프 전부 (둔화, 기절 등 하나라도 걸려 있으면)
    public class SwordDemonPassive : PassiveSkill
    {
        [Header("상흔 1개당 효과")]
        [SerializeField] private float defensePerScar        = 5f;    // 방어력 감소
        [SerializeField] private float evolvedDefensePerScar = 7f;    // 3차 진화 후
        [SerializeField] private float slowPerScar           = 0.03f; // 이동 속도 감소 비율
        [SerializeField] private float evolvedSlowPerScar    = 0.04f; // 3차 진화 후
        [SerializeField] private float scarDuration          = 4f;    // 지속 시간

        [Header("디버프 걸린 적 추가 치명타 확률 (%)")]
        [SerializeField] private float debuffCrit        = 10f;
        [SerializeField] private float evolvedDebuffCrit = 20f; // 3차 진화 후

        [Header("몸에 남는 상흔")]
        [SerializeField] private SwordDemonScarView scarView; // 없으면 그림만 생략

        #region UnityMethod

        private void Update()
        {
            Owner.DebuffCritChance = IsEvolved ? evolvedDebuffCrit : debuffCrit;
        }

        // 패시브가 바뀌면 되돌린다
        private void OnDestroy()
        {
            if (Owner != null) Owner.DebuffCritChance = 0f;
        }

        #endregion

        #region 외부 설정

        // 상흔 1개 쌓기 (ScarOnHit이 1타마다 부른다)
        public void AddScar(Enemy enemy)
        {
            if (enemy.Stat.IsDead) return;

            int before = enemy.Status.ScarCount;
            float duration = scarDuration * (1f + Owner.Stat.unitStat.Duration / 100f);
            enemy.Status.AddScar(1, duration,
                IsEvolved ? evolvedDefensePerScar : defensePerScar,
                IsEvolved ? evolvedSlowPerScar : slowPerScar);
            if (scarView != null) scarView.Show(enemy, before);
        }

        // 쌓인 상흔을 모두 터뜨려 없앤다 (Q의 마지막 폭발)
        public void BurstScar(Enemy enemy)
        {
            if (enemy.Stat.IsDead || enemy.Status.ScarCount == 0) return;

            if (scarView != null) scarView.Burst(enemy);
            enemy.Status.BurstScar();
        }

        #endregion

        #region 내부 설정

        protected override void OnInit() { } // 매 프레임 확인하므로 연결할 이벤트가 없다

        #endregion
    }
}
