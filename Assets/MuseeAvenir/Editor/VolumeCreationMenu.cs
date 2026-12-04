using UnityEditor;
using UnityEngine;

// Quick creation of trigger volumes: GameObject > Musee Avenir > ..., also in the
// Hierarchy's right-click > Create menu.
//
// A new volume is a 4 x 3 x 4 trigger box standing on the ground under the Scene view's
// centre (its pivot is at floor level, so it sits flat), on the Ignore Raycast layer so
// it never blocks the interaction ray. Right-clicking a Hierarchy object creates it as a
// child of that object, at the same place in the world.
//
// Every volume is drawn in the Scene view as a coloured box with its name, selected or not:
// yellow dialogue, green trigger, blue companion zone, red death, gold win.
static class VolumeCreationMenu
{
    const string Menu = "GameObject/Musee Avenir/";
    const int Priority = 10;
    static readonly Vector3 DefaultSize = new(4f, 3f, 4f);

    static readonly Color DialogueColor = new(1f, 0.85f, 0.2f);
    static readonly Color TriggerColor = new(0.3f, 0.9f, 0.4f);
    static readonly Color CompanionColor = new(0.3f, 0.75f, 1f);
    static readonly Color DeathColor = new(1f, 0.25f, 0.25f);
    static readonly Color WinColor = new(1f, 0.7f, 0.1f);

    // ---------------------------------------------------------------- menu items

    // With a Dialogue Sequence selected in the Project window, the volume plays it.
    [MenuItem(Menu + "Dialogue Volume", false, Priority)]
    static void CreateDialogueVolume(MenuCommand command)
    {
        var dialogue = Selection.activeObject as DialogueSequence;
        var go = CreateVolume(dialogue != null ? $"Dialogue - {dialogue.name}" : "Dialogue Volume", command);
        var trigger = go.AddComponent<DialogueTrigger>();
        if (dialogue != null)
        {
            var so = new SerializedObject(trigger);
            so.FindProperty("dialogue").objectReferenceValue = dialogue;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        Finish(go);
    }

    [MenuItem(Menu + "Trigger Box", false, Priority + 1)]
    static void CreateTriggerBox(MenuCommand command)
    {
        var go = CreateVolume("Trigger Box", command);
        go.AddComponent<TriggerBox>();
        Finish(go);
    }

    // Comes with its CompanionSpot, 2 m up in the middle of the box: move it where the
    // companion should wait.
    [MenuItem(Menu + "Companion Zone", false, Priority + 2)]
    static void CreateCompanionZone(MenuCommand command)
    {
        var go = CreateVolume("Companion Zone", command);
        var zone = go.AddComponent<CompanionZone>();

        var spotGo = new GameObject("Companion Spot");
        spotGo.transform.SetParent(go.transform, false);
        spotGo.transform.localPosition = new Vector3(0f, 2f, 0f);
        var spot = spotGo.AddComponent<CompanionSpot>();

        var so = new SerializedObject(zone);
        so.FindProperty("spot").objectReferenceValue = spot;
        so.ApplyModifiedPropertiesWithoutUndo();
        Finish(go);
    }

    [MenuItem(Menu + "Death Zone", false, Priority + 20)]
    static void CreateDeathZone(MenuCommand command)
    {
        var go = CreateVolume("Death Zone", command);
        go.AddComponent<DeathZone>();
        Finish(go);
    }

    [MenuItem(Menu + "Puzzle Win Zone", false, Priority + 21)]
    static void CreateWinZone(MenuCommand command)
    {
        var go = CreateVolume("Puzzle Win Zone", command);
        go.AddComponent<PuzzleWinZone>();
        Finish(go);
    }

    // ---------------------------------------------------------------- building

    static GameObject CreateVolume(string name, MenuCommand command)
    {
        var go = new GameObject(name) { layer = 2 }; // Ignore Raycast
        go.transform.position = GroundUnderSceneView();

        var parent = command.context as GameObject;
        if (parent != null)
        {
            go.transform.SetParent(parent.transform, true);
        }

        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = DefaultSize;
        box.center = new Vector3(0f, DefaultSize.y * 0.5f, 0f);
        return go;
    }

    static void Finish(GameObject go)
    {
        GameObjectUtility.EnsureUniqueNameForSibling(go);
        Undo.RegisterCreatedObjectUndo(go, $"Create {go.name}");
        Selection.activeGameObject = go;
    }

    // The floor below the point the Scene view is looking at (its pivot).
    static Vector3 GroundUnderSceneView()
    {
        var view = SceneView.lastActiveSceneView;
        var point = view != null ? view.pivot : Vector3.zero;

        if (Physics.Raycast(point + Vector3.up * 2f, Vector3.down, out var hit, 200f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return hit.point;
        }

        return point;
    }

    // ---------------------------------------------------------------- gizmos

    [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected | GizmoType.Pickable)]
    static void DrawDialogue(DialogueTrigger c, GizmoType type) => DrawVolume(c, type, DialogueColor);

    [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected | GizmoType.Pickable)]
    static void DrawTrigger(TriggerBox c, GizmoType type) => DrawVolume(c, type, TriggerColor);

