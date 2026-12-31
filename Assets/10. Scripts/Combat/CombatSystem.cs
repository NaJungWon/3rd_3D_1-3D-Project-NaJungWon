using System;
using System.Collections.Generic;
using UnityEngine;

namespace PROJECT3D
{
    public class CombatSystem : MonoBehaviour
    {
        // [변경] 삭제 : maxEventsPerFrame(읽는 곳 없음), enemyLayer / EnemyMask(콜라이더 판정 시절 값. 지금은 EnemyRegistry로 찾는다)
        public static CombatSystem Instance { get; private set; }

        [SerializeField] private float critMultiplier = 1.5f; // 새로 추가 : 치명타 데미지 배율

        public event Action<CombatEvent> OnCombatEvent;
        public event Action<HealEvent> OnHealEvent;

        // [변경] 삭제 : monsterDic (콜라이더 → 몹 사전. EnemyRegistry로 대체됨)
        private readonly Queue<InGameEvent> inGameEventQueue = new Queue<InGameEvent>();

        #region UnityMethod

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning($"{name}: CombatSystem이 이미 있습니다. 이 컴포넌트는 쓰지 않습니다");
                enabled = false;
                return;
            }

            Instance = this;
        }

        private void Update()
        {
            int count = inGameEventQueue.Count;

            for (int i = 0; i < count; i++)
            {
                var inGameEvent = inGameEventQueue.Dequeue();

                if (inGameEvent.Receiver is UnityEngine.Object receiverObject && 
                    receiverObject == null) continue;

                switch (inGameEvent.Type)
                {
                    case InGameEvent.EventType.Combat:
                        var combatEvent = inGameEvent as CombatEvent;
                        int hpBefore = GetHp(combatEvent.Receiver); // 새로 추가
                        inGameEvent.Receiver.TakeDamage(combatEvent);
                        ApplyLifeSteal(combatEvent, hpBefore); // 새로 추가
                        OnCombatEvent?.Invoke(combatEvent);
                        break;
                    case InGameEvent.EventType.Heal:
                        var healEvent = inGameEvent as HealEvent;
                        inGameEvent.Receiver.TakeHeal(healEvent);
                        OnHealEvent?.Invoke(healEvent);
                        break;
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        #endregion

        #region 외부 설정

        // 데미지 보내기 창구
        public void SendDamage(CombatEntity sender, CombatEntity receiver, int damage, Vector3 hitPosition, float lifeStealRate = 0f) // [변경] 흡혈률
        {
            if (sender == null || receiver == null)
            {
                Debug.LogWarning($"[CombatSystem] : sender 존재 여부 : {sender != null}, receiver 존재 여부 : {receiver != null}");
                return;
            }
            
            // 치명타 처리
            bool isCritical = false;
            float critChance = sender.BaseStat.unitStat.CritChance; // [변경] 변수로 분리
            if (sender is Player player && receiver.Status.HasAnyDebuff()) critChance += player.DebuffCritChance; // 새로 추가 : 디버프 걸린 적 추가 치명타 (검귀)
            if (UnityEngine.Random.Range(0f, 100f) < critChance)
            {
                isCritical = true;
                damage = Mathf.RoundToInt(damage * critMultiplier);
            }

            CombatEvent combatEvent = new CombatEvent();
            combatEvent.Sender = sender;
            combatEvent.Receiver = receiver;
            combatEvent.Damage = damage;
            combatEvent.HitPosition = hitPosition;
            combatEvent.IsCritical = isCritical; // 새로 추가
            combatEvent.LifeStealRate = lifeStealRate; // 새로 추가

            AddInGameEvent(combatEvent);
        }

        public void AddInGameEvent(InGameEvent inGameEvent)
        {
            inGameEventQueue.Enqueue(inGameEvent);
        }

        #endregion

        #region 내부 설정

        // ===== 새로 추가 : 흡혈 =====
        // 맞기 전 체력 - 맞은 뒤 체력 = 실제로 깎은 체력 (몹 체력을 넘는 피해는 세지 않는다)
        private void ApplyLifeSteal(CombatEvent combatEvent, int hpBefore)
        {
            if (combatEvent.LifeStealRate <= 0f) return;
            if (combatEvent.Sender is Player player == false) return;

            int lostHp = hpBefore - GetHp(combatEvent.Receiver);
            if (lostHp > 0) player.ApplyLifeSteal(lostHp * combatEvent.LifeStealRate);
        }

        private int GetHp(IDamageable target)
        {
            if (target is CombatEntity entity) return entity.BaseStat.Hp;
            return 0;
        }
        // ===== 새로 추가 끝 =====

        #endregion
    }
}
