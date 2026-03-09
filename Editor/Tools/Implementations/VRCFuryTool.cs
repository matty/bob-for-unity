using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace BobForUnity.Tools.Implementations
{
    /// <summary>
    /// Consolidated tool for working with VRCFury components.
    /// VRCFury is a popular non-destructive avatar tool for VRChat.
    /// All VRCFury types are discovered via reflection to avoid compile-time dependencies.
    /// </summary>
    public class VRCFuryTool : ToolBase
    {
        public override string Name => "vrcfury";
        public override string Description => "Inspect, add, and remove VRCFury components. Supports all ~30 feature types via add_feature, plus dedicated actions for toggles, armature links, blendshape links, full controllers, and gestures.";

        protected override Dictionary<string, object> GetInputSchema()
        {
            return MakeSchema(
                new Dictionary<string, object>
                {
                    { "action", EnumProperty("Action to perform",
                        new List<object> { "inspect", "add_toggle", "add_armature_link", "add_blendshape_link", "add_full_controller", "add_feature", "add_gesture", "remove", "list_features" }) },
                    { "gameobject_name", StringProperty("Target GameObject name") },
                    { "include_children", BoolProperty("Include children (default: true)") },
                    { "menu_path", StringProperty("Toggle menu path, e.g. 'Clothing/Hat'") },
                    { "default_on", BoolProperty("Toggle default state (default: true)") },
                    { "saved", BoolProperty("Save state between sessions (default: true)") },
                    { "slider", BoolProperty("Use radial slider (default: false)") },
                    { "objects_to_toggle", StringProperty("Comma-separated GameObject names to include in toggle state") },
                    { "blendshapes", StringProperty("Comma-separated blendshape specs: 'renderer:shapeName=value'") },
                    { "link_to", StringProperty("Armature root Transform name (auto-detected if omitted)") },
                    { "keep_bone_offsets", BoolProperty("Keep bone offsets (default: false)") },
                    { "mesh_rewrite_scaling", NumberProperty("Mesh rewrite scaling, 0=disable (default: 0)") },
                    { "source_renderer", StringProperty("Source SkinnedMeshRenderer GameObject") },
                    { "target_renderer", StringProperty("Target SkinnedMeshRenderer GameObject") },
                    { "include_all", BoolProperty("Include all matching blendshapes (default: true)") },
                    { "exact_match", BoolProperty("Require exact blendshape name match (default: false)") },
                    { "excludes", StringProperty("Comma-separated blendshape names to exclude") },
                    { "index", IntProperty("Component index for remove (0-based)") },
                    { "feature_type", StringProperty("VRCFury feature type name filter (e.g. Toggle, ArmatureLink)") },
                    { "controller_path", StringProperty("Asset path to AnimatorController") },
                    { "parameters_path", StringProperty("Asset path to VRC expression parameters") },
                    { "layer_type", EnumProperty("Animator layer type",
                        new List<object> { "FX", "Gesture", "Action", "Sitting", "TPose", "IKPose" }) },
                    { "from_path", StringProperty("Source menu path (MoveMenuItem)") },
                    { "to_path", StringProperty("Destination/target path (MoveMenuItem, SetIcon, ReorderMenuItem, SpsOptions)") },
                    { "pin_number", StringProperty("Security PIN number (SecurityLock)") },
                    { "write_defaults_mode", EnumProperty("Write defaults mode (FixWriteDefaults)",
                        new List<object> { "Auto", "ForceOff", "ForceOn", "Disabled" }) },
                    { "menu_item_position", IntProperty("Menu item position (ReorderMenuItem)") },
                    { "gesture_hand", EnumProperty("Gesture hand",
                        new List<object> { "EITHER", "LEFT", "RIGHT", "COMBO" }) },
                    { "gesture_sign", EnumProperty("Gesture sign",
                        new List<object> { "NEUTRAL", "FIST", "HANDOPEN", "FINGERPOINT", "VICTORY", "ROCKNROLL", "HANDGUN", "THUMBSUP" }) },
                    { "gesture_combo_sign", EnumProperty("Combo gesture sign (for COMBO hand)",
                        new List<object> { "NEUTRAL", "FIST", "HANDOPEN", "FINGERPOINT", "VICTORY", "ROCKNROLL", "HANDGUN", "THUMBSUP" }) },
                    { "radius", NumberProperty("Radius (AdvancedCollider)") },
                    { "height", NumberProperty("Height (AdvancedCollider)") }
                },
                new List<object> { "action" });
        }

        public override string Execute(Dictionary<string, object> input)
        {
            string action = GetString(input, "action", "");

            switch (action)
            {
                case "inspect": return ExecuteInspect(input);
                case "add_toggle": return ExecuteAddToggle(input);
                case "add_armature_link": return ExecuteAddArmatureLink(input);
                case "add_blendshape_link": return ExecuteAddBlendshapeLink(input);
                case "add_full_controller": return ExecuteAddFullController(input);
                case "add_feature": return ExecuteAddFeature(input);
                case "add_gesture": return ExecuteAddGesture(input);
                case "remove": return ExecuteRemove(input);
                case "list_features": return ExecuteListFeatures(input);
                default: return $"Error: Unknown action '{action}'. Use one of: inspect, add_toggle, add_armature_link, add_blendshape_link, add_full_controller, add_feature, add_gesture, remove, list_features.";
            }
        }

        // ─────────────────────────────────────────────
        // INSPECT
        // ─────────────────────────────────────────────

        private string ExecuteInspect(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            bool includeChildren = GetBool(input, "include_children", true);

            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for inspect action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            if (!VRCFuryTypeHelper.IsAvailable())
                return "Error: VRCFury is not installed in this project. Install it from https://vrcfury.com";

            var sb = new StringBuilder();
            sb.AppendLine($"=== VRCFury Components on '{goName}' ===");

            // Find all VRCFury components
            var vrcFuryBaseType = VRCFuryTypeHelper.FindVRCFuryType("VRCFury");
            Component[] components;

            if (vrcFuryBaseType != null)
            {
                components = includeChildren
                    ? go.GetComponentsInChildren(vrcFuryBaseType, true)
                    : go.GetComponents(vrcFuryBaseType);
            }
            else
            {
                // Fallback: search for any component in VRCFury namespace
                var allComps = includeChildren
                    ? go.GetComponentsInChildren<Component>(true)
                    : go.GetComponents<Component>();
                components = allComps.Where(c => c != null && c.GetType().Namespace != null &&
                    c.GetType().Namespace.Contains("VRCFury")).ToArray();
            }

            if (components.Length == 0)
            {
                sb.AppendLine("No VRCFury components found.");
                return sb.ToString();
            }

            sb.AppendLine($"Found {components.Length} VRCFury component(s):");

            foreach (var comp in components)
            {
                if (comp == null) continue;
                string typeName = comp.GetType().Name;
                string objPath = GetRelativeHierarchyPath(comp.transform, go.transform);

                sb.AppendLine($"\n  [{typeName}] on {objPath}");

                // Try to extract feature details from the content field
                var content = VRCFuryTypeHelper.GetFieldValue(comp, "content");
                if (content != null)
                {
                    DescribeContent(sb, content, "    ");
                }
                else
                {
                    // Inspect serialized properties as fallback
                    var serializedObj = new SerializedObject(comp);
                    var prop = serializedObj.GetIterator();
                    prop.Next(true);
                    int propCount = 0;
                    do
                    {
                        if (prop.name == "m_Script" || prop.name == "m_ObjectHideFlags") continue;
                        if (propCount >= 15) { sb.AppendLine("    ... (more properties)"); break; }
                        sb.AppendLine($"    {prop.name}: {GetPropertyValue(prop)}");
                        propCount++;
                    } while (prop.NextVisible(false));
                    serializedObj.Dispose();
                }
            }

            return sb.ToString();
        }

        // ─────────────────────────────────────────────
        // ADD TOGGLE
        // ─────────────────────────────────────────────

        private string ExecuteAddToggle(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string menuPath = GetString(input, "menu_path", "");
            bool defaultOn = GetBool(input, "default_on", true);
            bool saved = GetBool(input, "saved", true);
            bool slider = GetBool(input, "slider", false);
            string objectsToToggle = GetString(input, "objects_to_toggle");
            string blendshapes = GetString(input, "blendshapes");

            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for add_toggle action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            if (!VRCFuryTypeHelper.IsAvailable())
                return "Error: VRCFury is not installed.";

            var vrcFuryType = VRCFuryTypeHelper.FindVRCFuryType("VRCFury");
            if (vrcFuryType == null)
                return "Error: VRCFury main component type not found.";

            // Create Toggle feature instance and set properties via reflection
            var toggle = VRCFuryTypeHelper.CreateFeatureInstance("Toggle");
            if (toggle == null)
                return "Error: Could not create Toggle feature. VRCFury Toggle type not found.";

            VRCFuryTypeHelper.SetFieldValue(toggle, "name", menuPath);
            VRCFuryTypeHelper.SetFieldValue(toggle, "defaultOn", defaultOn);
            VRCFuryTypeHelper.SetFieldValue(toggle, "saved", saved);
            VRCFuryTypeHelper.SetFieldValue(toggle, "slider", slider);

            // Add VRCFury component and assign the feature to the [SerializeReference] content field
            var comp = Undo.AddComponent(go, vrcFuryType);
            if (comp == null)
                return "Error: Failed to add VRCFury component.";

            if (!VRCFuryTypeHelper.AssignContent(comp, toggle))
                return "Error: Failed to assign Toggle feature to VRCFury component.";

            // Populate toggle state actions via SerializedObject
            var extras = PopulateStateActions(comp, "content.state.actions", objectsToToggle, blendshapes, go.transform.root);

            EditorUtility.SetDirty(comp);

            string toggleInfo = !string.IsNullOrEmpty(menuPath) ? $" menu='{menuPath}'" : "";
            string extrasInfo = extras.Count > 0 ? $" actions=[{string.Join(", ", extras)}]" : "";
            return $"Added VRCFury toggle to '{goName}'{toggleInfo} (default={defaultOn}, saved={saved}){extrasInfo}.";
        }

        // ─────────────────────────────────────────────
        // ADD ARMATURE LINK
        // ─────────────────────────────────────────────

        private string ExecuteAddArmatureLink(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string linkTo = GetString(input, "link_to");
            bool keepOffsets = GetBool(input, "keep_bone_offsets", false);
            float meshScaling = GetFloat(input, "mesh_rewrite_scaling", 0f);

            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for add_armature_link action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            if (!VRCFuryTypeHelper.IsAvailable())
                return "Error: VRCFury is not installed.";

            var vrcFuryType = VRCFuryTypeHelper.FindVRCFuryType("VRCFury");
            if (vrcFuryType == null)
                return "Error: VRCFury component type not found.";

            // Create ArmatureLink feature instance and configure via reflection
            var armatureLink = VRCFuryTypeHelper.CreateFeatureInstance("ArmatureLink");
            if (armatureLink == null)
                return "Error: Could not create ArmatureLink feature. VRCFury ArmatureLink type not found.";

            // Set alignment flags (inverse of keep_bone_offsets)
            bool align = !keepOffsets;
            VRCFuryTypeHelper.SetFieldValue(armatureLink, "alignPosition", align);
            VRCFuryTypeHelper.SetFieldValue(armatureLink, "alignRotation", align);
            VRCFuryTypeHelper.SetFieldValue(armatureLink, "alignScale", align);

            if (meshScaling > 0)
            {
                VRCFuryTypeHelper.SetFieldValue(armatureLink, "skinRewriteScalingFactor", meshScaling);
                VRCFuryTypeHelper.SetFieldValue(armatureLink, "autoScaleFactor", false);
            }

            // Configure linkTo target if specified
            if (!string.IsNullOrEmpty(linkTo))
            {
                var linkTransform = FindTransformByName(go.transform.root, linkTo);
                if (linkTransform != null)
                {
                    // Modify the default linkTo list entry to use an object reference
                    var linkToList = VRCFuryTypeHelper.GetFieldValue(armatureLink, "linkTo") as System.Collections.IList;
                    if (linkToList != null && linkToList.Count > 0)
                    {
                        var firstEntry = linkToList[0];
                        VRCFuryTypeHelper.SetFieldValue(firstEntry, "useBone", false);
                        VRCFuryTypeHelper.SetFieldValue(firstEntry, "useObj", true);
                        VRCFuryTypeHelper.SetFieldValue(firstEntry, "obj", linkTransform.gameObject);
                    }
                }
            }

            // Add VRCFury component and assign the feature
            var comp = Undo.AddComponent(go, vrcFuryType);
            if (comp == null)
                return "Error: Failed to add VRCFury component.";

            if (!VRCFuryTypeHelper.AssignContent(comp, armatureLink))
                return "Error: Failed to assign ArmatureLink feature to VRCFury component.";

            EditorUtility.SetDirty(comp);

            return $"Added VRCFury Armature Link to '{goName}'" +
                   (!string.IsNullOrEmpty(linkTo) ? $" linked to '{linkTo}'" : "") + ".";
        }

        // ─────────────────────────────────────────────
        // ADD BLENDSHAPE LINK
        // ─────────────────────────────────────────────

        private string ExecuteAddBlendshapeLink(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string sourceName = GetString(input, "source_renderer");
            string targetName = GetString(input, "target_renderer");
            bool includeAll = GetBool(input, "include_all", true);
            bool exactMatch = GetBool(input, "exact_match", false);
            string excludes = GetString(input, "excludes");

            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for add_blendshape_link action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            if (!VRCFuryTypeHelper.IsAvailable())
                return "Error: VRCFury is not installed.";

            var vrcFuryType = VRCFuryTypeHelper.FindVRCFuryType("VRCFury");
            if (vrcFuryType == null)
                return "Error: VRCFury component type not found.";

            // Create BlendShapeLink feature instance
            var blendShapeLink = VRCFuryTypeHelper.CreateFeatureInstance("BlendShapeLink");
            if (blendShapeLink == null)
                return "Error: Could not create BlendShapeLink feature. VRCFury BlendShapeLink type not found.";

            // Set includeAll and exactMatch before assigning content
            VRCFuryTypeHelper.SetFieldValue(blendShapeLink, "includeAll", includeAll);
            VRCFuryTypeHelper.SetFieldValue(blendShapeLink, "exactMatch", exactMatch);

            // Add VRCFury component and assign the feature
            var comp = Undo.AddComponent(go, vrcFuryType);
            if (comp == null)
                return "Error: Failed to add VRCFury component.";

            if (!VRCFuryTypeHelper.AssignContent(comp, blendShapeLink))
                return "Error: Failed to assign BlendShapeLink feature to VRCFury component.";

            var serializedObj = new SerializedObject(comp);

            // Set source renderer via SerializedProperty (for proper Unity Object reference handling)
            if (!string.IsNullOrEmpty(sourceName))
            {
                var sourceGo = GameObject.Find(sourceName);
                if (sourceGo != null)
                {
                    var smr = sourceGo.GetComponent<SkinnedMeshRenderer>();
                    if (smr != null)
                    {
                        var linkSkinsProp = serializedObj.FindProperty("content.linkSkins");
                        if (linkSkinsProp != null && linkSkinsProp.isArray)
                        {
                            linkSkinsProp.InsertArrayElementAtIndex(0);
                            var rendererProp = linkSkinsProp.GetArrayElementAtIndex(0)
                                .FindPropertyRelative("renderer");
                            if (rendererProp != null)
                                rendererProp.objectReferenceValue = smr;
                        }
                    }
                }
            }

            // Populate excludes list
            if (!string.IsNullOrEmpty(excludes))
            {
                var excludesProp = serializedObj.FindProperty("content.excludes");
                if (excludesProp != null && excludesProp.isArray)
                {
                    var names = excludes.Split(',');
                    foreach (var name in names)
                    {
                        string trimmed = name.Trim();
                        if (string.IsNullOrEmpty(trimmed)) continue;
                        int idx = excludesProp.arraySize;
                        excludesProp.InsertArrayElementAtIndex(idx);
                        excludesProp.GetArrayElementAtIndex(idx).stringValue = trimmed;
                    }
                }
            }

            serializedObj.ApplyModifiedProperties();
            serializedObj.Dispose();

            EditorUtility.SetDirty(comp);

            var details = new List<string>();
            if (!includeAll) details.Add("includeAll=false");
            if (exactMatch) details.Add("exactMatch=true");
            if (!string.IsNullOrEmpty(excludes)) details.Add($"excludes=[{excludes}]");
            string detailStr = details.Count > 0 ? $" ({string.Join(", ", details)})" : "";

            return $"Added VRCFury Blendshape Link to '{goName}'{detailStr}.";
        }

        // ─────────────────────────────────────────────
        // REMOVE
        // ─────────────────────────────────────────────

        private string ExecuteRemove(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            int index = GetInt(input, "index", 0);
            string featureType = GetString(input, "feature_type");

            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for remove action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            if (!VRCFuryTypeHelper.IsAvailable())
                return "Error: VRCFury is not installed.";

            var vrcFuryBaseType = VRCFuryTypeHelper.FindVRCFuryType("VRCFury");
            if (vrcFuryBaseType == null)
                return "Error: VRCFury component type not found.";

            var components = go.GetComponents(vrcFuryBaseType);
            if (components.Length == 0)
                return $"Error: No VRCFury components found on '{goName}'.";

            Component target = null;

            if (!string.IsNullOrEmpty(featureType))
            {
                // Find first component whose content type name matches featureType
                foreach (var comp in components)
                {
                    var content = VRCFuryTypeHelper.GetFieldValue(comp, "content");
                    if (content != null && content.GetType().Name.Equals(featureType, StringComparison.OrdinalIgnoreCase))
                    {
                        target = comp;
                        break;
                    }
                }

                if (target == null)
                    return $"Error: No VRCFury component with feature type '{featureType}' found on '{goName}'.";
            }
            else
            {
                if (index < 0 || index >= components.Length)
                    return $"Error: Index {index} out of range. '{goName}' has {components.Length} VRCFury component(s) (0-{components.Length - 1}).";
                target = components[index];
            }

            var contentForLog = VRCFuryTypeHelper.GetFieldValue(target, "content");
            string typeName = contentForLog != null ? contentForLog.GetType().Name : "Unknown";

            Undo.DestroyObjectImmediate(target);

            return $"Removed VRCFury component ({typeName}) from '{goName}'.";
        }

        // ─────────────────────────────────────────────
        // ADD FULL CONTROLLER
        // ─────────────────────────────────────────────

        private string ExecuteAddFullController(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string controllerPath = GetString(input, "controller_path");
            string menuPath = GetString(input, "menu_path");
            string parametersPath = GetString(input, "parameters_path");
            string layerType = GetString(input, "layer_type", "FX");

            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for add_full_controller action.";
            if (string.IsNullOrEmpty(controllerPath))
                return "Error: 'controller_path' is required for add_full_controller action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            // Validate controller asset exists
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);
            if (controller == null)
                return $"Error: No AnimatorController found at '{controllerPath}'.";

            if (!VRCFuryTypeHelper.IsAvailable())
                return "Error: VRCFury is not installed.";

            var vrcFuryType = VRCFuryTypeHelper.FindVRCFuryType("VRCFury");
            if (vrcFuryType == null)
                return "Error: VRCFury component type not found.";

            var fullController = VRCFuryTypeHelper.CreateFeatureInstance("FullController");
            if (fullController == null)
                return "Error: Could not create FullController feature. VRCFury FullController type not found.";

            // Add VRCFury component and assign the feature
            var comp = Undo.AddComponent(go, vrcFuryType);
            if (comp == null)
                return "Error: Failed to add VRCFury component.";

            if (!VRCFuryTypeHelper.AssignContent(comp, fullController))
                return "Error: Failed to assign FullController feature to VRCFury component.";

            // Configure via SerializedObject
            var serializedObj = new SerializedObject(comp);
            var details = new List<string>();

            // Add controller entry
            var controllersProp = serializedObj.FindProperty("content.controllers");
            if (controllersProp != null && controllersProp.isArray)
            {
                controllersProp.InsertArrayElementAtIndex(0);
                var entry = controllersProp.GetArrayElementAtIndex(0);

                var controllerRef = entry.FindPropertyRelative("controller");
                if (controllerRef != null)
                {
                    // GuidWrapper stores object reference in a nested field
                    var objRef = controllerRef.FindPropertyRelative("objectReferenceValue");
                    if (objRef != null)
                        objRef.objectReferenceValue = controller;
                    else
                        controllerRef.objectReferenceValue = controller;
                }

                // Set layer type enum
                var typeProp = entry.FindPropertyRelative("type");
                if (typeProp != null)
                {
                    int typeIndex = layerType switch
                    {
                        "FX" => 5,
                        "Gesture" => 3,
                        "Action" => 4,
                        "Sitting" => 6,
                        "TPose" => 7,
                        "IKPose" => 8,
                        _ => 5
                    };
                    typeProp.enumValueIndex = typeIndex;
                }

                details.Add($"controller={System.IO.Path.GetFileNameWithoutExtension(controllerPath)} ({layerType})");
            }

            // Add menu entry if provided
            if (!string.IsNullOrEmpty(menuPath))
            {
                var menuAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(menuPath);
                if (menuAsset != null)
                {
                    var menusProp = serializedObj.FindProperty("content.menus");
                    if (menusProp != null && menusProp.isArray)
                    {
                        menusProp.InsertArrayElementAtIndex(0);
                        var menuEntry = menusProp.GetArrayElementAtIndex(0);

                        var menuRef = menuEntry.FindPropertyRelative("menu");
                        if (menuRef != null)
                        {
                            var objRef = menuRef.FindPropertyRelative("objectReferenceValue");
                            if (objRef != null)
                                objRef.objectReferenceValue = menuAsset;
                            else
                                menuRef.objectReferenceValue = menuAsset;
                        }

                        details.Add($"menu={menuAsset.name}");
                    }
                }
            }

            // Add parameters entry if provided
            if (!string.IsNullOrEmpty(parametersPath))
            {
                var paramsAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(parametersPath);
                if (paramsAsset != null)
                {
                    var prmsProp = serializedObj.FindProperty("content.prms");
                    if (prmsProp != null && prmsProp.isArray)
                    {
                        prmsProp.InsertArrayElementAtIndex(0);
                        var prmsEntry = prmsProp.GetArrayElementAtIndex(0);

                        var paramsRef = prmsEntry.FindPropertyRelative("parameters");
                        if (paramsRef != null)
                        {
                            var objRef = paramsRef.FindPropertyRelative("objectReferenceValue");
                            if (objRef != null)
                                objRef.objectReferenceValue = paramsAsset;
                            else
                                paramsRef.objectReferenceValue = paramsAsset;
                        }

                        details.Add($"params={paramsAsset.name}");
                    }
                }
            }

            serializedObj.ApplyModifiedProperties();
            serializedObj.Dispose();

            EditorUtility.SetDirty(comp);

            return $"Added VRCFury Full Controller to '{goName}': {string.Join(", ", details)}.";
        }

        // ─────────────────────────────────────────────
        // ADD FEATURE (generic)
        // ─────────────────────────────────────────────

        private string ExecuteAddFeature(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string featureType = GetString(input, "feature_type", "");
            string menuPath = GetString(input, "menu_path");
            string fromPath = GetString(input, "from_path");
            string toPath = GetString(input, "to_path");
            string pinNumber = GetString(input, "pin_number");
            string writeDefaultsMode = GetString(input, "write_defaults_mode");
            int menuItemPosition = GetInt(input, "menu_item_position", -1);
            float radius = GetFloat(input, "radius", -1f);
            float height = GetFloat(input, "height", -1f);
            string objectsToToggle = GetString(input, "objects_to_toggle");
            string blendshapes = GetString(input, "blendshapes");

            if (string.IsNullOrEmpty(featureType))
                return "Error: 'feature_type' is required for add_feature action. Use list_features to see available types.";
            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for add_feature action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            if (!VRCFuryTypeHelper.IsAvailable())
                return "Error: VRCFury is not installed.";

            var vrcFuryType = VRCFuryTypeHelper.FindVRCFuryType("VRCFury");
            if (vrcFuryType == null)
                return "Error: VRCFury component type not found.";

            var feature = VRCFuryTypeHelper.CreateFeatureInstance(featureType);
            if (feature == null)
                return $"Error: Could not create feature '{featureType}'. Type not found. Use list_features to see available types.";

            var featureActualType = feature.GetType();
            var details = new List<string>();

            // Map from_path → fromPath
            if (!string.IsNullOrEmpty(fromPath))
            {
                if (HasField(featureActualType, "fromPath"))
                {
                    VRCFuryTypeHelper.SetFieldValue(feature, "fromPath", fromPath);
                    details.Add($"fromPath={fromPath}");
                }
            }

            // Map to_path → toPath, path, menuPath, or nextText (whichever exists)
            if (!string.IsNullOrEmpty(toPath))
            {
                string[] toPathCandidates = { "toPath", "path", "menuPath", "nextText" };
                foreach (var candidate in toPathCandidates)
                {
                    if (HasField(featureActualType, candidate))
                    {
                        VRCFuryTypeHelper.SetFieldValue(feature, candidate, toPath);
                        details.Add($"{candidate}={toPath}");
                        break;
                    }
                }
            }

            // Map menu_path → name or menuPath
            if (!string.IsNullOrEmpty(menuPath))
            {
                string[] menuPathCandidates = { "name", "menuPath" };
                foreach (var candidate in menuPathCandidates)
                {
                    if (HasField(featureActualType, candidate))
                    {
                        VRCFuryTypeHelper.SetFieldValue(feature, candidate, menuPath);
                        details.Add($"{candidate}={menuPath}");
                        break;
                    }
                }
            }

            // Map pin_number → pinNumber
            if (!string.IsNullOrEmpty(pinNumber))
            {
                if (HasField(featureActualType, "pinNumber"))
                {
                    VRCFuryTypeHelper.SetFieldValue(feature, "pinNumber", pinNumber);
                    details.Add($"pinNumber={pinNumber}");
                }
            }

            // Map menu_item_position → position
            if (menuItemPosition >= 0)
            {
                if (HasField(featureActualType, "position"))
                {
                    VRCFuryTypeHelper.SetFieldValue(feature, "position", menuItemPosition);
                    details.Add($"position={menuItemPosition}");
                }
            }

            // Map radius and height (AdvancedCollider)
            if (radius >= 0)
            {
                if (HasField(featureActualType, "radius"))
                {
                    VRCFuryTypeHelper.SetFieldValue(feature, "radius", radius);
                    details.Add($"radius={radius}");
                }
            }
            if (height >= 0)
            {
                if (HasField(featureActualType, "height"))
                {
                    VRCFuryTypeHelper.SetFieldValue(feature, "height", height);
                    details.Add($"height={height}");
                }
            }

            // Map write_defaults_mode → mode (enum)
            if (!string.IsNullOrEmpty(writeDefaultsMode))
            {
                var modeField = featureActualType.GetField("mode", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (modeField != null && modeField.FieldType.IsEnum)
                {
                    try
                    {
                        var enumValue = Enum.Parse(modeField.FieldType, writeDefaultsMode, true);
                        modeField.SetValue(feature, enumValue);
                        details.Add($"mode={writeDefaultsMode}");
                    }
                    catch
                    {
                        return $"Error: Invalid write_defaults_mode '{writeDefaultsMode}'. Valid values: {string.Join(", ", Enum.GetNames(modeField.FieldType))}";
                    }
                }
            }

            // Add VRCFury component and assign the feature
            var comp = Undo.AddComponent(go, vrcFuryType);
            if (comp == null)
                return "Error: Failed to add VRCFury component.";

            if (!VRCFuryTypeHelper.AssignContent(comp, feature))
                return $"Error: Failed to assign {featureType} feature to VRCFury component.";

            // If objects_to_toggle or blendshapes provided, find the State field and populate
            if (!string.IsNullOrEmpty(objectsToToggle) || !string.IsNullOrEmpty(blendshapes))
            {
                var stateActionsPath = FindStateActionsPath(comp);
                if (stateActionsPath != null)
                {
                    var stateExtras = PopulateStateActions(comp, stateActionsPath, objectsToToggle, blendshapes, go.transform.root);
                    details.AddRange(stateExtras);
                }
            }

            EditorUtility.SetDirty(comp);

            string detailStr = details.Count > 0 ? $" ({string.Join(", ", details)})" : "";
            return $"Added VRCFury {featureType} to '{goName}'{detailStr}.";
        }

        private bool HasField(Type type, string fieldName)
        {
            return type.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null;
        }

        // ─────────────────────────────────────────────
        // ADD GESTURE
        // ─────────────────────────────────────────────

        private string ExecuteAddGesture(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string gestureHand = GetString(input, "gesture_hand", "EITHER");
            string gestureSign = GetString(input, "gesture_sign", "FIST");
            string comboSign = GetString(input, "gesture_combo_sign");
            string objectsToToggle = GetString(input, "objects_to_toggle");
            string blendshapes = GetString(input, "blendshapes");

            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for add_gesture action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            if (!VRCFuryTypeHelper.IsAvailable())
                return "Error: VRCFury is not installed.";

            var vrcFuryType = VRCFuryTypeHelper.FindVRCFuryType("VRCFury");
            if (vrcFuryType == null)
                return "Error: VRCFury component type not found.";

            // Look for an existing GestureDriver on this GameObject
            Component existingGestureComp = null;
            var existingComps = go.GetComponents(vrcFuryType);
            foreach (var existing in existingComps)
            {
                var content = VRCFuryTypeHelper.GetFieldValue(existing, "content");
                if (content != null && content.GetType().Name == "GestureDriver")
                {
                    existingGestureComp = existing;
                    break;
                }
            }

            Component comp;
            bool isNew = false;

            if (existingGestureComp != null)
            {
                comp = existingGestureComp;
            }
            else
            {
                // Create a new GestureDriver feature
                var gestureDriver = VRCFuryTypeHelper.CreateFeatureInstance("GestureDriver");
                if (gestureDriver == null)
                    return "Error: Could not create GestureDriver feature. VRCFury GestureDriver type not found.";

                comp = Undo.AddComponent(go, vrcFuryType);
                if (comp == null)
                    return "Error: Failed to add VRCFury component.";

                if (!VRCFuryTypeHelper.AssignContent(comp, gestureDriver))
                    return "Error: Failed to assign GestureDriver feature to VRCFury component.";

                isNew = true;
            }

            // Find the Gesture entry type
            var gestureEntryType = VRCFuryTypeHelper.FindFeatureType("Gesture");
            if (gestureEntryType == null)
                gestureEntryType = VRCFuryTypeHelper.FindVRCFuryType("Gesture");

            // Add a new gesture entry via SerializedObject
            var serializedObj = new SerializedObject(comp);
            var gesturesProp = serializedObj.FindProperty("content.gestures");

            if (gesturesProp == null || !gesturesProp.isArray)
            {
                serializedObj.Dispose();
                return "Error: Could not find gestures array on GestureDriver.";
            }

            int newIdx = gesturesProp.arraySize;
            gesturesProp.InsertArrayElementAtIndex(newIdx);
            var newGesture = gesturesProp.GetArrayElementAtIndex(newIdx);

            if (gestureEntryType != null)
            {
                var gestureInstance = Activator.CreateInstance(gestureEntryType);

                // Set hand enum
                var handField = gestureEntryType.GetField("hand", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (handField != null && handField.FieldType.IsEnum)
                {
                    try { handField.SetValue(gestureInstance, Enum.Parse(handField.FieldType, gestureHand, true)); }
                    catch { }
                }

                // Set sign enum
                var signField = gestureEntryType.GetField("sign", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (signField != null && signField.FieldType.IsEnum)
                {
                    try { signField.SetValue(gestureInstance, Enum.Parse(signField.FieldType, gestureSign, true)); }
                    catch { }
                }

                // Set comboSign if hand is COMBO
                if (!string.IsNullOrEmpty(comboSign))
                {
                    var comboField = gestureEntryType.GetField("comboSign", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (comboField != null && comboField.FieldType.IsEnum)
                    {
                        try { comboField.SetValue(gestureInstance, Enum.Parse(comboField.FieldType, comboSign, true)); }
                        catch { }
                    }
                }

                newGesture.managedReferenceValue = gestureInstance;
            }

            serializedObj.ApplyModifiedProperties();
            serializedObj.Dispose();

            // Populate state actions on the new gesture entry
            var stateExtras = new List<string>();
            if (!string.IsNullOrEmpty(objectsToToggle) || !string.IsNullOrEmpty(blendshapes))
            {
                string stateActionsPath = $"content.gestures.Array.data[{newIdx}].state.actions";
                stateExtras = PopulateStateActions(comp, stateActionsPath, objectsToToggle, blendshapes, go.transform.root);
            }

            EditorUtility.SetDirty(comp);

            string comboInfo = !string.IsNullOrEmpty(comboSign) ? $", comboSign={comboSign}" : "";
            string actionsInfo = stateExtras.Count > 0 ? $" actions=[{string.Join(", ", stateExtras)}]" : "";
            string newInfo = isNew ? " (new GestureDriver)" : " (existing GestureDriver)";
            return $"Added gesture to '{goName}'{newInfo}: hand={gestureHand}, sign={gestureSign}{comboInfo}{actionsInfo}.";
        }

        // ─────────────────────────────────────────────
        // LIST FEATURES
        // ─────────────────────────────────────────────

        private string ExecuteListFeatures(Dictionary<string, object> input)
        {
            if (!VRCFuryTypeHelper.IsAvailable())
                return "Error: VRCFury is not installed in this project.\n\nInstall from: https://vrcfury.com\nPackage: com.vrcfury.vrcfury";

            var sb = new StringBuilder();
            sb.AppendLine("=== Available VRCFury Features ===");

            // Search for all VRCFury-related types
            var vrcfuryTypes = new List<Type>();
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    if (!assembly.FullName.Contains("VRCFury") && !assembly.FullName.Contains("vrcfury"))
                        continue;

                    foreach (var type in assembly.GetTypes())
                    {
                        if (type.IsAbstract || type.IsInterface) continue;
                        vrcfuryTypes.Add(type);
                    }
                }
                catch { }
            }

            if (vrcfuryTypes.Count == 0)
            {
                sb.AppendLine("No VRCFury types found (SDK may not be properly installed).");
                return sb.ToString();
            }

            // Group by namespace
            var grouped = vrcfuryTypes.GroupBy(t => t.Namespace ?? "").OrderBy(g => g.Key);
            foreach (var group in grouped)
            {
                sb.AppendLine($"\n{(string.IsNullOrEmpty(group.Key) ? "Root" : group.Key)}:");
                foreach (var type in group.OrderBy(t => t.Name))
                {
                    bool isComponent = typeof(Component).IsAssignableFrom(type);
                    bool isSO = typeof(ScriptableObject).IsAssignableFrom(type);
                    string tag = isComponent ? "[Component]" : isSO ? "[Asset]" : "[Class]";
                    sb.AppendLine($"  {tag} {type.Name}");
                }
            }

            sb.AppendLine("\nUse 'add_feature' with feature_type to add ANY feature type listed above.");
            sb.AppendLine("Use 'add_gesture' to add gesture entries to a GestureDriver.");
            sb.AppendLine("\nDedicated actions (with extra params):");
            sb.AppendLine("  - add_toggle: Toggle with menu_path, default_on, saved, slider, objects_to_toggle, blendshapes");
            sb.AppendLine("  - add_armature_link: ArmatureLink with link_to, keep_bone_offsets, mesh_rewrite_scaling");
            sb.AppendLine("  - add_blendshape_link: BlendShapeLink with source/target_renderer, include_all, exact_match, excludes");
            sb.AppendLine("  - add_full_controller: FullController with controller_path, layer_type, parameters_path");
            sb.AppendLine("\nCommon add_feature types (zero-config — just provide feature_type):");
            sb.AppendLine("  DeleteDuringUpload, ShowInFirstPerson, SecurityRestricted, BlendshapeOptimizer,");
            sb.AppendLine("  DirectTreeOptimizer, AnchorOverrideFix, BoundingBoxFix, CrossEyeFix,");
            sb.AppendLine("  RemoveBlinking, RemoveHandGestures, MmdCompatibility, Slot4Fix,");
            sb.AppendLine("  HeadChopHead, AvatarScale, UnlimitedParameters, Gizmo, DescriptorDebug");
            sb.AppendLine("\nCommon add_feature types (with params):");
            sb.AppendLine("  MoveMenuItem: from_path, to_path");
            sb.AppendLine("  SecurityLock: pin_number");
            sb.AppendLine("  FixWriteDefaults: write_defaults_mode (Auto/ForceOff/ForceOn/Disabled)");
            sb.AppendLine("  SetIcon: to_path");
            sb.AppendLine("  ReorderMenuItem: to_path, menu_item_position");
            sb.AppendLine("  SpsOptions: to_path (menuPath)");
            sb.AppendLine("  Puppet: menu_path");
            sb.AppendLine("  ApplyDuringUpload, Talking, Blinking: objects_to_toggle, blendshapes");

            return sb.ToString();
        }

        // ─────────────────────────────────────────────
        // SHARED STATE POPULATION
        // ─────────────────────────────────────────────

        /// <summary>
        /// Populates state actions (object toggles and blendshapes) on a VRCFury feature's State field.
        /// Returns a list of description strings for the actions added.
        /// </summary>
        private List<string> PopulateStateActions(Component comp, string actionsPropertyPath,
            string objectsToToggle, string blendshapes, Transform searchRoot)
        {
            var extras = new List<string>();
            if (string.IsNullOrEmpty(objectsToToggle) && string.IsNullOrEmpty(blendshapes))
                return extras;

            var serializedObj = new SerializedObject(comp);
            var actionsProp = serializedObj.FindProperty(actionsPropertyPath);

            if (actionsProp != null && actionsProp.isArray)
            {
                // Add object toggle actions
                if (!string.IsNullOrEmpty(objectsToToggle))
                {
                    var objectToggleActionType = VRCFuryTypeHelper.FindFeatureType("ObjectToggleAction");
                    if (objectToggleActionType == null)
                        objectToggleActionType = VRCFuryTypeHelper.FindVRCFuryType("ObjectToggleAction");

                    var names = objectsToToggle.Split(',');
                    foreach (var objName in names)
                    {
                        string trimmed = objName.Trim();
                        if (string.IsNullOrEmpty(trimmed)) continue;

                        var targetGo = GameObject.Find(trimmed);
                        if (targetGo == null)
                            targetGo = FindTransformByName(searchRoot, trimmed)?.gameObject;

                        if (targetGo != null && objectToggleActionType != null)
                        {
                            int idx = actionsProp.arraySize;
                            actionsProp.InsertArrayElementAtIndex(idx);
                            var elem = actionsProp.GetArrayElementAtIndex(idx);

                            var actionInstance = Activator.CreateInstance(objectToggleActionType);
                            VRCFuryTypeHelper.SetFieldValue(actionInstance, "obj", targetGo);
                            elem.managedReferenceValue = actionInstance;
                            extras.Add($"object:{trimmed}");
                        }
                    }
                }

                // Add blendshape actions
                if (!string.IsNullOrEmpty(blendshapes))
                {
                    var blendShapeActionType = VRCFuryTypeHelper.FindFeatureType("BlendShapeAction");
                    if (blendShapeActionType == null)
                        blendShapeActionType = VRCFuryTypeHelper.FindVRCFuryType("BlendShapeAction");

                    var specs = blendshapes.Split(',');
                    foreach (var spec in specs)
                    {
                        string trimmed = spec.Trim();
                        if (string.IsNullOrEmpty(trimmed)) continue;

                        string rendererName = null;
                        string shapeName;
                        float shapeValue = 100f;

                        int colonIdx = trimmed.IndexOf(':');
                        string remainder = trimmed;
                        if (colonIdx >= 0)
                        {
                            rendererName = trimmed.Substring(0, colonIdx).Trim();
                            remainder = trimmed.Substring(colonIdx + 1).Trim();
                        }

                        int eqIdx = remainder.IndexOf('=');
                        if (eqIdx >= 0)
                        {
                            shapeName = remainder.Substring(0, eqIdx).Trim();
                            float.TryParse(remainder.Substring(eqIdx + 1).Trim(), out shapeValue);
                        }
                        else
                        {
                            shapeName = remainder;
                        }

                        if (blendShapeActionType != null)
                        {
                            int idx = actionsProp.arraySize;
                            actionsProp.InsertArrayElementAtIndex(idx);
                            var elem = actionsProp.GetArrayElementAtIndex(idx);

                            var actionInstance = Activator.CreateInstance(blendShapeActionType);
                            VRCFuryTypeHelper.SetFieldValue(actionInstance, "blendShape", shapeName);
                            VRCFuryTypeHelper.SetFieldValue(actionInstance, "blendShapeValue", shapeValue);

                            if (!string.IsNullOrEmpty(rendererName))
                            {
                                var rendererGo = GameObject.Find(rendererName);
                                if (rendererGo == null)
                                    rendererGo = FindTransformByName(searchRoot, rendererName)?.gameObject;
                                if (rendererGo != null)
                                {
                                    var smr = rendererGo.GetComponent<SkinnedMeshRenderer>();
                                    if (smr != null)
                                        VRCFuryTypeHelper.SetFieldValue(actionInstance, "renderer", smr);
                                }
                            }
                            else
                            {
                                VRCFuryTypeHelper.SetFieldValue(actionInstance, "allRenderers", true);
                            }

                            elem.managedReferenceValue = actionInstance;
                            extras.Add($"blendshape:{shapeName}={shapeValue}");
                        }
                    }
                }

                serializedObj.ApplyModifiedProperties();
            }

            serializedObj.Dispose();
            return extras;
        }

        /// <summary>
        /// Finds the first State field on a VRCFury feature instance.
        /// Checks common field names: state, action, down, up, splay.
        /// Returns the property path for the actions array, or null if not found.
        /// </summary>
        private string FindStateActionsPath(Component comp, string contentPrefix = "content")
        {
            var serializedObj = new SerializedObject(comp);
            string[] stateFieldNames = { "state", "action", "down", "up", "splay" };

            foreach (var fieldName in stateFieldNames)
            {
                var path = $"{contentPrefix}.{fieldName}.actions";
                var prop = serializedObj.FindProperty(path);
                if (prop != null && prop.isArray)
                {
                    serializedObj.Dispose();
                    return path;
                }
            }

            serializedObj.Dispose();
            return null;
        }

        // ─────────────────────────────────────────────
        // Private helpers
        // ─────────────────────────────────────────────

        private string GetRelativeHierarchyPath(Transform t, Transform root)
        {
            var parts = new List<string>();
            while (t != null && t != root)
            {
                parts.Insert(0, t.name);
                t = t.parent;
            }
            return parts.Count > 0 ? string.Join("/", parts) : root.name;
        }

        private void DescribeContent(StringBuilder sb, object content, string indent)
        {
            if (content == null) return;
            var type = content.GetType();
            string typeName = type.Name;

            sb.AppendLine($"{indent}Feature: {typeName}");

            // Common fields to look for across different VRCFury feature types
            string[] importantFields = {
                "name", "title", "menuPath", "parameter", "parameterName",
                "defaultOn", "saved", "slider", "securityEnabled",
                "blendshape", "blendshapes", "renderer", "mesh",
                "linkTo", "keepBoneOffsets", "meshRewriteScalingFactor",
                "state", "toggleMode", "exclusiveOffState",
                "hapticContacts", "addMenuItem"
            };

            foreach (var fieldName in importantFields)
            {
                var value = VRCFuryTypeHelper.GetFieldValue(content, fieldName);
                if (value != null)
                {
                    string displayValue = FormatFieldValue(value);
                    if (!string.IsNullOrEmpty(displayValue))
                        sb.AppendLine($"{indent}  {fieldName}: {displayValue}");
                }
            }

            // Look for lists/arrays of features (for full controller, etc.)
            var features = VRCFuryTypeHelper.GetFieldValue(content, "features");
            if (features is System.Collections.IList featureList && featureList.Count > 0)
            {
                sb.AppendLine($"{indent}  Features ({featureList.Count}):");
                foreach (var feature in featureList)
                {
                    if (feature != null)
                        sb.AppendLine($"{indent}    - {feature.GetType().Name}");
                }
            }
        }

        private string FormatFieldValue(object value)
        {
            if (value == null) return null;
            if (value is string s) return string.IsNullOrEmpty(s) ? null : s;
            if (value is bool b) return b.ToString();
            if (value is UnityEngine.Object obj) return obj != null ? obj.name : "None";
            if (value is System.Collections.IList list) return $"[{list.Count} items]";
            if (value.GetType().IsEnum) return value.ToString();
            if (value is float f) return f.ToString("F2");
            if (value is int i) return i.ToString();
            return value.ToString();
        }

        private string GetPropertyValue(SerializedProperty prop)
        {
            switch (prop.propertyType)
            {
                case SerializedPropertyType.String: return prop.stringValue;
                case SerializedPropertyType.Boolean: return prop.boolValue.ToString();
                case SerializedPropertyType.Integer: return prop.intValue.ToString();
                case SerializedPropertyType.Float: return prop.floatValue.ToString("F2");
                case SerializedPropertyType.Enum: return prop.enumValueIndex >= 0 && prop.enumValueIndex < prop.enumDisplayNames.Length
                    ? prop.enumDisplayNames[prop.enumValueIndex] : prop.enumValueIndex.ToString();
                case SerializedPropertyType.ObjectReference: return prop.objectReferenceValue != null ? prop.objectReferenceValue.name : "None";
                default: return $"({prop.propertyType})";
            }
        }

        private void SetNestedProperty(SerializedObject obj, string path, object value)
        {
            var prop = obj.FindProperty(path);
            if (prop == null) return;

            if (value is string s) prop.stringValue = s;
            else if (value is bool b) prop.boolValue = b;
            else if (value is int i) prop.intValue = i;
            else if (value is float f) prop.floatValue = f;
        }

        private Transform FindTransformByName(Transform root, string name)
            => FindTransformRecursive(root, name);
    }

    /// <summary>
    /// Helper for dynamically finding VRCFury types via reflection.
    /// </summary>
    internal static class VRCFuryTypeHelper
    {
        static bool? s_isAvailable;
        static readonly Dictionary<string, Type> s_TypeCache = new Dictionary<string, Type>();

        public static bool IsAvailable()
        {
            if (s_isAvailable.HasValue)
                return s_isAvailable.Value;

            s_isAvailable = FindVRCFuryType("VRCFury") != null;
            return s_isAvailable.Value;
        }

        public static Type FindVRCFuryType(string simpleName)
        {
            if (s_TypeCache.TryGetValue(simpleName, out var cached))
                return cached;

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    foreach (var type in assembly.GetTypes())
                    {
                        if (type.Name == simpleName &&
                            (type.Namespace?.Contains("VRCFury") == true ||
                             type.Namespace?.Contains("vrcfury") == true ||
                             assembly.FullName.Contains("VRCFury")))
                        {
                            s_TypeCache[simpleName] = type;
                            return type;
                        }
                    }
                }
                catch { }
            }

            s_TypeCache[simpleName] = null;
            return null;
        }

        public static object GetFieldValue(object obj, string fieldName)
        {
            if (obj == null) return null;
            var type = obj.GetType();

            var field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null)
                return field.GetValue(obj);

            var prop = type.GetProperty(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (prop != null)
                return prop.GetValue(obj);

            return null;
        }

        public static void SetFieldValue(object obj, string fieldName, object value)
        {
            if (obj == null) return;
            var type = obj.GetType();

            var field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null)
            {
                field.SetValue(obj, value);
                return;
            }

            var prop = type.GetProperty(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (prop != null && prop.CanWrite)
                prop.SetValue(obj, value);
        }

        /// <summary>
        /// Finds a VRCFury feature type (e.g., "Toggle", "ArmatureLink") in the Feature namespace.
        /// </summary>
        public static Type FindFeatureType(string simpleName)
        {
            string cacheKey = "Feature_" + simpleName;
            if (s_TypeCache.TryGetValue(cacheKey, out var cached))
                return cached;

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    if (!assembly.FullName.Contains("VRCFury") && !assembly.FullName.Contains("vrcfury"))
                        continue;

                    foreach (var type in assembly.GetTypes())
                    {
                        if (type.IsAbstract || type.IsInterface) continue;
                        if (type.Name == simpleName && type.Namespace != null &&
                            type.Namespace.Contains("Feature"))
                        {
                            s_TypeCache[cacheKey] = type;
                            return type;
                        }
                    }
                }
                catch { }
            }

            s_TypeCache[cacheKey] = null;
            return null;
        }

        /// <summary>
        /// Creates a VRCFury feature instance and sets its version to the latest to prevent upgrade migrations.
        /// </summary>
        public static object CreateFeatureInstance(string featureTypeName)
        {
            var type = FindFeatureType(featureTypeName);
            if (type == null) return null;

            var instance = Activator.CreateInstance(type);

            // Set version to latest to prevent unwanted upgrade migrations.
            // The "version" field is private on NewFeatureModel, so walk up the hierarchy.
            FieldInfo versionField = null;
            var current = type;
            while (current != null && versionField == null)
            {
                versionField = current.GetField("version", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                current = current.BaseType;
            }

            if (versionField != null)
            {
                var getLatestVersion = type.GetMethod("GetLatestVersion", BindingFlags.Instance | BindingFlags.Public);
                if (getLatestVersion != null)
                {
                    int latest = (int)getLatestVersion.Invoke(instance, null);
                    versionField.SetValue(instance, latest);
                }
            }

            return instance;
        }

        /// <summary>
        /// Assigns a feature instance to a VRCFury component's [SerializeReference] content field
        /// using SerializedProperty.managedReferenceValue.
        /// </summary>
        public static bool AssignContent(Component comp, object feature)
        {
            var serializedObj = new SerializedObject(comp);
            var contentProp = serializedObj.FindProperty("content");
            if (contentProp == null)
            {
                serializedObj.Dispose();
                return false;
            }

            contentProp.managedReferenceValue = feature;
            serializedObj.ApplyModifiedProperties();
            serializedObj.Dispose();
            return true;
        }
    }
}
