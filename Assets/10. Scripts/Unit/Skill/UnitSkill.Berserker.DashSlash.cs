using System.Collections.Generic;
using UnityEngine;

namespace PROJECT3D
{
    // 광전사 E : 돌진(구 범위) → 도착한 자리에서 휘두르기(구 범위 + 밀어내기)
    //  - 진화(3차) : 휘두르기 대신 난도질(짧은 간격 여러 타) → 마지막 타에 밀어내면서 X자 검기를 네 방향으로 날린다
    //    (참격마다 짧게 밀고, 크게 미는 것은 마지막 타만 : 처음부터 크게 밀면 적이 범위 밖으로 나가 뒤 타수가 빗나간다)
    //  - 벽에 막히거나 솟는 지형에 밀려나면 그 자리에서 휘두른다 (돌진 모션은 최소 시간만큼 항상 나온다)
    //  - 휘두르기 / 난도질 / 검기는 몸(BodyPivot) 기울기를 따라 나간다 (평지에서는 수평)
    //  - 시전 중 무적은 부모(UnitSkill)의 IsCasting이 처리
    public class BerserkerDashSlashSkill : UnitSkill
    {
        private enum Phase { None, Dash, Flurry, Swing }

        [Header("돌진 설정")]
        [SerializeField] private float     dashDistance = 8f;    // 최대 돌진 거리
        [SerializeField] private float     dashSpeed    = 30f;   // 돌진 속도 (초당 거리)
        [SerializeField] private float     minDashTime  = 0.15f; // 바로 막혀도 돌진 모션이 나오는 최소 시간
        [SerializeField] private SummonHit dashHitPrefab;        // 돌진 범위 (몸을 따라감)
        [SerializeField] private SummonHit evolvedDashHitPrefab; // 3차 돌진 범위 (이펙트만 다르다. 없으면 2차 것 그대로)

        [Header("휘두르기 설정")]
        [SerializeField] private HitUnit swingPrefab;             // 휘두르기 범위 (밀어내기는 프리팹의 KnockbackOnHit)
        [SerializeField] private float   swingDamageRatio = 1.5f; // 돌진 데미지의 배율
        [SerializeField] private float   swingTime        = 0.3f; // 휘두른 뒤 시전이 끝날 때까지

        [Header("3차 : 난도질")]
        [SerializeField] private SummonHit flurryPrefab;               // 난도질 범위 (프리팹 tickInterval마다 한 타, 몸을 따라감)
        [SerializeField] private float     flurryTime        = 0.45f;  // 난도질 판정 시간 (0.1초 간격이면 5타 = 프리팹의 참격 5개)
        [SerializeField] private float     flurryFinishDelay = 0.48f;  // 난도질 시작부터 마지막 타까지
        [SerializeField] private HitUnit   flurryFinishPrefab;         // 마지막 타 범위 (밀어내기는 프리팹의 KnockbackOnHit)
        [SerializeField] private float     flurryDamageRatio = 0.25f;  // 한 타 데미지 = 돌진 데미지의 배율 (0.25 x 6타 = 1.5)

        [Header("3차 : 네 방향 검기")]
        [SerializeField] private NonTargetHit wavePrefab;
        [SerializeField] private float        waveDamageRatio   = 0.8f; // 돌진 데미지의 배율
        [SerializeField] private float        waveStartDistance = 2f;   // 몸에서 이만큼 바깥에서 출발
        [SerializeField] private LayerMask    wallMask;                 // 출발 지점이 벽 너머면 그 방향은 쏘지 않는다
        private const int WaveCount = 4;
        private const float GroundCheckDistance = 3f; // 돌진 중 몸 중심에서 아래로 바닥을 찾는 거리 (더 멀면 공중으로 보고 똑바로 선다)

        // 내부 설정
        private CharacterController   ownerController;
        private CharacterController3D ownerMovement;
        private Phase     phase;
        private SummonHit dashHit;        // 이번 돌진 범위
        private SummonHit flurryHit;      // 이번 난도질 범위
        private HashSet<CombatEntity> waveTargets = new HashSet<CombatEntity>(); // 네 검기가 같이 쓰는 맞힌 목록 (검기가 커서 가까운 적이 겹쳐 맞지 않게)
        private Vector3   dashDirection;  // 돌진 방향
        private Vector3   flurryForward;  // 난도질 앞 방향 (수평. 난도질 중에 몸이 돌아도 그대로)
        private float     remainDistance; // 남은 돌진 거리
        private float     phaseTimer;     // 지금 단계가 지난 시간
        private bool      isBlocked;      // 막혔는지 (이동만 멈춘다)

        #region UnityMethod

        protected override void Update()
        {
            base.Update(); // 쿨타임 / 공격 시점 처리
            if (phase == Phase.None) return;

            phaseTimer += WorldClock.Instance.DeltaTime;
            if (phase == Phase.Dash) UpdateDash();
            else if (phase == Phase.Flurry)
            {
                TiltFlurryHit();
                if (phaseTimer >= flurryFinishDelay) FinishFlurry();
            }
            else if (phaseTimer >= swingTime) EndSkill();
        }

        protected override void OnDisable()
        {
            if (phase != Phase.None) EndSkill();
            base.OnDisable();
        }

        #endregion

        #region 외부 설정

        // 솟는 지형에 밀려남 = 벽에 부딪힘
        public override void OnBlocked()
        {
            if (phase == Phase.Dash) isBlocked = true;
        }

