using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PROJECT3D
{
    // 인게임 우측 하단 캐릭터 정보 (집중포화 방식)
    // 캐릭터 아이콘 - 레벨 - 체력 - 패시브 - E/Q 스킬 - 무기 증강 - 능력치 증강
    public class PlayerInfoUI : MonoBehaviour
    {
        [SerializeField] private Image playerIcon;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private Image hpBar;       // Image Type = Filled
        [SerializeField] private TMP_Text hpText;
        [SerializeField] private HealthBarTrail hpTrail; // 새로 추가 : 잔상 · 저체력 테두리 (없으면 예전처럼 바로 채움)
        [SerializeField] private RectTransform shieldBar; // 새로 추가 : 체력바 위에 겹치는 보호막 구간 (체력바의 자식)

        [Header("아이콘 칸")]
        [SerializeField] private HudSlotUI passiveSlot;
        [SerializeField] private HudSlotUI[] skillSlots;   // 0 : E, 1 : Q
        [SerializeField] private HudSlotUI[] weaponSlots;
        [SerializeField] private HudSlotUI[] abilitySlots;

        [Header("조준점")] // [변경]
        [SerializeField] private GameObject crosshair; // 새로 추가 : 화면 중앙 조준점 (조준 스킬로 줌인한 동안에만 켠다)

        private Player player;
        private PlayerController controller; // 새로 추가 : 조준 중인지 확인용
        private UnitSkill[] skills = new UnitSkill[2]; // 쿨타임 표시용 (0 : E, 1 : Q)

        #region UnityMethod

        private void Update()
        {
            if (player == null) return;

            // 체력
            int hp = player.Stat.Hp;
            int maxHp = player.Stat.unitStat.MaxHp;
            if (hpTrail != null) hpTrail.SetValue(hp, maxHp);          // [변경] 잔상 바가 메인 바까지 그린다
            else if (maxHp > 0) hpBar.fillAmount = (float)hp / maxHp;
            int shield = player.Shield.Total; // 새로 추가
            UpdateShieldBar(hp, maxHp, shield);
            if (shield > 0) hpText.SetText($"{hp} / {maxHp} (+{shield})"); // 새로 추가
            else hpText.SetText($"{hp} / {maxHp}");

            // 스킬 쿨타임
            for (int i = 0; i < skills.Length; i++)
            {
                if (skills[i] != null) skillSlots[i].SetCooldown(skills[i].CooldownRemain, skills[i].Cooldown); // [변경] 전체 시간도 넘겨서 원형 덮개 비율
            }

            // 새로 추가 : 패시브 쿨타임 (처치 회복 등 쿨타임 있는 패시브만. 없으면 Cooldown = 0이라 덮개 없음)
            if (controller != null && controller.Passive != null)
                passiveSlot.SetCooldown(controller.Passive.CooldownRemain, controller.Passive.Cooldown);

            // 새로 추가 : 조준점은 줌인(조준) 중에만
            if (crosshair != null && controller != null)
            {
                bool isAiming = controller.IsAiming;
                if (crosshair.activeSelf != isAiming) crosshair.SetActive(isAiming);
            }
        }

        private void OnDestroy()
        {
            if (AugmentManager.IsInitialized)
                AugmentManager.Instance.OnAugmentChanged -= RefreshAugments;
            if (controller != null) controller.OnSkillsChanged -= RefreshSkills; // 새로 추가
        }

        #endregion

        #region 외부 설정

        public void Init(Player player)
        {
            this.player = player;
            UnitDef def = player.unitDef;

            playerIcon.sprite = def.Sprite;
            SetLevel(1); // 레벨 시스템이 생기면 거기서 호출

            // [변경] 패시브 / E / Q 칸은 RefreshSkills로 (특화로 스킬이 바뀌면 다시 그린다)
            controller = player.GetComponent<PlayerController>(); // [변경] 지역 변수 → 필드 (Update에서 조준 확인)
            if (crosshair != null) crosshair.SetActive(false);   // 새로 추가 : 처음엔 조준점 숨김
            controller.OnSkillsChanged += RefreshSkills;
            RefreshSkills();

            // 증강은 바뀔 때마다 다시 그린다
            AugmentManager.Instance.OnAugmentChanged += RefreshAugments;
            RefreshAugments();
        }

        public void SetLevel(int level)
        {
            levelText.SetText(level.ToString());
        }

        #endregion

        #region 내부 설정

        // 새로 추가 : 보호막은 지금 체력 바로 오른쪽에 이어서 그린다
        //  체력이 많아 오른쪽 자리가 모자라면 끝에 맞춰 왼쪽으로 겹친다 (체력이 가득이어도 보이게)
        private void UpdateShieldBar(int hp, int maxHp, int shield)
        {
            if (shieldBar == null) return;

            bool isVisible = shield > 0 && maxHp > 0;
            if (shieldBar.gameObject.activeSelf != isVisible) shieldBar.gameObject.SetActive(isVisible);
            if (isVisible == false) return;

            float end = Mathf.Min(1f, (float)(hp + shield) / maxHp);
            float start = Mathf.Max(0f, end - (float)shield / maxHp);
            shieldBar.anchorMin = new Vector2(start, 0f);
            shieldBar.anchorMax = new Vector2(end, 1f);
        }

        #region 스킬 칸

        // 새로 추가 : 패시브 / E / Q 칸을 지금 스킬로 다시 그린다
        private void RefreshSkills()
        {
            // 패시브 (레벨 칸 없음)
            if (controller.PassiveDef != null) passiveSlot.SetIcon(controller.PassiveDef.Icon);
            else passiveSlot.SetEmpty();
            passiveSlot.SetCooldown(0f);

            skills[0] = controller.UnitESkill;
            skills[1] = controller.UnitQSkill;
            SetSkillSlot(skillSlots[0], controller.ESkillDef, "E");
            SetSkillSlot(skillSlots[1], controller.QSkillDef, "Q");
            if (controller.IsQLocked) skillSlots[1].SetLocked();
        }

        // [변경] keyText 추가 : 스킬 칸의 레벨 글자는 키(E/Q)로 고정
        private void SetSkillSlot(HudSlotUI slot, SkillDef skillDef, string keyText)
        {
            if (skillDef == null) slot.SetEmpty();
            else
            {
                slot.SetIcon(skillDef.Icon);
                slot.SetCooldown(0f);
            }

            slot.SetLevelText(keyText); // [변경] HideLevel() → E/Q 글자 (스킬이 없어도 키는 표시)
        }

        #endregion

        #region 증강 칸

        // 보유 증강을 무기 칸 / 능력치 칸에 앞에서부터 채운다
        private void RefreshAugments()
        {
            int weaponIndex = 0;
            int abilityIndex = 0;

            for (int i = 0; i < AugmentManager.Instance.OwnedAugments.Count; i++)
            {
                OwnedAugment owned = AugmentManager.Instance.OwnedAugments[i];

                if (owned.Def.Type == AugmentType.Weapon && weaponIndex < weaponSlots.Length)
                {
                    SetAugmentSlot(weaponSlots[weaponIndex], owned);
                    weaponIndex++;
                }
                else if (owned.Def.Type == AugmentType.Ability && abilityIndex < abilitySlots.Length)
                {
                    SetAugmentSlot(abilitySlots[abilityIndex], owned);
                    abilityIndex++;
                }
            }

            // 남은 칸은 비운다
            for (int i = weaponIndex; i < weaponSlots.Length; i++) weaponSlots[i].SetEmpty();
            for (int i = abilityIndex; i < abilitySlots.Length; i++) abilitySlots[i].SetEmpty();
        }

        private void SetAugmentSlot(HudSlotUI slot, OwnedAugment owned)
        {
            slot.SetIcon(owned.Def.Sprite);
            slot.SetCooldown(0f);

            // [변경] 특화가 있는 직업의 직업 무기는 레벨 대신 단계 (1차 / 2차 / 3차)
            AugmentManager manager = AugmentManager.Instance;
            if (manager.Spec.HasSpec && owned == manager.ClassWeapon) slot.SetLevelText($"{manager.Spec.Stage}차");
            else slot.SetLevel(owned.Level);
        }

        #endregion

        #endregion
    }
}
