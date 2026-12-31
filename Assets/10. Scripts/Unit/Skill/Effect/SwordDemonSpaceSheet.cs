using UnityEngine;

namespace PROJECT3D
{
    // 검귀 E 2차 / Q 연출의 공통 부모 : 공간이 깨지는 그림을 세우고 시간을 센다 (그림만. 판정은 스킬이 따로 한다)
    //  - 켜는 순간에만 카메라 쪽을 보고, 그 뒤로는 그 자리에 고정된다 → 화면을 돌려도 깨진 공간이 따라 돌지 않는다
    //  - 모양은 메시에 미리 정해 두었다. 자식은 자기 셰이더에 시각만 넣는다
    //  - 크기는 transform의 scale을 따른다 → 공격 범위 증가만큼 같이 커진다
    public abstract class SwordDemonSpaceSheet : MonoBehaviour
    {
        private static readonly int GroundHeightId = Shader.PropertyToID("_GroundHeight");

        [SerializeField] private Renderer view;

        protected MaterialPropertyBlock Block { get; private set; }
        protected float Timer { get; private set; } // 켜진 뒤 지난 시간
        private Transform cameraTransform;

        #region UnityMethod

        private void Awake()
        {
            Block = new MaterialPropertyBlock();
            cameraTransform = Camera.main.transform;
        }

        private void OnEnable()
        {
            Timer = 0f;
            UpdateView();
        }

        private void LateUpdate()
        {
            Timer += WorldClock.Instance.DeltaTime;
            UpdateView();
        }

        #endregion

        // 자리를 옮긴 뒤, 켜기 전에 부른다 : 지금 카메라 쪽을 보게 하고 바닥 높이를 잰다
        protected void Place()
        {
            transform.rotation = Quaternion.LookRotation(transform.position - cameraTransform.position);
            Tile tile = MapGrid.Instance.Grid.GetTileOrNull(transform.position);
            Block.SetFloat(GroundHeightId, tile != null ? tile.GroundHeight : transform.position.y - 1f);
        }

        // 셰이더에 시각 넣기
        protected abstract void SetTimes();

        private void UpdateView()
        {
            SetTimes();
            view.SetPropertyBlock(Block);
        }
    }
}
