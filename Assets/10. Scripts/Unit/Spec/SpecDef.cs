namespace PROJECT3D
{
    // 특화 표(specs.tsv) 한 줄
    public class SpecDto
    {
        public int    ID;
        public string Name;
        public int    UnitID;            // 이 특화를 고를 수 있는 캐릭터
        public int    WeaponID;          // 바뀔 무기 (augments.tsv)
        public int    PassiveSkillID;    // 바뀔 패시브 (skills.tsv)
        public int    ESkillID;          // 바뀔 E 스킬 (skills.tsv)
        public int    QSkillID;          // 3차에 열리는 Q 스킬 (skills.tsv)
        public string Description;       // 2차 카드 설명
        public string EvolveDescription; // 3차 카드 설명
    }

    // 특화 하나 (번호를 실제 데이터로 바꿔 둔 것)
    public class SpecDef
    {
        public int        ID;
        public string     Name;
        public int        UnitID;
        public AugmentDef Weapon;
        public SkillDef   Passive;
        public SkillDef   ESkill;
        public SkillDef   QSkill;
        public string     Description;
        public string     EvolveDescription;
    }
}
