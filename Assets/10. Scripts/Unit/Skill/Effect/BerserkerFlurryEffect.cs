using UnityEngine;

namespace PROJECT3D
{
    // 광전사 난도질의 바닥 영역 연출 (그림만. 판정은 Summon_BerserkerFlurry / FlurryFinish)
    //  - 바닥에 어두운 영역이 펼쳐지고 바람개비 결이 돈다 (참격은 같은 프리팹의 Arc 자식 파티클)
    //  - 마지막 타(burstTime)에 영역 테두리에서 고리가 터진다 → 스킬의 flurryFinishDelay와 맞춘다
    //  - 크기는 부모(SummonHit) scale을 따른다 → 공격 범위 증가만큼 같이 커진다
    public class BerserkerFlurryEffect : MonoBehaviour
    {
        private static readonly int OpenId  = Shader.PropertyToID("_Open");
        private static readonly int SpinId  = Shader.PropertyToID("_Spin");
        private static readonly int BurstId = Shader.PropertyToID("_Burst");
        private static readonly int FadeId  = Shader.PropertyToID("_Fade");

        [Header("바닥 영역")]
        [SerializeField] private Renderer zone;                    // 자식 Cube
        [SerializeField] private float    openTime  = 0.08f;
        [SerializeField] private float    spinSpeed = 9f;          // 초당 회전 (라디안)
        [SerializeField] private float    burstTime = 0.48f;       // 고리가 터지는 시각 (마지막 타)
        [SerializeField] private float    ringTime  = 0.35f;
        [SerializeField] private float    fadeTime  = 0.3f;

        private MaterialPropertyBlock block;
        private float timer;

        #region UnityMethod

        private void Awake()
        {
            block = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            timer = 0f;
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
            block.SetFloat(OpenId, Mathf.Clamp01(timer / openTime));
            block.SetFloat(SpinId, -timer * spinSpeed);
            block.SetFloat(BurstId, Mathf.Clamp01((timer - burstTime) / ringTime));
            block.SetFloat(FadeId, Mathf.Clamp01((timer - burstTime) / fadeTime));
            zone.SetPropertyBlock(block);
        }
    }
}
