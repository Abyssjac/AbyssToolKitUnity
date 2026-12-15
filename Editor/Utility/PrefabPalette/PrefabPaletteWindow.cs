using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace Abyss.PrefabPalette.Editor
{
    public sealed class PrefabPaletteWindow : EditorWindow
    {
        [Serializable] sealed class ActiveSelection {public List<string> ids=new List<string>();}
        [SerializeField] PrefabPaletteDatabase database;
        [SerializeField] List<string> activeIds=new List<string>();
        [SerializeField] string filter="";
        Vector2 scroll,pressPoint;Ray pressRay;double pressedAt,lastPopup;bool pressed,dragged;
        string LegacyPreference=>"Abyss.PrefabPalette."+Application.dataPath;
        string Preference=>LegacyPreference+".multi."+(database==null?"none":AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(database)));
        public IEnumerable<PrefabPaletteProperty> ActivePalettes=>database==null?Enumerable.Empty<PrefabPaletteProperty>():database.Entries.Where(p=>p!=null&&activeIds.Contains(p.FixedId));
        public PrefabPaletteProperty Active=>ActivePalettes.FirstOrDefault();
        [MenuItem("AbyssTools/PrefabPalette")]
        public static PrefabPaletteWindow Open(){return GetWindow<PrefabPaletteWindow>("Prefab Palette");}
        public void SelectPalette(PrefabPaletteDatabase db,PrefabPaletteProperty palette){SetPalettes(db,palette);}
        public void SetPalettes(PrefabPaletteDatabase db,params PrefabPaletteProperty[] palettes)
        {database=db;activeIds=palettes.Where(p=>p!=null).Select(p=>p.FixedId).Distinct().ToList();Persist();Repaint();}
        void Persist(){EditorPrefs.SetString(Preference,JsonUtility.ToJson(new ActiveSelection{ids=activeIds}));}
        void Restore()
        {
            string saved=EditorPrefs.GetString(Preference,"");
            if(saved.Length>0){var selection=JsonUtility.FromJson<ActiveSelection>(saved);activeIds=selection?.ids??new List<string>();}
            else if(activeIds.Count==0&&database!=null)
            {string id=EditorPrefs.GetString(LegacyPreference,"");var p=database.GetById(id)??database.Entries.FirstOrDefault(x=>x!=null);if(p!=null)activeIds.Add(p.FixedId);}
        }
        void OnEnable()
        {
            minSize=new Vector2(320,320);
            if(database==null){var ids=AssetDatabase.FindAssets("t:PrefabPaletteDatabase");if(ids.Length>0)database=AssetDatabase.LoadAssetAtPath<PrefabPaletteDatabase>(AssetDatabase.GUIDToAssetPath(ids[0]));}
            Restore();SceneView.duringSceneGui+=SceneGUI;Undo.undoRedoPerformed+=Repaint;EditorApplication.projectChanged+=Repaint;
        }
        void OnDisable(){SceneView.duringSceneGui-=SceneGUI;Undo.undoRedoPerformed-=Repaint;EditorApplication.projectChanged-=Repaint;}
        void OnGUI()
        {
            EditorGUI.BeginChangeCheck();var next=(PrefabPaletteDatabase)EditorGUILayout.ObjectField("Database",database,typeof(PrefabPaletteDatabase),false);
            if(EditorGUI.EndChangeCheck()){database=next;activeIds.Clear();Restore();}
            using(new EditorGUI.DisabledScope(database==null))if(GUILayout.Button("Open Database Overview"))JackyUtility.Editor.PropertyDatabaseOverview.PropertyDatabaseOverviewWindow.Open(database);
            if(database==null)return;
            if(!database.ValidateKeys(false))EditorGUILayout.HelpBox("Database contains empty or duplicate keys. Resolve these in Database Overview before placement.",MessageType.Warning);
            filter=EditorGUILayout.TextField("Search palettes",filter);
            EditorGUILayout.Space();EditorGUILayout.LabelField("Active palettes",EditorStyles.boldLabel);
            foreach(var p in database.Entries.Where(p=>p!=null&&p.StringKey.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0))
            {
                bool active=activeIds.Contains(p.FixedId);bool selected=EditorGUILayout.ToggleLeft(p.StringKey+"  ("+p.items.Count+")",active);
                if(active!=selected){if(selected)activeIds.Add(p.FixedId);else activeIds.Remove(p.FixedId);Persist();}
            }
            EditorGUILayout.Space();EditorGUILayout.LabelField("Read-only preview",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Scene: short right-click to create. Close this window to leave palette placement. 2D items require an active surface.",MessageType.None);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var p in ActivePalettes)
            {
                EditorGUILayout.LabelField(p.StringKey,EditorStyles.boldLabel);
                foreach(var item in p.items)
                {
                    EditorGUILayout.BeginHorizontal();Texture preview=item.prefab==null?null:AssetPreview.GetAssetPreview(item.prefab)??AssetPreview.GetMiniThumbnail(item.prefab);
                    GUILayout.Label(preview,GUILayout.Width(36),GUILayout.Height(36));EditorGUILayout.BeginVertical();EditorGUILayout.LabelField(FullPath(p,item));
                    using(new EditorGUI.DisabledScope(true))EditorGUILayout.ObjectField(item.prefab,typeof(GameObject),false);
                    EditorGUILayout.EndVertical();EditorGUILayout.EndHorizontal();
                }
            }
            if(!ActivePalettes.Any())EditorGUILayout.LabelField("Select one or more palettes above.");
            EditorGUILayout.EndScrollView();
        }
        public static string FullPath(PrefabPaletteProperty palette,PrefabPaletteItem item)=>palette.StringKey.Trim().Trim('/')+"/"+(item.menuPath??"").Trim().Trim('/');
        void SceneGUI(SceneView view)
        {
            if(EditorApplication.isPlaying||AuthoringSceneInput.IsCaptured||!ActivePalettes.Any())return;var e=Event.current;
            if(e.type==EventType.MouseDown&&e.button==1){pressed=true;dragged=false;pressPoint=e.mousePosition;pressedAt=EditorApplication.timeSinceStartup;pressRay=HandleUtility.GUIPointToWorldRay(pressPoint);}
            if(pressed&&e.type==EventType.MouseDrag&&(e.mousePosition-pressPoint).sqrMagnitude>16)dragged=true;
            bool release=e.type==EventType.MouseUp&&e.button==1&&pressed&&!dragged&&EditorApplication.timeSinceStartup-pressedAt<.45;
            bool context=e.type==EventType.ContextClick&&!dragged;
            if((release||context)&&EditorApplication.timeSinceStartup-lastPopup>.25)
            {if(!pressed)pressRay=HandleUtility.GUIPointToWorldRay(e.mousePosition);ShowContext(pressRay);lastPopup=EditorApplication.timeSinceStartup;e.Use();pressed=false;}
            if(e.type==EventType.MouseUp&&e.button==1)pressed=false;
        }
        public void ShowContext(Ray ray)
        {
            var menu=new GenericMenu();var used=new HashSet<string>();
            if(database==null||!database.ValidateKeys(false)){menu.AddDisabledItem(new GUIContent("Resolve database key conflicts in Overview"));menu.ShowAsContext();return;}
            foreach(var p in ActivePalettes)foreach(var item in p.items)
            {
                if(string.IsNullOrWhiteSpace(item.menuPath))continue;string path=FullPath(p,item);if(!used.Add(path))continue;var captured=item;
                if(PrefabPlacementService.Resolve(item,ray,0,out var placement,out var adapter))menu.AddItem(new GUIContent(path),false,()=>PrefabPlacementService.Create(captured,placement,adapter));
                else menu.AddDisabledItem(new GUIContent(path+" (no valid placement target)"));
            }
            if(used.Count==0)menu.AddDisabledItem(new GUIContent("No active palette entries"));menu.ShowAsContext();
        }
    }
}
