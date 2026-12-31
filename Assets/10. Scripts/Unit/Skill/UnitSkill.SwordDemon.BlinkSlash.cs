using System.Collections.Generic;
using UnityEngine;

namespace PROJECT3D
{
    // 검귀 E : 순간이동 발도. 조준한 쪽으로 최대 10m를 한순간에 이동하고, 지나온 공간을 난도질한다
    //  - 조준 중 도착할 자리와 베일 범위를 미리 보여준다 (벽이 있으면 도착할 자리도 가까워진다)
    //  - 적은 보스까지 모두 통과한다. 벽 / 오를 수 없는 턱 / 이동 중 솟은 지형에서만 멈춘다
    //  - 땅에서 쓰면 바닥을 따라가고, 공중이나 위를 조준하면 그 방향으로 곧장 간다
    //  - 범위는 출발점과 실제 도착점의 가운데를 중심으로 한 구. 한 타마다 구 전체에 데미지 + 작은 넉백 + 상흔 1개
    //  - 타수 = 기본 + 투사체 1개당 1타 + 공속 25%당 1타. 타수가 늘어도 베는 시간은 같다
    //  - 진화(3차) : 벨 때마다 공간에 금이 그어지고, 다 베면 한 번에 찢어지며 크게 한 번 더 데미지를 준다
    //  - 이동이 끝나면 바로 움직일 수 있다. 베기는 벤 자리에서 따로 진행된다 (무적도 이동까지만)
    public class SwordDemonBlinkSlashSkill : UnitSkill
    {
        [Header("순간이동 설정")]
        [SerializeField] private float     maxDistance = 10f;  // 최대 거리
        [SerializeField] private float     blinkTime   = 0.1f; // 최대 거리를 가는 데 걸리는 시간
        [SerializeField] private LayerMask wallMask;           // 막는 레이어 (지형 / 장애물)

        [Header("베기 설정")]
        [SerializeField] private SummonHit hitPrefab;                  // 한 타 판정 (구)
        [SerializeField] private float     slashTime          = 0.4f;  // 첫 타부터 마지막 타까지
        [SerializeField] private int       hitCount           = 6;     // 기본 타수
        [SerializeField] private int       evolvedHitCount    = 9;     // 3차 진화 후
        [SerializeField] private float     attackSpeedPerHit  = 0.25f; // 공속이 이만큼 오를 때마다 1타 추가
        [SerializeField] private float     hitDamageRatio     = 0.35f; // 한 타 데미지 배율
        [SerializeField] private float     knockbackDistance  = 0.25f; // 한 타 넉백
        [SerializeField] private float     maxTotalKnockback  = 2.5f;  // 타수가 많아도 베기 넉백 합계는 여기까지

        [Header("3차 : 공간이 한 번에 찢어짐")]
        [SerializeField] private SummonHit explosionPrefab;              // 찢어질 때의 판정 (구)
        [SerializeField] private float     explosionDelay       = 0.16f; // 마지막 타부터 가장 크게 벌어질 때까지
        [SerializeField] private float     explosionDamageRatio = 1f;    // 데미지 배율
        [SerializeField] private float     evolvedSlashKnockback = 1f;   // 3차의 베기 넉백 합계 (찢어지기 전에 범위 밖으로 밀려나지 않게 작게)
        [SerializeField] private float     explosionKnockback   = 1.2f;  // 찢어질 때 넉백

        [Header("이펙트")]
        [SerializeField] private ParticleEffect slashEffect;        // 한 타마다 하나씩 긋는 검격 (잔검격도 같은 프리팹)
        [SerializeField] private ParticleEffect spaceBreakEffect;   // 3차 : 금이 그어지고 찢어지는 연출 전체 (검격까지 들어 있다)
        [SerializeField] private float          spaceBreakHeight = 0.6f; // 3차 연출을 구 중심보다 올리는 높이 (아래쪽이 화면에서 잘리지 않게)
        [SerializeField] private Vector3        slashLine = new Vector3(3.6f, 2.85f, 2f); // 검격 프리팹 안에서 선이 뻗은 방향과 길이 (메시와 같은 값)
        [SerializeField] private float          minSlashTilt  = 15f;   // 검격이 땅과 이루는 가장 작은 각도 (누운 선이 나오지 않게)
        [SerializeField] private float          maxSlashTilt  = 50f;
        [SerializeField] private float          slashSpread   = 0.25f; // 구 중심에서 비켜 지나는 정도 (반경의 비율)
        [SerializeField] private int            thinSlashCount = 2;    // 한 타마다 사이사이에 긋는 가는 잔검격 수
        [SerializeField] private float          thinSlashSize  = 0.45f; // 잔검격의 크기 (큰 검격의 비율)

