using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Beast 평타 단계 표(3-11) <c>Data/BeastMelee.asset</c>을 없을 때만 만들고 PlayerTuning.beastMelee에 잇는다(여러 번 실행해도 같음, 수치는 덮어쓰지 않음).
    /// <see cref="WeaponSetup.Run"/>(Setup Weapons · Setup Test Room)이 부른다. 모델이 없어(평타 · 돌진은 기존 할퀴기 이펙트, 고속화는 화면 UI) 만들 프리팹은 없다.
    /// </summary>
    public static class BeastMeleeSetup
    {
        public const string TablePath = "Assets/Game/Data/BeastMelee.asset";
        private const string TuningPath = "Assets/Game/Data/PlayerTuning.asset";

        public static BeastMeleeTable Ensure()
        {
            var table = AssetDatabase.LoadAssetAtPath<BeastMeleeTable>(TablePath);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<BeastMeleeTable>();
                AssetDatabase.CreateAsset(table, TablePath);
                Debug.Log($"[BeastMeleeSetup] 평타 단계 표를 만듦 {TablePath}");
            }
            var tuning = AssetDatabase.LoadAssetAtPath<PlayerTuning>(TuningPath);
            if (tuning != null && tuning.beastMelee != table)
            {
                tuning.beastMelee = table;
                EditorUtility.SetDirty(tuning);
            }
            AssetDatabase.SaveAssets();
            return table;
        }
    }
}
