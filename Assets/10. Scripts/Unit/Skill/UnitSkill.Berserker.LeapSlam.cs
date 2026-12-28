using UnityEngine;

namespace PROJECT3D
{
    // 광전사 Q : 포물선으로 도약 → 발이 땅에 닿으면 내려찍기(구 범위)
    //  - 조준 중 착지 범위를 미리 보여준다 (GroundBombSkill과 같은 방식)
    //  - 벽에 막히거나 솟는 지형에 밀려나면 앞으로 가는 것만 멈추고 바로 떨어져서, 착지한 자리를 내려찍는다
    //  - 시전 중 무적은 부모(UnitSkill)의 IsCasting이 처리 (낙하 피해도 안 받는다)
    public class BerserkerLeapSlamSkill : UnitSkill
    {
        private enum Phase { None, Leap, Slam }

        [Header("도약 설정")]
        [SerializeField] private float     maxRange     = 15f;  // 최대 거리 (수평)
        [SerializeField] private float     leapTime     = 0.7f; // 목표 지점까지 걸리는 시간
        [SerializeField] private float     leapHeight   = 4f;   // 평지에서 뛰어오르는 높이
        [SerializeField] private float     maxFallSpeed = 40f;  // 떨어지는 속도 한계
        [SerializeField] private float     maxLeapTime  = 3f;   // 이 시간 안에 땅에 못 닿으면 스킬을 끝낸다
        [SerializeField] private LayerMask groundMask;          // 화면 중앙 Ray가 맞을 바닥 레이어

        [Header("내려찍기 설정")]
        [SerializeField] private HitUnit    slamPrefab;      // 내려찍기 범위
        [SerializeField] private float      slamTime = 0.3f; // 내려찍은 뒤 시전이 끝날 때까지
        [SerializeField] private GameObject previewPrefab;   // 조준 중 착지 범위 (반투명 구)

        // 내부 설정
        private CharacterController   ownerController;
        private CharacterController3D ownerMovement;
        private GameObject preview;
        private Phase   phase;
        private float   phaseTimer;     // 지금 단계가 지난 시간
        private Vector3 flatVelocity;   // 앞으로 가는 속도
        private float   upVelocity;     // 위아래 속도
        private float   gravity;        // 이번 도약의 중력 (높이와 시간으로 계산)
        private bool    isBlocked;      // 막혔는지 (앞 이동만 멈춘다)

        #region UnityMethod

        protected override void Update()
        {
            base.Update(); // 쿨타임 / 공격 시점 처리
            if (phase == Phase.None) return;

            phaseTimer += WorldClock.Instance.DeltaTime;
            if (phase == Phase.Leap) UpdateLeap();
            else if (phaseTimer >= slamTime) EndSkill();
        }

        protected override void OnDisable()
        {
            if (phase != Phase.None) EndSkill();
            base.OnDisable();
        }

        private void OnDestroy()
        {
            if (preview != null) Destroy(preview);
        }

        #endregion

        #region 외부 설정

        #region 조준 중 착지 범위

        public override void UpdateAim()
        {
            if (previewPrefab == null || slamPrefab == null) return;

            if (preview == null) preview = Instantiate(previewPrefab);

            bool hasRay = MakeScreenCenterRay(out Ray ray);
            preview.transform.position = FindGroundPoint(hasRay, ray, Owner.transform.forward, maxRange, groundMask);
            preview.transform.localScale = Vector3.one * (ApplyRangeBonus(slamPrefab.HitRadius) * 2f);
            if (preview.activeSelf == false) preview.SetActive(true);
        }

        public override void EndAim()
        {
            if (preview != null) preview.SetActive(false);
        }

        #endregion

        #region 스킬 사용

        // 솟는 지형에 밀려남 = 벽에 부딪힘
        public override void OnBlocked()
        {
            if (phase != Phase.Leap) return;
            isBlocked = true;
            upVelocity = Mathf.Min(upVelocity, 0f); // 올라가던 중이면 바로 떨어진다
        }

        protected override void Use(Vector3 aimDirection)
        {
            if (ownerController == null) ownerController = Owner.GetComponent<CharacterController>();
            if (ownerMovement == null) ownerMovement = Owner.GetComponent<CharacterController3D>();

            bool hasRay = TryGetScreenCenterRay(out Ray ray);
            Vector3 target = FindGroundPoint(hasRay, ray, aimDirection, maxRange, groundMask);
            Vector3 offset = target - Owner.transform.position;
            float height = offset.y; // 목표가 나보다 얼마나 높은지
            offset.y = 0f;
            if (offset.sqrMagnitude > 0.01f) Owner.transform.rotation = Quaternion.LookRotation(offset);

            // leapTime 뒤 목표 높이에 정확히 도착하는 포물선
            flatVelocity = offset / leapTime;
            gravity = 8f * leapHeight / (leapTime * leapTime);
            upVelocity = (height + 4f * leapHeight) / leapTime;

            IsCasting = true;
            phase = Phase.Leap;
            phaseTimer = 0f;
            isBlocked = false;
            ownerMovement.SetUseGravity(false); // 위아래 이동은 여기서 직접 한다
        }

        #endregion

        #endregion

        #region 내부 설정

        private void UpdateLeap()
        {
            float delta = WorldClock.Instance.DeltaTime;
            if (delta <= 0f) return; // 일시정지

            // 1. 이번 프레임 이동량 (다 왔거나 막혔으면 아래로만)
            Vector3 flatStep = Vector3.zero;
            if (isBlocked == false && phaseTimer < leapTime) flatStep = flatVelocity * delta;

            float nextUpVelocity = Mathf.Max(upVelocity - gravity * delta, -maxFallSpeed);
            float upStep = (upVelocity + nextUpVelocity) * 0.5f * delta; // 평균 속도 (프레임이 달라도 같은 포물선)
            upVelocity = nextUpVelocity;

            // 2. 이동
            Vector3 before = Owner.transform.position;
            CollisionFlags hitFlags = ownerController.Move(flatStep + Vector3.up * upStep);
            bool isLanded = ownerController.isGrounded && upVelocity <= 0f;

            // 3. 발이 땅에 닿았으면 내려찍기
            if (isLanded)
            {
                StartSlam();
                return;
            }

            // 4. 벽 : 앞으로 거의 못 갔으면 막힌 것 / 천장 : 바로 떨어진다
            Vector3 moved = Owner.transform.position - before;
            moved.y = 0f;
            if (flatStep.magnitude > 0.01f && moved.magnitude < flatStep.magnitude * 0.5f) OnBlocked();
            if ((hitFlags & CollisionFlags.Above) != 0) upVelocity = Mathf.Min(upVelocity, 0f);

            // 5. 안전장치 : 땅을 못 찾으면 끝낸다
            if (phaseTimer >= maxLeapTime) EndSkill();
        }

        private void StartSlam()
        {
            phase = Phase.Slam;
            phaseTimer = 0f;
            ownerMovement.SetUseGravity(true);
            FireHit(slamPrefab, Owner.transform.position, Owner.transform.forward, GetDamage());
        }

        private void EndSkill()
        {
            if (phase == Phase.Leap && ownerMovement != null) ownerMovement.SetUseGravity(true);
            phase = Phase.None;
            IsCasting = false;
        }

        #endregion
    }
}
