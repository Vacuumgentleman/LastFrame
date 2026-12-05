using System.Collections.Generic; // Lists
using LastFrame.Collectibles; // WeaponPickup
using LastFrame.GameFeel; // DoorVisual3D, InkBreakable, TVScreen
using LastFrame.Level; // SetDoor
using TMPro; // TextMeshPro
using UnityEditor; // Editor API
using UnityEditor.SceneManagement; // Scenes
using UnityEngine; // Core
using UnityEngine.AI; // NavMeshObstacle

namespace LastFrame.EditorTools // Editor tools of Last Frame
{
    /// <summary>
    /// Tools > Last Frame > Game Feel > Polish 05-12 (second pass after playtest feedback). Nothing is deleted:
    /// - 3D door: solid frame and leaf (colliders), snapped into the wall gap, leaf opens toward the room; longer exit delay for the fade.
    /// - Weapon pickups: the sprite was hidden in the prefab; now visible, bigger, with a name label, glow particles and a warm light.
    /// - Set 1: box barricade before the exit (break it with the pen), security camera tilted down, cartoons on the old TV.
    /// Safe to run again: it skips what is already done.
    /// </summary>
    public static class LastFrameGameFeelPolish // Second setup pass
    {
        const string k_root = "Assets/LastFrame";
        const string k_doorModel = k_root + "/Prefabs/Level/PF_Puerta3D.prefab";
        const string k_doorPrefab = k_root + "/Prefabs/Level/PF_SetDoor.prefab";
        const string k_corrector = k_root + "/Prefabs/Collectibles/PF_Pickup_Corrector.prefab";
        const string k_pen = k_root + "/Prefabs/Collectibles/PF_Pickup_Pluma.prefab";
        const string k_box = k_root + "/Art/Environment/Props/Caja.fbx";
        const string k_taSource = k_root + "/Settings/TextAnimator/LF_AnimatorSettings_Unscaled.asset";
        const string k_taResources = k_root + "/Resources/TextAnimator/LF_AnimatorSettings_Unscaled.asset";
        const float k_exitDelay = 0.9f; // Fade (0.55 s) finishes before the load

        static readonly string[] k_sets = { "10_Set1_Tutorial", "11_Set2_Props", "12_Set3_Iluminado", "13_Set4_Camaras", "14_Set5_Reemplazo" };
        static readonly List<string> s_log = new List<string>();

        [MenuItem("Tools/Last Frame/Game Feel/Polish 05-12 (current set)")]
        static void PolishCurrent()
        {
            s_log.Clear(); PrepareAssets(); PolishScene(EditorSceneManager.GetActiveScene());
            Debug.Log("[Game Feel polish]\n" + string.Join("\n", s_log));
        }

        [MenuItem("Tools/Last Frame/Game Feel/Polish 05-12 (all 5 sets)")]
        public static void PolishAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            s_log.Clear(); PrepareAssets();
            foreach (var name in k_sets)
            {
                var scene = EditorSceneManager.OpenScene($"{k_root}/Scenes/Sets/{name}.unity", OpenSceneMode.Single);
                PolishScene(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Debug.Log("[Game Feel polish]\n" + string.Join("\n", s_log));
        }

        // ---------- Assets ----------

        public static void PrepareAssets()
        {
            // Unscaled Text Animator settings reachable from code (Game Over, Results, menu).
            if (!AssetDatabase.LoadMainAssetAtPath(k_taResources) && AssetDatabase.LoadMainAssetAtPath(k_taSource))
            {
                EnsureFolder(k_root + "/Resources/TextAnimator");
                AssetDatabase.CopyAsset(k_taSource, k_taResources);
                s_log.Add("Text Animator unscaled settings copied to Resources");
            }
            DoorColliders();
            WeaponPickupLook(k_corrector, "Corrector", new Color(0.85f, 0.95f, 1f));
            WeaponPickupLook(k_pen, "Pluma", new Color(0.65f, 0.75f, 1f));
            UIFontsAsset(); TapePictures(); // 05/12 second pass
            using (var scope = new PrefabUtility.EditPrefabContentsScope(k_doorPrefab))
                foreach (var d in scope.prefabContentsRoot.GetComponentsInChildren<SetDoor>(true)) SetExitDelay(d);
            AssetDatabase.SaveAssets();
        }

        // Frame posts and leaf get box colliders: the door is solid when closed and can't be walked around inside the gap.
        static void DoorColliders()
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope(k_doorModel))
            {
                var root = scope.prefabContentsRoot;
                bool changed = false;
                changed |= Solid(root.transform.Find("Marco Izq"), new Vector3(0.2f, 3.6f, 0.4f));
                changed |= Solid(root.transform.Find("Marco Der"), new Vector3(0.2f, 3.6f, 0.4f));
                changed |= Solid(root.transform.Find("Bisagra/Hoja"), new Vector3(2.06f, 3.36f, 0.16f));
                if (changed) s_log.Add("PF_Puerta3D: colliders on frame and leaf");
            }
        }

