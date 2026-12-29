using System.Collections.Generic;

namespace PROJECT3D
{
    // 벽꿍 : 내가 밀던 적 / 날린 적이 지형에 박혔을 때의 추가 피해
    //  - 스킬을 한 번 쓸 때 하나 만들어서, 밀리는 적에게 Enemy.SetWallSlam으로 달아 둔다
    //  - 한 번 쓸 때 적마다 한 번만. 보스는 받지 않는다
    public class WallSlam
    {
        private readonly CombatEntity   owner;
        private readonly ParticleEffect effect; // 박힌 자리 이펙트 (없으면 생략)
        private readonly HashSet<Enemy> hitEnemies = new HashSet<Enemy>();

        public int  Damage         { get; set; }         // 피해량 (스킬이 지금 능력치로 갱신한다)
        public bool IsTerrainRisen { get; private set; } // 밀던 적 자리에서 지형이 솟았는지 (돌진이 멈춰야 한다)

        public WallSlam(CombatEntity owner, ParticleEffect effect)
        {
            this.owner = owner;
            this.effect = effect;
        }

        #region 외부 설정

        public void Hit(Enemy enemy)
        {
            if (enemy.Stat.IsDead || enemy.Def.EnemyGrade == EnemyGrade.Boss) return;
            if (hitEnemies.Add(enemy) == false) return; // 이번에 이미 받았다

            if (effect != null) ObjectPoolManager.PlayEffect(effect, enemy.HitCenter);
            CombatSystem.Instance.SendDamage(owner, enemy, Damage, enemy.HitCenter);
        }

        // 적의 자리에서 지형이 솟았을 때 (GridObstacle)
        public void HitByRisenTerrain(Enemy enemy)
        {
            IsTerrainRisen = true;
            Hit(enemy);
        }

        #endregion
    }
}
