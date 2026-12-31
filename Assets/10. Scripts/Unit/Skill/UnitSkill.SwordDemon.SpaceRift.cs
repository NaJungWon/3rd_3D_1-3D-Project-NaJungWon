using UnityEngine;

namespace PROJECT3D
{
    // 검귀 Q : 개화. 앞의 넓은 공간에 거대한 실금을 긋고, 금이 번진 공간이 한꺼번에 깨지며 폭발한다
    //  - 누르는 동안 베일 범위를 보여준다
    //  - 베는 순간 : 기절 + 상흔 1개 (데미지는 공간이 깨질 때 들어간다). 이때부터 바로 움직일 수 있다 (폭발은 벤 자리에서 따로 진행된다)
    //  - 폭발 한 번마다 벤 공간 전체에 데미지 + 작은 넉백 + 상흔 1개. 맞는 적의 상흔이 많을수록 아프다
    //  - 마지막 폭발이 가장 아프고, 몸에 쌓인 상흔까지 모두 터뜨려 없앤다
    //  - 폭발 수 = 기본 + 투사체 1개당 1번 + 공속 25%당 1번. 늘어도 전체 시간은 같다 (기절이 먼저 풀리지 않게)
    public class SwordDemonSpaceRiftSkill : UnitSkill
    {
        [Header("베기 설정")]
        [SerializeField] private SummonHit slashPrefab;            // 베기 판정 (직육면체)
        [SerializeField] private float     stunTime         = 1.5f; // 기절 시간 (지속시간 증가 적용. 보스는 안 걸린다)

        [Header("폭발 설정")]
        [SerializeField] private SummonHit blastPrefab;                // 폭발 한 번의 판정 (베기와 같은 크기)
        [SerializeField] private float     firstBlastTime    = 0.9f;   // 벤 뒤 공간이 깨지기 시작할 때까지 (= 첫 폭발)
        [SerializeField] private float     lastBlastTime     = 1.25f;  // 벤 뒤 마지막 폭발까지
        [SerializeField] private int       blastCount        = 8;      // 기본 폭발 수
        [SerializeField] private float     attackSpeedPerBlast = 0.25f; // 공속이 이만큼 오를 때마다 1번 추가
        [SerializeField] private float     blastDamageRatio  = 0.3f;   // 폭발 한 번의 데미지 배율
        [SerializeField] private float     lastBlastDamageRatio = 0.95f; // 마지막 폭발의 데미지 배율
        [SerializeField] private float     scarDamageRate    = 0.06f;  // 맞는 적의 상흔 1개당 폭발 데미지 증가
        [SerializeField] private float     knockbackDistance = 0.25f;  // 폭발 한 번의 넉백
        [SerializeField] private float     maxTotalKnockback = 1f;     // 마지막 전까지의 넉백 합계 (다 터지기 전에 범위 밖으로 밀려나지 않게)
        [SerializeField] private float     lastKnockback     = 1.2f;   // 마지막 폭발의 넉백
        [SerializeField] private float     pushOriginBack    = 5f;     // 넉백의 중심을 몸보다 이만큼 뒤에 둔다

        [Header("이펙트")]
        [SerializeField] private ParticleEffect riftEffect;        // 베기 ~ 폭발 연출 전체
        [SerializeField] private float          riftHeight = -0.7f; // 연출을 범위 중심보다 올리는 높이 (멀리 있어서 조금 내려야 위쪽이 화면에서 잘리지 않는다)

        [Header("조준 표시")]
        [SerializeField] private DashRangeIndicator rangePreviewPrefab;

        // 내부 설정 (폭발은 벤 뒤 플레이어와 따로 진행)
        private PlayerController   playerController;
        private DashRangeIndicator rangePreview;
        private bool       isBlasting;
        private float      blastTimer;   // 벤 뒤 지난 시간
        private int        currentBlast; // 지금까지 터진 수
        private int        totalBlast;   // 이번 폭발 수
        private Vector3    pushOrigin;   // 넉백이 퍼지는 중심. 벤 자리보다 뒤 → 나에게 붙은 적도 앞으로 밀린다
        private Vector3    zoneCenter;
        private Quaternion zoneRotation;

        #region UnityMethod

        protected override void Awake()
        {
            base.Awake();
            playerController = Owner.GetComponent<PlayerController>();
        }

        protected override void Update()
        {
            base.Update(); // 쿨타임 / 공격 시점 처리
            if (isBlasting) UpdateBlast();
        }

        protected override void OnDisable()
        {
            isBlasting = false;
            base.OnDisable();
        }

        private void OnDestroy()
        {
            if (rangePreview != null) Destroy(rangePreview.gameObject);
        }

        #endregion

        #region 외부 설정

