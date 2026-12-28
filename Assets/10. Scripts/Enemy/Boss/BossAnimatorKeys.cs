using UnityEngine;

namespace PROJECT3D
{
    // 보스 애니메이터에 이름(문자열)으로 들어가는 값 모음
    //  - 보스는 전이선 없이 상태를 코드에서 직접 재생하므로 대부분 '상태 이름'이다
    //  - 애니메이터 컨트롤러의 이름을 바꾸면 여기와 Editor/Boss.PatternAssetSetup의 StateNames를 같이 고친다
    public static class BossAnimatorKeys
    {
        #region 파라미터

        public static readonly int IsRun = Animator.StringToHash("IsRun"); // 달리기 bool

        #endregion

        #region 상태 : 지상

        public static readonly int Idle  = Animator.StringToHash("Idle");
        public static readonly int Walk  = Animator.StringToHash("Walk");
        public static readonly int Run   = Animator.StringToHash("Run");
        public static readonly int TurnL = Animator.StringToHash("Turn90L");
        public static readonly int TurnR = Animator.StringToHash("Turn90R");
        public static readonly int Roar  = Animator.StringToHash("RoarSpreadFire");

        #endregion

        #region 상태 : 공중 / 착지

        public static readonly int TakeOff       = Animator.StringToHash("TakeOff");                // 이륙 · 재이륙 · 점프
        public static readonly int Fly           = Animator.StringToHash("Fly");                    // 선회 (날갯짓하며 이동)
        public static readonly int FlyStationary = Animator.StringToHash("FlyStationary");          // 공중 대기
        public static readonly int Glide         = Animator.StringToHash("Glide");                  // 날개 펴고 활공
        public static readonly int Falling       = Animator.StringToHash("Falling");                // 떨어지는 중 (반복)
        public static readonly int FlyLanding    = Animator.StringToHash("FlyToLanding");           // 날아오다 착지 (점프 · 내려찍기)
        public static readonly int HoverLanding  = Animator.StringToHash("FlyStationaryToLanding"); // 제자리에서 착지 (발악 포효)

        #endregion

        #region 상태 : 경직 / 사망

        public static readonly int GetHit     = Animator.StringToHash("GetHit1");
        public static readonly int FlyHitFall = Animator.StringToHash("FlyStationaryGetHitToFalling"); // 공중에서 맞고 떨어지기 시작
        public static readonly int LandHit    = Animator.StringToHash("GetHit2");                      // 바닥에 부딪혀 휘청
        public static readonly int Death      = Animator.StringToHash("Death");

        #endregion
    }
}
