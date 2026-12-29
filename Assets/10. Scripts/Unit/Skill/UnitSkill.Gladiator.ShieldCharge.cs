using System.Collections.Generic;
using UnityEngine;

namespace PROJECT3D
{
    // 검투사 E : 방패 벽을 앞세우고 돌진해서 닿은 적을 앞에 붙인 채 밀고 간다
    //  - 쓰는 순간 맞았는지와 상관없이 보호막을 얻는다
    //  - 진화(3차) : 끝에서 방패로 앞을 쳐서 적을 날리고 방어력을 깎는다 (2차는 그냥 놓아준다)
    //  - 지형에 막히면 : 밀던 적이 낄 자리를 남기고 멈춘다. 벽에 박힌 적은 벽꿍 피해
    //  - 보스 / 중간보스에 막히면 : 같은 방법으로 멈추지만 벽꿍은 없다
    //  - 공중에서 가파르게 내려꽂으면 : 착지한 자리에서 사방으로 밀어낸다
    //  - 시전 중 무적은 부모(UnitSkill)의 IsCasting이 처리
    public class GladiatorShieldChargeSkill : UnitSkill
    {
        private enum Phase { None, Charge, Finish }

        [Header("돌진 설정")]
        [SerializeField] private float chargeDistance = 8f;    // 최대 돌진 거리
        [SerializeField] private float chargeSpeed    = 20f;   // 돌진 속도 (초당 거리)
        [SerializeField] private float minChargeTime  = 0.15f; // 바로 막혀도 돌진 모션이 나오는 최소 시간
        [SerializeField] private float finishTime     = 0.3f;  // 멈춘 뒤 시전이 끝날 때까지
        [SerializeField] private float airUpAngle     = 20f;   // 땅에서 이 각도보다 위를 보고 쓰면 공중으로 돌진
        [SerializeField] private float landSlamAngle  = 35f;   // 공중에서 이 각도보다 가파르게 내려오면 착지 충격
        [SerializeField] private LayerMask wallMask;           // 지형 / 장애물

        [Header("방패 벽 설정")]
        [SerializeField] private float     wallWidth  = 5f;    // 벽 폭 (범위 증가 적용)
        [SerializeField] private float     wallOffset = 1.2f;  // 몸 중심에서 벽까지
        [SerializeField] private float     wallHalfHeight = 1.5f;
        [SerializeField] private float     blockSpace = 0.2f;  // 막힐 때 가장 큰 적의 지름에 더 남기는 공간
        [SerializeField] [Range(0f, 1f)] private float heavyResist = 0.5f; // 밀림 저항이 이 이상이면 안 밀리는 적 (벽 취급)
        [SerializeField] private Transform wallVisualPrefab;   // 벽 모양 (폭 1m 기준)

        [Header("보호막 설정")]
        [SerializeField] private int   shieldAmount       = 40;
        [SerializeField] private float shieldDefenseRatio = 1f; // 방어력 계수
        [SerializeField] private float shieldTime         = 4f;

        [Header("벽꿍 설정")]
        [SerializeField] private float          slamDamageRatio  = 0.5f; // 공격력 계수
        [SerializeField] private float          slamDefenseRatio = 1f;   // 방어력 계수
        [SerializeField] private ParticleEffect slamEffect;

        [Header("착지 충격 (2차 : 피해 없이 밀기만)")]
        [SerializeField] private HitUnit landPushPrefab;

        [Header("3차 : 끝 강타")]
        [SerializeField] private HitUnit bashPrefab;     // 방패 앞 직육면체 (날리기는 프리팹의 KnockbackOnHit)
        [SerializeField] private float   bashHalfDepth = 2f; // 위 프리팹의 앞뒤 절반 두께
        [SerializeField] private HitUnit landBashPrefab; // 내려꽂았을 때의 원형 범위
        [SerializeField] private float   bashDamageRatio = 1.5f; // 돌진 데미지의 배율
        [SerializeField] private float   armorDown       = 20f;  // 방어력 감소
        [SerializeField] private float   armorDownTime   = 4f;

        private const float HoldTime          = 0.3f; // 붙잡기를 매 프레임 이 시간으로 다시 건다 (스킬이 사라지면 저절로 풀리게)
        private const float MaxStep           = 0.25f; // 한 번에 움직이는 최대 거리
        private const float PullSpeed         = 20f;  // 몸 가까이 있던 적을 벽 앞까지 옮기는 속도
        private const float GroundCheckHeight = 3f;   // 몸 중심에서 아래로 바닥을 찾는 거리
        private const float StepDownHeight    = 1f;   // 돌진 중 이 높이까지는 발을 바닥에 붙인다