        [Header("카메라")]
        [SerializeField, Range(0f, 1f)] private float cameraLag = 0.6f; // 이동한 거리 중 카메라가 뒤에 남는 비율 (난도질이 화면에 들어오게. 0 = 바로 따라감)
        [SerializeField] private float cameraLagTime = 0.8f;             // 카메라가 다 따라잡는 시간
        [SerializeField] private float evolvedCameraLagTime = 1.3f;      // 3차 (찢어지는 순간까지 화면에 다 들어오게 더 천천히)

        [Header("조준 표시")]
        [SerializeField] private ArtilleryRangeIndicator rangePreviewPrefab;    // 베일 범위
        [SerializeField] private ArtilleryRangeIndicator arrivalPreviewPrefab;  // 도착할 자리
        [SerializeField] private float                   arrivalRadius = 0.8f;

        private const float StepLength  = 0.5f;  // 길을 이만큼씩 나눠서 확인한다
        private const float StepUp      = 0.55f; // 한 걸음에 오를 수 있는 높이 (45도 경사까지)
        private const float StepDown    = 0.6f;  // 이보다 깊이 꺼지면 낭떠러지로 보고 높이를 유지한다
        private const float GroundSlope = 0.7f;  // 면의 위쪽 방향이 이보다 크면 바닥 (45도)
        private const float AimUpLimit  = 0.3f;  // 땅에서도 이보다 위를 조준하면 바닥을 따라가지 않고 날아간다

        private const float GoldenAngle = 137.5f; // 검격마다 돌리는 각도

        // 내부 설정 : 이동
        private CharacterController   ownerController;
        private CharacterController3D ownerMovement;
        private PlayerController      playerController;
        private List<Vector3> path        = new List<Vector3>(); // 이번 이동의 길 (몸 중심)
        private List<Vector3> previewPath = new List<Vector3>(); // 조준 표시용
        private int     pathIndex;     // 다음에 갈 점
        private bool    isBlinking;    // 이동 중인지
        private Vector3 startPosition; // 출발점

        // 내부 설정 : 베기 (이동이 끝난 뒤 플레이어와 따로 진행)
        private bool       isSlashing;
        private bool       isExploding;   // 이번 베기가 폭발까지 하는지 (3차)
        private float      slashTimer;
        private int        currentHit;    // 지금까지 벤 수
        private int        totalHit;      // 이번 타수
        private Vector3    zoneCenter;
        private float      zoneYaw;       // 이동한 방향 (검격은 이 방향을 기준으로 퍼진다)
        private ArtilleryRangeIndicator rangePreview;
        private ArtilleryRangeIndicator arrivalPreview;

        #region UnityMethod

        protected override void Awake()
        {
            base.Awake();
            ownerController = Owner.GetComponent<CharacterController>();
            ownerMovement = Owner.GetComponent<CharacterController3D>();
            playerController = Owner.GetComponent<PlayerController>();
        }

        protected override void Update()
        {
            base.Update(); // 쿨타임 / 공격 시점 처리
            if (isBlinking) UpdateBlink();
            if (isSlashing) UpdateSlash();
        }

        protected override void OnDisable()
        {
            if (isBlinking) EndBlink();
            isSlashing = false;
            base.OnDisable();
        }

        private void OnDestroy()
        {
            if (rangePreview != null) Destroy(rangePreview.gameObject);
            if (arrivalPreview != null) Destroy(arrivalPreview.gameObject);
        }

        #endregion

        #region 외부 설정

        #region 조준 중 표시

        public override void UpdateAim()
        {
            if (rangePreview == null) rangePreview = Instantiate(rangePreviewPrefab);
            if (arrivalPreview == null) arrivalPreview = Instantiate(arrivalPreviewPrefab);

            bool hasRay = MakeScreenCenterRay(out Ray ray);
            Vector3 direction = GetBlinkDirection(hasRay, ray, Owner.transform.forward);
            FindPath(direction, previewPath);

            Vector3 end = previewPath[previewPath.Count - 1];
            rangePreview.SetVisible(true);
            rangePreview.Show((previewPath[0] + end) * 0.5f, ApplyRangeBonus(hitPrefab.HitRadius), 1f);
            arrivalPreview.SetVisible(true);
            arrivalPreview.Show(end, arrivalRadius, 1f);
        }