        protected override void Use(Vector3 aimDirection)
        {
            if (ownerController == null) ownerController = Owner.GetComponent<CharacterController>();
            if (ownerMovement == null) ownerMovement = Owner.GetComponent<CharacterController3D>();

            dashDirection = GetScreenCenterDirection(Owner.HitCenter, aimDirection).normalized;
            Vector3 lookDirection = new Vector3(dashDirection.x, 0f, dashDirection.z);
            if (lookDirection.sqrMagnitude > 0.01f) Owner.transform.rotation = Quaternion.LookRotation(lookDirection);

            IsCasting = true;
            phase = Phase.Dash;
            phaseTimer = 0f;
            remainDistance = dashDistance;
            isBlocked = false;
            ownerMovement.SetUseGravity(false); // 돌진 중에는 중력 X

            SummonHit dashPrefab = IsEvolved && evolvedDashHitPrefab != null ? evolvedDashHitPrefab : dashHitPrefab;
            dashHit = FireHit(dashPrefab, Owner.HitCenter, dashDirection, GetDamage()) as SummonHit;
            if (dashHit != null) dashHit.SetDuration(Mathf.Max(minDashTime, dashDistance / dashSpeed));
        }

        #endregion

        #region 내부 설정

        private void UpdateDash()
        {
            if (isBlocked == false && remainDistance > 0f)
            {
                float step = Mathf.Min(dashSpeed * WorldClock.Instance.DeltaTime, remainDistance);
                Vector3 before = Owner.transform.position;
                ownerController.Move(dashDirection * step);
                remainDistance -= step;

                // 거의 못 움직였으면 막힌 것
                if ((Owner.transform.position - before).magnitude < step * 0.5f) isBlocked = true;
            }

            UpdateDashTilt();

            bool isArrived = isBlocked || remainDistance <= 0f;
            if (isArrived && phaseTimer >= minDashTime) Arrive();
        }

        // 돌진 중에도 몸을 발밑 경사에 맞춘다 → 도착하자마자 나가는 참격이 도착한 자리의 경사를 따른다
        private void UpdateDashTilt()
        {
            bool isGround = Physics.Raycast(Owner.HitCenter, Vector3.down, out RaycastHit hit, GroundCheckDistance, wallMask, QueryTriggerInteraction.Ignore);
            ownerMovement.SetGroundNormal(isGround && hit.normal.y > 0.5f ? hit.normal : Vector3.up);
        }

        // 도착 : 2차는 휘두르기, 3차는 난도질
        private void Arrive()
        {
            phaseTimer = 0f;
            ownerMovement.SetUseGravity(true);
            FinishDashHit();

            if (IsEvolved && flurryPrefab != null) StartFlurry();
            else StartSwing();
        }

        private void StartSwing()
        {
            phase = Phase.Swing;
            FireTiltedHit(swingPrefab, Owner.transform.forward, 0f, Mathf.RoundToInt(GetDamage() * swingDamageRatio));
        }

        private void StartFlurry()
        {
            phase = Phase.Flurry;
            flurryForward = Owner.transform.forward;
            flurryHit = FireTiltedHit(flurryPrefab, flurryForward, 0f, GetFlurryDamage()) as SummonHit;
            if (flurryHit != null) flurryHit.SetDuration(flurryTime); // 타수 고정 (지속시간 증가로 늘지 않게)
        }

        // 난도질은 몸을 따라다니므로 기울기도 계속 맞춘다
        private void TiltFlurryHit()
        {
            if (flurryHit != null) flurryHit.transform.rotation = Quaternion.LookRotation(TiltToBody(flurryForward), GetBodyUp());
        }

        // 마지막 타 : 밀어내기 + 네 방향 검기
        private void FinishFlurry()
        {
            phase = Phase.Swing;
            phaseTimer = 0f;
            StopFlurryHit();

            Vector3 forward = Owner.transform.forward;
            FireTiltedHit(flurryFinishPrefab, forward, 0f, GetFlurryDamage());
            FireWaves(forward);
        }

        private int GetFlurryDamage()
        {
            return Mathf.RoundToInt(GetDamage() * flurryDamageRatio);
        }

        private void StopFlurryHit()
        {
            if (flurryHit != null) flurryHit.Finish();
            flurryHit = null;
        }

        // 앞 / 오른쪽 / 뒤 / 왼쪽
        private void FireWaves(Vector3 forward)
        {
            if (wavePrefab == null) return;

            waveTargets.Clear();
            int damage = Mathf.RoundToInt(GetDamage() * waveDamageRatio);
            for (int i = 0; i < WaveCount; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, 360f / WaveCount * i, 0f) * forward;
                if (Physics.Raycast(Owner.HitCenter, TiltToBody(direction), waveStartDistance, wallMask, QueryTriggerInteraction.Ignore)) continue;
                HitUnit wave = FireTiltedHit(wavePrefab, direction, waveStartDistance, damage);
                if (wave is NonTargetHit nonTarget) nonTarget.ShareHitTargets(waveTargets);
            }
        }

        private void FinishDashHit()
        {
            if (dashHit != null) dashHit.Finish();
            dashHit = null;
        }

        private void EndSkill()
        {
            if (phase == Phase.Dash && ownerMovement != null) ownerMovement.SetUseGravity(true); // 돌진 중에 꺼진 경우
            FinishDashHit();
            StopFlurryHit();
            phase = Phase.None;
            IsCasting = false;
        }

        #endregion
    }
}
