using UnityEngine;

namespace PROJECT3D
{
    // 광전사 도약 내려찍기 : 땅에 박힌 세로 검기가 사방으로 뻗는 연출 (그림만. 판정은 Summon_BerserkerSlam의 구 하나)
    //  - 자식 검기들의 원래 방향(forward)으로 바닥을 따라 미끄러진다 → 경사에서도 땅에 박혀 있다
    //  - 땅의 빛줄기는 균열 셰이더의 _RayLength로 그린다 (검기 발밑까지)
    //  - 거리 / 크기는 부모 scale을 따른다 → 공격 범위 증가만큼 같이 커진다
    public class BerserkerGroundBlades : MonoBehaviour
    {
        private static readonly int RiseId = Shader.PropertyToID("_Rise");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");

        [SerializeField] private Renderer[] blades;                // 자식 검기들 (forward = 뻗는 방향)
        [SerializeField] private float      startDistance = 0.6f;
        [SerializeField] private float      endDistance   = 5.1f;  // 불룩한 날까지 판정 반경(6m) 안에 들어오게
        [SerializeField] private float      smallRate     = 0.78f; // 작은 검기(홀수 번째)의 거리 비율 (균열 재질 _SmallRate와 같게)
        [SerializeField] private float      moveTime      = 0.3f; // 뻗는 시간
        [SerializeField] private float      riseTime      = 0.22f; // 땅에서 자라나는 시간
        [SerializeField] private float      fadeStart     = 0.6f;
        [SerializeField] private float      fadeTime      = 0.5f;
        [SerializeField] private float      buryDepth     = 0.08f; // 땅에 박히는 깊이
        [SerializeField] private LayerMask  groundMask;

        private MaterialPropertyBlock block;
        private float timer;

        // 지금 검기까지의 거리 (균열의 빛줄기 길이용, scale 곱하기 전)
        public float Distance
        {
            get
            {
                float rate = Mathf.Clamp01(timer / moveTime);
                return Mathf.Lerp(startDistance, endDistance, 1f - (1f - rate) * (1f - rate)); // 빠르게 나가 천천히 멈춤
            }
        }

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
            float scale = transform.lossyScale.x;
            float fade = Mathf.Clamp01((timer - fadeStart) / fadeTime);
            float rise = Mathf.Clamp01(timer / riseTime);
            block.SetFloat(RiseId, 1f - (1f - rise) * (1f - rise)); // 터지듯 빠르게 자란다
            block.SetFloat(FadeId, fade);

            for (int i = 0; i < blades.Length; i++)
            {
                Renderer blade = blades[i];
                blade.enabled = fade < 1f;
                if (blade.enabled == false) continue;

                Vector3 position = transform.position + blade.transform.forward * (Distance * (i % 2 == 0 ? 1f : smallRate) * scale);
                bool isGround = Physics.Raycast(position + Vector3.up * (3f * scale), Vector3.down, out RaycastHit hit, 6f * scale, groundMask, QueryTriggerInteraction.Ignore);
                blade.enabled = isGround; // 낭떠러지 위에는 안 그린다
                if (isGround == false) continue;

                blade.transform.position = hit.point + Vector3.down * (buryDepth * scale);
                blade.SetPropertyBlock(block);
            }
        }
    }
}
