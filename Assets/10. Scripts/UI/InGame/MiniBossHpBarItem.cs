using TMPro;
using UnityEngine;
using UnityEngine.UI;

// ===== 새로 추가 : 파일 전체 (중간보스 체력 바 하나) =====
namespace PROJECT3D
{
    // 중간보스 한 마리의 체력 바 (보스 체력 바와 같은 HealthBarTrail 잔상)
    //  - 무기상자를 가진 중간보스는 테두리 / 이름이 주황색
    //  - 죽거나 풀로 돌아가면 흐려진 뒤 꺼진다 (MiniBossHpBarUI가 다시 쓴다)
    public class MiniBossHpBarItem : MonoBehaviour
    {
        [Header("연결")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private HealthBarTrail bar;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private Image frame;

        [Header("색")]
        [SerializeField] private Color normalFrameColor = Color.white;
        [SerializeField] private Color normalNameColor = Color.white;
        [SerializeField] private Color weaponChestColor = new Color(1f, 0.55f, 0.1f); // 무기상자 개체

        [Header("연출")]
        [SerializeField] private float fadeTime = 0.4f; // 나타나고 사라지는 시간(초)

        private Enemy enemy; // 보여 주는 중간보스 (null = 사라지는 중)

        #region UnityMethod

        private void Update()
        {
            float target = enemy != null ? 1f : 0f;
            canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, target, Time.unscaledDeltaTime / fadeTime);

            if (enemy == null)
            {
                if (canvasGroup.alpha <= 0f) gameObject.SetActive(false);
                return;
            }

            bar.SetValue(enemy.Stat.Hp, enemy.Unit.MaxHp);
            if (enemy.Stat.IsDead || enemy.gameObject.activeInHierarchy == false) enemy = null; // 죽음 → 사라지기 시작
        }

        #endregion

        #region 외부 설정

        public void Show(Enemy target)
        {
            enemy = target;
            canvasGroup.alpha = 0f;

            nameText.SetText(enemy.MiniBossName);
            nameText.color = enemy.HasWeaponChest ? weaponChestColor : normalNameColor;
            frame.color = enemy.HasWeaponChest ? weaponChestColor : normalFrameColor;
            bar.SetInstant(1f);
            gameObject.SetActive(true);
        }

        #endregion
    }
}
// ===== 새로 추가 끝 =====
