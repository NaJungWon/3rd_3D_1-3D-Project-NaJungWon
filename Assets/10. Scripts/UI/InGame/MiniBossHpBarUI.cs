using System.Collections.Generic;
using UnityEngine;

// ===== 새로 추가 : 파일 전체 (상단 중앙 중간보스 체력 바 묶음) =====
namespace PROJECT3D
{
    // 중간보스가 나오면 타이머 아래에 작은 체력 바를 한 마리에 하나씩 띄운다
    //  - 나타남 : 땅에서 다 올라왔을 때 (Enemy.OnAnyAppeared) / 사라짐 : 죽었을 때 (바가 스스로 확인)
    //  - 배치   : GridLayoutGroup이 한 줄에 3개씩 놓는다 (4마리부터 둘째 줄)
    //  - 보스 체력 바가 보이는 동안에는 그 아래로 내려간다
    public class MiniBossHpBarUI : MonoBehaviour
    {
        [Header("연결")]
        [SerializeField] private RectTransform barParent;   // 바를 넣을 곳 (GridLayoutGroup)
        [SerializeField] private MiniBossHpBarItem barPrefab; // 바 하나
        [SerializeField] private GameObject bossBar;        // 보스 체력 바 (켜져 있으면 자리를 비켜 준다)

        [Header("위치")]
        [SerializeField] private float bossBarOffset = 80f; // 보스 바가 보일 때 내려가는 거리(픽셀)

        private readonly List<MiniBossHpBarItem> items = new List<MiniBossHpBarItem>(); // 만들어 둔 바 (재사용)
        private Vector2 basePosition; // 원래 자리

        #region UnityMethod

        private void Awake()
        {
            basePosition = barParent.anchoredPosition;
        }

        private void OnEnable()
        {
            Enemy.OnAnyAppeared += HandleEnemyAppeared;
        }

        private void OnDisable()
        {
            Enemy.OnAnyAppeared -= HandleEnemyAppeared;
        }

        private void Update()
        {
            float offset = bossBar != null && bossBar.activeSelf ? bossBarOffset : 0f;
            barParent.anchoredPosition = basePosition + Vector2.down * offset;
        }

        #endregion

        #region 내부 설정

        private void HandleEnemyAppeared(Enemy enemy)
        {
            if (enemy.Def == null || enemy.Def.EnemyGrade != EnemyGrade.MiniBoss) return;

            MiniBossHpBarItem item = GetFreeItem();
            item.transform.SetAsLastSibling(); // 새로 나온 바는 맨 뒤 칸
            item.Show(enemy);
        }

        // 꺼져 있는 바를 다시 쓰고, 없으면 새로 만든다
        private MiniBossHpBarItem GetFreeItem()
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].gameObject.activeSelf == false) return items[i];
            }

            MiniBossHpBarItem item = Instantiate(barPrefab, barParent);
            items.Add(item);
            return item;
        }

        #endregion
    }
}
// ===== 새로 추가 끝 =====