        // 내부 설정
        private CharacterController   ownerController;
        private CharacterController3D ownerMovement;
        private Phase     phase;
        private float     phaseTimer;      // 지금 단계가 지난 시간
        private float     remainDistance;  // 남은 돌진 거리
        private Vector3   chargeDirection; // 조준한 방향
        private Vector3   forward;         // 위 방향의 수평 성분
        private bool      isOnGround;      // 바닥을 따라 달리는 중 (꺼지면 조준한 방향으로 곧장)
        private bool      isSteep;         // 가파르게 내려꽂는 중 (적을 밀지 않는다)
        private bool      isLandSlam;      // 내려꽂아 착지했는지
        private bool      isBlocked;       // 막혔는지 (이동만 멈춘다)
        private bool      CanMove => isBlocked == false && isLandSlam == false && remainDistance > 0f;
        private WallSlam  wallSlam;        // 이번 시전의 벽꿍
        private Transform wallVisual;
        private List<Enemy>    heldEnemies = new List<Enemy>();       // 벽에 붙여 미는 적
        private HashSet<Enemy> hitEnemies  = new HashSet<Enemy>();    // 이번 돌진에 이미 맞은 적
        private List<Enemy>    enemyBuffer = new List<Enemy>();       // 판정 결과 (재사용)

        #region UnityMethod

        protected override void Update()
        {
            base.Update(); // 쿨타임 / 공격 시점 처리
            if (phase == Phase.None) return;

            float deltaTime = WorldClock.Instance.DeltaTime;
            if (deltaTime <= 0f) return; // 일시정지

            phaseTimer += deltaTime;
            if (phase == Phase.Charge) UpdateCharge(deltaTime);
            else if (phaseTimer >= finishTime) EndSkill();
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
            if (phase == Phase.Charge) isBlocked = true;
        }

        protected override void Use(Vector3 aimDirection)
        {
            if (ownerController == null) ownerController = Owner.GetComponent<CharacterController>();
            if (ownerMovement == null) ownerMovement = Owner.GetComponent<CharacterController3D>();

            // 1. 보호막 : 맞았는지와 상관없이 바로
            if (Owner is Player player)
                player.Shield.Add(name, shieldAmount + Mathf.RoundToInt(OwnerStat.Defense * shieldDefenseRatio), shieldTime);

            // 2. 방향
            chargeDirection = GetScreenCenterDirection(Owner.HitCenter, aimDirection).normalized;
            forward = new Vector3(chargeDirection.x, 0f, chargeDirection.z);
            if (forward.sqrMagnitude < 0.01f) forward = Owner.transform.forward; // 발밑 / 하늘을 똑바로 볼 때
            forward.Normalize();
            Owner.transform.rotation = Quaternion.LookRotation(forward);

            float angle = Mathf.Asin(Mathf.Clamp(chargeDirection.y, -1f, 1f)) * Mathf.Rad2Deg; // 위 +, 아래 -
            isOnGround = ownerMovement.IsGrounded && angle <= airUpAngle;
            isSteep = isOnGround == false && angle <= -landSlamAngle;

            // 3. 이번 시전 준비
            wallSlam = new WallSlam(Owner, slamEffect);
            UpdateSlamDamage();
            heldEnemies.Clear();
            hitEnemies.Clear();
            remainDistance = chargeDistance;
            isBlocked = false;
            isLandSlam = false;
            phaseTimer = 0f;
            phase = Phase.Charge;
            IsCasting = true;
            ownerMovement.SetUseGravity(false); // 돌진 중에는 중력 X
            ShowWall(true);
        }

        #endregion

        #region 내부 설정

        #region 돌진

