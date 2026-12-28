// ===== 새로 추가 : 파일 전체 =====
namespace PROJECT3D
{
    // 장애물이 내 자리나 바로 앞에 소환되면, 밀려나지 않고 "부딪친 것"으로 처리하는 몹 (지금은 돌진 몹)
    //  장애물(GridObstacle)이 솟을 때 주변 몹에게 물어본다
    public interface IObstacleCrasher
    {
        // 부딪쳤으면 멈추고 true → 장애물은 부서진다. false면 다른 몹처럼 밀려난다
        bool TryCrash(GridObstacle obstacle);
    }
}
// ===== 새로 추가 끝 =====