        static bool Solid(Transform t, Vector3 size)
        {
            if (!t || t.GetComponent<BoxCollider>()) return false;
            var c = t.gameObject.AddComponent<BoxCollider>(); c.center = Vector3.zero; c.size = size;
            return true;
        }

        // The weapon sprite was inactive in the prefab (invisible pickup). Show it bigger, with label, glow and light.
        static void WeaponPickupLook(string path, string label, Color light)
        {
            using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
            {
                var root = scope.prefabContentsRoot.transform;
                if (root.Find("Luz del arma")) return; // Already done
                var visual = root.Find("Visual"); if (!visual) return;
                foreach (var n in new[] { "Sprite", "Outline" })
                {
                    var t = visual.Find(n); if (!t) continue;
                    t.gameObject.SetActive(true);
                    var sr = t.GetComponent<SpriteRenderer>();
                    if (sr && sr.sprite) t.localScale = Vector3.one * (1.4f / Mathf.Max(0.01f, sr.sprite.bounds.size.y)) * (n == "Outline" ? 1.18f : 1f); // About 1.4 m
                }
                visual.localPosition = new Vector3(0f, 0.95f, 0f); // Float a bit higher
                var type = visual.Find("TypeLabel");
                if (type)
                {
                    type.gameObject.SetActive(true);
                    type.localPosition = new Vector3(0f, -0.95f, -0.01f);
                    var tmp = type.GetComponent<TextMeshPro>(); if (tmp) { tmp.text = label; tmp.color = new Color(1f, 0.95f, 0.6f); }
                }
                var prompt = visual.Find("Prompt"); if (prompt) prompt.localPosition = new Vector3(0f, 1.05f, 0f);
                var glow = root.Find("Model3D/PickupGlow");
                if (glow) { var copy = Object.Instantiate(glow.gameObject, root); copy.name = "PickupGlow (arma)"; copy.transform.localPosition = new Vector3(0f, 0.6f, 0f); copy.SetActive(true); }
                var lightGo = new GameObject("Luz del arma"); lightGo.transform.SetParent(root, false); lightGo.transform.localPosition = new Vector3(0f, 1.2f, -0.4f);
                var l = lightGo.AddComponent<Light>(); l.type = LightType.Point; l.range = 3.2f; l.intensity = 2.5f; l.color = light; l.shadows = LightShadows.None;
                s_log.Add($"{label} pickup: visible sprite, label, glow and light");
            }
        }

