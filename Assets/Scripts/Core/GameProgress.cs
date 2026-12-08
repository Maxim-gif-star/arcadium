using UnityEngine;

namespace Arcadium
{
    /// <summary>Persistent unlocks + pending arena mode. Stamp: compile-fix-v26 (UTF-8 no BOM).</summary>
    public static class GameProgress
    {
        const string StoryClearKey = "arcadium_story_cleared_v1";

        public enum Mode
        {
            Story = 0,
            Waves = 1
        }

        /// <summary>Set before loading Arena / Boot. Consumed by ArenaDirector.</summary>
        public static Mode PendingMode { get; set; } = Mode.Story;

        public static bool StoryCleared
        {
            get => PlayerPrefs.GetInt(StoryClearKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(StoryClearKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static void MarkStoryCleared()
        {
            StoryCleared = true;
        }
    }
}