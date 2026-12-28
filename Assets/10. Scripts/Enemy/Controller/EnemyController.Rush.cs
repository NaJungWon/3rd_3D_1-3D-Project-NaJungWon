using UnityEngine;

// ===== 새로 추가 : 파일 전체 (돌진 중간보스) =====
namespace PROJECT3D
{
    // 돌진 몹 : 플레이어 한 명을 계속 쫓아가며 점점 빨라지고, 부딪치면 피해 + 밀어내기
    //  0. 타겟 : 생성될 때 살아 있는 플레이어 중 무작위 한 명. 끝까지 바뀌지 않는다 (죽거나 나갔을 때만 다시 고른다)
    //  1. 추격 : 흐름장 방향으로. 표의 Speed에서 시작해 speedUpTime 동안 maxSpeed까지 빨라진다
    //  2. 회전 : 빠를수록 천천히 꺾는다 → 옆으로 피하면 지나친다. 지나치면 속도를 줄이며 돌아선다
    //  3. 충돌 : 피해 + 밀어내기 후 restTime 동안 멈춘다 (공격할 기회). 속도는 처음으로
    //  4. 벽 : 달리다 부딪치면 (생성 지형이면 부수고. 대쉬와 같다) wallRestTime 동안 멈췄다가 다시 타겟에게. 속도는 처음으로
    //  5. 장애물 소환 : 내 자리나 달리는 앞 crashDistance 안에 소환되면 밀려나지 않고 부딪친 것으로 본다 → 가속을 끊는 방법
    //  ※ 멈춰서 준비한 뒤 직선으로 달리는 몹은 Dash (대쉬)
    //  ※ 충돌 피해를 여기서 주므로 프리팹의 contactDamageRate는 0으로 둔다
    public class Rush : EnemyControllerBase, IObstacleCrasher
    {
        [Header("돌진 설정")]
        [SerializeField] private float maxSpeed      = 10f;  // 최고 속도 (시작 속도 = 표의 Speed)
        [SerializeField] private float speedUpTime   = 7f;   // 최고 속도까지 걸리는 시간(초)
        [SerializeField] private float slowTurnAngle = 180f; // 느릴 때 1초에 꺾는 각도
        [SerializeField] private float fastTurnAngle = 60f;  // 최고 속도일 때 1초에 꺾는 각도
        [SerializeField] private float missAngle     = 70f;  // 플레이어가 이 각도 밖이면 지나친 것으로 보고 속도를 줄인다
        [SerializeField] private float brakeRate     = 4f;   // 지나쳤을 때 줄어드는 속도 (빨라지는 속도의 몇 배)

        [Header("충돌 설정")]
        [SerializeField] private float hitDamageRate = 1f;   // 공격력의 몇 배
        [SerializeField] private float hitExtraRadius = 0.6f; // 피격 반경보다 더 닿는 거리 (머리가 몸 원통보다 앞에 있어서)
        [SerializeField] private float pushDistance  = 5f;   // 밀어내는 거리
        [SerializeField] private float pushDuration  = 0.3f; // 밀리는 시간
        [SerializeField] private float pushUpSpeed   = 5f;   // 살짝 띄우는 속도
        [SerializeField] private float restTime      = 2f;   // 부딪친 뒤 멈추는 시간

        [Header("벽 충돌 설정")]
        [SerializeField] private float wallRestTime = 1f;    // 벽에 부딪친 뒤 멈추는 시간
        [SerializeField] private float wallHitSpeed = 1f;    // 시작 속도보다 이만큼 이상 빨라졌을 때만 벽 충돌로 본다 (막 출발할 때 모서리에 걸린 것은 길을 찾아 돌아간다)

        [SerializeField] private float crashDistance = 4f;   // 달리는 앞 이 거리 안에 장애물이 소환되면 부딪친 것으로 본다 (몸 중심 기준. 머리 끝이 약 3.4)

        private Player  target;        // 쫓아갈 플레이어 (고정)
        private float   rushSpeed;     // 지금 속도
        private float   restTimer;     // 남은 멈춤 시간
        private Vector3 rushDirection; // 지금 달리는 방향

        protected override float MoveSpeed => rushSpeed * Enemy.Status.SpeedRate;
        private float StartSpeed => Enemy.Unit.Speed;

        #region UnityMethod

        // 풀에서 다시 나올 때 지난번 속도 / 방향을 지우고 타겟을 새로 고른다
        protected override void OnEnable()
        {
            StopRush(0f);
            target = PickRandomPlayer();
            base.OnEnable();
        }

        #endregion

        #region 외부 설정

        // 장애물이 소환될 때 장애물이 부른다 (IObstacleCrasher)
        public bool TryCrash(GridObstacle obstacle)
        {
            if (IsInFront(obstacle) == false) return false;

            StopRush(Mathf.Max(restTimer, wallRestTime)); // 이미 더 오래 쉬는 중이면 줄이지 않는다
            return true;
        }

        #endregion

        #region 내부 설정

        // 장애물이 내 자리에 있거나, 달리는 중에 앞 crashDistance 안에 있는지
        private bool IsInFront(GridObstacle obstacle)
        {
            if (obstacle.Contains(transform.position)) return true;
            if (restTimer > 0f) return false; // 멈춰 있을 때는 앞에 생겨도 부딪친 게 아니다

            for (float distance = 0.5f; distance <= crashDistance; distance += 0.5f) // 0.5m씩 앞을 짚어 본다
            {
                if (obstacle.Contains(transform.position + rushDirection * distance)) return true;
            }
            return false;
        }

