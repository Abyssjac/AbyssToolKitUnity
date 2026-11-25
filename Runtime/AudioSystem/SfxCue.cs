using JackyUtility;
using UnityEngine;

namespace Abyss.Audio
{
    [CreateAssetMenu(menuName = "AllProperties/SfxCue", fileName = "Sfx_")]
    public sealed class SfxCue : EnumStringKeyedProperty<Key_Sfx>
    {
        [SerializeField] private AudioClip[] clips = new AudioClip[0];
        [SerializeField] private AudioBus bus = AudioBus.UI;
        [SerializeField, Range(0, 1)] private float volume = 0.75f;
        [SerializeField] private Vector2 pitchRange = Vector2.one;
        [SerializeField] private bool loop;
        [SerializeField, Range(0, 1)] private float spatialBlend;
        [SerializeField, Min(0.01f)] private float minDistance = 1;
        [SerializeField, Min(0.01f)] private float maxDistance = 20;
        [SerializeField] private int priority;
        [SerializeField, Min(0)] private float cooldown = 0.035f;
        [SerializeField, Min(1)] private int maxConcurrent = 4;
        public AudioBus Bus => bus;
        public float Volume => volume;
        public bool Loop => loop;
        public float SpatialBlend => spatialBlend;
        public float MinDistance => minDistance;
        public float MaxDistance => Mathf.Max(minDistance, maxDistance);
        public int Priority => priority;
        public float Cooldown => cooldown;
        public int MaxConcurrent => Mathf.Max(1, maxConcurrent);
        public float RandomPitch => Random.Range(Mathf.Clamp(Mathf.Min(pitchRange.x, pitchRange.y), 0.1f, 3),
            Mathf.Clamp(Mathf.Max(pitchRange.x, pitchRange.y), 0.1f, 3));
        internal AudioClip PickClip()
        {
            if (clips == null || clips.Length == 0) return null;
            int start = Random.Range(0, clips.Length);
            for (int i = 0; i < clips.Length; i++)
                if (clips[(start + i) % clips.Length] != null) return clips[(start + i) % clips.Length];
            return null;
        }
    }
}
