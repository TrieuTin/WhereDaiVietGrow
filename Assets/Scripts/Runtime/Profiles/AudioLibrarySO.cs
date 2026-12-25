using UnityEngine;

namespace WhereKingdomsGrow.Runtime.Profiles
{
    /// <summary>
    /// Swappable Audio Library!
    /// Assign your own Vietnamese folk music (đàn tranh / sáo trúc) or custom SFX AudioClips here.
    /// Any unassigned slot automatically falls back to gentle procedural audio synthesis.
    /// </summary>
    [CreateAssetMenu(menuName = "Where Kingdoms Grow/Audio Library", fileName = "AudioLibrary")]
    public class AudioLibrarySO : ScriptableObject
    {
        [Header("Ambient & Music (Optional Overrides)")]
        public AudioClip CozyVillageMusic;
        public AudioClip AmbientWindLoop;
        public AudioClip AmbientRainLoop;

        [Header("Seasonal Vietnamese Folk Music (Optional Overrides)")]
        public AudioClip SpringFolkMusic;
        public AudioClip SummerFolkMusic;
        public AudioClip AutumnFolkMusic;
        public AudioClip WinterFolkMusic;
        public AudioClip FestivalMusic;

        [Header("SFX (Optional Overrides)")]
        public AudioClip WoodChopSfx;
        public AudioClip GatherSfx;
        public AudioClip CraftSfx;
        public AudioClip HarvestSfx;
        public AudioClip BuildCompleteSfx;
        public AudioClip PlaceRoadSfx;
        public AudioClip TierUpChimeSfx;
        public AudioClip EventChimeSfx;
        public AudioClip RallyDrumSfx;
        public AudioClip ArrowShotSfx;
    }
}
