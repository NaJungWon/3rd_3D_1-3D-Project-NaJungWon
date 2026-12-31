using UnityEngine;

namespace PROJECT3D
{
    // 검귀 Q 연출 : ① 거대한 실금 하나가 그어짐 → ② 실금 주변으로 금이 번짐 → ③ 가운데부터 바깥으로 와장창 깨짐 → 닫힘
    public class SwordDemonSpaceRift : SwordDemonSpaceSheet
    {
        private const int StepCount = 8; // 메시에 정해 둔 깨지는 횟수
        private static readonly int TimesId    = Shader.PropertyToID("_Times");
        private static readonly int StepTimesId = Shader.PropertyToID("_StepTimes");
        private static readonly int CrackTimesId = Shader.PropertyToID("_CrackTimes");

        [SerializeField] private float slashTime = 0.06f;  // 빗금을 긋는 시간
        [SerializeField] private float crackStart = 0.38f; // 금이 번지기 시작하는 시각
        [SerializeField] private float crackEnd  = 0.76f;  // 금이 다 번진 시각 (잠깐 멈췄다가 깨진다)
        [SerializeField] private float breakTime = 0.08f;  // 한 번 깨지는 데 걸리는 시간
        [SerializeField] private float holdTime  = 0.16f;  // 마지막에 다 깨진 채 버티는 시간
        [SerializeField] private float closeTime = 0.32f;  // 닫히는 시간

        private float firstBreak; // 첫 조각이 깨지는 시각 (= 첫 폭발)
        private float lastBreak;  // 마지막 조각이 깨지는 시각 (= 마지막 폭발)

        // 켜기 전에 부른다. 스킬의 첫 폭발 / 마지막 폭발 시각과 같은 값을 받는다
        public void Set(float firstBreak, float lastBreak)
        {
            this.firstBreak = firstBreak;
            this.lastBreak = lastBreak;
            Place();
        }

        protected override void SetTimes()
        {
            float breakGap = (lastBreak - firstBreak) / (StepCount - 1);
            Block.SetVector(TimesId, new Vector4(Timer, firstBreak, breakGap, lastBreak + holdTime));
            Block.SetVector(StepTimesId, new Vector4(slashTime, breakTime, closeTime, StepCount));
            Block.SetVector(CrackTimesId, new Vector4(crackStart, crackEnd));
        }
    }
}