        private void UpdateCharge(float deltaTime)
        {
            RemoveLostEnemies();
            UpdateSlamDamage();
            if (wallSlam.IsTerrainRisen) isBlocked = true; // 밀던 적 자리에서 지형이 솟았다

            // 프레임이 낮아도 벽 앞에서 같은 자리에 멈추게 짧게 나눠 움직인다
            float frameDistance = Mathf.Min(chargeSpeed * deltaTime, remainDistance);
            int stepCount = Mathf.Max(1, Mathf.CeilToInt(frameDistance / MaxStep));
            for (int i = 0; i < stepCount; i++)
            {
                float step = CanMove ? frameDistance / stepCount : 0f;
                if (step > 0f) Advance(step);
                CarryEnemies(step + PullSpeed * deltaTime / stepCount);
            }
            UpdateWall();

            bool isArrived = isBlocked || isLandSlam || remainDistance <= 0f;
            if (isArrived && phaseTimer >= minChargeTime) FinishCharge();
        }

        // 한 걸음 : 앞의 적을 붙이고, 막히지 않았으면 움직인다
        private void Advance(float step)
        {
            CatchEnemies(step);

            float distance = wallOffset + GetNeededSpace() + step;
            if (HitHeavyEnemy(distance)) isBlocked = true; // 보스 / 중간보스 앞 (벽꿍 없음)
            else if (IsWallAhead(distance))
            {
                isBlocked = true;
                SlamHeldEnemies(distance);
            }
            else MoveOwner(step);
        }

        // 벽꿍 피해는 지금 능력치로 (보호막으로 오른 방어력까지)
        private void UpdateSlamDamage()
        {
            wallSlam.Damage = Mathf.RoundToInt(OwnerStat.Damage * slamDamageRatio + OwnerStat.Defense * slamDefenseRatio);
        }

        private void MoveOwner(float step)
        {
            Vector3 direction = chargeDirection;
            float down = 0f; // 바닥에 붙이려고 내리는 양
            if (isOnGround)
            {
                bool hasGround = FindGround(out RaycastHit ground);
                Vector3 normal = hasGround ? ground.normal : Vector3.up;
                ownerMovement.SetGroundNormal(normal);
                direction = Vector3.ProjectOnPlane(forward, normal).normalized;

                float gap = hasGround ? ownerController.bounds.min.y - ground.point.y : 0f; // 발에서 바닥까지
                if (gap > 0f && gap < StepDownHeight) down = Mathf.Min(gap + 0.05f, step + 0.05f);
            }

            Vector3 before = Owner.transform.position;
            CollisionFlags flags = ownerController.Move(direction * step + Vector3.down * down);
            remainDistance -= step;

            // 거의 못 움직였으면 막힌 것
            float moved = Vector3.Dot(Owner.transform.position - before, direction);
            bool isLanded = isOnGround == false && (flags & CollisionFlags.Below) != 0;
            if (isLanded)
            {
                isLandSlam = isSteep; // 가파르면 여기서 끝, 완만하면 바닥을 따라 계속
                isOnGround = true;
            }
            else if (moved < step * 0.5f)
            {
                isBlocked = true;
                SlamHeldEnemies(wallOffset + GetNeededSpace());
            }
        }

        // 발밑 바닥 (벽처럼 가파른 면은 제외)
        private bool FindGround(out RaycastHit hit)
        {
            return Physics.Raycast(Owner.HitCenter, Vector3.down, out hit, GroundCheckHeight, wallMask, QueryTriggerInteraction.Ignore)
                && hit.normal.y > 0.5f;
        }

        // 앞이 distance 안에서 지형에 막혔는지
        private bool IsWallAhead(float distance)
        {
            // 1. 방패가 닿는 벽
            Vector3 direction = isOnGround ? TiltToBody(forward) : chargeDirection;
            if (isSteep == false
                && Physics.Raycast(Owner.HitCenter, direction, out RaycastHit hit, distance, wallMask, QueryTriggerInteraction.Ignore)
                && hit.normal.y < 0.5f) return true;

            // 2. 밀고 있는 적이 못 가는 칸 (적은 콜라이더가 없어서 격자로 막힌다)
            if (heldEnemies.Count == 0) return false;

            MapGrid map = MapGrid.Instance;
            Tile from = map.Grid.GetTileOrNull(Owner.transform.position);
            if (from == null || from.IsWalkable == false) return false; // 내가 격자 밖에 서 있으면 적마다 따로 확인한다 (CarryEnemies)

            float piece = map.Grid.CellSize * 0.4f;
            for (float checkedDistance = piece; checkedDistance <= distance; checkedDistance += piece)
            {
                Tile to = map.Grid.GetTileOrNull(Owner.transform.position + forward * checkedDistance);
                if (to == null) return true;
                if (to.Coord == from.Coord) continue;
                if (map.CanPush(from, to) == false) return true;
                from = to;
            }
            return false;
        }