        public override void EndAim()
        {
            if (rangePreview != null) rangePreview.SetVisible(false);
            if (arrivalPreview != null) arrivalPreview.SetVisible(false);
        }

        #endregion

        #region 스킬 사용

        // 솟는 지형에 밀려남 = 벽에 부딪힘
        public override void OnBlocked()
        {
            if (isBlinking) Arrive();
        }

        protected override void Use(Vector3 aimDirection)
        {
            bool hasRay = TryGetScreenCenterRay(out Ray ray);
            Vector3 blinkDirection = GetBlinkDirection(hasRay, ray, aimDirection);
            Vector3 lookDirection = new Vector3(blinkDirection.x, 0f, blinkDirection.z);
            if (lookDirection.sqrMagnitude > 0.01f) Owner.transform.rotation = Quaternion.LookRotation(lookDirection);

            FindPath(blinkDirection, path);
            startPosition = path[0];
            pathIndex = 1;
            isBlinking = true;
            IsCasting = true;
            ownerMovement.SetUseGravity(false); // 이동하는 동안에는 중력 X
        }

        #endregion

        #endregion

        #region 내부 설정

        #region 길 찾기

        // 몸에서 화면 중앙이 가리키는 쪽 (어깨 시점이라 카메라와 몸의 위치가 다르다 → 최대 거리의 점을 향한다)
        private Vector3 GetBlinkDirection(bool hasRay, Ray ray, Vector3 aimDirection)
        {
            Vector3 direction = aimDirection;
            if (hasRay)
            {
                float bodyDistance = Vector3.Dot(Owner.transform.position - ray.origin, ray.direction); // 카메라에서 몸까지
                direction = ray.GetPoint(bodyDistance + maxDistance) - Owner.transform.position;
            }

            // 땅에서 앞이나 아래를 조준하면 바닥을 따라간다
            direction.Normalize();
            if (ownerMovement.IsGrounded && direction.y < AimUpLimit) direction.y = 0f;
            return direction.sqrMagnitude > 0.01f ? direction.normalized : Owner.transform.forward;
        }

        // 지금 자리에서 direction으로 갈 수 있는 길을 짧은 걸음으로 나눠서 찾는다
        private void FindPath(Vector3 direction, List<Vector3> result)
        {
            Vector3 position = Owner.transform.position;
            bool isOnGround = ownerMovement.IsGrounded && direction.y < AimUpLimit;
            result.Clear();
            result.Add(position);

            for (float moved = 0f; moved < maxDistance; moved += StepLength)
            {
                bool isBlocked = isOnGround ? StepOnGround(ref position, direction) : StepInAir(ref position, ref direction, ref isOnGround);
                if (MapGrid.Instance.Grid.GetTileOrNull(position) == null) return; // 맵 밖
                result.Add(position);
                if (isBlocked) return;
            }
        }

        // 바닥을 따라 한 걸음 : 살짝 들어서 앞으로 → 바닥까지 내린다. 막혔으면 true
        private bool StepOnGround(ref Vector3 position, Vector3 direction)
        {
            Vector3 lifted = position + Vector3.up * StepUp;
            bool isBlocked = CastBody(lifted, direction, StepLength, 1f, out RaycastHit wall);
            Vector3 next = lifted + direction * (isBlocked ? wall.distance : StepLength);

            if (CastBody(next, Vector3.down, StepUp + StepDown, 0.9f, out RaycastHit ground)) next.y -= ground.distance;
            else next.y = position.y; // 낭떠러지 : 그대로 건너간다
            position = next;
            return isBlocked;
        }

        // 공중에서 한 걸음 : 곧장 간다. 바닥에 닿으면 그때부터 바닥을 따라간다. 막혔으면 true
        private bool StepInAir(ref Vector3 position, ref Vector3 direction, ref bool isOnGround)
        {
            if (CastBody(position, direction, StepLength, 0.9f, out RaycastHit hit) == false)
            {
                position += direction * StepLength;
                return false;
            }

            position += direction * hit.distance;
            Vector3 flat = new Vector3(direction.x, 0f, direction.z);
            if (hit.normal.y < GroundSlope || flat.sqrMagnitude < 0.01f) return true; // 벽이거나 바로 아래로 쓴 경우

            isOnGround = true;
            direction = flat.normalized;
            return false;
        }

