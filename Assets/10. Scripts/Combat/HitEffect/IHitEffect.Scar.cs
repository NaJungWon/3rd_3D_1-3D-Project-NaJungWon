using UnityEngine;

namespace PROJECT3D
{
    // 맞은 적에게 검귀 상흔을 쌓는다
    //  - 검귀 무기 / E / Q 공격 프리팹에 붙이고, FireHit 뒤에 Set으로 켠다 (안 켜면 효과 없음)
    //  - SetBurst로 켜면 쌓지 않고, 쌓여 있던 상흔을 모두 터뜨린다 (Q의 마지막 폭발)
    //  - 1타 = 상흔 1개. 수치(방어력, 둔화, 시간)와 몸에 보이는 상흔은 패시브가 관리한다
    public class ScarOnHit : MonoBehaviour, IHitEffect
    {
        private SwordDemonPassive passive;
        private bool isBurst; // 쌓는 대신 터뜨리는지

        #region 외부 설정

        public void Set(SwordDemonPassive owner)
        {
            passive = owner;
        }

        public void SetBurst(SwordDemonPassive owner)
        {
            passive = owner;
            isBurst = true;
        }

        public void ResetEffect()
        {
            passive = null;
            isBurst = false;
        }

        public void Apply(CombatEntity target)
        {
            if (passive == null || target is Enemy == false) return;
            if (isBurst) passive.BurstScar((Enemy)target);
            else passive.AddScar((Enemy)target);
        }

        #endregion
    }
}