        #endregion

        #region 적 밀기

        // 방패 벽 뒤 ~ 앞 length까지의 상자에 닿은 적을 enemyBuffer에 찾는다
        private void FindEnemiesInFront(float length)
        {
            float halfDepth = length * 0.5f;
            Quaternion rotation = Quaternion.LookRotation(forward);
            EnemyRegistry.FindHitTargets(Owner.HitCenter + forward * halfDepth, GetHalfWidth(), HitShape.Cube, wallHalfHeight, rotation, halfDepth, ref enemyBuffer);

            // 상자 판정은 몸을 네모로 봐서 큰 적은 조금 일찍 닿는다 → 실제 몸 표면이 닿은 적만 남긴다
            for (int i = enemyBuffer.Count - 1; i >= 0; i--)
            {
                if (GetSurfaceDistance(enemyBuffer[i]) > length) enemyBuffer.RemoveAt(i);
            }
        }

        // 내 몸 중심에서 적의 몸 표면(가장 가까운 피격 부위)까지의 앞쪽 거리
        private float GetSurfaceDistance(Enemy enemy)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < enemy.HurtVolumeCount; i++)
            {
                if (enemy.TryGetHurtVolume(i, out Vector3 center, out Quaternion rotation, out float radius, out float halfHeight) == false) continue;

                float lying = Mathf.Abs(Vector3.Dot(rotation * Vector3.up, forward)) * halfHeight; // 누운 원통은 길이만큼 더 가깝다
                nearest = Mathf.Min(nearest, Vector3.Dot(center - Owner.HitCenter, forward) - radius - lying);
            }
            return nearest;
        }

        // 벽에 닿은 적 : 피해 1회 + 밀 수 있으면 붙인다
        private void CatchEnemies(float step)
        {
            FindEnemiesInFront(wallOffset + step);
            for (int i = 0; i < enemyBuffer.Count; i++)
            {
                Enemy enemy = enemyBuffer[i];
                HitOnce(enemy);
                if (enemy.Stat.IsDead || isSteep || IsHeavy(enemy) || heldEnemies.Contains(enemy)) continue;

                Tile tile = MapGrid.Instance.Grid.GetTileOrNull(enemy.transform.position);
                if (tile == null || tile.IsWalkable == false) continue; // 지형에 낀 적은 밀지 않는다

                heldEnemies.Add(enemy);
                enemy.Push.Hold(HoldTime);
                enemy.SetWallSlam(wallSlam);
            }
        }

        // 안 밀리는 적이 앞 distance 안에 있으면 피해를 주고 true
        private bool HitHeavyEnemy(float distance)
        {
            bool isFound = false;
            FindEnemiesInFront(distance);
            for (int i = 0; i < enemyBuffer.Count; i++)
            {
                Enemy enemy = enemyBuffer[i];
                if (IsHeavy(enemy) == false) continue;
                if (Vector3.Dot(enemy.HitCenter - Owner.HitCenter, forward) < 0.5f) continue; // 옆이나 뒤에 있으면 막지 않는다

                HitOnce(enemy);
                isFound = true;
            }
            return isFound;
        }

        // 붙인 적을 벽 앞으로 옮긴다. 혼자 지형에 걸린 적은 벽꿍을 주고 놓는다 (돌진은 계속)
        private void CarryEnemies(float maxMove)
        {
            for (int i = heldEnemies.Count - 1; i >= 0; i--)
            {
                Enemy enemy = heldEnemies[i];
                enemy.Push.Hold(HoldTime);

                float gap = wallOffset + enemy.HurtRadius - GetForwardDistance(enemy);
                if (gap <= 0f) continue;
                if (enemy.Controller.TryCarry(forward * Mathf.Min(gap, maxMove))) continue;

                wallSlam.Hit(enemy);
                Release(enemy);
                heldEnemies.RemoveAt(i);
            }
        }

        // 벽에 막혔다 : 남은 틈만큼 끝까지 밀어 보고, 정말로 지형에 박힌 적만 벽꿍
        private void SlamHeldEnemies(float wallDistance)
        {
            for (int i = 0; i < heldEnemies.Count; i++)
            {
                Enemy enemy = heldEnemies[i];
                float gap = wallDistance - GetForwardDistance(enemy);
                if (gap <= 0f || enemy.Controller.TryCarry(forward * gap) == false) wallSlam.Hit(enemy);
            }
        }

        // 죽었거나, 솟는 지형에 밀려나 더는 붙어 있지 않은 적을 뺀다
        private void RemoveLostEnemies()
        {
            for (int i = heldEnemies.Count - 1; i >= 0; i--)
            {
                if (heldEnemies[i].Stat.IsDead || heldEnemies[i].Push.IsHeld == false) heldEnemies.RemoveAt(i);
            }
        }

        private void ReleaseAll()
        {
            RemoveLostEnemies();
            for (int i = 0; i < heldEnemies.Count; i++) Release(heldEnemies[i]);
            heldEnemies.Clear();
        }

        private void Release(Enemy enemy)
        {
            if (enemy.Stat.IsDead) return;
            enemy.Push.Stop();
            enemy.SetWallSlam(null);
        }

        private void HitOnce(Enemy enemy)
        {
            if (hitEnemies.Add(enemy)) DealDamage(enemy, GetDamage());
        }

        private bool IsHeavy(Enemy enemy)
        {
            return enemy.Resist >= heavyResist || (enemy.Controller != null && enemy.Controller.IsUnstoppable);
        }

        // 막힐 때 남길 공간 : 밀고 있는 가장 큰 적의 지름 + 여유 (미는 적이 없으면 0)
        private float GetNeededSpace()
        {
            float maxRadius = 0f;
            for (int i = 0; i < heldEnemies.Count; i++)
            {
                if (heldEnemies[i].Stat.IsDead == false) maxRadius = Mathf.Max(maxRadius, heldEnemies[i].HurtRadius);
            }
            return maxRadius > 0f ? maxRadius * 2f + blockSpace : 0f;
        }

        private float GetForwardDistance(Enemy enemy)
        {
            return Vector3.Dot(enemy.transform.position - Owner.transform.position, forward);
        }

        private float GetHalfWidth()
        {
            return ApplyRangeBonus(wallWidth) * 0.5f;
        }

        #endregion

        #region 끝

        private void FinishCharge()
        {
            phase = Phase.Finish;
            phaseTimer = 0f;
            ownerMovement.SetUseGravity(true);
            ShowWall(false);
            ReleaseAll();

            int damage = Mathf.RoundToInt(GetDamage() * bashDamageRatio);
            HitUnit hit = null;
            if (isLandSlam && IsEvolved) hit = FireTiltedHit(landBashPrefab, forward, 0f, damage);
            else if (isLandSlam) hit = FireTiltedHit(landPushPrefab, forward, 0f, 0);
            else if (IsEvolved) hit = FireTiltedHit(bashPrefab, forward, wallOffset + ApplyRangeBonus(bashHalfDepth), damage);
            if (hit == null) return;

            if (hit.TryGetComponent(out KnockbackOnHit knockback)) knockback.SetOrigin(Owner.transform.position); // 내 몸에서 바깥으로 퍼지게
            if (hit.TryGetComponent(out ArmorBreakOnHit armorBreak)) armorBreak.Set(armorDown, 0f, armorDownTime);
            if (hit.TryGetComponent(out WallSlamOnHit slam)) slam.Set(wallSlam);
        }

        private void EndSkill()
        {
            if (phase == Phase.Charge && ownerMovement != null) ownerMovement.SetUseGravity(true); // 돌진 중에 꺼진 경우
            ReleaseAll();
            ShowWall(false);
            phase = Phase.None;
            IsCasting = false;
        }

        #endregion

        #region 방패 벽 모양

        private void ShowWall(bool isOn)
        {
            if (wallVisualPrefab == null) return;
            if (wallVisual == null)
            {
                if (isOn == false) return;
                wallVisual = Instantiate(wallVisualPrefab, transform);
            }
            wallVisual.gameObject.SetActive(isOn);
            if (isOn) UpdateWall();
        }

        private void UpdateWall()
        {
            if (wallVisual == null) return;

            Vector3 direction = isOnGround ? TiltToBody(forward) : forward;
            Vector3 up = isOnGround ? GetBodyUp() : Vector3.up;
            wallVisual.SetPositionAndRotation(Owner.HitCenter + direction * wallOffset, Quaternion.LookRotation(direction, up));
            wallVisual.localScale = new Vector3(GetHalfWidth() * 2f, 1f, 1f);
        }

        #endregion

        #endregion
    }
}
