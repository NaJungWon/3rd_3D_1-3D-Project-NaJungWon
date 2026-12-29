using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PROJECT3D
{
    // 증강 선택창의 카드 한 장
    // BS Project처럼 카드마다 오브젝트를 만들지 않고, 3장을 재사용하면서 Bind로 내용만 바꾼다
    public class AugmentCardUI : MonoBehaviour
    {
        [SerializeField] private GameObject[] cardCase; //AugmentType 순서. 0: 무기 1: 능력치 2: 특수
        [SerializeField] private Button button;
        [SerializeField] private Image[] cardIcon; //케이스와 동일
        [SerializeField] private Image arousalEffect; //진화시 카드장식
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private GameObject newText; // 새로 추가 : 처음 고르는 증강일 때만 켜는 "New!" 표시
        [SerializeField] private Button rerollButton; // 새로 추가 : 카드 아래 리롤 버튼 (테스트용. 횟수 제한 없음)

        // ===== 새로 추가 : 무기 태그 (나무 명판 = 타겟팅, 색 리본 = 무기특성) =====
        [Header("무기 태그 (무기 카드에서만 켠다)")]
        [SerializeField] private GameObject weaponTag;       // 명판 + 리본 + 구분선 묶음
        [SerializeField] private HoverNoteUI targetingNote;  // 명판에 마우스를 올리면 나오는 설명 쪽지
        [SerializeField] private Image targetingIcon;
        [SerializeField] private TMP_Text targetingText;
        [SerializeField] private Sprite[] targetingIcons;    // TargetingType 순서 (0번 None은 비워 둔다)
        [SerializeField] private Image traitRibbon;
        [SerializeField] private Image traitIcon;
        [SerializeField] private TMP_Text traitText;
        [SerializeField] private Sprite[] traitRibbons;      // WeaponTraitType 순서 (0번 None은 비워 둔다)
        [SerializeField] private Sprite[] traitIcons;        // 위와 같은 순서
        // ===== 새로 추가 끝 =====

        // ===== 새로 추가 : 카드 이펙트 (Eric VFX Studio 카드 이펙트) =====
        // [변경] 코드에서 만들고 크기 맞추던 방식 → 카드 프리팹 안에 미리 넣어 둔 이펙트 오브젝트를 바로 연결 (크기 / 위치 / 정렬은 프리팹에서)
        [Header("카드 이펙트 (카드 프리팹 안의 자식)")]
        [SerializeField] private ParticleSystem appearEffect; // 카드 등장 : FX_CardFlash_B
        [SerializeField] private ParticleSystem idleEffect;   // 카드 기본 (반복) : FX_CardRimStar_B
        [SerializeField] private ParticleSystem selectEffect; // 카드 선택 : FX_CardFlare_B
        // ===== 새로 추가 끝 =====

        #region 외부 설정

        #region 카드 이펙트

        // 새로 추가 : 카드가 나타날 때 (등장 번쩍 + 기본 반복 이펙트 시작)
        public void PlayAppearEffect()
        {
            if (selectEffect != null) selectEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // 지난번 선택 이펙트 지우기 (Play On Awake로 켜진 것도)

            Restart(appearEffect);
            Restart(idleEffect);
        }

        // 새로 추가 : 카드를 골랐을 때 (선택 이펙트)
        public void PlaySelectEffect()
        {
            Restart(selectEffect);
        }

        // 새로 추가 : 선택 이펙트가 아직 재생 중인지 (반복하는 자식은 빼고, 한 번만 도는 파티클이 하나라도 남아 있으면 true)
        public bool IsSelectEffectPlaying()
        {
            if (selectEffect == null) return false;

            ParticleSystem[] systems = selectEffect.GetComponentsInChildren<ParticleSystem>();
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i].main.loop) continue;
                if (systems[i].IsAlive(false)) return true;
            }
            return false;
        }

        // 새로 추가 : 이펙트 전부 끄기 (선택창이 닫힐 때)
        public void StopEffects()
        {
            if (appearEffect != null) appearEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (idleEffect != null) idleEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (selectEffect != null) selectEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        #endregion

        #region 카드 내용

        // 새로 추가 : 리롤 버튼을 눌렀을 때 할 일 (선택창이 이 카드 번호로 넣어준다)
        public void SetReroll(Action onReroll)
        {
            if (rerollButton == null) return;
            rerollButton.onClick.RemoveAllListeners();
            rerollButton.onClick.AddListener(() => onReroll());
        }

        // 데이터를 받아 카드를 채운다. 클릭하면 onClicked로 자기 데이터를 넘겨준다
        public void Bind(AugmentOffer offer, Action<AugmentOffer> onClicked)
        {
            AugmentDef def = offer.Def;
            
            // 증강 타입에 맞는 카드 테두리만 켠다
            for (int i = 0; i < cardCase.Length; i++)
            {
                cardCase[i].SetActive(i == (int)def.Type);
                cardIcon[i].sprite = def.Sprite;
            }
            
            // [변경] 특화 카드는 무기 이름 대신 특화 이름
            nameText.text = offer.Spec != null ? offer.Spec.Name : def.Name;

            if (offer.Kind == OfferKind.Arousal)
                descriptionText.text = def.ArousalDescription;
            else if (offer.Kind == OfferKind.Spec) // 새로 추가 : 특화 카드
                descriptionText.text = offer.Spec.Description;
            else if (offer.Kind == OfferKind.SpecEvolve) // 새로 추가
                descriptionText.text = offer.Spec.EvolveDescription;
            else if (offer.Kind == OfferKind.LevelUp)
                descriptionText.text = GetLevelUpStatText(offer.Target); // [변경] 레벨업은 설명 없이 바뀌는 수치만
            else
                descriptionText.text = def.Description;

            BindWeaponTag(def); // 새로 추가 : 타겟팅 / 무기특성

            levelText.text = GetLevelText(offer);
            if (newText != null) newText.SetActive(offer.Kind == OfferKind.New); // 새로 추가 : 카드 3장을 재사용하니 매번 켜고 끈다

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClicked(offer));
        }

        // 새로 추가 : 카드 / 리롤 버튼 클릭 막기 (선택 이펙트가 도는 동안 다시 못 누르게)
        public void SetInteractable(bool interactable)
        {
            button.interactable = interactable;
            if (interactable == false) targetingNote.Hide(); // 새로 추가 : 카드를 고르면 쪽지도 끈다
            if (rerollButton != null) rerollButton.interactable = interactable;
        }

        #endregion

        #endregion

        #region 내부 설정

        #region 카드 이펙트

        // 처음부터 다시 재생
        private void Restart(ParticleSystem effect) // 새로 추가
        {
            if (effect == null) return;
            effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            effect.Play(true);
        }

        #endregion

        #region 카드 내용

        // ===== 새로 추가 : 무기 태그 =====
        private void BindWeaponTag(AugmentDef def)
        {
            targetingNote.Hide(); // 카드를 재사용하니 지난 쪽지를 끄고 시작

            bool isWeapon = def.Type == AugmentType.Weapon;
            weaponTag.SetActive(isWeapon);
            if (isWeapon == false) return;

            ITargetingStrategy targeting = TargetingFactory.Get(def.Targeting);
            targetingIcon.sprite = targetingIcons[(int)def.Targeting];
            targetingText.text = targeting.Name;
            targetingNote.SetText($"{targeting.Name} 우선", targeting.Description);

            traitRibbon.gameObject.SetActive(def.WeaponTrait != WeaponTraitType.None);
            traitRibbon.sprite = traitRibbons[(int)def.WeaponTrait];
            traitIcon.sprite = traitIcons[(int)def.WeaponTrait];
            traitText.text = GetTraitName(def.WeaponTrait);
        }

        private string GetTraitName(WeaponTraitType trait)
        {
            switch (trait)
            {
                case WeaponTraitType.Firepower: return "화력";
                case WeaponTraitType.Utility:   return "유틸";
                case WeaponTraitType.Control:   return "제어";
                default:                        return "";
            }
        }
        // ===== 새로 추가 끝 =====

        private string GetLevelText(AugmentOffer offer)
        {
            if (offer.Kind == OfferKind.New) return ""; // [변경] "NEW" 글자 대신 newText 오브젝트를 켠다
            if (offer.Kind == OfferKind.LevelUp) return $"Lv.{offer.Target.Level} → {offer.Target.Level + 1}";
            if (offer.Kind == OfferKind.Arousal) return "진화!";
            if (offer.Kind == OfferKind.Spec) return "1차 → 2차";       // 새로 추가
            if (offer.Kind == OfferKind.SpecEvolve) return "2차 → 3차"; // 새로 추가
            return "";
        }

        // ===== 새로 추가 : 레벨업 카드의 수치 변화 (예 : 공격력 10 → 15) =====
        // 지금 레벨과 다음 레벨의 레벨 데이터(augmentLevels.tsv)를 비교해서, 값이 바뀌는 스탯만 한 줄씩
        // 스탯 이름 / 단위는 스탯 창(PlayerStatPanel)과 같은 것을 쓴다
        private string GetLevelUpStatText(OwnedAugment target)
        {
            if (target == null || target.Level >= target.MaxLevel) return "";

            AugmentLevelTable levelTable = TableLoader.Instance.AugmentLevelTable;
            StatClass now = levelTable.Get(target.Def.ID, target.Level).AugmentLevelStat;
            StatClass next = levelTable.Get(target.Def.ID, target.Level + 1).AugmentLevelStat;

            string result = "";
            for (int i = 1; i < (int)StatType.Count; i++) // 0번 None은 건너뛴다
            {
                StatType type = (StatType)i;
                float nowValue = now.Get(type);
                float nextValue = next.Get(type);
                if (Mathf.Approximately(nowValue, nextValue)) continue; // 안 바뀌는 스탯은 안 보여준다

                if (result != "") result += "\n"; // [변경] 설명 없이 수치만 쓰니까 첫 줄은 줄바꿈 없이
                result += $"{PlayerStatPanel.GetStatName(type)} {PlayerStatPanel.GetStatValueText(type, nowValue)} → {PlayerStatPanel.GetStatValueText(type, nextValue)}";
            }

            if (result == "") result = GetNextChangeText(target, now); // 새로 추가 : 이번 레벨에 바뀌는 수치가 없으면 빈칸 대신
            return result;
        }

        // 새로 추가 : 이번 레벨업에 바뀌는 수치가 없을 때 (예 : 투사체 1 → 1) 언제 늘어나는지 알려준다
        private string GetNextChangeText(OwnedAugment target, StatClass now)
        {
            AugmentLevelTable levelTable = TableLoader.Instance.AugmentLevelTable;
            for (int level = target.Level + 2; level <= target.MaxLevel; level++)
            {
                StatClass later = levelTable.Get(target.Def.ID, level).AugmentLevelStat;
                for (int i = 1; i < (int)StatType.Count; i++)
                {
                    StatType type = (StatType)i;
                    if (Mathf.Approximately(now.Get(type), later.Get(type))) continue;

                    string statName = PlayerStatPanel.GetStatName(type);
                    return $"{statName} {PlayerStatPanel.GetStatValueText(type, now.Get(type))} 유지\nLv.{level}에 {PlayerStatPanel.GetStatValueText(type, later.Get(type))}로 증가";
                }
            }
            return "";
        }
        // ===== 새로 추가 끝 =====

        #endregion

        #endregion
    }
}