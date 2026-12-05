using System.Collections.Generic; // Lists
using Febucci.TextAnimatorForUnity; // AnimatorSettingsScriptable
using Febucci.TextAnimatorForUnity.TextMeshPro; // TextAnimator_TMP
using LastFrame.Collectibles; // Pickups
using LastFrame.Core; // SetFlow
using LastFrame.Enemies; // EnemyAI
using LastFrame.GameFeel; // Game feel components
using LastFrame.Level; // SetDoor
using LastFrame.Player; // PlayerHealth
using LastFrame.Weapons; // WeaponId
using MoreMountains.FeedbacksForThirdParty; // Cinemachine and URP shakers
using MoreMountains.Feedbacks; // MMTimeManager
using TMPro; // TextMeshPro
using Unity.Cinemachine; // Cinemachine 3
using Unity.Cinemachine.TargetTracking; // BindingMode
using UnityEditor; // Editor API
using UnityEditor.SceneManagement; // Scenes
using UnityEngine; // Core
using UnityEngine.AI; // NavMesh
using UnityEngine.ProBuilder; // ProBuilder shapes
using UnityEngine.Rendering; // Volume
using UnityEngine.Rendering.Universal; // URP overrides

namespace LastFrame.EditorTools // Editor tools of Last Frame
{
    /// <summary>
    /// Tools > Last Frame > Game Feel (05/12). Sets up the game feel of the sets in one click, without deleting anything:
    /// Cinemachine gameplay camera (TestRoomCamera stays, disabled), Feel shakers and volume, PF_GameFeel (Feel director,
    /// popups, cinematics), Text Animator on prompts, the 3D exit door (ProBuilder), weapon pickups and tutorial in set 1,
    /// and balanced ink / heart pickups. Safe to run again: it skips what is already there.
    /// </summary>
    public static class LastFrameGameFeelSetup // One-click setup
    {
        const string k_root = "Assets/LastFrame"; // Project root
        const string k_taSettings = k_root + "/Settings/TextAnimator/LF_AnimatorSettings_Unscaled.asset"; // Text Animator (unscaled)
        const string k_taSource = "Assets/Plugins/Febucci/Text Animator for Unity/Settings/Shared Animator Settings.asset"; // Febucci default
        const string k_volumeProfile = k_root + "/Settings/Rendering/VP_GameFeel.asset"; // Feel volume profile
        const string k_font = k_root + "/Art/Fonts/DynaPuff-Bold SDF.asset"; // Last Frame font
        const string k_gameFeelPrefab = k_root + "/Prefabs/Managers/PF_GameFeel.prefab"; // Director prefab
        const string k_doorModel = k_root + "/Prefabs/Level/PF_Puerta3D.prefab"; // 3D door
        const string k_doorPrefab = k_root + "/Prefabs/Level/PF_SetDoor.prefab"; // Door logic prefab
        const string k_matFolder = k_root + "/Art/Materials/Door3D"; // Door materials
        const string k_pickups = k_root + "/Prefabs/Collectibles"; // Pickup prefabs
        const string k_ink = k_pickups + "/PF_Pickup_Ink.prefab";
        const string k_heart = k_pickups + "/PF_Pickup_Heart.prefab";
        const string k_tape = k_pickups + "/PF_Pickup_Tape.prefab";
        const string k_corrector = k_pickups + "/PF_Pickup_Corrector.prefab";
        const string k_pen = k_pickups + "/PF_Pickup_Pluma.prefab";
        const string k_shakeProfile = "Assets/Feel/MMFeedbacks/MMFeedbacksForThirdParty/Cinemachine/Resources/MM_6D_Shake.asset"; // Feel noise

        static readonly string[] k_sets = { "10_Set1_Tutorial", "11_Set2_Props", "12_Set3_Iluminado", "13_Set4_Camaras", "14_Set5_Reemplazo" };
        // Ink / heart pickups per set (team decision 05/12: more ink as the sets get harder, an extra heart before the boss).
        static readonly Dictionary<string, Vector2Int> k_balance = new Dictionary<string, Vector2Int>
        {
            { "10_Set1_Tutorial", new Vector2Int(1, 1) }, { "11_Set2_Props", new Vector2Int(2, 1) },
            { "12_Set3_Iluminado", new Vector2Int(3, 1) }, { "13_Set4_Camaras", new Vector2Int(3, 1) },
            { "14_Set5_Reemplazo", new Vector2Int(3, 2) },
        };

