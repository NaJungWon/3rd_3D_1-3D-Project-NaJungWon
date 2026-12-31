using System.Collections.Generic;
using UnityEngine;

namespace PROJECT3D
{
    // 검귀 상흔 그리기 : 상흔 1개 = 몹의 중심에 꽂힌 듯 남는 베인 선 1줄
    //  - 몹마다 오브젝트를 붙이지 않고, 상흔이 있는 몹을 모아 한 번에 그린다 (GPU 인스턴싱) → 몹이 많아도 드로우콜이 거의 안 는다
    //  - 크기는 피격 부위로 정한다 → 부위가 많은 보스는 몸 전체에 걸쳐 크게 그려진다
    //  - 선의 모양은 셰이더(SwordDemonScar)에 있다. 몹마다 다르게 돌려 모양을 바꾼다
    public class SwordDemonScarView : MonoBehaviour
    {
        private const int BatchSize   = 256; // 한 번에 그리는 몹 수
        private const int LineSegment = 6;   // 선 1줄의 칸 수
        private static readonly int ScarId = Shader.PropertyToID("_Scar");

        private class ScarMark
        {
            public Enemy Enemy;
            public int   FirstNew; // 이번에 새로 생긴 상흔 번호 (이 번호부터 하얗게 그어진다)
            public float Age;      // 새로 생긴 뒤 지난 시간
            public float Size;     // 몹 크기 (지름 m)
        }

        // 터지는 상흔 : 몹이 죽어도 끝까지 보이게 터진 자리를 따로 기억한다
        private struct ScarBurst
        {
            public Matrix4x4 Matrix;
            public int       Count;
            public float     Age;
        }

        [SerializeField] private Material scarMaterial;
        [SerializeField] private float    sizeRate     = 1f;  // 상흔 크기 배율 (1 = 피격 부위 크기)
        [SerializeField] private float    burstTime    = 0.28f; // 상흔이 터지며 사라지는 시간
        [SerializeField] private float    drawDistance = 45f;   // 카메라에서 이보다 멀면 안 그린다

        private readonly List<ScarMark>  marks    = new List<ScarMark>();
        private readonly Dictionary<Enemy, ScarMark> markDic = new Dictionary<Enemy, ScarMark>(); // 몹 → 상흔 (빨리 찾기용)
        private readonly List<ScarBurst> bursts   = new List<ScarBurst>();
        private readonly Stack<ScarMark> markPool = new Stack<ScarMark>(); // 재사용
        private readonly Matrix4x4[]     matrices = new Matrix4x4[BatchSize];
        private readonly Vector4[]       values   = new Vector4[BatchSize]; // x 상흔 수, y 새 상흔 나이, z 새 상흔 번호, w 남은 시간
        private int drawCount; // 이번에 모은 수
        private MaterialPropertyBlock block;
        private Mesh lineMesh;

        #region UnityMethod

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            lineMesh = MakeLineMesh();
        }

        // 몹이 모두 움직인 뒤에 그린다
        private void LateUpdate()
        {
            Camera view = Camera.main;
            if (view == null || marks.Count + bursts.Count == 0) return;

            float deltaTime = WorldClock.Instance.DeltaTime;
            Vector3 cameraPosition = view.transform.position;
            drawCount = 0;

            for (int i = marks.Count - 1; i >= 0; i--)
            {
                ScarMark mark = marks[i];
                if (IsFinished(mark.Enemy))
                {
                    markDic.Remove(mark.Enemy);
                    markPool.Push(mark);
                    marks[i] = marks[marks.Count - 1]; // 맨 뒤와 바꿔서 뺀다
                    marks.RemoveAt(marks.Count - 1);
                    continue;
                }

                mark.Age += deltaTime;
                if ((mark.Enemy.HitCenter - cameraPosition).sqrMagnitude > drawDistance * drawDistance) continue;

                AddDraw(GetMatrix(mark), new Vector4(mark.Enemy.Status.ScarCount, mark.Age, mark.FirstNew, mark.Enemy.Status.ScarTime), cameraPosition);
            }

            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                ScarBurst burst = bursts[i];
                burst.Age += deltaTime;
                bursts[i] = burst;
                if (burst.Age >= burstTime) bursts.RemoveAt(i);
                else AddDraw(burst.Matrix, new Vector4(burst.Count, burst.Age / burstTime, -1f, 1f), cameraPosition); // z가 -1이면 터지는 중
            }

