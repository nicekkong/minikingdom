using MiniKingdom.Core;
using UnityEngine;
using static MiniKingdom.EditorTools.BoardKit;

namespace MiniKingdom.EditorTools
{
    /// <summary>'초원 마을' 판. 마을의 집과 숲, 뒤쪽의 산과 풍차, 앞쪽의 밀밭.</summary>
    static class MeadowBoard
    {
        static MapDef Map => MeadowVillage.Map;

        /// <summary>판을 board 아래에 만들고 카메라가 담을 점을 돌려준다.</summary>
        public static Vector3[] Build(Transform board)
        {
            Ground(board, Map, "road");
            Obstacles(board, Map,
                Castle(Map), HomeWithWell(), HomeWithCrates(),
                Grove(11), Grove(12), Grove(13),
                Rocks(0f), Rocks(140f), Grove(14));
            Scenery(board);
            Entrance(board, Map);
            Details(board, Map, "meadow_details", 20, _ => true);
            return FramePoints(Map);
        }

        // 놀이 범위 바깥의 풍경
        static void Scenery(Transform board)
        {
            Transform parent = Group(board, "Scenery");

            // 뒤쪽: 산과 숲이 배경이 된다.
            Place(parent, "mountain_B_grass_trees", -9.0f, 5.45f, 0f, 1.0f);
            Place(parent, "mountain_A_grass_trees", -7.1f, 5.50f, 60f, 0.95f);
            Place(parent, "trees_A_large", -5.1f, 5.50f, 0f, 0.95f);
            Place(parent, "hills_B_trees", -3.1f, 5.40f, 180f, 1.0f);
            Place(parent, "trees_B_medium", -1.1f, 5.45f, 30f, 0.95f);
            Place(parent, "hills_A", 0.9f, 5.45f, 180f, 1.0f);
            Place(parent, "trees_A_medium", 2.9f, 5.50f, 0f, 0.95f);
            Place(parent, "building_windmill_red", 4.9f, 5.45f, 190f, 1.45f);
            Place(parent, "trees_B_large", 7.0f, 5.50f, 60f, 0.95f);
            Place(parent, "hills_C_trees", 9.0f, 5.45f, 200f, 1.0f);

            // 왼쪽
            Place(parent, "trees_B_small", -9.1f, 1.75f, 0f, 1.0f);
            Place(parent, "hills_C_trees", -9.1f, -1.75f, 90f, 0.95f);
            Place(parent, "rock_single_E", -8.5f, 0.2f, 40f, 1.5f);

            // 오른쪽
            Place(parent, "hills_A_trees", 9.15f, 1.75f, 200f, 0.9f);
            Place(parent, "trees_A_small", 9.1f, -1.75f, 0f, 1.0f);
            Place(parent, "rock_single_E", 8.5f, -0.1f, 120f, 1.5f);

            // 앞쪽: 낮은 것만 두어 길을 가리지 않는다.
            Place(parent, "trees_B_small", -9.0f, -5.45f, 0f, 1.0f);
            Place(parent, "building_grain", -5.0f, -5.35f, 0f, 0.88f);
            Place(parent, "building_grain", -3.0f, -5.35f, 60f, 0.88f);
            Place(parent, "building_grain", -1.0f, -5.35f, 120f, 0.88f);
            Place(parent, "fence_wood_straight", -5.0f, -5.35f, 0f, 1f);
            Place(parent, "fence_wood_straight", -1.0f, -5.35f, 180f, 1f);
            Place(parent, "wheelbarrow", 0.75f, -5.05f, 60f, 1.6f);
            Place(parent, "building_well_blue", 2.9f, -5.2f, 200f, 1.35f);
            Place(parent, "resource_lumber", 3.9f, -4.95f, 35f, 0.95f);
            Place(parent, "rock_single_E", 5.1f, -5.4f, 200f, 1.5f);
            Place(parent, "tree_single_B", 6.7f, -5.3f, 0f, 0.85f);
            Place(parent, "trees_A_small", 9.0f, -5.45f, 120f, 1.0f);
            MakeStatic(parent.gameObject);
        }
    }
}