        // 플레이어 몸 모양의 캡슐을 쏜다. sizeRate를 1보다 작게 하면 이미 닿아 있는 바닥 · 벽에 안 걸린다
        private bool CastBody(Vector3 position, Vector3 direction, float distance, float sizeRate, out RaycastHit hit)
        {
            float radius = ownerController.radius * sizeRate;
            Vector3 toEnd = Vector3.up * (ownerController.height * 0.5f - ownerController.radius);
            return Physics.CapsuleCast(position + toEnd, position - toEnd, radius, direction, out hit, distance, wallMask, QueryTriggerInteraction.Ignore);
        }

        #endregion

        #region 이동

        // 찾아 둔 길을 따라간다. CharacterController로 움직여서 그사이 솟은 지형에는 막힌다
        private void UpdateBlink()
        {
            float remain = maxDistance / blinkTime * WorldClock.Instance.DeltaTime; // 이번 프레임에 갈 거리
            while (remain > 0f && pathIndex < path.Count)
            {
                Vector3 toPoint = path[pathIndex] - Owner.transform.position;
                float step = Mathf.Min(remain, toPoint.magnitude);
                Vector3 target = Owner.transform.position + toPoint.normalized * step;
                if (MoveTo(target) == false) // 길을 찾은 뒤에 지형이 솟았다
                {
                    Arrive();
                    return;
                }

                remain -= Mathf.Max(step, 0.01f);
                if (step >= toPoint.magnitude - 0.001f) pathIndex++;
            }

            if (pathIndex >= path.Count) Arrive();
        }

        // 한 걸음 옮긴다. 낮은 턱에 걸리면 길을 찾을 때처럼 살짝 들어서 넘는다. 그래도 못 가면 false
        private bool MoveTo(Vector3 target)
        {
            ownerController.Move(target - Owner.transform.position);
            if (IsNear(target)) return true;

            ownerController.Move(Vector3.up * StepUp);
            Vector3 offset = target - Owner.transform.position;
            ownerController.Move(new Vector3(offset.x, 0f, offset.z));
            ownerController.Move(Vector3.up * Mathf.Min(0f, target.y - Owner.transform.position.y));
            return IsNear(target);
        }

        private bool IsNear(Vector3 target)
        {
            Vector3 offset = target - Owner.transform.position;
            offset.y = 0f; // 비탈에서는 높이가 조금 다를 수 있다
            return offset.magnitude < StepLength * 0.5f;
        }

        private void Arrive()
        {
            EndBlink();
            Vector3 endPosition = Owner.transform.position;
            if (CameraController.Main != null) CameraController.Main.FollowLate((startPosition - endPosition) * cameraLag, IsEvolved ? evolvedCameraLagTime : cameraLagTime);
            StartSlash(startPosition, endPosition);
        }

        private void EndBlink()
        {
            isBlinking = false;
            IsCasting = false;
            ownerMovement.SetUseGravity(true);
        }

        #endregion

        #region 베기

        // 출발점과 도착점의 한가운데를 난도질한다
        private void StartSlash(Vector3 start, Vector3 end)
        {
            zoneCenter = (start + end) * 0.5f;
            isSlashing = true;
            isExploding = IsEvolved;
            slashTimer = 0f;
            currentHit = 0;
            totalHit = GetHitCount();
            zoneYaw = Owner.transform.eulerAngles.y; // 이동을 시작할 때 이동 방향으로 돌려 놓았다
            if (isExploding) PlaySpaceBreak();
        }

        private int GetHitCount()
        {
            int count = IsEvolved ? evolvedHitCount : hitCount;
            int speedBonus = Mathf.FloorToInt((GetAttackSpeedRate() - 1f) / attackSpeedPerHit + 0.001f);
            return count + GetProjectileCount() + Mathf.Max(0, speedBonus);
        }

        private void UpdateSlash()
        {
            slashTimer += WorldClock.Instance.DeltaTime;

            // 프레임이 느려도 타수가 줄지 않게, 시간이 지난 타는 모두 벤다
            float gap = slashTime / Mathf.Max(1, totalHit - 1);
            while (currentHit < totalHit && slashTimer >= gap * currentHit)
            {
                float distance = Mathf.Min(knockbackDistance, (isExploding ? evolvedSlashKnockback : maxTotalKnockback) / totalHit);
                FireZone(hitPrefab, hitDamageRatio, distance, gap * 0.9f); // 다음 타 전에 다 밀려야 거리가 쌓인다
                if (isExploding == false) PlaySlashEffect();
                currentHit++;
            }

            if (currentHit < totalHit) return;

            // 3차 : 다 벤 뒤 한 번에 찢어진다
            if (isExploding)
            {
                if (slashTimer < slashTime + explosionDelay) return;
                FireZone(explosionPrefab, explosionDamageRatio, explosionKnockback, 0.15f);
            }
            isSlashing = false;
        }

