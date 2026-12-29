using System.Collections;
using System.Collections.Generic; // 새로 추가
using UnityEngine;

namespace PROJECT3D
{
    // 생성·파괴되는 장애물에 붙인다. 지정 영역은 월드 축 기준 상자다.
    public class GridObstacle : MonoBehaviour
    {
        public Vector3 areaCenter = Vector3.zero;
        public Vector3 areaSize = new Vector3(8f, 5f, 8f);
        public float riseTime = 1.5f;
        private MapGrid grid;
        protected virtual Bounds Area => new Bounds(transform.position + areaCenter, areaSize); // [변경] private → protected virtual (솟아오르는 벽은 다 올라온 자리 기준)

        // 새로 추가 : 솟기 전에 영역 안의 몹 · 플레이어를 밖으로 밀어낸다 (저항 무시, Resist 1인 보스만 그대로)
        [Header("밀어내기 설정")]
        [SerializeField] private float pushOutDuration = 0.2f; // 밖으로 밀려나는 시간
        [SerializeField] private int extraSearchRadius = 4;    // 빈 칸을 찾을 때 영역 크기보다 더 찾아볼 칸 수

        // 새로 추가 : 돌진 몹 앞에 소환됐을 때 (IObstacleCrasher)
        [Header("충돌 설정")]
        [SerializeField] private float crashSearchRange = 4f;   // 영역 밖 이 거리까지 부딪칠 몹을 찾는다 (돌진 몹의 crashDistance 이상)
        [SerializeField] private float crashBreakDelay  = 0.3f; // 부딪친 뒤 부서지기까지. 바로 부수면 아직 땅속이라 안 보인다
        private bool isCrashed; // 솟는 순간 몹이 부딪쳤는지

        private List<Enemy> enemyBuffer = new List<Enemy>(); // 영역 안 몹 후보 (재사용. ref로 넘겨서 readonly 불가)

        // 새로 추가 : 지금 칸을 막고 있는 장애물 목록 (돌진 몹이 부술 장애물 찾기용)
        private static readonly List<GridObstacle> blocking = new List<GridObstacle>();

        #region UnityMethod

        protected IEnumerator Start() // [변경] private → protected (자식 벽에서도 확실히 불리게)
        {
            grid = MapGrid.Instance;
            if (grid == null)
            {
                Debug.LogError("격자맵이 없어 장애물을 반영하지 못했습니다.", this);
                yield break;
            }
            // 새로 추가 : 돌진 몹이 부딪쳤으면 조금 솟다가 부서진다
            // [변경] 밀어내기보다 먼저 확인 : 어차피 부서지므로 아무도 밀어내지 않고 칸도 막지 않는다
            CheckCrash();
            if (isCrashed)
            {
                DisableBlockColliders();
                yield return new WaitForSeconds(crashBreakDelay);
                Remove();
                yield break;
            }

            PushOutUnits(); // 새로 추가 : 막기 전에 (막힌 뒤에는 빈 칸 판정이 달라진다)
            grid.BlockArea(Area);
            blocking.Add(this); // 새로 추가

            if (riseTime > 0f) yield return new WaitForSeconds(riseTime);
            grid.RebakeArea(Area);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(Area.center, Area.size);
        }

        // 새로 추가 : 다른 방법으로 지워져도 목록에서 빠지게
        private void OnDestroy()
        {
            blocking.Remove(this);
        }

        #endregion

        #region 외부 설정

        // 새로 추가 : position(수평)이 들어 있는 칸을 막고 있는 장애물 (없으면 null). 영역 위로 떠 있으면 제외
        public static GridObstacle FindAt(Vector3 position)
        {
            for (int i = 0; i < blocking.Count; i++)
            {
                GridObstacle obstacle = blocking[i];
                if (obstacle == null || obstacle.grid == null) continue;

                if (obstacle.Contains(position)) return obstacle; // [변경] 판정을 Contains로 분리
            }
            return null;
        }

        // 새로 추가 : position(수평)이 이 장애물의 칸 안인지. 영역 위로 떠 있으면 제외
        public bool Contains(Vector3 position)
        {
            Bounds area = Area;
            if (position.y > area.max.y + 1f) return false;
            return grid.IsInArea(position, area);
        }

        // 새로 추가 : position에서 direction으로 달리다 막혔을 때, 그 원인이 생성 지형이면 부순다. 부쉈으면 true (대쉬 / 돌진 몹)
        //  ([변경] Dash.BreakObstacleAhead를 옮김. 지형을 부수는 몹들이 같이 쓴다)
        //  - 발밑 : 달리는 중에 지형이 솟아 내 칸이 막힌 경우 / 바로 앞 조각 : 달리다가 지형에 부딪힌 경우
        //  - 벽 · 절벽처럼 원래 있던 지형은 GridObstacle이 아니라서 부서지지 않는다
        public static bool TryBreak(Vector3 position, Vector3 direction)
        {
            GridObstacle obstacle = FindAt(position);
            if (obstacle == null)
            {
                float ahead = MapGrid.Instance != null ? MapGrid.Instance.Grid.CellSize * 0.4f : 0.4f; // 몹이 한 번에 옮겨 가는 조각 크기 (EnemyControllerBase.TryStep)
                obstacle = FindAt(position + direction.normalized * ahead);
            }
            if (obstacle == null) return false;

            obstacle.Remove();
            return true;
        }