            if (drawCount > 0) Draw(drawCount, cameraPosition);
        }

        private void OnDestroy()
        {
            Destroy(lineMesh);
        }

        #endregion

        #region 외부 설정

        // 상흔이 쌓인 직후에 부른다. before = 쌓이기 전 상흔 수
        public void Show(Enemy enemy, int before)
        {
            if (markDic.TryGetValue(enemy, out ScarMark mark) == false)
            {
                mark = markPool.Count > 0 ? markPool.Pop() : new ScarMark();
                mark.Enemy = enemy;
                mark.FirstNew = 0;
                mark.Age = float.MaxValue;
                mark.Size = GetSize(enemy);
                marks.Add(mark);
                markDic.Add(enemy, mark);
            }

            // 같은 순간에 여러 개가 쌓이면 처음 것부터 같이 그어진다. 이미 최대면 마지막 줄이 다시 빛난다
            if (mark.Age > 0f) mark.FirstNew = Mathf.Min(before, StatusHandler.MaxScar - 1);
            mark.Age = 0f;
        }

        // 상흔이 모두 터질 때 (지우기 전에 부른다)
        public void Burst(Enemy enemy)
        {
            if (markDic.TryGetValue(enemy, out ScarMark mark) == false) return;
            bursts.Add(new ScarBurst { Matrix = GetMatrix(mark), Count = enemy.Status.ScarCount });
        }

        #endregion

        #region 내부 설정

        private static bool IsFinished(Enemy enemy)
        {
            return enemy == null || enemy.gameObject.activeInHierarchy == false || enemy.Stat.IsDead || enemy.Status.ScarCount == 0;
        }

        // 몹 중심에서 피격 부위 끝까지의 거리로 구한 지름
        //  - 부위가 여러 개인 보스는 평균을 쓴다 (가장 먼 날개 끝에 맞추면 몸보다 훨씬 커진다)
        private static float GetSize(Enemy enemy)
        {
            float reach = 0f;
            int count = 0;
            for (int i = 0; i < enemy.HurtVolumeCount; i++)
            {
                if (enemy.TryGetHurtVolume(i, out Vector3 center, out _, out float radius, out float halfHeight) == false) continue;
                reach += Vector3.Distance(center, enemy.HitCenter) + Mathf.Max(radius, halfHeight);
                count++;
            }
            return count > 0 ? reach / count * 2f : 0f;
        }

        // 몹이 돌면 상흔도 같이 돈다. 몹마다 시작 각도가 다르다
        private Matrix4x4 GetMatrix(ScarMark mark)
        {
            float turn = Mathf.Abs(mark.Enemy.GetInstanceID() % 360);
            Quaternion rotation = Quaternion.Euler(0f, mark.Enemy.transform.eulerAngles.y + turn, 0f);
            return Matrix4x4.TRS(mark.Enemy.HitCenter, rotation, Vector3.one * (mark.Size * sizeRate));
        }

        // 그릴 것을 모은다. 가득 차면 한 번 그리고 다시 모은다
        private void AddDraw(Matrix4x4 matrix, Vector4 value, Vector3 cameraPosition)
        {
            matrices[drawCount] = matrix;
            values[drawCount] = value;
            drawCount++;
            if (drawCount < BatchSize) return;

            Draw(drawCount, cameraPosition);
            drawCount = 0;
        }

        private void Draw(int count, Vector3 center)
        {
            block.SetVectorArray(ScarId, values);

            RenderParams scar = new RenderParams(scarMaterial);
            scar.matProps = block;
            scar.worldBounds = new Bounds(center, Vector3.one * drawDistance * 2.5f);
            Graphics.RenderMeshInstanced(scar, lineMesh, 0, matrices, count);
        }

        // 선 메시 : 위치는 셰이더가 정하므로 번호만 넣는다 (x 상흔 번호, y 길이 방향 0~1, z 폭 -1 / 1)
        private static Mesh MakeLineMesh()
        {
            List<Vector3> points = new List<Vector3>();
            List<int> triangles = new List<int>();
            for (int line = 0; line < StatusHandler.MaxScar; line++)
            {
                for (int i = 0; i <= LineSegment; i++)
                {
                    int start = points.Count;
                    points.Add(new Vector3(line, i / (float)LineSegment, -1f));
                    points.Add(new Vector3(line, i / (float)LineSegment, 1f));
                    if (i == LineSegment) continue;
                    triangles.AddRange(new[] { start, start + 1, start + 2, start + 1, start + 3, start + 2 });
                }
            }

            Mesh mesh = new Mesh();
            mesh.name = "SwordDemonScarLine";
            mesh.SetVertices(points);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        #endregion
    }
}