        // 한 타 : 구 전체에 데미지 + 작은 넉백 + 상흔 1개 (벨 때 / 찢어질 때 공통)
        private void FireZone(SummonHit prefab, float damageRatio, float knockback, float knockbackTime)
        {
            HitUnit hit = FireHit(prefab, zoneCenter, Vector3.forward, Mathf.RoundToInt(GetDamage() * damageRatio));
            if (hit == null) return;

            if (hit.TryGetComponent(out ScarOnHit scar)) scar.Set(playerController.Passive as SwordDemonPassive);
            if (hit.TryGetComponent(out KnockbackOnHit knockbackOnHit)) knockbackOnHit.Set(knockback, knockbackTime, 0f);
        }

        // 구를 가로지르는 큰 검격 하나 + 사이를 채우는 가는 잔검격
        //  - 첫 획 : 달려온 방향 그대로 길게 / 마지막 획 : 그 방향을 가로지르며 길게
        //  - 나머지 : 달려온 방향에서 황금각(137.5도)씩 돌린다 → 몇 개를 긋든 사방으로 고르게 퍼진다
        private void PlaySlashEffect()
        {
            float radius = ApplyRangeBonus(hitPrefab.HitRadius);
            bool isFirst = currentHit == 0;
            bool isLast = currentHit == totalHit - 1;

            float yaw = zoneYaw + currentHit * GoldenAngle;
            if (isLast) yaw = zoneYaw + 90f;

            float tilt = Random.Range(minSlashTilt, maxSlashTilt);
            if (isFirst) tilt = minSlashTilt;
            if (isLast) tilt = (minSlashTilt + maxSlashTilt) * 0.5f;

            bool isLong = isFirst || isLast; // 처음과 마지막은 중심을 정확히 지나는 가장 긴 획
            float size = isLong ? 1f : Random.Range(0.7f, 0.9f);
            Vector3 offset = isLong ? Vector3.zero : Random.insideUnitSphere * (radius * slashSpread);
            PlaySlash(offset, yaw, tilt, radius, size);

            for (int i = 0; i < thinSlashCount; i++)
            {
                offset = Random.insideUnitSphere * (radius * 0.7f);
                PlaySlash(offset, Random.Range(0f, 360f), Random.Range(minSlashTilt, maxSlashTilt), radius, thinSlashSize * Random.Range(0.7f, 1f));
            }
        }

        // offset = 구 중심에서 떨어진 거리, yaw / tilt = 선의 방향, size = 구의 지름에 대한 길이
        private void PlaySlash(Vector3 offset, float yaw, float tilt, float radius, float size)
        {
            offset.y = Mathf.Abs(offset.y); // 땅에 묻히지 않게 위쪽으로만
            Vector3 direction = Quaternion.Euler(-tilt, yaw, 0f) * Vector3.forward;
            ParticleEffect effect = ObjectPoolManager.Instance.GetObjectOrNull(slashEffect.gameObject) as ParticleEffect;
            if (effect == null) return;

            effect.transform.SetPositionAndRotation(zoneCenter + offset, Quaternion.FromToRotation(slashLine, direction));
            effect.transform.localScale = Vector3.one * (radius * 2f / slashLine.magnitude * size);
            effect.gameObject.SetActive(true);
        }

        // 3차 연출 전체를 구 가운데에 한 번 켠다
        private void PlaySpaceBreak()
        {
            ParticleEffect effect = ObjectPoolManager.Instance.GetObjectOrNull(spaceBreakEffect.gameObject) as ParticleEffect;
            if (effect == null) return;

            effect.transform.position = zoneCenter + Vector3.up * (spaceBreakHeight * RangeRate);
            effect.transform.localScale = Vector3.one * RangeRate;
            effect.GetComponent<SwordDemonSpaceBreak>().Set(slashTime, slashTime + explosionDelay); // 가장 크게 벌어지는 순간 = 데미지가 들어가는 순간
            effect.gameObject.SetActive(true);
        }

        #endregion

        #endregion
    }
}
