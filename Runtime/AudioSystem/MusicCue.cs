using JackyUtility;
using UnityEngine;

namespace Abyss.Audio
{
    [CreateAssetMenu(menuName = "AllProperties/MusicCue", fileName = "Music_")]
    public sealed class MusicCue : EnumStringKeyedProperty<Key_Music>
    {
        [SerializeField] private AudioClip clip;
        [SerializeField, Range(0, 1)] private float volume = 0.65f;
        [SerializeField] private bool loop = true;
        [SerializeField] private MusicTransition transition = new MusicTransition(1.2f, 1f);
        public AudioClip Clip => clip;
        public float Volume => volume;
        public bool Loop => loop;
        public MusicTransition Transition => transition;
    }
}
