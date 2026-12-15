using UnityEngine;
namespace Abyss.PrefabPalette
{
    public enum TransformEditMode { Direct, Locked, Adapted }
    public struct TransformEditRules
    {
        public TransformEditMode position,rotation,scale;
        public TransformEditRules(TransformEditMode p,TransformEditMode r,TransformEditMode s){position=p;rotation=r;scale=s;}
    }
    // Existing authoring components supply these rules; no extra component is required.
    // Only editor clients consume this interface. It never intercepts script Transform writes.
    public interface ITransformEditProvider
    {
        TransformEditRules TransformRules {get;}
        Vector3 EditHandlePosition {get;}
        Quaternion EditHandleRotation {get;}
        Object[] EditUndoTargets {get;}
        void EditMove(Vector3 worldPosition);
        void EditResize(Vector3 factor);
        void RefreshAuthoring();
    }
}
