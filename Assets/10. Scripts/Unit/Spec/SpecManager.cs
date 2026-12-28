using System.Collections.Generic;

namespace PROJECT3D
{
    // 직업 무기 단계 관리 (AugmentManager가 하나 가진다)
    //  - 1차 : 시작 상태 (Q 잠김)
    //  - 2차 : 첫 무기상자. 특화를 골라 무기 / E / 패시브 교체
    //  - 3차 : 둘째 무기상자. 무기 / E / 패시브 진화 + Q 해금
    //  - 그 뒤의 무기상자는 증강상자와 같은 카드
    public class SpecManager
    {
        public const int MaxStage = 3;

        public bool    HasSpec { get; private set; }            // 특화가 있는 캐릭터인지
        public int     Stage   { get; private set; } = 1;       // 지금 단계 (1 ~ 3)
        public SpecDef Current { get; private set; }            // 고른 특화 (1차면 null)

        private Player           player;
        private PlayerController controller;

        #region 외부 설정

        public void Init(Player player)
        {
            this.player = player;
            controller = player.GetComponent<PlayerController>();
            HasSpec = TableLoader.Instance.SpecTable.HasSpec(player.unitDef.ID);
        }

        // 무기상자에서 특화 카드가 나올 차례인지
        public bool HasOffer()
        {
            return HasSpec && Stage < MaxStage;
        }

        // 1차 → 고를 수 있는 특화 전부, 2차 → 고른 특화의 진화 1장
        public List<AugmentOffer> BuildOffers()
        {
            List<AugmentOffer> offers = new List<AugmentOffer>();
            if (HasOffer() == false) return offers;

            if (Stage == 1)
            {
                List<SpecDef> specs = TableLoader.Instance.SpecTable.GetSpecs(player.unitDef.ID);
                for (int i = 0; i < specs.Count; i++) offers.Add(MakeOffer(OfferKind.Spec, specs[i]));
            }
            else
            {
                offers.Add(MakeOffer(OfferKind.SpecEvolve, Current));
            }
            return offers;
        }

        // 2차 : 특화 선택
        public void Select(SpecDef spec)
        {
            Current = spec;
            Stage = 2;
            controller.ApplySpec(Current, Stage);
        }

        // 3차 : 진화
        public void Evolve()
        {
            Stage = 3;
            controller.ApplySpec(Current, Stage);
        }

        #endregion

        #region 내부 설정

        private AugmentOffer MakeOffer(OfferKind kind, SpecDef spec)
        {
            AugmentOffer offer = new AugmentOffer();
            offer.Kind = kind;
            offer.Def = spec.Weapon; // 카드 그림 / 테두리는 무기 것을 쓴다
            offer.Spec = spec;
            return offer;
        }

        #endregion
    }
}
