using UnityEngine;

namespace PROJECT3D
{
    // 큰 투사체가 카메라를 스쳐 지나갈 때 화면을 덮지 않게 그림만 숨긴다 (판정은 그대로)
    //  - 투사체 기준으로 카메라가 아래 상자 안에 들어오면 그때부터 끝까지 숨긴다
    //  - 상자 크기는 투사체 scale을 따른다 (공격 범위 증가)
    public class HideNearCamera : MonoBehaviour
    {
        [SerializeField] private Renderer[] targets;            // 숨길 렌더러들
        [SerializeField] private float      halfWidth = 5f;     // 좌우 / 위아래 절반
        [SerializeField] private float      front     = 4f;     // 진행 방향 앞쪽
        [SerializeField] private float      back      = 5f;     // 뒤쪽

        private Transform cameraTransform;

        private void OnEnable()
        {
            if (Camera.main != null) cameraTransform = Camera.main.transform;
            SetVisible(true); // 풀 재사용 시 다시 보이게
        }

        private void LateUpdate()
        {
            if (cameraTransform == null) return;

            Vector3 local = transform.InverseTransformPoint(cameraTransform.position);
            bool isInside = Mathf.Abs(local.x) < halfWidth && Mathf.Abs(local.y) < halfWidth && local.z < front && local.z > -back;
            if (isInside) SetVisible(false);
        }

        private void SetVisible(bool isVisible)
        {
            for (int i = 0; i < targets.Length; i++)
            {
                targets[i].enabled = isVisible;
            }
        }
    }
}
