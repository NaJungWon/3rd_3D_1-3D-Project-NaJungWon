using UnityEngine;

namespace PROJECT3D
{
    // 검귀 태도 : 앞의 공간을 사선( / )으로 빠르게 한 번 벤다 (조준 / 둘레 배치는 부모 Slash 그대로)
    //  - 벨 때마다 맞은 적에게 상흔 1개 (수치는 패시브 SwordDemonPassive)
    //  - 진화(3차) : 벤 자리에 상흔이 남았다가 잠시 뒤 깨지며 한 번 더 피해 + 바깥으로 살짝 넉백 + 상흔 1개
    //  - 폭발까지 걸리는 시간은 폭발 프리팹(SummonHit)의 delay. 베기 이펙트의 breakStart와 같게 맞춘다
    public class SwordDemonKatana : Slash
    {
        [Header("3차 : 공간 상흔 폭발")]
        [SerializeField] private SummonHit evolvedSlashPrefab;           // 금이 가고 깨지는 이펙트가 들어간 베기
        [SerializeField] private SummonHit explosionPrefab;              // 폭발 판정 (그림 없음)
        [SerializeField] private float     explosionDamageRatio = 0.6f;  // 베기 피해의 몇 배

        private PlayerController controller;

        #region UnityMethod

        protected override void Awake()
        {
            base.Awake();
            controller = Owner.GetComponent<PlayerController>();
        }

        #endregion

        #region 내부 설정

        protected override void Attack()
        {
            SlashAround(isArousal ? evolvedSlashPrefab : slashPrefab, GetTargetOrForwardDirection(), GetDamage());
        }

        protected override void OnSlashFired(HitUnit slash, Vector3 direction)
        {
            SetScar(slash);
            if (isArousal) FireExplosion(direction);
        }

        // 벤 자리 그대로 폭발 판정을 만든다 (delay 뒤에 터진다)
        private void FireExplosion(Vector3 direction)
        {
            int damage = Mathf.RoundToInt(GetDamage() * explosionDamageRatio);
            HitUnit hit = FireTiltedHit(explosionPrefab, direction, ApplyRangeBonus(spawnDistance), damage);
            if (hit == null) return;

            SetScar(hit);
            if (hit.TryGetComponent(out KnockbackOnHit knockback)) knockback.SetOrigin(Owner.HitCenter); // 상자 중심이 아니라 벤 사람 기준으로 바깥쪽
        }

        // 맞은 적에게 상흔을 쌓게 한다 (검귀 패시브가 있을 때만)
        private void SetScar(HitUnit hit)
        {
            if (hit.TryGetComponent(out ScarOnHit scar)) scar.Set(controller.Passive as SwordDemonPassive);
        }

        #endregion
    }
}