        // 파괴 시 Destroy 대신 호출한다. 솟아오르기 대기 중인 검사도 취소한다.
        // [변경] virtual (부서지는 벽은 조각을 흩뿌리고 나중에 끈다)
        public virtual void Remove()
        {
            DisableBlockColliders(); // [변경] 함수로 분리
            ReleaseArea(); // [변경] 목록 제외 · 검사 취소 · 다시 굽기 → ReleaseArea로 묶음
            Destroy(gameObject);
        }

        #endregion

        #region 자식 공용

        // [변경] Remove에서 분리 : 길을 막는 콜라이더를 끈다
        protected virtual void DisableBlockColliders()
        {
            foreach (Collider obstacleCollider in GetComponentsInChildren<Collider>())
                obstacleCollider.enabled = false;
        }

        // 새로 추가 : 칸 막기를 끝낸다 (목록에서 빼고, 솟기 대기 검사 취소, 영역 다시 굽기)
        //  다시 굽기 전에 칸을 막던 콜라이더는 부르는 쪽이 꺼 둔다
        protected void ReleaseArea()
        {
            blocking.Remove(this); // 같은 프레임에 또 찾히지 않게
            StopAllCoroutines();
            if (grid == null) grid = MapGrid.Instance;
            if (grid != null) grid.RebakeArea(Area);
        }

        #endregion

        #region 내부 설정

        // [변경] PushOutUnits에서 분리 : 돌진 몹이 부딪쳤는지
        private void CheckCrash()
        {
            Bounds searchArea = Area;
            searchArea.Expand(crashSearchRange * 2f); // 바로 앞에서 달려오는 돌진 몹까지 찾는다
            EnemyRegistry.FindInArea(searchArea, ref enemyBuffer);
            for (int i = 0; i < enemyBuffer.Count; i++)
            {
                Enemy enemy = enemyBuffer[i];
                if (enemy.Stat.IsDead || enemy.Resist >= 1f) continue;
                if (enemy.Controller is IObstacleCrasher crasher && crasher.TryCrash(this)) isCrashed = true;
            }
        }

        // 새로 추가 : 영역 안의 몹 · 플레이어를 영역 밖 가장 가까운 빈 칸으로 (목표 지점 방식)
        //  - 저항은 무시한다. Resist 1(보스)만 밀지 않는다 → 보스는 ObstacleBreaker로 지형을 부순다
        //  - 영역 위로 높이 떠 있는 공중몹은 건드리지 않는다
        //  - 빈 칸을 못 찾으면 그 자리에 둔다 (몹은 기존 "끼었을 때 빠져나오기"로 걸어 나온다)
        private void PushOutUnits()
        {
            Bounds area = Area;
            float topY = area.max.y + 1f;
            int maxRadius = Mathf.CeilToInt(Mathf.Max(area.size.x, area.size.z) / grid.cellSize) + extraSearchRadius;

            // 1. 몹
            EnemyRegistry.FindInArea(area, ref enemyBuffer); // [변경] 돌진 몹 확인은 CheckCrash로 옮김
            for (int i = 0; i < enemyBuffer.Count; i++)
            {
                Enemy enemy = enemyBuffer[i];
                if (enemy.Stat.IsDead || enemy.Resist >= 1f) continue;

                if (enemy.Controller != null && enemy.Controller.IsUnstoppable) continue; // 새로 추가 : 돌진 중인 몹은 밀지 않는다 (돌진이 지형을 부수고 멈춘다)
                if (TryGetPushOutPosition(enemy.transform.position, area, topY, maxRadius, out Vector3 target) == false) continue;
                enemy.NotifyWallHit(true); // 새로 추가 : 방패에 밀리던 / 날아가던 적이면 벽꿍
                if (enemy.Stat.IsDead) continue;
                enemy.Push.StartTo(enemy.transform.position, target, pushOutDuration);
            }

            // 2. 플레이어 (무적이어도 밀어낸다. 지형에 끼는 걸 막는 처리라서)
            IReadOnlyList<Player> players = PlayerRegistry.All;
            for (int i = 0; i < players.Count; i++)
            {
                Player player = players[i];
                if (player == null || player.Stat.IsDead) continue;
                if (TryGetPushOutPosition(player.transform.position, area, topY, maxRadius, out Vector3 target) == false) continue;
                player.Push.StartTo(player.transform.position, target, pushOutDuration);
                player.NotifyPushedOut(); // 새로 추가 : 돌진 / 도약 중이면 부딪힌 것으로 처리
            }
        }

        // 영역 안에 있으면 밀어낼 자리 (칸 가운데)
        private bool TryGetPushOutPosition(Vector3 position, Bounds area, float topY, int maxRadius, out Vector3 target)
        {
            target = default;
            if (position.y > topY) return false;                 // 영역 위로 떠 있음
            if (grid.IsInArea(position, area) == false) return false;

            Tile tile = grid.FindPushOutTile(position, area, maxRadius);
            if (tile == null) return false;

            target = grid.Grid.CellToWorld(tile.Coord);
            return true;
        }

        #endregion
    }
}