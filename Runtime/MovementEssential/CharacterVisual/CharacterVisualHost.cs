using JackyUtility;
using UnityEngine.Serialization;
using System;
using UnityEngine;

namespace Abyss.CharacterVisual
{
    [DisallowMultipleComponent]
    public sealed class CharacterVisualHost : MonoBehaviour
    {
        [PropertyDatabaseLink(typeof(CharacterVisualDatabase))] public string profileId;
        [SerializeField,HideInInspector,FormerlySerializedAs("profile")] CharacterVisualProperty legacyProfile;
        public CharacterVisualProperty profile=>PropertyDatabaseManager.Instance!=null?PropertyDatabaseManager.Instance.GetDatabase<CharacterVisualDatabase>()?.GetById(profileId):null;
        public Transform visualRoot;
        public event Action Changed;
        public Animator Animator => visualRoot!=null?visualRoot.GetComponentInChildren<Animator>(true):null;
        void Awake() { Bind(); }
        public void Bind()
        {
            var animator=Animator;
            if(animator==null)return;
            animator.applyRootMotion=false;
            var bridge=GetComponent<PlayerAnimationController>();
            if(bridge!=null)bridge.BindAnimator(animator);
            Changed?.Invoke();
        }
        public void SetVisible(bool value)
        {
            if(visualRoot!=null)visualRoot.gameObject.SetActive(value);
        }
    }
}
