using UnityEngine;

namespace Strefa.Body
{
    /// <summary>Poza dłoni jako asset (parametry jako dane); zmiany w inspektorze działają od razu, także w trakcie gry.</summary>
    [CreateAssetMenu(menuName = "Strefa/Postać/Poza dłoni", fileName = "HandPose")]
    public class HandPosePreset : ScriptableObject
    {
        public HandPose Pose = new HandPose();
    }
}
