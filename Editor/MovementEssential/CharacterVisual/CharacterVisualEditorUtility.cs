using System;
using System.Linq;
using JackyUtility;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Abyss.CharacterVisual.Editor
{
    public static class CharacterVisualEditorUtility
    {
        public static string Validate(CharacterVisualProperty profile)
        {
            if (profile == null) return "Choose a character Profile.";
            var error = ValidateVisual(profile.visualPrefab, profile.avatar, profile.animatorController);
            if (error != null) return error;
            if (profile.localScale.x <= 0 || profile.localScale.y <= 0 || profile.localScale.z <= 0)
                return "Visual scale must be positive.";
            if (profile.controllerHeight < profile.controllerRadius * 2)
                return "Controller height must be at least twice the radius.";
            return null;
        }

        public static string ValidateVisual(GameObject source, Avatar avatar, RuntimeAnimatorController controller)
        {
            if (source == null) return "Choose a Visual Prefab.";
            if (!PrefabUtility.IsPartOfPrefabAsset(source)) return "Visual must be a prefab/model asset.";
            if (source.GetComponentsInChildren<Renderer>(true).Length == 0) return "Visual has no Renderer.";
            if (source.GetComponentsInChildren<Collider>(true).Length != 0 ||
                source.GetComponentsInChildren<Rigidbody>(true).Length != 0)
                return "Visual contains physics components. Choose the visual child of the gameplay prefab.";
            if (source.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.sharedMesh == null || r.bones.Any(b => b == null)))
                return "Skinned mesh has missing mesh/bone references.";
            if (avatar != null && !avatar.isValid) return "Avatar is invalid. Fix the model Rig import first.";
            if (controller != null && avatar == null) return "Choose the Avatar matching the visual skeleton.";
            return null;
        }

        public static void Apply(GameObject target,CharacterVisualProperty profile,bool applyCollision,bool undo=true)
        {
            var error=Validate(profile);if(error!=null)throw new InvalidOperationException(error);
            if(target==null||target.GetComponent<CharacterController>()==null)throw new InvalidOperationException("Choose a CharacterController gameplay root.");
            if(target.transform.localScale!=Vector3.one)throw new InvalidOperationException("Gameplay root scale must be 1,1,1.");
            if(EditorUtility.IsPersistent(target))throw new InvalidOperationException("Use Apply to Prefab Asset for a persistent target.");
            if(undo)Undo.RegisterFullObjectHierarchyUndo(target,"Apply character visual");
            var host=target.GetComponent<CharacterVisualHost>();if(host==null)host=undo?Undo.AddComponent<CharacterVisualHost>(target):target.AddComponent<CharacterVisualHost>();
            Transform old=host.visualRoot;
            if(old==null)old=target.transform.Find("PlayerVisual");
            if(old==null)old=target.transform.Find("VisualRoot");
            if(old!=null){if(undo)Undo.DestroyObjectImmediate(old.gameObject);else Object.DestroyImmediate(old.gameObject);}
            var root=new GameObject("VisualRoot");if(undo)Undo.RegisterCreatedObjectUndo(root,"Create character visual");root.transform.SetParent(target.transform,false);
            var controller=target.GetComponent<CharacterController>();
            if(applyCollision){controller.height=profile.controllerHeight;controller.radius=profile.controllerRadius;controller.center=profile.controllerCenter;}
            root.transform.localPosition=new Vector3(0,controller.center.y-controller.height*.5f,0)+profile.localPosition;
            root.transform.localRotation=Quaternion.Euler(profile.localEuler);root.transform.localScale=profile.localScale;
            var visual=(GameObject)PrefabUtility.InstantiatePrefab(profile.visualPrefab,root.transform);
            if(undo)Undo.RegisterCreatedObjectUndo(visual,"Instantiate visual");
            foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=target.layer;
            var animator=visual.GetComponentInChildren<Animator>(true);if(animator==null)animator=visual.AddComponent<Animator>();
            if(profile.avatar!=null)animator.avatar=profile.avatar;
            if(profile.animatorController!=null)animator.runtimeAnimatorController=profile.animatorController;
            animator.applyRootMotion=false;
            host.profileId=profile.FixedId;host.visualRoot=root.transform;
            var bridge=target.GetComponent<PlayerAnimationController>();if(bridge==null)bridge=undo?Undo.AddComponent<PlayerAnimationController>(target):target.AddComponent<PlayerAnimationController>();
            if(target.GetComponent<PlayerLocalAnimationDriver>()==null){if(undo)Undo.AddComponent<PlayerLocalAnimationDriver>(target);else target.AddComponent<PlayerLocalAnimationDriver>();}
            host.Bind();
            foreach(var c in target.GetComponentsInChildren<Component>(true))if(c!=null&&PrefabUtility.IsPartOfPrefabInstance(c))PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            EditorUtility.SetDirty(target);EditorUtility.SetDirty(host);EditorUtility.SetDirty(bridge);
            EditorSceneManager.MarkSceneDirty(target.scene);
        }
        public static void ApplyPrefab(string path,CharacterVisualProperty profile,bool collision)
        {
            var root=PrefabUtility.LoadPrefabContents(path);
            try{Apply(root,profile,collision,false);PrefabUtility.SaveAsPrefabAsset(root,path);}
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        public static CharacterVisualProperty Create(CharacterVisualDatabase db,string key,string folder,GameObject source,Avatar avatar,RuntimeAnimatorController controller)
        {
            if(db==null||source==null||!AssetDatabase.IsValidFolder(folder)||!folder.StartsWith("Assets/",StringComparison.Ordinal))throw new ArgumentException("Choose a database, source asset and an existing writable Assets folder.");
            string safe=new string(key.Select(c=>char.IsLetterOrDigit(c)||c=='_'||c=='-'?c:'_').ToArray());
            if(string.IsNullOrWhiteSpace(safe))throw new ArgumentException("StringKey is required.");
            if(db.Entries.Any(p=>p!=null&&string.Equals(p.StringKey,key.Trim(),StringComparison.OrdinalIgnoreCase)))throw new ArgumentException("Duplicate StringKey: "+key);
            string path=AssetDatabase.GenerateUniqueAssetPath(folder+"/"+safe+".asset");
            var profile=(CharacterVisualProperty)PropertyIdentityEditorService.Create(typeof(CharacterVisualProperty),path,key,db);
            profile.visualPrefab=source;profile.avatar=avatar;profile.animatorController=controller;db.Add(profile);EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();return profile;
        }
        public static GameObject SaveVisualWrapper(CharacterVisualProperty profile,string folder)
        {
            var error=Validate(profile);if(error!=null)throw new InvalidOperationException(error);
            if(!AssetDatabase.IsValidFolder(folder)||!folder.StartsWith("Assets/",StringComparison.Ordinal))throw new ArgumentException("Choose a writable Assets folder.");
            var root=new GameObject("Visual_"+profile.StringKey);GameObject asset;
            try
            {
                var child=(GameObject)PrefabUtility.InstantiatePrefab(profile.visualPrefab,root.transform);
                var animator=child.GetComponentInChildren<Animator>(true);if(animator==null)animator=child.AddComponent<Animator>();
                animator.avatar=profile.avatar;animator.runtimeAnimatorController=profile.animatorController;animator.applyRootMotion=false;
                asset=PrefabUtility.SaveAsPrefabAsset(root,AssetDatabase.GenerateUniqueAssetPath(folder+"/Visual_"+profile.name+".prefab"));
            }
            finally{Object.DestroyImmediate(root);}
            Undo.RecordObject(profile,"Set normalized visual prefab");profile.visualPrefab=asset;EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();return asset;
        }
    }
}