        static void SetExitDelay(SetDoor d)
        {
            var so = new SerializedObject(d); var p = so.FindProperty("m_exitDelay");
            if (p != null && p.floatValue < k_exitDelay) { p.floatValue = k_exitDelay; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        // ---------- Scene ----------

        public static void PolishScene(UnityEngine.SceneManagement.Scene scene)
        {
            s_log.Add($"== {scene.name}");
            Physics.SyncTransforms();
            foreach (var door in Object.FindObjectsByType<SetDoor>(FindObjectsInactive.Include)) { SetExitDelay(door); SnapDoor(door); }
            if (scene.name == k_sets[0]) { Barricade(); SecurityCamera(); TV(); Set1SecondPass(); }
            EditorSceneManager.MarkSceneDirty(scene);
        }

        // Moves the door into the wall gap in front of (or behind) it and makes the leaf open toward the room.
        static void SnapDoor(SetDoor door)
        {
            var t = door.transform; Vector3 o = t.position + Vector3.up; Vector3 side = t.right * 1.8f;
            if (Physics.CheckSphere(o + side, 0.15f, ~0, QueryTriggerInteraction.Ignore) && Physics.CheckSphere(o - side, 0.15f, ~0, QueryTriggerInteraction.Ignore))
            { s_log.Add($"  {door.name}: already in the wall"); return; }
            foreach (float sign in new[] { 1f, -1f })
            {
                Vector3 dir = t.forward * sign;
                if (!Ray(o + side, dir, out float a) || !Ray(o - side, dir, out float b)) continue;
                if (Mathf.Abs(a - b) > 0.3f || Mathf.Min(a, b) < 0.15f) continue;
                if (Ray(o, dir, out float c) && c < Mathf.Max(a, b) + 0.5f) continue; // No gap in the middle: not a doorway
                float d = (a + b) * 0.5f + 0.15f; // Into the middle of the wall
                Undo.RecordObject(t, "Snap door"); t.position += dir * d;
                var visual = door.GetComponentInChildren<DoorVisual3D>(true);
                if (visual) { var so = new SerializedObject(visual); so.FindProperty("m_openAngle").floatValue = 105f * sign; so.ApplyModifiedProperties(); } // Toward the room
                s_log.Add($"  {door.name}: moved {d:0.00} m into the wall gap, now {t.position}");
                return;
            }
            s_log.Add($"  {door.name}: no wall gap found, left as is");
        }

        static bool Ray(Vector3 from, Vector3 dir, out float dist)
        {
            bool hit = Physics.Raycast(from, dir, out var h, 4f, ~0, QueryTriggerInteraction.Ignore);
            dist = hit ? h.distance : 0f; return hit;
        }

        // Set 1: a row of cardboard boxes across the exit room. Breaking any of them with the pen opens the way.
        static void Barricade()
        {
            if (Object.FindAnyObjectByType<InkBreakable>(FindObjectsInactive.Include)) { s_log.Add("  barricade already there"); return; }
            var boxModel = AssetDatabase.LoadAssetAtPath<GameObject>(k_box);
            var group = new GameObject("--- Barricada de cajas (rompible con pluma, 05/12) ---");
            Undo.RegisterCreatedObjectUndo(group, "Barricade");
            const float x0 = 7.15f, x1 = 12.07f, z = 56.0f, h = 1.3f, depth = 0.9f; // From the left wall to the crates by the right wall
            int count = 4; float w = (x1 - x0) / count;
            var rng = new System.Random(512);
            for (int i = 0; i < count; i++)
            {
                var seg = new GameObject($"Cajas {i + 1}");
                seg.transform.SetParent(group.transform, false);
                seg.transform.position = new Vector3(x0 + w * (i + 0.5f), 0f, z);
                var col = seg.AddComponent<BoxCollider>(); col.size = new Vector3(w, h, depth); col.center = new Vector3(0f, h * 0.5f, 0f);
                var obstacle = seg.AddComponent<NavMeshObstacle>(); obstacle.shape = NavMeshObstacleShape.Box; obstacle.size = col.size; obstacle.center = col.center; obstacle.carving = true;
                var visual = new GameObject("Visual").transform; visual.SetParent(seg.transform, false);
                seg.AddComponent<InkBreakable>();
                for (int row = 0; row < 2; row++)
                    for (int c = 0; c < 2; c++)
                    {
                        if (row == 1 && c == (i % 2)) continue; // Uneven top: reads as a pile
                        var box = (GameObject)PrefabUtility.InstantiatePrefab(boxModel, seg.scene);
                        box.transform.SetParent(visual, false);
                        foreach (var cc in box.GetComponentsInChildren<Collider>()) cc.enabled = false; // The segment collider is the one that counts
                        Fit(box, new Vector3(w * 0.5f, h * 0.5f, depth) * 0.95f);
                        box.transform.localPosition = new Vector3((c - 0.5f) * w * 0.5f, row * h * 0.5f, (float)(rng.NextDouble() - 0.5) * 0.1f) + box.transform.localPosition;
                        box.transform.localRotation = Quaternion.Euler(0f, (float)(rng.NextDouble() - 0.5) * 14f, 0f);
                    }
            }
            s_log.Add($"  barricade of {count} box piles at z={z} (x {x0}..{x1})");
        }

        // Scales a model to fit a cell and rests it on y = 0 of its parent.
        static void Fit(GameObject go, Vector3 cell)
        {
            var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return;
            go.transform.localScale = Vector3.one; go.transform.localPosition = Vector3.zero;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var s = new Vector3(cell.x / Mathf.Max(0.01f, b.size.x), cell.y / Mathf.Max(0.01f, b.size.y), cell.z / Mathf.Max(0.01f, b.size.z));
            float u = Mathf.Min(s.x, s.y, s.z); // Uniform, keeps the box shape
            go.transform.localScale = Vector3.one * u;
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            Vector3 local = go.transform.parent.InverseTransformPoint(b.center);
            float bottom = local.y - b.extents.y / go.transform.parent.lossyScale.y;
            go.transform.localPosition = new Vector3(-local.x, -bottom, -local.z); // Centered, on the floor
        }

        // Set 1 security camera looked over everyone's heads (16°); now tilted down so its cone reaches the floor.
        static void SecurityCamera()
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (t.name != "Camera" || !t.parent || t.parent.name != "Camera Pivot") continue;
                var e = t.localEulerAngles; if (e.x >= 34f && e.x < 90f) continue;
                Undo.RecordObject(t, "Tilt security camera"); t.localEulerAngles = new Vector3(35f, e.y, e.z);
                s_log.Add($"  security camera tilted from {e.x:0}° to 35°");
            }
        }