        static readonly List<string> s_log = new List<string>(); // Report

        [MenuItem("Tools/Last Frame/Game Feel/Setup current set")]
        static void SetupCurrent()
        {
            s_log.Clear();
            PrepareAssets();
            SetupScene(EditorSceneManager.GetActiveScene());
            Debug.Log("[Game Feel setup]\n" + string.Join("\n", s_log));
        }

        [MenuItem("Tools/Last Frame/Game Feel/Setup all 5 sets")]
        public static void SetupAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return; // Keep the user's work
            s_log.Clear();
            PrepareAssets();
            foreach (var name in k_sets)
            {
                string path = $"{k_root}/Scenes/Sets/{name}.unity";
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                SetupScene(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Debug.Log("[Game Feel setup]\n" + string.Join("\n", s_log));
        }

        // ---------- Assets ----------

        public static void PrepareAssets()
        {
            EnsureFolder(k_root + "/Settings/TextAnimator");
            EnsureFolder(k_matFolder);
            TextAnimatorSettings();
            VolumeProfileAsset();
            WeaponPickupPrefab(k_corrector, WeaponId.Corrector, "Arma_Corrector", "Corrector");
            WeaponPickupPrefab(k_pen, WeaponId.Pen, "Arma_Pluma", "Pluma");
            PromptsOnPrefabs();
            DoorModelPrefab();
            GameFeelPrefab();
            AssetDatabase.SaveAssets();
        }

        static AnimatorSettingsScriptable TextAnimatorSettings()
        {
            var s = AssetDatabase.LoadAssetAtPath<AnimatorSettingsScriptable>(k_taSettings);
            if (s) return s;
            AssetDatabase.CopyAsset(k_taSource, k_taSettings); // Copy, keep Febucci's original
            s = AssetDatabase.LoadAssetAtPath<AnimatorSettingsScriptable>(k_taSettings);
            var so = new SerializedObject(s);
            var it = so.GetIterator();
            while (it.Next(true)) if (it.name == "timeScale" && it.propertyType == SerializedPropertyType.Enum) it.enumValueIndex = 1; // Unscaled
            so.ApplyModifiedPropertiesWithoutUndo();
            s_log.Add("Text Animator: unscaled settings copy created");
            return s;
        }

        static VolumeProfile VolumeProfileAsset()
        {
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(k_volumeProfile);
            if (p) return p;
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, k_volumeProfile);
            var v = p.Add<Vignette>(false); v.intensity.value = 0f; v.color.value = Color.black; // Released by LFVignetteShaker_URP
            var ca = p.Add<ChromaticAberration>(false); ca.intensity.Override(0f);
            var ld = p.Add<LensDistortion>(false); ld.intensity.Override(0f);
            foreach (var c in p.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, p); }
            EditorUtility.SetDirty(p);
            s_log.Add("Feel volume profile created");
            return p;
        }

