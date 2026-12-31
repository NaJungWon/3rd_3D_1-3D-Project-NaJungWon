using UnityEngine;

namespace PROJECT3D
{
    // 검귀 E 2차 연출 : 빗금이 차례로 그어지며 금이 번짐 → 마지막 획에 공간이 한 번에 깨져 조각이 튀어나감 → 잠깐 버팀 → 다시 닫힘
    public class SwordDemonSpaceBreak : SwordDemonSpaceSheet
    {
        private static readonly int TimesId     = Shader.PropertyToID("_Times");
        private static readonly int StepTimesId = Shader.PropertyToID("_StepTimes");
        private static readonly int CrackTimesId = Shader.PropertyToID("_CrackTimes");

        [SerializeField] private float holdTime  = 0.12f; // 깨진 채 버티는 시간
        [SerializeField] private float closeTime = 0.26f; // 닫히는 시간

        private float slashEnd; // 마지막 획을 긋는 시각
        private float openTime; // 다 깨지는 시각 (= 데미지)

        // 켜기 전에 부른다. 스킬의 판정 시각과 같은 값을 받는다
        public void Set(float slashEnd, float openTime)
        {
            this.slashEnd = slashEnd;
            this.openTime = openTime;
            Place();
        }

        protected override void SetTimes()
        {
            Block.SetVector(TimesId, new Vector4(Timer, openTime, 1f, openTime + holdTime));
            Block.SetVector(StepTimesId, new Vector4(slashEnd, openTime - slashEnd, closeTime, 1f)); // 한 번에 깨진다
            Block.SetVector(CrackTimesId, new Vector4(slashEnd * 0.25f, slashEnd - 0.06f)); // 긋는 동안 금이 같이 번진다
        }
    }
}
