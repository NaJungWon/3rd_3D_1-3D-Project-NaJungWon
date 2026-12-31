using UnityEngine;

namespace PROJECT3D
{
    // 검귀 공간 베기 연출 (그림만. 판정은 스킬 / SummonHit이 따로 한다)
    //  - 순서 : 곧은 참격이 한순간에 그어짐 → 짧은 정적 → 참격마다 차례로 금이 가고 깨짐
    //  - 공중(airView)과 지형 · 적의 몸(surfaceView)이 같은 시각 / 같은 칼 평면을 쓴다 → 선이 서로 이어진다
    //  - n번째 폭발 시각 = breakStart + breakGap * n → 판정 시각과 맞춘다
    //  - 크기는 부모 scale을 따른다 → 공격 범위 증가만큼 같이 커진다
    public class SwordDemonSpaceCut : MonoBehaviour
    {
        private static readonly int CutTimesId   = Shader.PropertyToID("_CutTimes");
        private static readonly int BreakTimesId = Shader.PropertyToID("_BreakTimes");
        private static readonly int NearFadeId   = Shader.PropertyToID("_NearFade");
        private static readonly int PointsId     = Shader.PropertyToID("_CutPoints");
        private static readonly int NormalsId    = Shader.PropertyToID("_CutNormals");
        private static readonly int CenterId     = Shader.PropertyToID("_ZoneCenter");
        private static readonly int SizeId       = Shader.PropertyToID("_ZoneSize");

        [Header("그림")]
        [SerializeField] private Renderer airView;     // 공중의 참격 / 금 / 조각
        [SerializeField] private Renderer surfaceView; // 지형 · 적의 몸에 남는 선 (자식 Cube). 없으면 생략 (자주 나가는 무기)
        [SerializeField] private Renderer shatterView; // 공간이 판으로 깨져 벌어지는 그림 (SwordDemonSpaceShatter). 없으면 생략

        [Header("칼 평면 (메시와 같은 값. 참격마다 하나)")]
        [SerializeField] private Vector4[] cutPoints;
        [SerializeField] private Vector4[] cutNormals;

        [Header("시각 (켜진 뒤 몇 초)")]
        [SerializeField] private float cutGap     = 0.0125f; // 참격 사이 간격
        [SerializeField] private float cutTime    = 0.03f;   // 한 줄 긋는 시간
        [SerializeField] private float silentEnd  = 0.27f;   // 정적이 끝나는 시각 (흰 선이 식어 검은 선만 남는다)
        [SerializeField] private float crackTime  = 0.2f;    // 금이 가는 시간 (참격마다 자기 폭발 직전까지)
        [SerializeField] private float breakStart = 0.52f;   // 첫 번째 폭발
        [SerializeField] private float breakGap   = 0.11f;   // 폭발 사이 간격
        [SerializeField] private float breakTime  = 0.56f;   // 조각이 흩어지고 틈이 닫히는 시간

        [Header("가림")]
        [SerializeField, Range(0f, 1f)] private float nearFade; // 플레이어보다 카메라에 가까운 부분을 벽처럼 도트로 흐리게 (0 = 안 씀, 벽은 0.7)

        private MaterialPropertyBlock block;
        private float timer;

        #region UnityMethod

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            if (surfaceView == null) return;

            block.SetVectorArray(PointsId, cutPoints);
            block.SetVectorArray(NormalsId, cutNormals);
            block.SetVector(CenterId, surfaceView.transform.localPosition);
            block.SetVector(SizeId, surfaceView.transform.localScale);
        }

        private void OnEnable()
        {
            timer = 0f;
            block.SetVector(BreakTimesId, new Vector4(crackTime, breakStart, breakGap, breakTime));
            UpdateView();
        }

        private void Update()
        {
            timer += WorldClock.Instance.DeltaTime;
            UpdateView();
        }

        #endregion

        private void UpdateView()
        {
            block.SetVector(CutTimesId, new Vector4(timer, cutGap, cutTime, silentEnd));
            if (nearFade > 0f)
            {
                Vector4 playerPosition = LocalPlayer.Instance.transform.position;
                playerPosition.w = nearFade;
                block.SetVector(NearFadeId, playerPosition);
            }
            airView.SetPropertyBlock(block);
            if (surfaceView != null) surfaceView.SetPropertyBlock(block);
            if (shatterView != null) shatterView.SetPropertyBlock(block);
        }
    }
}