        // Copies the ink pickup into a weapon pickup (same float, glow and prompt), with the HUD weapon drawing.
        static void WeaponPickupPrefab(string path, WeaponId id, string spriteName, string label)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path)) return;
            AssetDatabase.CopyAsset(k_ink, path);
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{k_root}/Art/UI/HUD/Weapons/{spriteName}.png");
            using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
            {
                var root = scope.prefabContentsRoot;
                root.name = System.IO.Path.GetFileNameWithoutExtension(path);
                var ink = root.GetComponent<InkPickup>();
                var weapon = root.AddComponent<WeaponPickup>();
                var from = new SerializedObject(ink); var to = new SerializedObject(weapon);
                foreach (var f in new[] { "m_radius", "m_promptText", "m_visual", "m_bobHeight", "m_bobSpeed", "m_outline", "m_glowSpeed", "m_glowAlpha", "m_prompt", "m_sound", "m_volume" })
                {
                    var prop = from.FindProperty(f); if (prop != null) to.CopyFromSerializedProperty(prop);
                }
                to.FindProperty("m_weapon").enumValueIndex = (int)id;
                to.ApplyModifiedPropertiesWithoutUndo();
                Object.DestroyImmediate(ink, true);
                var model = root.transform.Find("Model3D"); if (model) model.gameObject.SetActive(false); // Inkwell model off (kept)
                var visual = root.transform.Find("Visual");
                if (visual && sprite)
                {
                    float scale = 1.1f / Mathf.Max(0.01f, sprite.bounds.size.y); // About 1.1 m tall
                    var body = visual.Find("Sprite"); if (body) { var sr = body.GetComponent<SpriteRenderer>(); sr.sprite = sprite; sr.enabled = true; body.localScale = Vector3.one * scale; }
                    var outline = visual.Find("Outline"); if (outline) { var sr = outline.GetComponent<SpriteRenderer>(); sr.sprite = sprite; sr.enabled = true; outline.localScale = Vector3.one * scale * 1.18f; }
                    var type = visual.Find("TypeLabel"); if (type) type.gameObject.SetActive(false);
                    var prompt = visual.Find("Prompt"); if (prompt) prompt.localPosition = new Vector3(0f, 1.1f, 0f);
                }
            }
            s_log.Add($"Weapon pickup prefab created: {label}");
        }

        // Text Animator on the prompts of the pickup and door prefabs, with animated texts.
        static void PromptsOnPrefabs()
        {
            foreach (var path in new[] { k_ink, k_heart, k_tape, k_corrector, k_pen })
            {
                if (!AssetDatabase.LoadAssetAtPath<GameObject>(path)) continue;
                using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
                {
                    var c = scope.prefabContentsRoot.GetComponent<Collectible>();
                    if (c) SetupCollectiblePrompt(c);
                }
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(k_doorPrefab))
                using (var scope = new PrefabUtility.EditPrefabContentsScope(k_doorPrefab))
                {
                    var d = scope.prefabContentsRoot.GetComponent<SetDoor>();
                    if (d) SetupDoorPrompt(d);
                }
        }

        static void SetupCollectiblePrompt(Collectible c)
        {
            var so = new SerializedObject(c);
            var text = so.FindProperty("m_promptText");
            if (text != null && text.stringValue == "E") { text.stringValue = "<bounce>E</bounce>"; so.ApplyModifiedPropertiesWithoutUndo(); }
            AddAnimator(c.transform.Find("Visual/Prompt"));
        }

        static void SetupDoorPrompt(SetDoor d)
        {
            var so = new SerializedObject(d);
            var open = so.FindProperty("m_openPrompt"); if (open.stringValue == "E · Salir") open.stringValue = "<bounce>E</bounce> · <wave>Salir</wave>";
            var locked = so.FindProperty("m_lockedPrompt"); if (locked.stringValue == "Necesitas la cinta") locked.stringValue = "<shake>Necesitas la cinta</shake>";
            so.ApplyModifiedPropertiesWithoutUndo();
            var prompt = d.transform.Find("Visual/Prompt");
            if (prompt) { AddAnimator(prompt); prompt.localPosition = new Vector3(0f, 2.9f, 0f); } // Above the SALIDA sign
        }

        static void AddAnimator(Transform t)
        {
            if (!t || !t.GetComponent<TMP_Text>()) return;
            var a = t.GetComponent<TextAnimator_TMP>(); if (!a) a = t.gameObject.AddComponent<TextAnimator_TMP>();
            a.sharedSettings = AssetDatabase.LoadAssetAtPath<AnimatorSettingsScriptable>(k_taSettings);
            EditorUtility.SetDirty(a);
        }

        // Exit door in 3D: frame, leaf on a hinge, push bar, kick plate and a lit SALIDA sign (ProBuilder cubes).
        static void DoorModelPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(k_doorModel)) return;
            var frameMat = Mat("M_Puerta_Marco", new Color(0.22f, 0.16f, 0.14f), true);
            var leafMat = Mat("M_Puerta_Hoja", new Color(0.18f, 0.42f, 0.45f), true);
            var metalMat = Mat("M_Puerta_Metal", new Color(0.78f, 0.74f, 0.66f), true);
            var signMat = Mat("M_Puerta_Letrero", new Color(1f, 0.2f, 0.15f), false);

            var root = new GameObject("PF_Puerta3D");
            Box("Marco Izq", root.transform, new Vector3(0.2f, 3.6f, 0.4f), new Vector3(-1.15f, 1.8f, 0f), frameMat);
            Box("Marco Der", root.transform, new Vector3(0.2f, 3.6f, 0.4f), new Vector3(1.15f, 1.8f, 0f), frameMat);
            Box("Dintel", root.transform, new Vector3(2.5f, 0.22f, 0.4f), new Vector3(0f, 3.49f, 0f), frameMat);
            var hinge = new GameObject("Bisagra").transform; hinge.SetParent(root.transform, false); hinge.localPosition = new Vector3(-1.04f, 0f, 0f);
            var leaf = Box("Hoja", hinge, new Vector3(2.06f, 3.36f, 0.1f), new Vector3(1.03f, 1.7f, 0f), leafMat);
            Box("Barra", leaf.transform, new Vector3(1.5f, 0.09f, 0.09f), new Vector3(0.12f, -0.2f, -0.1f), metalMat);
            Box("Placa", leaf.transform, new Vector3(1.9f, 0.32f, 0.02f), new Vector3(0f, -1.45f, -0.06f), metalMat);
            Box("Ventanilla", leaf.transform, new Vector3(0.5f, 0.7f, 0.02f), new Vector3(0.45f, 0.75f, -0.06f), metalMat);
            var sign = Box("Letrero", root.transform, new Vector3(1.1f, 0.36f, 0.12f), new Vector3(0f, 3.9f, -0.1f), signMat);

            var textGo = new GameObject("Letrero Texto"); textGo.transform.SetParent(root.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 3.9f, -0.17f);
            var tmp = textGo.AddComponent<TextMeshPro>();
            tmp.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_font);
            tmp.text = "SALIDA"; tmp.fontSize = 2.6f; tmp.color = new Color(1f, 0.97f, 0.9f);
            tmp.alignment = TextAlignmentOptions.Center; tmp.rectTransform.sizeDelta = new Vector2(1.1f, 0.36f);

            var lightGo = new GameObject("Luz Letrero"); lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 3.7f, -0.7f);
            var light = lightGo.AddComponent<Light>(); light.type = LightType.Point; light.range = 4.5f; light.intensity = 2f; light.shadows = LightShadows.None;

            var visual = root.AddComponent<DoorVisual3D>();
            var so = new SerializedObject(visual);
            so.FindProperty("m_hinge").objectReferenceValue = hinge;
            so.FindProperty("m_sign").objectReferenceValue = sign.GetComponent<MeshRenderer>();
            so.FindProperty("m_signLight").objectReferenceValue = light;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, k_doorModel);
            Object.DestroyImmediate(root);
            s_log.Add("3D door prefab created (ProBuilder)");
        }

        static ProBuilderMesh Box(string name, Transform parent, Vector3 size, Vector3 localPos, Material mat)
        {
            var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
            pb.gameObject.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.localPosition = localPos;
            pb.SetMaterial(pb.faces, mat);
            pb.ToMesh(); pb.Refresh();
            var col = pb.GetComponent<Collider>(); if (col) Object.DestroyImmediate(col); // Decoration only
            return pb;
        }

        static Material Mat(string name, Color color, bool lit)
        {
            string path = $"{k_matFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            var baseMat = AssetDatabase.LoadAssetAtPath<Material>(k_root + "/Art/Materials/Gameplay/M_Ruido_Caja_de_cartón.mat"); // FlatKit look of the props
            m = lit && baseMat ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void GameFeelPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(k_gameFeelPrefab)) return;
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_font);
            var settings = AssetDatabase.LoadAssetAtPath<AnimatorSettingsScriptable>(k_taSettings);
            var root = new GameObject("PF_GameFeel");
            root.AddComponent<MMTimeManager>(); // Hit-stop and slow motion
            root.AddComponent<GameFeelDirector>();
            var popups = root.AddComponent<FeelPopups>();
            var cine = root.AddComponent<CinematicDirector>();
            foreach (Component c in new Component[] { popups, cine })
            {
                var so = new SerializedObject(c);
                so.FindProperty("m_font").objectReferenceValue = font;
                so.FindProperty("m_animatorSettings").objectReferenceValue = settings;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            PrefabUtility.SaveAsPrefabAsset(root, k_gameFeelPrefab);
            Object.DestroyImmediate(root);
            s_log.Add("PF_GameFeel prefab created");
        }

        // ---------- Scene ----------

        public static void SetupScene(UnityEngine.SceneManagement.Scene scene)
        {
            s_log.Add($"== {scene.name}");
            var player = Object.FindAnyObjectByType<PlayerHealth>();
            if (!player) { s_log.Add("  no player: skipped"); return; }
            var gameplay = player.transform.parent; // "--- Gameplay ---" group (or root)

            CameraRig(player.transform, gameplay);
            FeelVolume(gameplay);
            GameFeelInstance(gameplay, scene.name == SetFlow.FirstSet);
            PromptsInScene();
            Door3D();
            if (scene.name == SetFlow.FirstSet) Tutorial(player.transform);
            if (k_balance.TryGetValue(scene.name, out var counts)) Balance(scene.name, player.transform, counts);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        // Cinemachine follow camera with Feel shakers; TestRoomCamera kept but disabled.
        static void CameraRig(Transform player, Transform parent)
        {
            var cam = Camera.main; if (!cam) { s_log.Add("  no main camera"); return; }
            var brain = cam.GetComponent<CinemachineBrain>(); if (!brain) brain = Undo.AddComponent<CinemachineBrain>(cam.gameObject);
            brain.IgnoreTimeScale = true; // Cinematics blend while paused
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.7f);

            float pitch = 57f, distance = 14f; Vector3 targetOffset = new Vector3(0f, 1f, 2f); // TestRoomCamera defaults
            var old = cam.GetComponent("TestRoomCamera") as Behaviour;
            if (old)
            {
                var so = new SerializedObject(old);
                pitch = so.FindProperty("Pitch").floatValue; distance = so.FindProperty("Distance").floatValue; targetOffset = so.FindProperty("TargetOffset").vector3Value;
                Undo.RecordObject(old, "Disable TestRoomCamera"); old.enabled = false; // Kept, not deleted
            }
            var exists = Object.FindAnyObjectByType<GameplayCameraZoom>();
            if (exists) { s_log.Add("  camera rig already there"); return; }

            Vector3 offset = targetOffset - Quaternion.Euler(pitch, 0f, 0f) * Vector3.forward * distance; // Same framing as before
            var go = new GameObject("CM Gameplay");
            Undo.RegisterCreatedObjectUndo(go, "CM Gameplay");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(player.position + offset, Quaternion.Euler(pitch, 0f, 0f));
            var vcam = go.AddComponent<CinemachineCamera>();
            vcam.Target.TrackingTarget = player;
            vcam.Lens = LensSettings.FromCamera(cam);
            vcam.Priority = 10;
            var follow = go.AddComponent<CinemachineFollow>();
            follow.FollowOffset = offset;
            var tracker = follow.TrackerSettings; tracker.BindingMode = BindingMode.WorldSpace; tracker.PositionDamping = new Vector3(0.25f, 0.25f, 0.25f); follow.TrackerSettings = tracker;
            var noise = go.AddComponent<CinemachineBasicMultiChannelPerlin>();
            noise.NoiseProfile = AssetDatabase.LoadAssetAtPath<NoiseSettings>(k_shakeProfile); noise.AmplitudeGain = 0f; noise.FrequencyGain = 0f; // Still at rest
            go.AddComponent<MMCinemachineCameraShaker>(); // Feel camera shake
            go.AddComponent<CinemachineImpulseListener>(); // Impulses
            go.AddComponent<MMCinemachineZoom>(); // Feel zoom punches
            go.AddComponent<GameplayCameraZoom>(); // Mouse wheel
            s_log.Add("  Cinemachine gameplay camera added (TestRoomCamera disabled)");
        }

        static void FeelVolume(Transform parent)
        {
            if (Object.FindAnyObjectByType<LFVignetteShaker_URP>()) return;
            var go = new GameObject("Feel Volume");
            Undo.RegisterCreatedObjectUndo(go, "Feel Volume");
            go.transform.SetParent(parent, false);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 100; vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(k_volumeProfile);
            go.AddComponent<LFVignetteShaker_URP>();
            go.AddComponent<MMChromaticAberrationShaker_URP>();
            go.AddComponent<MMLensDistortionShaker_URP>();
            s_log.Add("  Feel volume added");
        }

        static void GameFeelInstance(Transform parent, bool tutorial)
        {
            var director = Object.FindAnyObjectByType<GameFeelDirector>();
            if (!director)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(k_gameFeelPrefab), parent.gameObject.scene);
                Undo.RegisterCreatedObjectUndo(go, "PF_GameFeel");
                go.transform.SetParent(parent, false);
                director = go.GetComponent<GameFeelDirector>();
                s_log.Add("  PF_GameFeel added");
            }
            if (tutorial && !director.GetComponent<TutorialDirector>()) { Undo.AddComponent<TutorialDirector>(director.gameObject); s_log.Add("  TutorialDirector added"); }
        }

        static void PromptsInScene()
        {
            foreach (var c in Object.FindObjectsByType<Collectible>(FindObjectsInactive.Include)) SetupCollectiblePrompt(c);
            foreach (var d in Object.FindObjectsByType<SetDoor>(FindObjectsInactive.Include)) SetupDoorPrompt(d);
        }

        // Puts the 3D door in every exit door and hides the sprite placeholder (kept).
        static void Door3D()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(k_doorModel);
            foreach (var door in Object.FindObjectsByType<SetDoor>(FindObjectsInactive.Include))
            {
                if (door.GetComponentInChildren<DoorVisual3D>(true)) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model, door.gameObject.scene);
                Undo.RegisterCreatedObjectUndo(go, "Door 3D");
                go.transform.SetParent(door.transform, false);
                var visual = go.GetComponent<DoorVisual3D>();
                var so = new SerializedObject(visual); so.FindProperty("m_door").objectReferenceValue = door; so.ApplyModifiedProperties();
                foreach (var n in new[] { "Visual/Sprite", "Visual/Outline", "Visual/TypeLabel" })
                {
                    var t = door.transform.Find(n); if (!t) continue;
                    var r = t.GetComponent<Renderer>();
                    if (r) { Undo.RecordObject(r, "Hide placeholder"); r.enabled = false; } // Placeholder hidden, not deleted
                }
                s_log.Add($"  3D door on {door.name}");
            }
        }

        // Set 1: corrector by the animators' desks, pen after the sofa guard, guard facing the TV.
        static void Tutorial(Transform player)
        {
            EnemyAI guard = null;
            foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include)) if (e.name.Contains("Guardia viendo dibujos")) guard = e;
            if (guard)
            {
                Undo.RecordObject(guard.transform, "Guard faces the TV");
                guard.transform.rotation = Quaternion.LookRotation(new Vector3(1.07f, 0f, 2.08f)); // Back to the player's path
                var tutorial = Object.FindAnyObjectByType<TutorialDirector>();
                if (tutorial) { var so = new SerializedObject(tutorial); so.FindProperty("m_stealthTarget").objectReferenceValue = guard; so.ApplyModifiedProperties(); }
                s_log.Add("  sofa guard rotated toward the TV");
            }
            if (!HasWeaponPickup(WeaponId.Corrector)) Place(k_corrector, Sample(new Vector3(2.5f, 0f, 21f)), "Pickup Corrector (tutorial)");
            if (!HasWeaponPickup(WeaponId.Pen))
            {
                var door = Object.FindAnyObjectByType<SetDoor>();
                Vector3 from = guard ? guard.transform.position : player.position;
                Vector3 to = door ? door.transform.position : from + Vector3.forward * 10f;
                Place(k_pen, Sample(Vector3.Lerp(from, to, 0.4f)), "Pickup Pluma (tutorial)");
            }
        }

        static bool HasWeaponPickup(WeaponId id)
        {
            foreach (var w in Object.FindObjectsByType<WeaponPickup>(FindObjectsInactive.Include)) if (w.Weapon == id) return true;
            return false;
        }

        // Adds ink and heart pickups until the set has its share, spread along the way from the start to the tape and the door.
        static void Balance(string sceneName, Transform player, Vector2Int target)
        {
            var taken = new List<Vector3>();
            int ink = 0, hearts = 0;
            foreach (var c in Object.FindObjectsByType<Collectible>(FindObjectsInactive.Exclude))
            {
                taken.Add(c.transform.position);
                if (c is InkPickup) ink++; else if (c is HeartPickup) hearts++;
            }
            var avoid = new List<Vector3> { player.position };
            foreach (var e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Exclude)) avoid.Add(e.transform.position);

            var route = new List<Vector3> { player.position };
            var tape = Object.FindAnyObjectByType<MemoryTape>(); if (tape) route.Add(tape.transform.position);
            var door = Object.FindAnyObjectByType<SetDoor>(); if (door) route.Add(door.transform.position);
            if (route.Count < 2) route.Add(player.position + Vector3.forward * 20f);

            var rng = new System.Random(sceneName.Length * 7919 + 17); // Same result every run
            int added = 0;
            for (int i = 0; i < target.x - ink; i++) if (TryPlace(k_ink, route, taken, avoid, rng, $"Pickup Tinta (balance {i + 1})")) added++;
            for (int i = 0; i < target.y - hearts; i++) if (TryPlace(k_heart, route, taken, avoid, rng, $"Pickup Corazón (balance {i + 1})")) added++;
            s_log.Add($"  pickups: had {ink} ink / {hearts} hearts, target {target.x}/{target.y}, added {added}");
        }

        static bool TryPlace(string prefab, List<Vector3> route, List<Vector3> taken, List<Vector3> avoid, System.Random rng, string name)
        {
            for (int attempt = 0; attempt < 300; attempt++)
            {
                float t = 0.12f + (float)rng.NextDouble() * 0.83f; // Along the route
                Vector3 p = AlongRoute(route, t) + new Vector3((float)rng.NextDouble() * 12f - 6f, 0f, (float)rng.NextDouble() * 12f - 6f); // Side rooms too
                if (!NavMesh.SamplePosition(p, out var hit, 2.5f, NavMesh.AllAreas)) continue;
                if (Near(hit.position, taken, 6f) || Near(hit.position, avoid, 4f)) continue;
                Place(prefab, hit.position, name);
                taken.Add(hit.position);
                return true;
            }
            s_log.Add($"  could not place {name}");
            return false;
        }

        static Vector3 AlongRoute(List<Vector3> route, float t)
        {
            float total = 0f; for (int i = 1; i < route.Count; i++) total += Vector3.Distance(route[i - 1], route[i]);
            float d = t * total;
            for (int i = 1; i < route.Count; i++)
            {
                float seg = Vector3.Distance(route[i - 1], route[i]);
                if (d <= seg) return Vector3.Lerp(route[i - 1], route[i], seg > 0f ? d / seg : 0f);
                d -= seg;
            }
            return route[route.Count - 1];
        }

        static bool Near(Vector3 p, List<Vector3> list, float r)
        {
            foreach (var q in list) { var d = p - q; d.y = 0f; if (d.sqrMagnitude < r * r) return true; }
            return false;
        }

        static Vector3 Sample(Vector3 p) => NavMesh.SamplePosition(p, out var hit, 4f, NavMesh.AllAreas) ? hit.position : p;

        static void Place(string prefab, Vector3 position, string name)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
            var scene = EditorSceneManager.GetActiveScene();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
            Undo.RegisterCreatedObjectUndo(go, name);
            var group = GameObject.Find("--- Pickups (balance 05/12) ---");
            if (!group) { group = new GameObject("--- Pickups (balance 05/12) ---"); Undo.RegisterCreatedObjectUndo(group, "Pickups group"); }
            go.transform.SetParent(group.transform, true);
            go.transform.position = position;
            go.name = name;
            s_log.Add($"  placed {name} at {position}");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