    [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected | GizmoType.Pickable)]
    static void DrawCompanion(CompanionZone c, GizmoType type) => DrawVolume(c, type, CompanionColor);

    [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected | GizmoType.Pickable)]
    static void DrawDeath(DeathZone c, GizmoType type) => DrawVolume(c, type, DeathColor);

    [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected | GizmoType.Pickable)]
    static void DrawWin(PuzzleWinZone c, GizmoType type) => DrawVolume(c, type, WinColor);

    static void DrawVolume(Component c, GizmoType type, Color color)
    {
        var box = c.GetComponent<BoxCollider>();
        if (box == null || !box.isTrigger)
        {
            return;
        }

        var selected = (type & GizmoType.Selected) != 0;
        Gizmos.matrix = c.transform.localToWorldMatrix;
        Gizmos.color = new Color(color.r, color.g, color.b, selected ? 0.25f : 0.08f);
        Gizmos.DrawCube(box.center, box.size);
        Gizmos.color = new Color(color.r, color.g, color.b, selected ? 1f : 0.6f);
        Gizmos.DrawWireCube(box.center, box.size);
        Gizmos.matrix = Matrix4x4.identity;

        if (selected || (type & GizmoType.InSelectionHierarchy) != 0 || SceneView.lastActiveSceneView == null
            || Vector3.Distance(SceneView.lastActiveSceneView.camera.transform.position, c.transform.position) < 30f)
        {
            var top = c.transform.TransformPoint(box.center + Vector3.up * box.size.y * 0.5f);
            Handles.Label(top, c.gameObject.name, LabelStyle(color));
        }
    }

    static GUIStyle labelStyle;

    static GUIStyle LabelStyle(Color color)
    {
        labelStyle ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.LowerCenter };
        labelStyle.normal.textColor = color;
        return labelStyle;
    }
}

// Adds a "New dialogue asset" button to DialogueTrigger while it has no dialogue: makes
// one in the Dialogues folder, named after the object, and plugs it in.
[CustomEditor(typeof(DialogueTrigger)), CanEditMultipleObjects]
class DialogueTriggerEditor : Editor
{
    const string Folder = "Assets/MuseeAvenir/Dialogues";

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var dialogue = serializedObject.FindProperty("dialogue");
        if (targets.Length != 1 || dialogue.objectReferenceValue != null)
        {
            return;
        }

        EditorGUILayout.Space();
        if (GUILayout.Button("New dialogue asset"))
        {
            var trigger = (DialogueTrigger)target;
            var name = trigger.gameObject.name.Replace("Dialogue - ", "").Replace("Dialogue Volume", "NewDialogue");
            var path = AssetDatabase.GenerateUniqueAssetPath($"{Folder}/{name}.asset");

            var asset = CreateInstance<DialogueSequence>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();

            serializedObject.Update();
            dialogue.objectReferenceValue = asset;
            serializedObject.ApplyModifiedProperties();
            EditorGUIUtility.PingObject(asset);
        }
    }
}
