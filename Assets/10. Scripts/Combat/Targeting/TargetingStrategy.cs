using UnityEngine;

namespace PROJECT3D
{
    // 무기증강이 누구를 먼저 노릴지 (augments.tsv의 Targeting)
    public enum TargetingType
    {
        None,      // 없음 (능력치 / 특수 카드)
        Nearest,   // 근접 : 가장 가까운 적
        Strongest, // 강적 : 최대 체력이 가장 높은 적 (보스 우선)
        Weakest    // 약체 : 남은 체력이 가장 적은 적
    }

    // [Strategy] 사거리 안 여러 적 중 "누구를 때릴지"의 기준
    //  - 기준마다 클래스를 하나씩 만들고, 점수만 매긴다 (점수가 가장 높은 적을 노린다)
    //  - 적을 하나씩 비교하는 반복문은 EnemyRegistry.FindBest에 한 번만 있다 (점수가 같으면 가까운 적)
    //  - 새 기준 추가 : TargetingType 한 줄 + 클래스 하나 + TargetingFactory 한 줄
    public interface ITargetingStrategy
    {
        string Name        { get; } // 카드 명판에 쓰는 짧은 이름
        string Description { get; } // 마우스를 올렸을 때 나오는 설명
        float GetScore(Enemy enemy, Vector3 from);
    }

    public class NearestTargeting : ITargetingStrategy
    {
        public string Name        => "근접";
        public string Description => "가장 가까운 적을 노린다";

        public float GetScore(Enemy enemy, Vector3 from)
        {
            return -(enemy.transform.position - from).sqrMagnitude; // 가까울수록 높은 점수
        }
    }

    public class StrongestTargeting : ITargetingStrategy
    {
        public string Name        => "강적";
        public string Description => "최대 체력이 가장 높은 적을 노린다";

        public float GetScore(Enemy enemy, Vector3 from)
        {
            return enemy.Stat.unitStat.MaxHp;
        }
    }

    public class WeakestTargeting : ITargetingStrategy
    {
        public string Name        => "약체";
        public string Description => "남은 체력이 가장 적은 적을 노린다";

        public float GetScore(Enemy enemy, Vector3 from)
        {
            return -enemy.Stat.Hp; // 적게 남을수록 높은 점수
        }
    }

    // 종류 → 전략. 전략은 들고 있는 값이 없어서 하나씩만 만들어 모두 같이 쓴다
    public static class TargetingFactory
    {
        private static readonly ITargetingStrategy nearest   = new NearestTargeting();
        private static readonly ITargetingStrategy strongest = new StrongestTargeting();
        private static readonly ITargetingStrategy weakest   = new WeakestTargeting();

        public static ITargetingStrategy Get(TargetingType type)
        {
            switch (type)
            {
                case TargetingType.Strongest: return strongest;
                case TargetingType.Weakest:   return weakest;
                default:                      return nearest;
            }
        }
    }
}
