using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class RebuildTutorialDiagrams
{
    private static Transform _root;
    private static Sprite _soil;
    private static Sprite _surface;
    private static Sprite _spike;
    private static Material _material;
    private static Sprite _block;
    private const float FloorY = -3.5f;

    public static void Build()
    {
        const string blockPath = "Assets/Art/Graveyard/TutorialBlock.asset";
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(blockPath))
            if (asset is Sprite sprite) _block = sprite;
        if (_block == null)
        {
            var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            texture.name = "TutorialBlock";
            texture.filterMode = FilterMode.Point;
            var pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            texture.SetPixels(pixels);
            texture.Apply();
            AssetDatabase.CreateAsset(texture, blockPath);
            _block = Sprite.Create(texture, new Rect(0, 0, 4, 4), Vector2.one * .5f, 4f, 0, SpriteMeshType.FullRect);
            _block.name = "TutorialBlockSprite";
            AssetDatabase.AddObjectToAsset(_block, texture);
            AssetDatabase.SaveAssets();
        }
        _soil = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Graveyard/GraveyardSoil.png");
        _surface = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Graveyard/GraveyardSurface.png");
        _spike = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Graveyard/GraveyardSpike.png");
        _material = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
        if (_soil == null || _surface == null || _spike == null || _material == null)
            throw new System.InvalidOperationException("Original graveyard sprites or URP sprite material are missing.");
        for (int room = 1; room <= 5; room++)
        {
            string path = "Assets/Scenes/Rooms/Tutorial0" + room + ".unity";
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            foreach (var old in scene.GetRootGameObjects()) Undo.DestroyObjectImmediate(old);
            _root = NewObject("Tutorial0" + room, null).transform;
            float width;
            float entryTop;
            float exitTop;
            if (room == 1)
            {
                // Image 2: horizontal pixel edges relative to x=31; surface heights above y=278.
                width = 957 * .04f;
                int[] edges = { 0, 224, 421, 475, 551, 579, 612, 653, 725, 804, 878, 957 };
                int[] heights = { 0, 34, 0, 87, 56, 25, 0, 25, 69, 0, 69 };
                for (int i = 0; i < heights.Length; i++)
                    Ground("Step" + i, edges[i] * .04f, edges[i + 1] * .04f, FloorY + heights[i] * .025f, FloorY - .8f);
                Sign(268 * .04f, FloorY + 34 * .025f, "CONTROLS\nLeft / Right arrows: move\nUp arrow: jump\nPractice the steps, then jump over the iron spikes.");
                Spikes(804 * .04f, 878 * .04f, FloorY);
                entryTop = FloorY;
                exitTop = FloorY + 69 * .025f;
            }
            else if (room == 2)
            {
                // Image 3: elevated starting ledge, lower Fledgling, long pit, floating Fledgling platform.
                width = 1218 * .032f;
                Ground("StartingLedge", 0, 261 * .032f, FloorY + 35 * .03f, FloorY - 1.56f);
                Ground("LowerGround", 261 * .032f, 610 * .032f, FloorY, FloorY - 1.56f);
                Ground("SpikePitBed", 610 * .032f, 967 * .032f, FloorY - 1.05f, FloorY - 1.56f);
                Ground("LandingGround", 967 * .032f, width, FloorY, FloorY - 1.56f);
                Ground("FloatingPlatform", 691 * .032f, 892 * .032f, FloorY + 69 * .03f, FloorY + 69 * .03f - .57f);
                Sign(137 * .032f, FloorY + 35 * .03f, "ENEMIES\nZ: attack\nX: bite\nDefeat the Fledglings and use the platform to cross the spikes.");
                Enemy("Fledgling", 389 * .032f, FloorY);
                Enemy("Fledgling", 864 * .032f, FloorY + 69 * .03f);
                Spikes(610 * .032f, 967 * .032f, FloorY - 1.05f);
                entryTop = exitTop = FloorY;
                entryTop += 35 * .03f;
            }
            else if (room == 3)
            {
                // Image 4: seven staggered stepping platforms and optional upper-left chest shelf.
                width = 1218 * .032f;
                Ground("StartingGround", 0, 251 * .032f, FloorY, FloorY - 1.24f);
                Ground("PitBed", 251 * .032f, 923 * .032f, FloorY - .82f, FloorY - 1.24f);
                Ground("LandingGround", 923 * .032f, width, FloorY + 20 * .024f, FloorY - 1.24f);
                Ground("ChestShelf", 0, 251 * .032f, FloorY + 356 * .024f, FloorY + 305 * .024f);
                int[] px = { 330, 284, 373, 449, 574, 640, 756 };
                int[] py = { 49, 208, 304, 140, 233, 49, 131 };
                for (int i = 0; i < px.Length; i++)
                    Ground("Platform" + (i + 1), px[i] * .032f, (px[i] + 86) * .032f, FloorY + py[i] * .024f, FloorY + py[i] * .024f - .45f);
                Spikes(251 * .032f, 923 * .032f, FloorY - .82f);
                // Cube placeholder, as requested; no reward mechanic is implied.
                var chest = NewObject("Chest", _root);
                chest.transform.position = new Vector3(42 * .032f, FloorY + 356 * .024f + .28f);
                var chestSprite = chest.AddComponent<SpriteRenderer>();
                chestSprite.sprite = _block;
                chestSprite.sharedMaterial = _material;
                chestSprite.drawMode = SpriteDrawMode.Sliced;
                chestSprite.size = new Vector2(.56f, .56f);
                chestSprite.color = new Color(1f, .79f, .18f);
                chestSprite.sortingOrder = 5;
                var chestBox = chest.AddComponent<BoxCollider2D>();
                chestBox.size = new Vector2(.56f, .56f);
                entryTop = FloorY;
                exitTop = FloorY + 20 * .024f;
            }
            else if (room == 4)
            {
                width = 963 * .035f;
                Ground("Ground", 0, width, FloorY, FloorY - 2f);
                // Vertical distance is 2.6 units, within the original 2.75-unit jump apex.
                Ground("UpperGhoulPlatform", 445 * .035f, 773 * .035f, FloorY + 2.6f, FloorY + 2.6f - .45f);
                Sign(217 * .035f, FloorY, "WEAPONS\n1: Scythe   2: Longsword\n3: Axe   4: Claws\nCreating weapons costs health. Hits consume durability; broken weapons return to claws.");
                Enemy("Ghoul", 610 * .035f, FloorY);
                Enemy("Ghoul", 610 * .035f, FloorY + 2.6f);
                entryTop = exitTop = FloorY;
            }
            else
            {
                width = 667 * .032f;
                Ground("ArenaGround", 0, width, FloorY, FloorY - 2f);
                Enemy("GrandGhoul", 482 * .032f, FloorY);
                entryTop = exitTop = FloorY;
                // Diagram ends in an arena: do not send a room transition into a menu without room metadata.
            }
            var info = _root.gameObject.AddComponent<RoomSceneInfo>();
            SetFloat(info, "minX", 0);
            SetFloat(info, "maxX", width);
            Entry("Start", 1.7f, entryTop);
            Entry("FromLeft", 1.7f, entryTop);
            if (room < 5)
            {
                var exit = NewObject("ExitToTutorial0" + (room + 1), _root);
                exit.transform.position = new Vector3(width - .35f, exitTop + 1.5f);
                var box = exit.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                box.size = new Vector2(.65f, 4f);
                var zone = exit.AddComponent<RoomTransitionZone>();
                SetString(zone, "destinationScenePath", "Assets/Scenes/Rooms/Tutorial0" + (room + 1) + ".unity");
                SetString(zone, "destinationEntryId", "FromLeft");
                // Ensure the player stays within the authored room while approaching the exit.
            }
            ScaleRoom(scene);
            EditorSceneManager.SaveScene(scene);
        }
        var shell = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        foreach (var root in shell.GetRootGameObjects())
            foreach (var manager in root.GetComponentsInChildren<RoomTransitionManager>(true))
            {
                Undo.RecordObject(manager, "Set diagram tutorial start");
                SetString(manager, "initialScenePath", "Assets/Scenes/Rooms/Tutorial01.unity");
                SetString(manager, "initialEntryId", "Start");
            }
        EditorSceneManager.SaveScene(shell);
        AssetDatabase.SaveAssets();
    }

    public static void ScaleRoom(UnityEngine.SceneManagement.Scene scene)
    {
        RoomSceneInfo info = RoomSceneInfo.Get(scene);
        if (info == null) throw new System.InvalidOperationException("Room metadata missing: " + scene.path);
        Transform root = info.transform;
        if (Mathf.Approximately(root.localScale.x, 2f) && Mathf.Approximately(root.localScale.y, 2f)) return;
        if (root.localScale != Vector3.one) throw new System.InvalidOperationException("Unexpected existing room scale: " + scene.path);
        Undo.RecordObject(root, "Double level dimensions");
        root.position = new Vector3(root.position.x * 2f, FloorY + (root.position.y - FloorY) * 2f, root.position.z);
        root.localScale = new Vector3(2f, 2f, 1f);
        foreach (Transform child in root)
        {
            float pivotHeight;
            if (child.GetComponent<RoomEntryPoint>() != null)
            {
                Undo.RecordObject(child, "Keep player spawn above scaled floor");
                child.position -= Vector3.up * 1.06f;
                continue;
            }
            if (child.GetComponent<TutorialSign>() != null) pivotHeight = .5f;
            else if (child.GetComponent<Enemy>() != null)
            {
                var box = child.GetComponent<BoxCollider2D>();
                pivotHeight = (box.size.y * .5f - box.offset.y) * child.localScale.y + .03f;
            }
            else if (child.name == "Chest") pivotHeight = .28f;
            else continue;
            Undo.RecordObject(child, "Preserve actor size and footing");
            var localScale = child.localScale;
            localScale.x *= .5f;
            localScale.y *= .5f;
            child.localScale = localScale;
            child.position -= Vector3.up * pivotHeight;
        }
        Undo.RecordObject(info, "Expand room camera bounds");
        SetFloat(info, "minX", info.MinX * 2f);
        SetFloat(info, "maxX", info.MaxX * 2f);
        Physics2D.SyncTransforms();
    }

    private static GameObject NewObject(string name, Transform parent)
    {
        var obj = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(obj, "Rebuild tutorial diagrams");
        if (parent != null) obj.transform.SetParent(parent, false);
        return obj;
    }

    private static void Ground(string name, float left, float right, float top, float bottom)
    {
        var ground = NewObject(name, _root);
        ground.layer = 6;
        ground.transform.position = new Vector3((left + right) * .5f, (top + bottom) * .5f);
        var collider = ground.AddComponent<BoxCollider2D>();
        collider.size = new Vector2(right - left, top - bottom);
        float capHeight = Mathf.Min(.35f, top - bottom);
        Visual("Graveyard Soil", ground.transform, _soil, new Vector2(right - left, top - bottom), Vector2.zero, 0);
        Visual("Grass and Stone Surface", ground.transform, _surface, new Vector2(right - left, capHeight), new Vector2(0, (top - bottom - capHeight) * .5f), 1);
    }

    private static void Visual(string name, Transform parent, Sprite sprite, Vector2 size, Vector2 position, int order)
    {
        var obj = NewObject(name, parent);
        obj.transform.localPosition = position;
        var renderer = obj.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = _material;
        renderer.drawMode = SpriteDrawMode.Tiled;
        renderer.size = size;
        renderer.sortingOrder = order;
    }

    private static void Spikes(float left, float right, float bottom)
    {
        var strip = NewObject("IronSpikeStrip", _root);
        int count = Mathf.CeilToInt((right - left) / .65f);
        float cell = (right - left) / count;
        for (int i = 0; i < count; i++)
        {
            var obj = NewObject("IronSpike" + i, strip.transform);
            obj.layer = 8;
            obj.transform.position = new Vector3(left + (i + .5f) * cell, bottom + .3f);
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = _spike;
            renderer.sharedMaterial = _material;
            obj.transform.localScale = new Vector3(cell / _spike.bounds.size.x, .6f / _spike.bounds.size.y, 1);
            renderer.sortingOrder = 3;
            var box = obj.AddComponent<PolygonCollider2D>();
            box.isTrigger = true;
            box.SetPath(0, new[] { new Vector2(-.48f, -.42f), new Vector2(.48f, -.42f), new Vector2(0, .42f) });
            obj.AddComponent<SpikeHazard>();
        }
    }

    private static void Enemy(string name, float x, float groundTop)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/" + name + ".prefab");
        var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Undo.RegisterCreatedObjectUndo(obj, "Place diagram enemy");
        obj.transform.SetParent(_root, false);
        var box = obj.GetComponent<BoxCollider2D>();
        float bottom = (box.offset.y - box.size.y * .5f) * obj.transform.localScale.y;
        obj.transform.position = new Vector3(x, groundTop - bottom + .03f);
    }

    private static void Entry(string id, float x, float top)
    {
        var obj = NewObject(id, _root);
        obj.transform.position = new Vector3(x, top + 1.06f);
        var entry = obj.AddComponent<RoomEntryPoint>();
        SetString(entry, "entryId", id);
    }

    private static void Sign(float x, float top, string message)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Environment/TutorialSign.prefab");
        var obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Undo.RegisterCreatedObjectUndo(obj, "Place tutorial sign");
        obj.transform.SetParent(_root, false);
        obj.transform.position = new Vector3(x, top + .5f);
        var board = obj.GetComponent<SpriteRenderer>();
        board.sprite = _block;
        board.sharedMaterial = _material;
        board.drawMode = SpriteDrawMode.Sliced;
        board.size = new Vector2(.95f, .5f);
        board.color = new Color(.42f, .12f, .06f);
        board.sortingOrder = 5;
        var post = NewObject("SignPost", obj.transform);
        post.transform.localPosition = new Vector3(0, -.23f, 0);
        var postRenderer = post.AddComponent<SpriteRenderer>();
        postRenderer.sprite = board.sprite;
        postRenderer.sharedMaterial = _material;
        postRenderer.drawMode = SpriteDrawMode.Sliced;
        postRenderer.size = new Vector2(.12f, .5f);
        postRenderer.color = new Color(.27f, .15f, .06f);
        postRenderer.sortingOrder = 4;
        var proximity = obj.GetComponent<BoxCollider2D>();
        proximity.size = new Vector2(4f, 3f);
        proximity.offset = new Vector2(0, .7f);
        proximity.isTrigger = true;
        SetString(obj.GetComponent<TutorialSign>(), "_tutorialText", message);
        var canvas = obj.GetComponentInChildren<Canvas>(true);
        canvas.transform.localScale = new Vector3(.01f, .01f, 1f);
        canvas.transform.localPosition = new Vector3(0, 3f, 0);
        canvas.overrideSorting = true;
        canvas.sortingOrder = 100;
        canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, 220f);
        var group = canvas.GetComponent<CanvasGroup>();
        group.alpha = 0;
        group.blocksRaycasts = false;
        group.interactable = false;
        foreach (var image in canvas.GetComponentsInChildren<UnityEngine.UI.Image>(true))
        {
            var rt = image.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            image.color = new Color(.08f, .055f, .045f, .96f);
            image.raycastTarget = false;
        }
        var text = canvas.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
        text.text = message;
        text.fontSize = 29;
        text.enableAutoSizing = true;
        text.fontSizeMin = 23;
        text.fontSizeMax = 29;
        text.color = new Color(1f, .92f, .77f);
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = new Vector2(16, 12);
        text.rectTransform.offsetMax = new Vector2(-16, -12);
    }

    private static void SetFloat(Object obj, string name, float value)
    {
        var so = new SerializedObject(obj);
        so.FindProperty(name).floatValue = value;
        so.ApplyModifiedProperties();
    }
    private static void SetString(Object obj, string name, string value)
    {
        var so = new SerializedObject(obj);
        so.FindProperty(name).stringValue = value;
        so.ApplyModifiedProperties();
    }
}
