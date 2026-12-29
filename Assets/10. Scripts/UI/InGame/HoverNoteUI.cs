using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PROJECT3D
{
    // 마우스를 올리면 설명 쪽지가 뜨는 UI (지금은 증강 카드의 타겟팅 명판)
    //  - 이 스크립트가 붙은 칸에 마우스가 들어오면 쪽지를 켜고, 나가면 끈다
    //  - 클릭은 처리하지 않아서 부모(카드 버튼)로 그대로 넘어간다 → 칸을 눌러도 카드가 선택된다
    public class HoverNoteUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private GameObject note;   // 쪽지 (평소에는 꺼 둔다)
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;

        #region UnityMethod

        // 마우스를 올린 채로 창이 닫히면 나가는 이벤트가 안 올 수 있어서 직접 끈다
        private void OnDisable()
        {
            Hide();
        }

        #endregion

        #region 외부 설정

        public void SetText(string title, string body)
        {
            titleText.text = title;
            bodyText.text = body;
        }

        public void Hide()
        {
            note.SetActive(false);
        }

        #endregion

        #region 마우스

        public void OnPointerEnter(PointerEventData eventData)
        {
            note.SetActive(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Hide();
        }

        #endregion
    }
}
