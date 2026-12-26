using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;

/// <summary>Creates the coursework scenes and their serialized Unity assets.</summary>
public static class GameAutoBuilder
{
    private const string Root = "Assets/GameData";
    private static Sprite placeholderSprite;
    private static Sprite cloudSprite;
    private static int cloudPrefabIndex;
    private static Dictionary<string, Sprite> cloudSpriteCache;
    private static Transform worldRoot;
    private static Transform platformRoot;

    [MenuItem("Tools/Build Physics 2D Game")]
    public static void Build()
    {
        BuildInternal(false);
    }

    /// <summary>Entry point for Unity -executeMethod in Batch Mode.</summary>
    public static void BuildGameFromCommandLine()
    {
        try
        {
            BuildInternal(true);
            ValidateBuiltProject();
            Debug.Log("BATCH_BUILD_SUCCESS: scenes and build settings are ready.");
            EditorApplication.Exit(0);
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
            Debug.LogError("BATCH_BUILD_FAILED: " + exception.Message);
            EditorApplication.Exit(1);
        }
    }

    private static void BuildInternal(bool commandLine)
    {
        string builderGameTempPath = null;
        string builderClearTempPath = null;
        string gameScenePath = "Assets/Scenes/GameScene.unity";
        string clearScenePath = "Assets/Scenes/ClearScene.unity";
        Scene previouslyActiveScene = SceneManager.GetActiveScene();
        string previouslyActiveScenePath = previouslyActiveScene.IsValid() ? previouslyActiveScene.path : string.Empty;
        try
        {
            if (!commandLine) ClosePreviousBuilderScratchScenes();
            Scene activeScene = SceneManager.GetActiveScene();
            if (!commandLine && activeScene.IsValid() && string.IsNullOrEmpty(activeScene.path))
                throw new System.InvalidOperationException("The active scene is untitled and was not created by this builder. Save it in Unity before building so its contents are preserved.");
            if (!commandLine) EditorUtility.DisplayProgressBar("Physics 2D Game Builder", "Preparing folders and source assets...", .1f);
            Directory.CreateDirectory("Assets/GameData");
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory("Assets/Animations");
            CreateSprites();
            cloudSpriteCache = new Dictionary<string, Sprite>();
            if (!commandLine) EditorUtility.DisplayProgressBar("Physics 2D Game Builder", "Creating animation controller...", .25f);
            CreateAnimator();
            if (!commandLine)
            {
                // Build to unique staging paths first. This avoids asking Unity to
                // overwrite a scene asset while another open Scene still owns it.
                builderGameTempPath = AssetDatabase.GenerateUniqueAssetPath("Assets/Scenes/__GameSceneBuildTemp.unity");
                builderClearTempPath = AssetDatabase.GenerateUniqueAssetPath("Assets/Scenes/__ClearSceneBuildTemp.unity");
            }
            string gameOutputPath = commandLine ? gameScenePath : builderGameTempPath;
            string clearOutputPath = commandLine ? clearScenePath : builderClearTempPath;
            if (!commandLine) EditorUtility.DisplayProgressBar("Physics 2D Game Builder", "Building GameScene...", .5f);
            BuildGameScene(commandLine, gameOutputPath);
            if (!commandLine) EditorUtility.DisplayProgressBar("Physics 2D Game Builder", "Building ClearScene...", .75f);
            BuildClearScene(commandLine, clearOutputPath);
            if (!commandLine)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                CommitStagedScene(builderGameTempPath, gameScenePath, previouslyActiveScenePath);
                CommitStagedScene(builderClearTempPath, clearScenePath, previouslyActiveScenePath);
            }
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene("Assets/Scenes/GameScene.unity", true),
                new EditorBuildSettingsScene("Assets/Scenes/ClearScene.unity", true)
            };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Physics 2D game built successfully. Scenes: Assets/Scenes/GameScene.unity and Assets/Scenes/ClearScene.unity");
            if (!commandLine) EditorUtility.DisplayDialog("Physics 2D Game Builder", "GameScene and ClearScene were created and added to Build Settings.", "OK");
        }
        catch (System.Exception exception)
        {
            Debug.LogError("Physics 2D game build failed: " + exception);
            if (commandLine) throw;
            EditorUtility.DisplayDialog("Physics 2D Game Builder", "Build failed. See the Console for the detailed exception.\n\n" + exception.Message, "OK");
        }
        finally
        {
            if (!commandLine)
            {
                CleanupBuilderTempScene(builderGameTempPath);
                CleanupBuilderTempScene(builderClearTempPath);
                EditorUtility.ClearProgressBar();
            }
        }
    }

    private static void CommitStagedScene(string stagedPath, string destinationPath, string previouslyActiveScenePath)
    {
        if (string.IsNullOrEmpty(stagedPath) || !File.Exists(stagedPath))
            throw new IOException("Builder staging scene was not saved: " + stagedPath);

        List<Scene> openDestinationScenes = new List<Scene>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.IsValid() && scene.path == destinationPath) openDestinationScenes.Add(scene);
        }
        foreach (Scene scene in openDestinationScenes)
            if (scene.isDirty)
                throw new System.InvalidOperationException("Cannot replace " + destinationPath + " because it is open with unsaved changes. Save or discard those changes, then run the builder again.");
        foreach (Scene scene in openDestinationScenes)
            if (!EditorSceneManager.CloseScene(scene, true))
                throw new System.InvalidOperationException("Could not close the open scene before replacing " + destinationPath + ".");

        string absoluteStagedPath = Path.GetFullPath(stagedPath);
        string absoluteDestinationPath = Path.GetFullPath(destinationPath);
        File.Copy(absoluteStagedPath, absoluteDestinationPath, true);
        string stagedMetaPath = absoluteStagedPath + ".meta";
        string destinationMetaPath = absoluteDestinationPath + ".meta";
        if (!File.Exists(destinationMetaPath) && File.Exists(stagedMetaPath))
            File.Copy(stagedMetaPath, destinationMetaPath, false);
        AssetDatabase.DeleteAsset(stagedPath);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        if (previouslyActiveScenePath == destinationPath)
        {
            OpenSceneMode openMode = SceneManager.sceneCount > 0 ? OpenSceneMode.Additive : OpenSceneMode.Single;
            Scene replacement = EditorSceneManager.OpenScene(destinationPath, openMode);
            EditorSceneManager.SetActiveScene(replacement);
        }
    }

    private static void CleanupBuilderTempScene(string path)
    {
        if (string.IsNullOrEmpty(path)) return;
        for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.IsValid() && scene.path == path) EditorSceneManager.CloseScene(scene, true);
        }
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
    }

    /// <summary>Closes only the unnamed ClearScene scratch created by an interrupted builder run.</summary>
    private static void ClosePreviousBuilderScratchScenes()
    {
        List<Scene> builderScratchScenes = new List<Scene>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.IsValid() || scene.name != "Untitled" || !string.IsNullOrEmpty(scene.path)) continue;
            GameObject[] roots = scene.GetRootGameObjects();
            bool hasCamera = false, hasCanvas = false, hasGoalLabel = false;
            foreach (GameObject root in roots)
            {
                if (root.name == "Main Camera") hasCamera = true;
                if (root.name == "Canvas")
                {
                    hasCanvas = true;
                    if (root.GetComponentInChildren<Text>() != null) hasGoalLabel = true;
                }
            }
            if (roots.Length == 2 && hasCamera && hasCanvas && hasGoalLabel) builderScratchScenes.Add(scene);
        }
        foreach (Scene scratch in builderScratchScenes) EditorSceneManager.CloseScene(scratch, true);
    }

    private static void CreateSprites()
    {
        placeholderSprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/PlayerPlaceholder.png");
        if (placeholderSprite == null)
        {
            Texture2D tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float dx = (x - 31.5f) / 28f, dy = (y - 31.5f) / 30f;
                bool body = dx * dx + dy * dy < 1f;
                bool eye = (x > 39 && x < 44 && y > 36 && y < 42) || (x > 20 && x < 25 && y > 36 && y < 42);
                tex.SetPixel(x, y, eye ? new Color(.15f,.1f,.12f) : body ? new Color(1f,.58f,.32f) : Color.clear);
            }
            tex.Apply();
            File.WriteAllBytes(Root + "/PlayerPlaceholder.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(Root + "/PlayerPlaceholder.png");
            TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(Root + "/PlayerPlaceholder.png");
            ti.textureType = TextureImporterType.Sprite; ti.spritePixelsPerUnit = 64; ti.alphaIsTransparency = true; ti.SaveAndReimport();
            placeholderSprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/PlayerPlaceholder.png");
        }
        cloudSprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/CloudPlaceholder.png");
        if (cloudSprite == null)
        {
            Texture2D tex = new Texture2D(128, 48, TextureFormat.RGBA32, false);
            for (int y = 0; y < 48; y++) for (int x = 0; x < 128; x++)
            {
                bool cloud = ((x-32)*(x-32)+(y-23)*(y-23)<22*22) || ((x-63)*(x-63)+(y-29)*(y-29)<20*20) || ((x-94)*(x-94)+(y-22)*(y-22)<22*22);
                tex.SetPixel(x,y,cloud?new Color(.98f,.99f,1f):Color.clear);
            }
            tex.Apply(); File.WriteAllBytes(Root + "/CloudPlaceholder.png", tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(Root + "/CloudPlaceholder.png");
            TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(Root + "/CloudPlaceholder.png");
            ti.textureType=TextureImporterType.Sprite; ti.spritePixelsPerUnit=64; ti.alphaIsTransparency=true; ti.SaveAndReimport();
            cloudSprite=AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/CloudPlaceholder.png");
        }
    }

    private static void CreateAnimator()
    {
        string path = "Assets/Animations/Player.controller";
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        bool has = false; foreach (var p in controller.parameters) if (p.name == "isWalking") has = true;
        if (!has) controller.AddParameter("isWalking", AnimatorControllerParameterType.Bool);
        AnimationClip idle = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/DragonEx_Free/Animation/Yellow1/idle.anim");
        AnimationClip walk = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/DragonEx_Free/Animation/Yellow1/Move.anim");
        if (idle == null || walk == null)
            throw new System.InvalidOperationException("DragonEx Yellow1 idle/Move animation clips could not be loaded.");
        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idleState = FindState(sm, "Idle") ?? sm.AddState("Idle");
        AnimatorState walkState = FindState(sm, "Walk") ?? sm.AddState("Walk");
        idleState.motion = idle; walkState.motion = walk; sm.defaultState = idleState;
        AnimatorStateTransition toWalk = FindTransition(idleState, walkState) ?? idleState.AddTransition(walkState);
        toWalk.hasExitTime = false; EnsureCondition(toWalk, AnimatorConditionMode.If, "isWalking");
        AnimatorStateTransition toIdle = FindTransition(walkState, idleState) ?? walkState.AddTransition(idleState);
        toIdle.hasExitTime = false; EnsureCondition(toIdle, AnimatorConditionMode.IfNot, "isWalking");
        EditorUtility.SetDirty(controller);
    }

    private struct ProjectedCloudTriangle
    {
        public Vector2 a, b, c;
    }

    /// <summary>
    /// Converts the supplied 3D cloud mesh silhouette to a 2D Sprite. The 2D
    /// Renderer in this template does not reliably draw the package's 3D Lit
    /// prefab in a game camera, so the derived sprite keeps the exact source
    /// mesh outline while using a native SpriteRenderer at runtime.
    /// </summary>
    private static Sprite BakeCloudSprite(string prefabPath)
    {
        if (cloudSpriteCache != null && cloudSpriteCache.TryGetValue(prefabPath, out Sprite cached)) return cached;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) throw new System.InvalidOperationException("Cloud platform prefab is missing: " + prefabPath);

        MeshFilter[] filters = prefab.GetComponentsInChildren<MeshFilter>(true);
        if (filters.Length == 0) throw new System.InvalidOperationException("Cloud prefab has no MeshFilter: " + prefabPath);
        HashSet<string> modelPaths = new HashSet<string>();
        foreach (MeshFilter filter in filters)
            if (filter.sharedMesh != null) modelPaths.Add(AssetDatabase.GetAssetPath(filter.sharedMesh));
        foreach (string modelPath in modelPaths)
        {
            ModelImporter modelImporter = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (modelImporter != null && !modelImporter.isReadable)
            {
                // Preserve the FBX file and enable CPU mesh access so the
                // derived 2D silhouette can be baked from its real triangles.
                modelImporter.isReadable = true;
                modelImporter.SaveAndReimport();
            }
        }
        prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        filters = prefab.GetComponentsInChildren<MeshFilter>(true);
        Bounds bounds = new Bounds();
        bool hasBounds = false;
        foreach (MeshFilter filter in filters)
        {
            if (filter.sharedMesh == null) continue;
            Matrix4x4 toPrefab = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            foreach (Vector3 vertex in filter.sharedMesh.vertices)
            {
                Vector3 point = toPrefab.MultiplyPoint3x4(vertex);
                if (!hasBounds) { bounds = new Bounds(point, Vector3.zero); hasBounds = true; }
                else bounds.Encapsulate(point);
            }
        }
        if (!hasBounds) throw new System.InvalidOperationException("Cloud prefab has no usable mesh vertices: " + prefabPath);

        Vector3 extents = bounds.extents;
        // The package demo camera looks along +Z, so its intended cloud
        // silhouette is the model's X/Y plane. Keep that same front view.
        int horizontalAxis = 0;
        int verticalAxis = 1;
        if (GetAxis(extents, horizontalAxis) < .001f || GetAxis(extents, verticalAxis) < .001f)
            throw new System.InvalidOperationException("Cloud mesh has a degenerate 2D silhouette: " + prefabPath);

        const int resolution = 512;
        const float padding = .06f;
        Color32[] pixels = new Color32[resolution * resolution];
        // Near-white keeps the supplied low-poly mesh silhouette readable as a
        // cloud under both the 2D renderer and the scene's global light.
        Color32 cloudColor = new Color32(247, 250, 255, 255);
        List<ProjectedCloudTriangle> triangles = new List<ProjectedCloudTriangle>();
        float minH = GetAxis(bounds.min, horizontalAxis), maxH = GetAxis(bounds.max, horizontalAxis);
        float minV = GetAxis(bounds.min, verticalAxis), maxV = GetAxis(bounds.max, verticalAxis);
        float rangeH = maxH - minH, rangeV = maxV - minV;
        float squareRange = Mathf.Max(rangeH, rangeV) / (1f - padding * 2f);
        float centerH = (minH + maxH) * .5f, centerV = (minV + maxV) * .5f;
        foreach (MeshFilter filter in filters)
        {
            Mesh mesh = filter.sharedMesh;
            if (mesh == null) continue;
            Matrix4x4 toPrefab = prefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            Vector3[] vertices = mesh.vertices;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                int[] indices = mesh.GetTriangles(sub);
                for (int i = 0; i + 2 < indices.Length; i += 3)
                {
                    Vector3 p0 = toPrefab.MultiplyPoint3x4(vertices[indices[i]]);
                    Vector3 p1 = toPrefab.MultiplyPoint3x4(vertices[indices[i + 1]]);
                    Vector3 p2 = toPrefab.MultiplyPoint3x4(vertices[indices[i + 2]]);
                    triangles.Add(new ProjectedCloudTriangle
                    {
                        a = ProjectCloudPoint(p0, horizontalAxis, verticalAxis, centerH, centerV, squareRange, resolution),
                        b = ProjectCloudPoint(p1, horizontalAxis, verticalAxis, centerH, centerV, squareRange, resolution),
                        c = ProjectCloudPoint(p2, horizontalAxis, verticalAxis, centerH, centerV, squareRange, resolution)
                    });
                }
            }
        }
        foreach (ProjectedCloudTriangle triangle in triangles) RasterizeCloudTriangle(pixels, resolution, triangle, cloudColor);

        Texture2D texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        string spritePath = Root + "/CloudSprites/" + Path.GetFileNameWithoutExtension(prefabPath) + ".png";
        Directory.CreateDirectory(Root + "/CloudSprites");
        File.WriteAllBytes(spritePath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(spritePath, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter importer = AssetImporter.GetAtPath(spritePath) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }
        Sprite result = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (cloudSpriteCache != null) cloudSpriteCache[prefabPath] = result;
        if (result == null) throw new System.InvalidOperationException("Could not import the baked cloud sprite: " + spritePath);
        return result;
    }

    private static float GetAxis(Vector3 value, int axis)
    { return axis == 0 ? value.x : axis == 1 ? value.y : value.z; }

    private static Vector2 ProjectCloudPoint(Vector3 point, int hAxis, int vAxis, float centerH, float centerV, float range, int resolution)
    {
        float scale = (resolution * .88f) / range;
        return new Vector2(resolution * .5f + (GetAxis(point, hAxis) - centerH) * scale,
            resolution * .5f + (GetAxis(point, vAxis) - centerV) * scale);
    }

    private static void RasterizeCloudTriangle(Color32[] pixels, int resolution, ProjectedCloudTriangle triangle, Color32 color)
    {
        float minX = Mathf.Max(0, Mathf.Min(triangle.a.x, Mathf.Min(triangle.b.x, triangle.c.x)));
        float maxX = Mathf.Min(resolution - 1, Mathf.Max(triangle.a.x, Mathf.Max(triangle.b.x, triangle.c.x)));
        float minY = Mathf.Max(0, Mathf.Min(triangle.a.y, Mathf.Min(triangle.b.y, triangle.c.y)));
        float maxY = Mathf.Min(resolution - 1, Mathf.Max(triangle.a.y, Mathf.Max(triangle.b.y, triangle.c.y)));
        float denominator = (triangle.b.y - triangle.c.y) * (triangle.a.x - triangle.c.x) +
            (triangle.c.x - triangle.b.x) * (triangle.a.y - triangle.c.y);
        if (Mathf.Abs(denominator) < .001f) return;
        for (int y = (int)minY; y <= (int)maxY; y++)
            for (int x = (int)minX; x <= (int)maxX; x++)
            {
                float px = x + .5f, py = y + .5f;
                float wa = ((triangle.b.y - triangle.c.y) * (px - triangle.c.x) + (triangle.c.x - triangle.b.x) * (py - triangle.c.y)) / denominator;
                float wb = ((triangle.c.y - triangle.a.y) * (px - triangle.c.x) + (triangle.a.x - triangle.c.x) * (py - triangle.c.y)) / denominator;
                float wc = 1f - wa - wb;
                if (wa >= 0f && wb >= 0f && wc >= 0f) pixels[y * resolution + x] = color;
            }
    }

    private static AnimatorStateTransition FindTransition(AnimatorState source, AnimatorState destination)
    {
        foreach (AnimatorStateTransition transition in source.transitions)
            if (transition.destinationState == destination) return transition;
        return null;
    }

    private static void EnsureCondition(AnimatorStateTransition transition, AnimatorConditionMode mode, string parameter)
    {
        foreach (AnimatorCondition condition in transition.conditions)
            if (condition.mode == mode && condition.parameter == parameter) return;
        transition.AddCondition(mode, 0f, parameter);
    }

    private static AnimatorState FindState(AnimatorStateMachine sm, string name)
    { foreach (var child in sm.states) if (child.state.name == name) return child.state; return null; }

    private static AnimationClip MakeClip(string name, bool walking)
    {
        string path = "Assets/Animations/" + name + ".anim";
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
        clip.frameRate = 8;
        if (walking)
        {
            var binding = EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalScale.y");
            AnimationCurve curve = new AnimationCurve(new Keyframe(0, 1), new Keyframe(.125f, 1.08f), new Keyframe(.25f, .96f), new Keyframe(.375f, 1.08f), new Keyframe(.5f, 1));
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }
        EditorUtility.SetDirty(clip); return clip;
    }

    private static void BuildGameScene(bool commandLine, string savePath)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, commandLine ? NewSceneMode.Single : NewSceneMode.Additive);
        EditorSceneManager.SetActiveScene(scene);
        cloudPrefabIndex = 0;
        worldRoot = new GameObject("GameWorld").transform;
        platformRoot = new GameObject("Platforms").transform; platformRoot.SetParent(worldRoot);
        Transform actorRoot = new GameObject("Actors").transform; actorRoot.SetParent(worldRoot);
        Transform backdropRoot = new GameObject("Backdrop").transform; backdropRoot.SetParent(worldRoot);
        // The route climbs vertically; the camera tracks only the player's Y.
        Camera cam = MakeCamera(new Vector3(.7f, 1.1f, -10), 8.5f);
        cam.gameObject.AddComponent<CameraFollow>();
        AddCloudLighting();
        AddParallaxSky(backdropRoot, cam.transform);
        GameObject startPlatform = Platform("Cloud Tower Start", new Vector2(-4.9f, -6f), new Vector2(7.6f, 1f));
        // jumpImpulse 11 and gravity 9.8 * 3 give ~2.06 world units of
        // theoretical rise. A 1.68-unit step leaves room for the body collider;
        // the largest center-to-center horizontal move is 2.6 units at speed 6.
        float[] stepX = { -3.6f, -1f, 1.6f, 3.6f, 1f, -1.6f, -3.6f, -1f, 1.6f, 3.6f, 1f, -1.6f };
        const float firstStepY = -4.3f;
        const float stepRise = 1.68f;
        GameObject[] steps = new GameObject[stepX.Length];
        for (int i = 0; i < stepX.Length; i++)
            steps[i] = Platform("Cloud Tower Step " + (i + 1), new Vector2(stepX[i], firstStepY + i * stepRise), new Vector2(3.3f, .8f));
        float goalY = firstStepY + stepX.Length * stepRise;
        GameObject summitPlatform = Platform("Cloud Tower Summit", new Vector2(.5f, goalY), new Vector2(5f, .95f));
        GameObject yellow1Prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DragonEx_Free/prefab/Yellow1.prefab");
        if (yellow1Prefab == null) throw new System.InvalidOperationException("DragonEx Yellow1 prefab could not be loaded.");
        GameObject player = PrefabUtility.InstantiatePrefab(yellow1Prefab, actorRoot) as GameObject;
        if (player == null) throw new System.InvalidOperationException("DragonEx Yellow1 prefab could not be instantiated.");
        player.name = "Player (DragonEx Yellow1)"; player.tag = "Player"; player.transform.position = new Vector3(-5.35f,-5.35f,0);
        // Yellow1's source art faces left by default. Keep movement direction and
        // sprite direction aligned by reversing the source art once here.
        Transform yellow1Art = player.transform.Find("yellow1");
        if (yellow1Art != null)
        {
            Vector3 artScale = yellow1Art.localScale;
            artScale.x = -Mathf.Abs(artScale.x);
            yellow1Art.localScale = artScale;
        }
        // Keep the source rig and SpriteSkin components, while removing the demo's
        // unrelated attack sequence and IK solvers from the platformer player.
        foreach (Ex.Scripts demoScript in player.GetComponentsInChildren<Ex.Scripts>(true)) Object.DestroyImmediate(demoScript);
        foreach (UnityEngine.U2D.IK.IKManager2D ikManager in player.GetComponentsInChildren<UnityEngine.U2D.IK.IKManager2D>(true)) Object.DestroyImmediate(ikManager);
        foreach (UnityEngine.U2D.IK.CCDSolver2D ikSolver in player.GetComponentsInChildren<UnityEngine.U2D.IK.CCDSolver2D>(true)) Object.DestroyImmediate(ikSolver);
        Animator playerAnimator = player.GetComponentInChildren<Animator>(true);
        if (playerAnimator == null) throw new System.InvalidOperationException("DragonEx Yellow1 prefab has no Animator.");
        playerAnimator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Player.controller");
        Rigidbody2D rb=player.AddComponent<Rigidbody2D>(); rb.gravityScale=3; rb.freezeRotation=true; rb.collisionDetectionMode=CollisionDetectionMode2D.Continuous;
        CircleCollider2D circle=player.AddComponent<CircleCollider2D>(); circle.radius=.48f; circle.offset=new Vector2(0,-.02f);
        player.AddComponent<PlayerController>();
        CloudTowerLayout towerLayout = platformRoot.gameObject.AddComponent<CloudTowerLayout>();
        towerLayout.Configure(player.GetComponent<PlayerController>(), platformRoot, startPlatform.transform,
            summitPlatform.transform, steps.Length, firstStepY, stepRise);
        GameObject flag=new GameObject("Goal Flag (Single)"); flag.transform.SetParent(actorRoot); flag.transform.position=new Vector3(2.25f,goalY+1.35f,0);
        Sprite flagSprite=LoadSingleFlagSprite(); if(flagSprite!=null){SpriteRenderer fs=flag.AddComponent<SpriteRenderer>();fs.sprite=flagSprite;fs.sortingOrder=3;flag.transform.localScale=new Vector3(3.2f,3.2f,1);}
        else { var fs=flag.AddComponent<SpriteRenderer>(); fs.sprite=placeholderSprite; fs.color=Color.red; }
        BoxCollider2D trigger=flag.AddComponent<BoxCollider2D>();
        trigger.isTrigger=true;
        // SingleFlag is 17 x 49 px at PPU 100, then scaled 3.2x. Keep the
        // trigger close to the visible pole and pennant with a small margin.
        trigger.size=new Vector2(.78f / 3.2f, 1.72f / 3.2f);
        flag.AddComponent<FlagController>();
        SaveBuiltScene(scene, savePath, commandLine);
    }

    private static Sprite LoadSingleFlagSprite()
    {
        const string path = "Assets/GameData/SingleFlag.png";
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite != null) return sprite;
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        return null;
    }

    private static GameObject Platform(string name, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(platformRoot);
        go.transform.position = pos;
        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        // The collider follows the broad upper body of the visible cloud and
        // stops short of the tapered silhouette edges.
        box.size = new Vector2(size.x * .82f, size.y * .16f);
        box.offset = new Vector2(0, size.y * .05f);

        // The source pack contains several distinctly shaped models; variant 02
        // has the broad, rounded profile that reads clearly as a 2D platform.
        // Keep the imported prefab as the source of each baked visible sprite.
        int variant = 2;
        cloudPrefabIndex++;
        string prefabPath = "Assets/cloud/Clouds Pack v07/Prefabs/Clouds_v07_" + variant.ToString("00") + ".prefab";
        GameObject cloudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (cloudPrefab == null) throw new System.InvalidOperationException("Cloud platform prefab is missing: " + prefabPath);
        GameObject visual = PrefabUtility.InstantiatePrefab(cloudPrefab, go.transform) as GameObject;
        if (visual == null) throw new System.InvalidOperationException("Cloud platform prefab could not be instantiated: " + prefabPath);
        visual.transform.localPosition = new Vector3(0, -size.y * .12f, .15f);
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;
        foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
        {
            renderer.enabled = false;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
        Sprite cloud = BakeCloudSprite(prefabPath);
        GameObject art = new GameObject("Cloud Pack 2D Surface");
        art.transform.SetParent(go.transform, false);
        art.transform.localPosition = new Vector3(0, -size.y * .12f, 0f);
        SpriteRenderer spriteRenderer = art.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = cloud;
        spriteRenderer.sortingOrder = 0;
        spriteRenderer.color = Color.white;
        spriteRenderer.flipX = cloudPrefabIndex % 2 == 0;
        Vector2 spriteSize = cloud.bounds.size;
        // The mesh silhouette occupies only part of its square bake; use the
        // measured shape bounds so the cloud reads as a puffy platform instead
        // of a thin strip, while keeping its width visually aligned to the box.
        // Keep the visible silhouette close to the actual platform footprint.
        // Oversized artwork filled the vertical lane between adjacent steps.
        art.transform.localScale = new Vector3(size.x * 1.04f / spriteSize.x, size.y * 1.32f / spriteSize.y, 1f);
        return go;
    }

    private static void AddCloudLighting()
    {
        // The supplied cloud material uses URP/Lit and includes a Universal2D
        // pass. A Global Light 2D lights that pass in this project's 2D Renderer.
        GameObject lightObject = new GameObject("Cloud Tower Global Light 2D");
        Light2D light = lightObject.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Global;
        light.color = Color.white;
        light.intensity = 1f;
    }

    private static Sprite square;
    private static Sprite SquareSprite()
    {
        if(square!=null)return square;
        Texture2D t=new Texture2D(2,2);t.SetPixels(new[]{Color.white,Color.white,Color.white,Color.white});t.Apply();
        square=Sprite.Create(t,new Rect(0,0,2,2),new Vector2(.5f,.5f),1);return square;
    }

    private static Sprite LoadPixelSkyLayer(string path)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = 100f;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        return sprite;
    }

    private static void AddParallaxSky(Transform parent, Transform cameraTransform)
    {
        const string root = "Assets/Pixel Skies DEMO/Parallax Pixel Skies 240x135px/Demo 01 Parallax Pixel Sky/";
        Sprite sky = LoadPixelSkyLayer(root + "demo01_PixelSky_layer01.png");
        Sprite distantClouds = LoadPixelSkyLayer(root + "demo01_PixelSky_layer02.png");
        Sprite nearerClouds = LoadPixelSkyLayer(root + "demo01_PixelSky_layer03.png");
        if (sky == null || distantClouds == null || nearerClouds == null)
            throw new System.InvalidOperationException("Pixel Skies Demo 01 parallax layers could not be loaded as Sprites.");

        const float tileScale = 12.6f; // 240 x 135 pixels at 100 PPU -> 30.24 x 17.01 units.
        const float tilePitch = 16.75f; // small overlap avoids seams without stretching the source art.
        for (int tile = -2; tile <= 3; tile++)
        {
            float y = tile * tilePitch;
            AddParallaxSprite(parent, cameraTransform, "Pixel Sky Base " + tile, sky,
                new Vector3(0f, y, 4f), tileScale, .06f, -120, 1f);
            AddParallaxSprite(parent, cameraTransform, "Distant Cloud Layer " + tile, distantClouds,
                new Vector3(0f, y, 3.8f), tileScale, .22f, -110, .48f);
            AddParallaxSprite(parent, cameraTransform, "Near Cloud Layer " + tile, nearerClouds,
                new Vector3(1.5f, y + 4.2f, 3.6f), tileScale * .94f, .38f, -100, .34f);
        }
    }

    private static void AddParallaxSprite(Transform parent, Transform cameraTransform, string name,
        Sprite sprite, Vector3 position, float scale, float factor, int sortingOrder, float alpha)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = position;
        go.transform.localScale = new Vector3(scale, scale, 1f);
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = new Color(1f, 1f, 1f, alpha);
        renderer.sortingOrder = sortingOrder;
        ParallaxBackground parallax = go.AddComponent<ParallaxBackground>();
        parallax.Configure(cameraTransform, factor);
    }

    private static Camera MakeCamera(Vector3 pos,float size)
    { GameObject go=new GameObject("Main Camera",typeof(Camera));go.tag="MainCamera";go.transform.position=pos;Camera c=go.GetComponent<Camera>();c.orthographic=true;c.orthographicSize=size;c.backgroundColor=new Color(.12f,.35f,.58f);return c; }

    private static void BuildClearScene(bool commandLine, string savePath)
    {
        Scene scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,commandLine?NewSceneMode.Single:NewSceneMode.Additive);EditorSceneManager.SetActiveScene(scene);MakeCamera(new Vector3(0,0,-10),5.5f);
        GameObject canvasGo=new GameObject("Canvas",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));Canvas canvas=canvasGo.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler=canvasGo.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);
        GameObject panel=UIRect("Pastel Panel",canvasGo.transform,new Vector2(0,0),new Vector2(1,1));
        RectTransform panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero; panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero; panelRect.offsetMax = Vector2.zero;
        Image bg=panel.AddComponent<Image>();bg.color=new Color(.69f,.87f,1f);
        Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (uiFont == null) throw new System.InvalidOperationException("Unity built-in font LegacyRuntime.ttf is unavailable.");
        GameObject title=UIRect("Clear Message",canvasGo.transform,new Vector2(.5f,.63f),new Vector2(.8f,.22f));Text text=title.AddComponent<Text>();text.text="恭喜過關！\n角色順利抵達終點";text.alignment=TextAnchor.MiddleCenter;text.font=uiFont;text.fontSize=64;text.color=new Color(.14f,.28f,.4f);
        GameObject buttonGo=UIRect("Play Again Button",canvasGo.transform,new Vector2(.5f,.38f),new Vector2(.28f,.12f));Image bi=buttonGo.AddComponent<Image>();bi.color=new Color(1f,.65f,.36f);Button button=buttonGo.AddComponent<Button>();
        GameObject label=UIRect("Button Label",buttonGo.transform,new Vector2(.5f,.5f),new Vector2(.95f,.9f));Text labelText=label.AddComponent<Text>();labelText.text="重新遊玩";labelText.alignment=TextAnchor.MiddleCenter;labelText.font=uiFont;labelText.fontSize=42;labelText.color=Color.white;
        ClearSceneController controller=canvasGo.AddComponent<ClearSceneController>();UnityEditor.Events.UnityEventTools.AddPersistentListener(button.onClick,controller.PlayAgain);
        GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem));
        var inputModule = eventSystem.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        inputModule.AssignDefaultActions();
        SaveBuiltScene(scene, savePath, commandLine);
    }

    private static GameObject UIRect(string name,Transform parent,Vector2 anchor,Vector2 size)
    {
        GameObject go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);
        RectTransform rt=go.GetComponent<RectTransform>();rt.anchorMin=anchor;rt.anchorMax=anchor;rt.anchoredPosition=Vector2.zero;
        RectTransform parentRect=parent as RectTransform;
        Vector2 referenceSize = parent.GetComponent<Canvas>() != null
            ? new Vector2(1920f,1080f)
            : parentRect != null && parentRect.sizeDelta.sqrMagnitude > 1f
                ? parentRect.sizeDelta
                : new Vector2(1920f,1080f);
        rt.sizeDelta=Vector2.Scale(size,referenceSize);return go;
    }
    private static void SaveBuiltScene(Scene scene,string path,bool commandLine)
    {
        if (!EditorSceneManager.SaveScene(scene,path)) throw new IOException("Could not save scene: " + path);
        if (!commandLine) EditorSceneManager.CloseScene(scene,true);
    }

    private static void ValidateBuiltProject()
    {
        string gamePath = "Assets/Scenes/GameScene.unity";
        string clearPath = "Assets/Scenes/ClearScene.unity";
        EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
        if (buildScenes.Length != 2 || !buildScenes[0].enabled || buildScenes[0].path != gamePath ||
            !buildScenes[1].enabled || buildScenes[1].path != clearPath)
            throw new System.InvalidOperationException("Build Settings must contain GameScene first and ClearScene second.");

        Scene game = EditorSceneManager.OpenScene(gamePath, OpenSceneMode.Single);
        GameObject player = FindInScene<PlayerController>(game)?.gameObject;
        if (player == null || !player.CompareTag("Player"))
            throw new System.InvalidOperationException("GameScene has no PlayerController object tagged Player.");
        Rigidbody2D body = player.GetComponent<Rigidbody2D>();
        CircleCollider2D circle = player.GetComponent<CircleCollider2D>();
        if (body == null || Mathf.Abs(body.gravityScale - 3f) > .001f || !body.freezeRotation)
            throw new System.InvalidOperationException("Player Rigidbody2D is missing or does not use Gravity Scale 3 and frozen rotation.");
        if (circle == null) throw new System.InvalidOperationException("Player CircleCollider2D is missing.");
        Animator animator = player.GetComponentInChildren<Animator>();
        bool hasWalkingParameter = false;
        if (animator != null && animator.runtimeAnimatorController != null)
            foreach (AnimatorControllerParameter parameter in animator.parameters)
                if (parameter.name == "isWalking" && parameter.type == AnimatorControllerParameterType.Bool) hasWalkingParameter = true;
        if (!hasWalkingParameter) throw new System.InvalidOperationException("Player Animator is missing its bool isWalking parameter.");
        if (FindInScene<CameraFollow>(game) == null) throw new System.InvalidOperationException("GameScene is missing CameraFollow.");
        FlagController flag = FindInScene<FlagController>(game);
        Collider2D flagCollider = flag != null ? flag.GetComponent<Collider2D>() : null;
        if (flag == null || flagCollider == null || !flagCollider.isTrigger)
            throw new System.InvalidOperationException("Goal flag is missing its trigger collider or FlagController.");
        if (FindInScene<CloudTowerLayout>(game) == null)
            throw new System.InvalidOperationException("GameScene is missing its runtime cloud route generator.");
        int solidPlatforms = 0;
        foreach (BoxCollider2D platform in FindAllInScene<BoxCollider2D>(game)) if (!platform.isTrigger) solidPlatforms++;
        if (solidPlatforms < 6) throw new System.InvalidOperationException("GameScene has too few solid 2D platform colliders.");
        if (FindAllInScene<MeshFilter>(game).Length < 10) throw new System.InvalidOperationException("GameScene is missing the Cloud Pack mesh platform visuals.");
        if (FindInScene<Light2D>(game) == null || FindInScene<Light2D>(game).lightType != Light2D.LightType.Global)
            throw new System.InvalidOperationException("GameScene is missing the Global Light 2D required to illuminate the supplied cloud meshes.");
        if (FindAllInScene<AudioListener>(game).Length != 0) throw new System.InvalidOperationException("GameScene should not add an AudioListener to its camera.");
        SpriteRenderer flagSprite = flag.GetComponent<SpriteRenderer>();
        if (flagSprite == null || flagSprite.sprite == null || flagSprite.sprite.rect.width >= 30f)
            throw new System.InvalidOperationException("Goal flag is not using the isolated single-flag sprite.");
        if (flagCollider.bounds.size.x > .85f || flagCollider.bounds.size.y > 1.8f)
            throw new System.InvalidOperationException("Goal flag trigger is larger than its intended contact area.");
        float minPlatformY = float.PositiveInfinity, maxPlatformY = float.NegativeInfinity;
        foreach (BoxCollider2D platform in FindAllInScene<BoxCollider2D>(game))
        {
            if (platform.isTrigger) continue;
            minPlatformY = Mathf.Min(minPlatformY, platform.bounds.min.y);
            maxPlatformY = Mathf.Max(maxPlatformY, platform.bounds.max.y);
        }
        if (maxPlatformY - minPlatformY < 18f) throw new System.InvalidOperationException("GameScene platform route is not tall enough for the cloud tower.");
        Transform yellow1Art = player.transform.Find("yellow1");
        if (yellow1Art == null || yellow1Art.localScale.x >= 0f)
            throw new System.InvalidOperationException("Yellow1 sprite orientation correction is missing.");
        Debug.Log("VALIDATION_PASS: Yellow1 physics and facing, vertical Cloud Pack platforms, single flag, camera and trigger.");

        Scene clear = EditorSceneManager.OpenScene(clearPath, OpenSceneMode.Single);
        if (FindInScene<ClearSceneController>(clear) == null) throw new System.InvalidOperationException("ClearScene is missing ClearSceneController.");
        Button button = FindInScene<Button>(clear);
        if (button == null || button.onClick.GetPersistentEventCount() == 0)
            throw new System.InvalidOperationException("ClearScene replay Button is missing its persistent callback.");
        if (FindInScene<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(clear) == null)
            throw new System.InvalidOperationException("ClearScene is missing the Input System UI module.");
        Debug.Log("VALIDATION_PASS: ClearScene replay button, callback, and Input System UI module.");
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T component = root.GetComponentInChildren<T>(true);
            if (component != null) return component;
        }
        return null;
    }

    private static T[] FindAllInScene<T>(Scene scene) where T : Component
    {
        List<T> found = new List<T>();
        foreach (GameObject root in scene.GetRootGameObjects()) found.AddRange(root.GetComponentsInChildren<T>(true));
        return found.ToArray();
    }
}
