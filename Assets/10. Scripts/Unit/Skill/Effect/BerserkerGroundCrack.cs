using UnityEngine;

namespace PROJECT3D
{
    // 광전사 도약 내려찍기 : 땅이 갈라지고 바위 조각이 솟는 연출 (그림만. 지형 / 판정은 그대로)
    //  - 균열 : 상자(Cube) 안의 실제 바닥 표면에 그린다 (셰이더 PROJECT3D/BerserkerGroundCrack) → 경사에도 붙는다
    //  - 바위 : 조각마다 바닥 높이 / 기울기를 재서 그 자리에 솟았다가 가라앉는다
    //  - 크기는 부모(ParticleEffect)의 scale을 따른다 → 공격 범위 증가만큼 같이 커진다
    //  - 풀 반납은 같은 오브젝트의 ParticleEffect가 한다 (lifeTime = 아래 시간 합보다 길게)
    public class BerserkerGroundCrack : MonoBehaviour
    {
        private static readonly int OpenId  = Shader.PropertyToID("_Open");
        private static readonly int HeatId  = Shader.PropertyToID("_Heat");
        private static readonly int RingId  = Shader.PropertyToID("_Ring");
        private static readonly int FadeId  = Shader.PropertyToID("_Fade");
        private static readonly int RayId   = Shader.PropertyToID("_RayLength");
        private static readonly int AngleId = Shader.PropertyToID("_Angle");

        [Header("균열")]
        [SerializeField] private Renderer crackRenderer;   // 자식 Crack (Cube)
        [SerializeField] private float    openTime = 0.12f; // 갈라지는 시간
        [SerializeField] private float    ringTime = 0.35f; // 충격파가 끝까지 퍼지는 시간
        [SerializeField] private float    heatTime = 0.8f;  // 틈 불빛이 식는 시간
        [SerializeField] private float    holdTime = 1f;    // 사라지기 시작하는 시각
        [SerializeField] private float    fadeTime = 0.5f;  // 사라지는 시간

        [Header("사방으로 뻗는 검기 (땅의 빛줄기 길이)")]
        [SerializeField] private BerserkerGroundBlades blades;

        [Header("솟는 바위")]
        [SerializeField] private Transform[] rocks;         // 자식 바위 조각들
        [SerializeField] private float     minDistance = 3f;   // 중심에서 가장 가까운 거리
        [SerializeField] private float     maxDistance = 5.2f; // 중심에서 가장 먼 거리
        [SerializeField] private float     riseTime    = 0.12f;
        [SerializeField] private float     sinkDepth   = 1.2f; // 땅속에 숨는 깊이
        [SerializeField] private LayerMask groundMask;

        private MaterialPropertyBlock block;
        private Vector3[] rockGrounds; // 바위마다 솟은 자리
        private float     timer;

        #region UnityMethod

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            rockGrounds = new Vector3[rocks.Length];
        }

        // 풀에서 꺼내 자리를 잡은 뒤에 켜진다
        private void OnEnable()
        {
            timer = 0f;
            block.SetFloat(AngleId, Random.Range(0f, Mathf.PI * 2f)); // 매번 다른 모양으로
            PlaceRocks();
            UpdateView();
        }

        private void Update()
        {
            timer += WorldClock.Instance.DeltaTime;
            UpdateView();
        }

        #endregion

        #region 내부 설정

        // 둘레에 고르게 놓고, 바닥 높이와 기울기에 맞춘다
        private void PlaceRocks()
        {
            float scale = transform.lossyScale.x;
            for (int i = 0; i < rocks.Length; i++)
            {
                float angle = 360f / rocks.Length * (i + Random.Range(-0.3f, 0.3f));
                Vector3 outward = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                Vector3 position = transform.position + outward * (Random.Range(minDistance, maxDistance) * scale);

                bool isGround = Physics.Raycast(position + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 6f, groundMask, QueryTriggerInteraction.Ignore);
                rocks[i].gameObject.SetActive(isGround); // 낭떠러지면 안 나온다
                if (isGround == false) continue;

                rockGrounds[i] = hit.point;
                // 바깥쪽으로 젖혀진 채 솟는다
                Vector3 up = (hit.normal + outward * Random.Range(0.3f, 0.8f)).normalized;
                rocks[i].rotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            }
        }

        private void UpdateView()
        {
            float fade = Mathf.Clamp01((timer - holdTime) / fadeTime);
            block.SetFloat(OpenId, Mathf.Clamp01(timer / openTime));
            block.SetFloat(RingId, Mathf.Clamp01(timer / ringTime));
            block.SetFloat(HeatId, 1f - Mathf.Clamp01(timer / heatTime));
            block.SetFloat(FadeId, fade);
            block.SetFloat(RayId, blades.Distance / (crackRenderer.transform.localScale.x * 0.5f)); // 판정 반경 = 1
            crackRenderer.SetPropertyBlock(block);

            // 바위 : 빠르게 솟고, 균열이 사라질 때 같이 가라앉는다
            float rise = Mathf.Clamp01(timer / riseTime) * (1f - fade);
            float depth = sinkDepth * transform.lossyScale.x * (1f - rise);
            for (int i = 0; i < rocks.Length; i++)
            {
                if (rocks[i].gameObject.activeSelf) rocks[i].position = rockGrounds[i] - rocks[i].up * depth;
            }
        }

        #endregion
    }
}