        public override void UpdateAim()
        {
            if (rangePreview == null) rangePreview = Instantiate(rangePreviewPrefab);

            Vector3 direction = MakeScreenCenterRay(out Ray ray) ? ray.direction : Owner.transform.forward;
            Vector3 forward = TiltToBody(GetFlatDirection(direction));
            float length = ApplyRangeBonus(slashPrefab.HitDepth) * 2f;
            float startY = Owner.HitCenter.y;
            float endY = startY + forward.y * length;
            rangePreview.SetVisible(true);
            rangePreview.Show(Owner.HitCenter, forward, length, ApplyRangeBonus(slashPrefab.HitRadius) * 2f, Mathf.Min(startY, endY), Mathf.Max(startY, endY), 1f);
        }

        public override void EndAim()
        {
            if (rangePreview != null) rangePreview.SetVisible(false);
        }

        protected override void Use(Vector3 aimDirection)
        {
            Vector3 flatDirection = GetFlatDirection(aimDirection);
            Owner.transform.rotation = Quaternion.LookRotation(flatDirection);

            // 범위는 몸 바로 앞에서 시작한다. 비탈에서는 땅과 같이 기운다
            Vector3 forward = TiltToBody(flatDirection);
            zoneCenter = Owner.HitCenter + forward * ApplyRangeBonus(slashPrefab.HitDepth);
            zoneRotation = Quaternion.LookRotation(forward, GetBodyUp());

            pushOrigin = Owner.transform.position - flatDirection * pushOriginBack;
            isBlasting = true;
            blastTimer = 0f;
            currentBlast = 0;
            totalBlast = GetBlastCount();
            PlayRiftEffect();
            Slash();
        }

        #endregion

        #region 내부 설정

        private Vector3 GetFlatDirection(Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude > 0.01f ? direction.normalized : Owner.transform.forward;
        }

        private int GetBlastCount()
        {
            int speedBonus = Mathf.FloorToInt((GetAttackSpeedRate() - 1f) / attackSpeedPerBlast + 0.001f);
            return blastCount + GetProjectileCount() + Mathf.Max(0, speedBonus);
        }

        private void Slash()
        {
            HitUnit hit = FireZone(slashPrefab, 0f);
            if (hit == null) return;

            if (hit.TryGetComponent(out ScarOnHit scar)) scar.Set(playerController.Passive as SwordDemonPassive);
            if (hit.TryGetComponent(out StunOnHit stun)) stun.Set(stunTime * DurationRate, 1, 0f);
        }

        private void UpdateBlast()
        {
            blastTimer += WorldClock.Instance.DeltaTime;

            // 프레임이 느려도 횟수가 줄지 않게, 시간이 지난 폭발은 모두 터뜨린다
            float gap = (lastBlastTime - firstBlastTime) / Mathf.Max(1, totalBlast - 1);
            while (currentBlast < totalBlast && blastTimer >= firstBlastTime + gap * currentBlast)
            {
                Blast(gap);
                currentBlast++;
            }
            if (currentBlast >= totalBlast) isBlasting = false;
        }

        private void Blast(float gap)
        {
            bool isLast = currentBlast == totalBlast - 1;
            HitUnit hit = FireZone(blastPrefab, isLast ? lastBlastDamageRatio : blastDamageRatio);
            if (hit == null) return;

            hit.SetScarDamage(scarDamageRate);

            if (hit.TryGetComponent(out ScarOnHit scar))
            {
                SwordDemonPassive passive = playerController.Passive as SwordDemonPassive;
                if (isLast) scar.SetBurst(passive);
                else scar.Set(passive);
            }

            if (hit.TryGetComponent(out KnockbackOnHit knockback))
            {
                knockback.SetOrigin(pushOrigin);
                if (isLast) knockback.Set(lastKnockback, 0.15f, 0f);
                else knockback.Set(Mathf.Min(knockbackDistance, maxTotalKnockback / totalBlast), gap * 0.9f, 0f); // 다음 폭발 전에 다 밀려야 거리가 쌓인다
            }
        }

        // 벤 공간 전체 판정 (베기 / 폭발 공통)
        private HitUnit FireZone(SummonHit prefab, float ratio)
        {
            HitUnit hit = FireHit(prefab, zoneCenter, zoneRotation * Vector3.forward, Mathf.RoundToInt(GetDamage() * ratio));
            if (hit != null) hit.transform.rotation = zoneRotation;
            return hit;
        }

        private void PlayRiftEffect()
        {
            ParticleEffect effect = ObjectPoolManager.Instance.GetObjectOrNull(riftEffect.gameObject) as ParticleEffect;
            if (effect == null) return;

            effect.transform.position = zoneCenter + Vector3.up * (riftHeight * RangeRate);
            effect.transform.localScale = Vector3.one * RangeRate;
            effect.GetComponent<SwordDemonSpaceRift>().Set(firstBlastTime, lastBlastTime); // 조각이 깨져 나가는 순간 = 폭발하는 순간
            effect.gameObject.SetActive(true);
        }

        #endregion
    }
}
