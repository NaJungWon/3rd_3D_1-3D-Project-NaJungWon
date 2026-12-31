using UnityEngine;

namespace PROJECT3D
{
    // 전사 기본 무기 : 검기 베기
    //  - 범위(searchRange) 안에 적이 있으면 가장 가까운 적 방향, 없으면 캐릭터 정면으로 벤다 (캐릭터 기준 수평)
    //  - 플레이어 몸 중심에서 그 방향으로 spawnDistance만큼 떨어진 곳에 직육면체(Cube) 범위를 생성
    //  - 판정 Cube와 이펙트는 몸(BodyPivot) 기울기를 따라 바닥 경사에 맞춰 기운다. 평지에서는 수평
    //  - 투사체 수만큼 벤다 : 첫 번째는 노린 방향, 나머지는 플레이어 둘레로 같은 간격
    //  - 범위 증가 : 탐색 범위 / 생성 거리 / 판정 크기는 수치로, 이펙트 크기는 HitUnit이 오브젝트 scale로 키운다
    public class Slash : WeaponAugment
    {
        [Header("무기 설정")]
        [SerializeField] protected SummonHit slashPrefab;          // 베기 범위 (SummonHit, hitShape = Cube)
        [SerializeField] protected float   spawnDistance = 1.2f; // 몸 중심에서 이만큼 앞에 생성 (범위 증가 적용)

        #region 외부 설정

        protected override void Attack()
        {
            SlashAround(slashPrefab, GetTargetOrForwardDirection(), GetDamage()); // 부모(WeaponAugment) 공용 조준 재사용
        }

        #endregion

        #region 내부 설정

        // [변경] Attack에서 분리 (대검이 2차 / 3차 베기 프리팹을 바꿔 쓴다)
        // 투사체 수만큼 둘레로 벤다. lifeStealRate = 흡혈률 (0이면 흡혈 없음)
        protected void SlashAround(SummonHit prefab, Vector3 aimDirection, int damage, float lifeStealRate = 0f)
        {
            int slashCount = GetWeaponProjectileCount(); // 무기 기본 개수 + 플레이어 개수(상점 + 능력증강)
            float angleStep = 360f / slashCount;

            for (int i = 0; i < slashCount; i++)
            {
                // 노린 방향에서 i번째 각도만큼 돌린 방향 (i = 0이면 노린 방향 그대로)
                Vector3 direction = Quaternion.Euler(0f, angleStep * i, 0f) * aimDirection;
                HitUnit hit = FireTiltedHit(prefab, direction, ApplyRangeBonus(spawnDistance), damage); // [변경] FireSlash → 부모(UnitAttack) 공용 (광전사 E도 같이 쓴다)
                if (hit == null) continue; // [변경]
                hit.SetLifeSteal(lifeStealRate);
                OnSlashFired(hit, direction); // 새로 추가
            }
        }

        // 새로 추가 : 베기 1번이 나갈 때마다 부른다. 벤 자리에 효과를 더하는 무기만 재정의 (검귀)
        protected virtual void OnSlashFired(HitUnit slash, Vector3 direction) { }

        #endregion
    }
}
