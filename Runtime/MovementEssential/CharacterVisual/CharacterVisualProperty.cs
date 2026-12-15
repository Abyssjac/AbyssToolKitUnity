using JackyUtility;
using UnityEngine;

namespace Abyss.CharacterVisual
{
    [CreateAssetMenu(menuName="AbyssTools/CharacterVisual/Profile",fileName="CharacterVisual_")]
    public sealed class CharacterVisualProperty : PropertyEntry
    {
        public GameObject visualPrefab;
        public Avatar avatar;
        public RuntimeAnimatorController animatorController;
        [Tooltip("Foot-relative offset. Gameplay root and its scale stay unchanged.")]
        public Vector3 localPosition;
        public Vector3 localEuler;
        public Vector3 localScale=Vector3.one;
        public bool applyControllerSize;
        [Min(.01f)] public float controllerRadius=.5f;
        [Min(.02f)] public float controllerHeight=2;
        public Vector3 controllerCenter;
    }
}