        // 고정한 타겟을 돌려준다. 타겟이 죽었거나 나갔으면 그때만 다시 고른다
        protected override CombatEntity GetTargetOrNull()
        {
            if (target == null || target.Stat.IsDead) target = PickRandomPlayer();
            return target;
        }

        // 살아 있는 플레이어 중 무작위 한 명 (없으면 null)
        private Player PickRandomPlayer()
        {
            Player picked = null;
            int aliveCount = 0;
            for (int i = 0; i < PlayerRegistry.All.Count; i++)
            {
                Player player = PlayerRegistry.All[i];
                if (player.Stat.IsDead) continue;

                aliveCount++;
                if (Random.Range(0, aliveCount) == 0) picked = player; // n번째를 1/n 확률로 교체 → 모두 같은 확률
            }
            return picked;
        }

        protected override void Move(float deltaTime)
        {
            IsMoving = false;

            // 부딪친 뒤 멈춤
            if (restTimer > 0f)
            {
                restTimer -= deltaTime;
                return;
            }

            // 속박 중이면 제자리, 풀리면 처음 속도부터
            if (Enemy.Status.CanMove == false)
            {
                rushSpeed = StartSpeed;
                return;
            }

            Vector3 chase = GetChaseDirection();
            if (chase.sqrMagnitude < 0.01f) chase = GetTargetDirection(); // 플레이어와 같은 칸이면 흐름장 방향이 없다
            if (rushDirection == Vector3.zero) rushDirection = chase;

            UpdateSpeed(chase, deltaTime);
            UpdateDirection(chase, deltaTime);
            LookDirection = rushDirection;

            IsMoving = TryStep(rushDirection, deltaTime);
            if (IsMoving == false && deltaTime > 0f)
            {
                // 달리다가 벽에 부딪침 : 잠시 멈췄다가 처음 속도부터 다시
                //  생성 지형이면 대쉬처럼 부순다 (느릴 때도 부수고 멈춘다)
                bool isBroken = GridObstacle.TryBreak(transform.position, rushDirection);
                if (isBroken || rushSpeed >= StartSpeed + wallHitSpeed)
                {
                    StopRush(wallRestTime);
                    return;
                }

                // 막 출발했는데 모서리에 걸림 : 일반 몹처럼 길을 찾아간다
                rushSpeed = StartSpeed;
                rushDirection = chase;
                IsMoving = ApplyMovement(chase, deltaTime);
            }

            CombatEntity player = GetTargetOrNull();
            if (deltaTime > 0f && player != null && IsTouchingTarget(player, hitExtraRadius)) HitTarget(player);
        }

        // 플레이어가 앞에 있으면 빨라지고, 지나쳤으면 느려진다
        private void UpdateSpeed(Vector3 chase, float deltaTime)
        {
            float speedUp = (maxSpeed - StartSpeed) / Mathf.Max(speedUpTime, 0.01f); // 1초에 늘어나는 속도

            if (Vector3.Angle(rushDirection, chase) > missAngle)
                rushSpeed = Mathf.Max(StartSpeed, rushSpeed - speedUp * brakeRate * deltaTime);
            else
                rushSpeed = Mathf.Min(maxSpeed, rushSpeed + speedUp * deltaTime);
        }

        // 빠를수록 천천히 꺾는다
        private void UpdateDirection(Vector3 chase, float deltaTime)
        {
            float speedRate = Mathf.InverseLerp(StartSpeed, maxSpeed, rushSpeed); // 0 = 처음 속도, 1 = 최고 속도
            float turnAngle = Mathf.Lerp(slowTurnAngle, fastTurnAngle, speedRate);
            rushDirection = Vector3.RotateTowards(rushDirection, chase, turnAngle * Mathf.Deg2Rad * deltaTime, 0f);
            rushDirection.y = 0f;
        }

        // 부딪침 : 피해 + 밀어내기 → 멈춤
        private void HitTarget(CombatEntity player)
        {
            int damage = Mathf.RoundToInt(Enemy.Unit.Damage * hitDamageRate);
            Vector3 pushDirection = GetTargetDirection();

            if (Animator != null) Animator.SetTrigger(AnimatorKeys.Attack);
            CombatSystem.Instance.SendDamage(Enemy, player, damage, player.HitCenter);
            player.Knockback(pushDirection, pushDistance, pushDuration, pushUpSpeed);

            StopRush(restTime);
        }

        // 멈추고 속도 / 방향을 처음으로 (time초 뒤 다시 출발)
        private void StopRush(float time)
        {
            rushSpeed = StartSpeed;
            rushDirection = Vector3.zero;
            restTimer = time;
            IsMoving = false;
        }

        // 플레이어 쪽 수평 방향 (겹쳐 있으면 내 정면)
        private Vector3 GetTargetDirection()
        {
            CombatEntity player = GetTargetOrNull();
            if (player == null) return transform.forward;

            Vector3 direction = player.transform.position - transform.position;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.01f ? direction.normalized : transform.forward;
        }

        #endregion
    }
}
// ===== 새로 추가 끝 =====
