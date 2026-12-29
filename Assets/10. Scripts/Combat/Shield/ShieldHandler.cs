using System.Collections.Generic;
using UnityEngine;

namespace PROJECT3D
{
    // 시간제 보호막 하나
    public class ShieldBuff
    {
        public string Key;        // 보호막 종류 (같은 스킬이 다시 걸면 새것으로 바꾼다)
        public int    Amount;     // 남은 양
        public float  RemainTime; // 남은 시간
    }

    // 걸려 있는 보호막 관리 (Player.Shield)
    //  - 보호막마다 양과 남은 시간을 따로 센다. 시간이 끝나면 남은 양과 상관없이 사라진다
    //  - 다른 종류끼리는 합쳐서 막는다. 최대치는 없다
    //  - 피해는 먼저 사라질 보호막부터 깎는다
    public class ShieldHandler
    {
        private readonly List<ShieldBuff> shields = new List<ShieldBuff>();

        public int  Total     { get; private set; } // 지금 막을 수 있는 양의 합 (체력바 표시용)
        public bool HasShield => Total > 0;

        #region 외부 설정

        public void Add(string key, int amount, float duration)
        {
            if (amount <= 0 || duration <= 0f) return;

            ShieldBuff shield = shields.Find(x => x.Key == key);
            if (shield == null)
            {
                shield = new ShieldBuff { Key = key };
                shields.Add(shield);
            }
            shield.Amount = amount;
            shield.RemainTime = duration;
            UpdateTotal();
        }

        public void Clear()
        {
            shields.Clear();
            Total = 0;
        }

        // 시간 진행 (일시정지 중에는 deltaTime이 0)
        public void Tick(float deltaTime)
        {
            if (shields.Count == 0) return;

            for (int i = shields.Count - 1; i >= 0; i--)
            {
                shields[i].RemainTime -= deltaTime;
                if (shields[i].RemainTime <= 0f) shields.RemoveAt(i);
            }
            UpdateTotal();
        }

        // 보호막으로 막고 남은 피해를 돌려준다
        public int Absorb(int damage)
        {
            while (damage > 0 && shields.Count > 0)
            {
                ShieldBuff shield = FindFirstToEnd();
                int blocked = Mathf.Min(damage, shield.Amount);
                shield.Amount -= blocked;
                damage -= blocked;
                if (shield.Amount <= 0) shields.Remove(shield);
            }
            UpdateTotal();
            return damage;
        }

        #endregion

        #region 내부 설정

        // 가장 먼저 사라질 보호막
        private ShieldBuff FindFirstToEnd()
        {
            ShieldBuff first = shields[0];
            for (int i = 1; i < shields.Count; i++)
            {
                if (shields[i].RemainTime < first.RemainTime) first = shields[i];
            }
            return first;
        }

        private void UpdateTotal()
        {
            Total = 0;
            for (int i = 0; i < shields.Count; i++) Total += shields[i].Amount;
        }

        #endregion
    }
}