        static void TV()
        {
            var tv = GameObject.Find("Televisor antiguo (dibujos en bucle)");
            if (!tv) { s_log.Add("  TV not found"); return; }
            float yaw = tv.transform.eulerAngles.y;
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, 200f)) < 1f) // Its screen faced away from the sofa guard and the game camera
            {
                Undo.RecordObject(tv.transform, "Turn TV"); tv.transform.rotation = Quaternion.Euler(0f, yaw - 180f, 0f);
                s_log.Add("  TV turned 180° so its screen faces the guard and the camera");
            }
            if (tv.GetComponent<TVScreen>()) return;
            Undo.AddComponent<TVScreen>(tv);
            s_log.Add("  cartoons on the old TV");
        }

        // ---------- Second pass (05/12, after the second playtest) ----------

        const string k_fontsAsset = k_root + "/Resources/LF_UIFonts.asset";
        const string k_inkPrefab = k_root + "/Prefabs/Collectibles/PF_Pickup_Ink.prefab";

        // Resources/LF_UIFonts: points to Caprasimo and DynaPuff so code can use the project fonts in any scene.
        static void UIFontsAsset()
        {
            if (AssetDatabase.LoadAssetAtPath<UIFonts>(k_fontsAsset)) return;
            var fonts = ScriptableObject.CreateInstance<UIFonts>();
            fonts.Title = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_root + "/Art/Fonts/Caprasimo-Regular SDF.asset");
            fonts.Body = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_root + "/Art/Fonts/DynaPuff-Bold SDF.asset");
            EnsureFolder(k_root + "/Resources");
            AssetDatabase.CreateAsset(fonts, k_fontsAsset);
            s_log.Add("Resources/LF_UIFonts created");
        }

        // Memory pictures of the tapes (Resources/Cintas/Cinta_N.png): UI textures, no mipmaps, full size.
        static void TapePictures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { k_root + "/Resources/Cintas" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                if (imp.mipmapEnabled == false && imp.maxTextureSize == 2048 && imp.textureCompression == TextureImporterCompression.CompressedHQ) continue;
                imp.textureType = TextureImporterType.Default; imp.mipmapEnabled = false; imp.maxTextureSize = 2048;
                imp.textureCompression = TextureImporterCompression.CompressedHQ; imp.wrapMode = TextureWrapMode.Clamp; imp.npotScale = TextureImporterNPOTScale.None;
                imp.SaveAndReimport();
                s_log.Add("  tape picture set up: " + path);
            }
        }

        // Set 1 second pass: boxes break with the corrector, the ON AIR sign is hit with ink to open the exit,
        // an endless inkwell next to it, the TV guard moved left with the tape and projector behind it (reward for a stealth takedown).
        static void Set1SecondPass()
        {
            // 1) Boxes: corrector.
            foreach (var b in Object.FindObjectsByType<InkBreakable>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(b); var p = so.FindProperty("m_breakWith");
                if (p.enumValueIndex == (int)InkBreakable.BreakWith.Corrector) continue;
                p.enumValueIndex = (int)InkBreakable.BreakWith.Corrector; so.ApplyModifiedProperties();
                if (b.transform.parent && b.transform.parent.name.Contains("con pluma")) { Undo.RecordObject(b.transform.parent.gameObject, "Rename"); b.transform.parent.name = "--- Barricada de cajas (a golpes con el corrector, 05/12) ---"; }
                s_log.Add($"  {b.name}: breaks with the corrector");
            }

            // 2) ON AIR sign next to the exit: ink target.
            var onAir = GameObject.Find("Luz ON AIR");
            if (onAir && !onAir.GetComponent<InkTarget>()) { Undo.AddComponent<InkTarget>(onAir); s_log.Add("  ON AIR sign: ink target (opens the exit)"); }
            else if (!onAir) s_log.Add("  ON AIR sign not found");

            // 3) Endless inkwell in front of the boxes, on the left (where Ollie stands to shoot the sign).
            const string wellName = "Tintero sin fondo (tutorial, 05/12)";
            if (!GameObject.Find(wellName))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_inkPrefab);
                var parent = GameObject.Find("Collectibles");
                var well = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent ? parent.transform : null);
                Undo.RegisterCreatedObjectUndo(well, "Inkwell");
                well.name = wellName;
                well.transform.position = new Vector3(8.3f, 0.04f, 53.6f);
                var ink = well.GetComponent<InkPickup>();
                var so = new SerializedObject(ink); so.FindProperty("m_respawnAfter").floatValue = 1.5f; so.ApplyModifiedProperties();
                s_log.Add($"  endless inkwell at {well.transform.position}");
            }
            EndlessInkLook(GameObject.Find(wellName));

            // 4) TV guard 4 m to the left, the TV and its glow with it (it keeps watching the same cartoons).
            const float dx = -4.0f;
            var guard = GameObject.Find("Capibara IA · Guardia viendo dibujos");
            if (guard && guard.transform.position.x > 2f)
            {
                var tv = GameObject.Find("Televisor antiguo (dibujos en bucle)"); var glow = GameObject.Find("Brillo de la tele");
                Vector3 oldGuard = guard.transform.position;
                foreach (var go in new[] { guard, tv, glow }) if (go) { Undo.RecordObject(go.transform, "Move guard"); go.transform.position += new Vector3(dx, 0f, 0f); }
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) // Its armchair and the light pool on the floor go too
                    if ((t.name == "Sillón" || t.name == "Zona de luz") && Vector3.Distance(Flat(t.position), Flat(oldGuard)) < 1.5f)
                    { Undo.RecordObject(t, "Move guard"); t.position += new Vector3(dx, 0f, 0f); s_log.Add($"  {t.name} moved with the guard"); }
                var ai = guard.GetComponent<LastFrame.Enemies.EnemyAI>();
                var pts = new SerializedObject(ai).FindProperty("m_patrolPoints");
                for (int i = 0; i < pts.arraySize; i++) { var t = pts.GetArrayElementAtIndex(i).objectReferenceValue as Transform; if (t) { Undo.RecordObject(t, "Move guard"); t.position += new Vector3(dx, 0f, 0f); } }
                s_log.Add($"  TV guard moved to {guard.transform.position} with its TV");

                // 5) Projector and tape right behind the guard: to get the tape she has to sneak behind it (melee takedown).
                Vector3 g = guard.transform.position; Vector3 back = -guard.transform.forward; back.y = 0f; back.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, back);
                var tape = Object.FindAnyObjectByType<MemoryTape>(FindObjectsInactive.Include);
                var projector = GameObject.Find("Proyector de cine (encendido)");
                var label = GameObject.Find("Label · CINTA (OBLIGATORIA: ABRE LA SALIDA)");
                Vector3 tapeOld = tape ? tape.transform.position : Vector3.zero;
                if (tape)
                {
                    Vector3 tapeNew = g + back * 1.8f; tapeNew.y = tapeOld.y;
                    Undo.RecordObject(tape.transform, "Move tape"); tape.transform.position = tapeNew;
                    if (label) { Undo.RecordObject(label.transform, "Move label"); label.transform.position += tapeNew - tapeOld; }
                    s_log.Add($"  tape moved behind the guard: {tapeNew}");
                }
                if (projector)
                {
                    var pt = projector.transform; Vector3 beamLocal = pt.InverseTransformDirection(tapeOld - pt.position); beamLocal.y = 0f; // Its beam pointed at the tape
                    Vector3 pNew = g + back * 3.2f + right * 0.9f; pNew.y = pt.position.y;
                    Undo.RecordObject(pt, "Move projector"); pt.position = pNew;
                    Vector3 aim = (tv ? tv.transform.position : g) - pNew; aim.y = 0f; // It projects over the guard toward the TV
                    if (beamLocal.sqrMagnitude > 0.01f && aim.sqrMagnitude > 0.01f) pt.rotation = Quaternion.FromToRotation(pt.TransformDirection(beamLocal.normalized), aim.normalized) * pt.rotation;
                    s_log.Add($"  projector moved behind the guard: {pNew}");
                }
                Physics.SyncTransforms();
                foreach (var probe in new[] { tape ? tape.transform.position : g, projector ? projector.transform.position : g })
                    foreach (var c in Physics.OverlapSphere(probe + Vector3.up * 0.6f, 0.45f, ~0, QueryTriggerInteraction.Ignore))
                        if (!c.transform.IsChildOf(guard.transform) && (!projector || !c.transform.IsChildOf(projector.transform)) && (!tape || !c.transform.IsChildOf(tape.transform)))
                            s_log.Add($"    overlap at {probe}: {c.name}");
            }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // The endless inkwell must read from the top camera: open floor between the crate and the boxes, bigger, a name label and a blue light.
        static void EndlessInkLook(GameObject well)
        {
            // Second look (05/12): the first one turned on the flat sprite and its outline on top of the 3D inkwell
            // (black square behind it), the label crossed the bottle and the light washed it pink. Now: only the 3D bottle,
            // a bit bigger, the label above it in the game font, and a soft blue light.
            if (!well) return;
            Undo.RecordObject(well.transform, "Inkwell"); well.transform.position = new Vector3(9.7f, 0.04f, 53.2f);
            var visual = well.transform.Find("Visual");
            if (visual)
            {
                Undo.RecordObject(visual, "Inkwell"); visual.localScale = Vector3.one * 1.25f;
                foreach (Transform c in visual)
                {
                    if (c.name == "Sprite" || c.name == "Outline") { Undo.RecordObject(c.gameObject, "Inkwell"); c.gameObject.SetActive(false); }
                    if (c.name == "Model3D") { Undo.RecordObject(c.gameObject, "Inkwell"); c.gameObject.SetActive(true); }
                }
                var label = visual.Find("TypeLabel");
                if (label)
                {
                    Undo.RecordObject(label.gameObject, "Inkwell"); label.gameObject.SetActive(true);
                    Undo.RecordObject(label, "Inkwell"); label.localPosition = new Vector3(0f, 2.2f, -1.5f);
                    var tmp = label.GetComponent<TMP_Text>();
                    if (tmp)
                    {
                        Undo.RecordObject(tmp, "Inkwell"); tmp.text = "Tinta infinita"; tmp.color = new Color(0.78f, 0.9f, 1f); tmp.fontStyle = FontStyles.Bold;
                        var fonts = AssetDatabase.LoadAssetAtPath<UIFonts>(k_fontsAsset); if (fonts && fonts.Body) tmp.font = fonts.Body;
                    }
                }
            }
            var lt = well.transform.Find("Luz del tintero");
            if (!lt) { var lg = new GameObject("Luz del tintero"); Undo.RegisterCreatedObjectUndo(lg, "Inkwell"); lg.transform.SetParent(well.transform, false); lg.AddComponent<Light>(); lt = lg.transform; }
            lt.localPosition = new Vector3(0f, 1.2f, 0f);
            var l = lt.GetComponent<Light>(); Undo.RecordObject(l, "Inkwell"); l.type = LightType.Point; l.range = 2.2f; l.intensity = 0.9f; l.color = new Color(0.55f, 0.72f, 1f);
            s_log.Add($"  endless inkwell look: 3D bottle only, label above, soft light");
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
