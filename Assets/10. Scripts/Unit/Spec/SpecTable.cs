using System.Collections.Generic;
using System.IO;
using Jay.FileIO;
using UnityEngine;

namespace PROJECT3D
{
    // 특화 표 (specs.tsv). 무기 / 스킬 표를 먼저 읽은 뒤에 Load한다
    public class SpecTable
    {
        private const string TableName = "Table/PROJECT3D/specs.tsv";

        private List<SpecDef> specDefs = new List<SpecDef>();

        #region 외부 설정

        // 특화가 있는 캐릭터인지 (없으면 직업 무기 / Q를 예전 방식 그대로 쓴다)
        public bool HasSpec(int unitID)
        {
            return GetSpecs(unitID).Count > 0;
        }

        // 이 캐릭터가 고를 수 있는 특화 목록
        public List<SpecDef> GetSpecs(int unitID)
        {
            List<SpecDef> result = new List<SpecDef>();
            for (int i = 0; i < specDefs.Count; i++)
            {
                if (specDefs[i].UnitID == unitID) result.Add(specDefs[i]);
            }
            return result;
        }

        // 특화로만 얻는 무기인지 (새 증강 카드에 나오지 않게)
        public bool IsSpecWeapon(int augmentID)
        {
            for (int i = 0; i < specDefs.Count; i++)
            {
                if (specDefs[i].Weapon.ID == augmentID) return true;
            }
            return false;
        }

        public void Load(SkillTable skillTable, AugmentTable augmentTable)
        {
            specDefs.Clear();
            string path = Path.Combine(Application.streamingAssetsPath, TableName);
            List<SpecDto> rows = TSVReader.ReadTable<SpecDto>(path);

            for (int i = 0; i < rows.Count; i++)
            {
                SpecDto dto = rows[i];

                SpecDef def = new SpecDef();
                def.ID = dto.ID;
                def.Name = dto.Name;
                def.UnitID = dto.UnitID;
                def.Weapon = augmentTable.GetOrNull(dto.WeaponID);
                def.Passive = skillTable.Get(dto.PassiveSkillID);
                def.ESkill = skillTable.Get(dto.ESkillID);
                def.QSkill = skillTable.Get(dto.QSkillID);
                def.Description = dto.Description;
                def.EvolveDescription = dto.EvolveDescription;

                // 하나라도 없으면 고를 수 없는 특화라서 뺀다
                if (def.Weapon == null || def.Passive == null || def.ESkill == null || def.QSkill == null)
                {
                    Debug.LogWarning($"[SpecTable] {dto.Name} : 무기 / 스킬 번호가 표에 없습니다");
                    continue;
                }
                specDefs.Add(def);
            }
        }

        #endregion
    }
}
