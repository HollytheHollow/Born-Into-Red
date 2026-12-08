using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(RoomTransitionZone))]
public class RoomTransitionZoneEditor : Editor
{
    public override UnityEngine.UIElements.VisualElement CreateInspectorGUI()
    {
        var root = new UnityEngine.UIElements.VisualElement();
        var path = serializedObject.FindProperty("destinationScenePath");
        var field = new UnityEditor.UIElements.ObjectField("Destination Scene")
        {
            objectType = typeof(SceneAsset),
            allowSceneObjects = false,
            value = AssetDatabase.LoadAssetAtPath<SceneAsset>(path.stringValue)
        };
        var status = new UnityEngine.UIElements.HelpBox("", UnityEngine.UIElements.HelpBoxMessageType.Info);
        System.Action updateStatus = () =>
        {
            bool included = false;
            foreach (var scene in EditorBuildSettings.scenes)
                if (scene.enabled && scene.path == path.stringValue) included = true;
            status.text = included ? path.stringValue : "Choose a scene and enable it in File > Build Profiles > Scene List before playing.";
            status.messageType = included ? UnityEngine.UIElements.HelpBoxMessageType.Info : UnityEngine.UIElements.HelpBoxMessageType.Warning;
        };
        field.RegisterCallback<UnityEngine.UIElements.ChangeEvent<UnityEngine.Object>>(evt =>
        {
            serializedObject.Update();
            path.stringValue = evt.newValue == null ? "" : AssetDatabase.GetAssetPath(evt.newValue);
            serializedObject.ApplyModifiedProperties();
            updateStatus();
        });
        root.Add(field);
        root.Add(new UnityEditor.UIElements.PropertyField(serializedObject.FindProperty("destinationEntryId"), "Destination Entry ID"));
        root.Add(new UnityEditor.UIElements.PropertyField(serializedObject.FindProperty("exitDirection"), "Exit Direction"));
        root.Add(status);
        root.Add(new UnityEngine.UIElements.HelpBox("Resize the trigger Box Collider 2D below. Direction: 1 right, -1 left, 0 either. Place a RoomEntryPoint in the destination with this exact ID, outside all exit triggers and clear of terrain/hazards. Entry position is the player's collider center.", UnityEngine.UIElements.HelpBoxMessageType.Info));
        updateStatus();
        return root;
    }
}
