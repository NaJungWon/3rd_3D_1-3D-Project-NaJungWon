using UnityEngine;

namespace PROJECT3D
{
    // 이 공격에 날아간 적이 벽에 박히면 벽꿍 피해를 받게 한다
    //  - 프리팹에서 KnockbackOnHit보다 아래에 붙인다 (밀리기 시작한 적에게만 단다)
    //  - 스킬이 FireHit 뒤에 Set으로 켠다 (안 켜면 효과 없음)
    public class WallSlamOnHit : MonoBehaviour, IHitEffect
    {
        private WallSlam wallSlam;

        #region 외부 설정

        public void Set(WallSlam slam)
        {
            wallSlam = slam;
        }

        public void ResetEffect()
        {
            wallSlam = null;
        }

        public void Apply(CombatEntity target)
        {
            if (wallSlam == null || target is Enemy == false) return;

            Enemy enemy = (Enemy)target;
            if (enemy.Stat.IsDead || enemy.Push.IsActive == false || enemy.Push.IgnoreBlock) return;
            enemy.SetWallSlam(wallSlam);
        }

        #endregion
    }
}
