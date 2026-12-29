using UnityEngine;
namespace DaggerfallWorkshop.Game
{
    public class QuestSetPieceBossTag : MonoBehaviour
    {
        public string ArcId;
        public string StageId;
        public void Bind(string arcId, string stageId)
        {
            ArcId = arcId ?? string.Empty;
            StageId = stageId ?? string.Empty;
        }
    }
}
