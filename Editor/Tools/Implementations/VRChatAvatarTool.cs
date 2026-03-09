using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace BobForUnity.Tools.Implementations
{
    public class VRChatAvatarTool : ToolBase
    {
        public override string Name => "vrchat_avatar";
        public override string Description => "Manage VRChat avatar descriptors, PhysBones, contacts, expressions, blendshapes, eye look, colliders, and playable layers.";

        protected override Dictionary<string, object> GetInputSchema()
        {
            return MakeSchema(
                new Dictionary<string, object>
                {
                    { "action", EnumProperty("Action to perform",
                        new List<object> { "get_info", "setup", "physbones", "contacts", "expressions", "blendshapes", "eye_look", "colliders", "playable_layers" }) },
                    { "gameobject_name", StringProperty("Avatar root GameObject name") },
                    { "add_descriptor", BoolProperty("Add descriptor if missing (default: true)") },
                    { "view_position", StringProperty("Eye position as 'x,y,z'") },
                    { "lip_sync_mode", EnumProperty("Lip sync mode",
                        new List<object> { "Default", "JawFlapBone", "JawFlapBlendShape", "VisemeBlendShape", "VisemeParameterOnly" }) },
                    { "auto_detect_visemes", BoolProperty("Auto-detect visemes (default: false)") },
                    { "physbone_action", EnumProperty("PhysBone sub-action",
                        new List<object> { "add", "inspect", "configure" }) },
                    { "root_transform", StringProperty("Root bone Transform name") },
                    { "pull", NumberProperty("Pull force 0-1") },
                    { "spring", NumberProperty("Spring force 0-1") },
                    { "stiffness", NumberProperty("Stiffness 0-1") },
                    { "gravity", NumberProperty("Gravity -1 to 1") },
                    { "gravity_falloff", NumberProperty("Gravity falloff 0-1") },
                    { "immobile", NumberProperty("Immobile factor 0-1") },
                    { "max_stretch", NumberProperty("Max stretch 0-1") },
                    { "radius", NumberProperty("Collision radius") },
                    { "allow_grabbing", BoolProperty("Allow grabbing (default: true)") },
                    { "allow_posing", BoolProperty("Allow posing (default: true)") },
                    { "is_animated", BoolProperty("Is animated (default: false)") },
                    { "limit_type", EnumProperty("PhysBone rotation limit type", new List<object> { "None", "Angle", "Hinge", "Polar" }) },
                    { "max_angle_x", NumberProperty("Max angle X in degrees (pitch/primary)") },
                    { "max_angle_z", NumberProperty("Max angle Z in degrees (yaw, Polar only)") },
                    { "colliders", StringProperty("Comma-separated GameObject names with PhysBoneCollider components to assign") },
                    { "contact_action", EnumProperty("Contact sub-action",
                        new List<object> { "add_sender", "add_receiver", "inspect" }) },
                    { "collision_tags", StringProperty("Comma-separated tags, e.g. 'Head,Hand'") },
                    { "height", NumberProperty("Capsule height (default: 0)") },
                    { "parameter", StringProperty("Expression parameter name") },
                    { "receiver_type", EnumProperty("Receiver type",
                        new List<object> { "Constant", "OnEnter", "Proximity" }) },
                    { "avatar_name", StringProperty("Avatar root for expressions") },
                    { "asset_path", StringProperty("Expressions menu/parameters asset path") },
                    { "include_children", BoolProperty("Include children (default: false)") },
                    { "enable", BoolProperty("Enable feature (default: true)") },
                    { "left_eye", StringProperty("Left eye bone Transform name") },
                    { "right_eye", StringProperty("Right eye bone Transform name") },
                    { "eyelid_mesh", StringProperty("SkinnedMeshRenderer name for eyelids") },
                    { "eyelids_blendshapes", StringProperty("Comma-separated eyelid blendshape names (blink,lookUp,lookDown)") },
                    { "collider_action", EnumProperty("PhysBone collider sub-action",
                        new List<object> { "add", "inspect", "configure" }) },
                    { "shape_type", EnumProperty("Collider shape",
                        new List<object> { "Sphere", "Capsule", "Plane" }) },
                    { "position", StringProperty("Position offset as 'x,y,z'") },
                    { "rotation", StringProperty("Rotation as 'x,y,z'") },
                    { "blendshape_action", EnumProperty("Blendshape sub-action", new List<object> { "list", "set" }) },
                    { "blendshape_name", StringProperty("Blendshape name to set") },
                    { "value", NumberProperty("Blendshape weight 0-100") },
                    { "renderer_name", StringProperty("Optional: specific SkinnedMeshRenderer GameObject name") }
                },
                new List<object> { "action" });
        }

        public override string Execute(Dictionary<string, object> input)
        {
            string action = GetString(input, "action", "");

            switch (action)
            {
                case "get_info": return ExecuteGetInfo(input);
                case "setup": return ExecuteSetup(input);
                case "physbones": return ExecutePhysBones(input);
                case "contacts": return ExecuteContacts(input);
                case "expressions": return ExecuteExpressions(input);
                case "blendshapes": return ExecuteBlendshapes(input);
                case "eye_look": return ExecuteEyeLook(input);
                case "colliders": return ExecuteColliders(input);
                case "playable_layers": return ExecutePlayableLayers(input);
                default: return $"Error: Unknown action '{action}'. Use one of: get_info, setup, physbones, contacts, expressions, blendshapes, eye_look, colliders, playable_layers.";
            }
        }

        // ─────────────────────────────────────────────
        // GET_INFO
        // ─────────────────────────────────────────────

        private string ExecuteGetInfo(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for get_info action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            var descriptorType = VRChatTypeHelper.FindType("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor");
            if (descriptorType == null)
                return "Error: VRChat Avatar SDK (SDK3) is not installed in this project. Install com.vrchat.avatars package.";

            var descriptor = go.GetComponent(descriptorType);
            if (descriptor == null)
                return $"Error: '{goName}' does not have a VRCAvatarDescriptor component.";

            var sb = new StringBuilder();
            sb.AppendLine($"=== VRChat Avatar: {go.name} ===");

            // View position
            var viewPos = VRChatTypeHelper.GetFieldValue(descriptor, "ViewPosition");
            sb.AppendLine($"View Position: {viewPos}");

            // Lip sync
            var lipSync = VRChatTypeHelper.GetFieldValue(descriptor, "lipSync");
            sb.AppendLine($"Lip Sync Mode: {lipSync}");

            var visemeMesh = VRChatTypeHelper.GetFieldValue(descriptor, "VisemeSkinnedMesh");
            if (visemeMesh != null)
                sb.AppendLine($"Viseme Mesh: {((SkinnedMeshRenderer)visemeMesh).name}");

            // Eye Look
            var enableEyeLook = VRChatTypeHelper.GetFieldValue(descriptor, "enableEyeLook");
            sb.AppendLine($"Eye Look: {enableEyeLook}");

            // Expressions
            var expressionsMenu = VRChatTypeHelper.GetFieldValue(descriptor, "expressionsMenu");
            var expressionParameters = VRChatTypeHelper.GetFieldValue(descriptor, "expressionParameters");
            sb.AppendLine($"Expressions Menu: {(expressionsMenu != null ? ((UnityEngine.Object)expressionsMenu).name : "None")}");
            sb.AppendLine($"Expression Parameters: {(expressionParameters != null ? ((UnityEngine.Object)expressionParameters).name : "None")}");

            // Custom playable layers
            var customizeAnimLayers = VRChatTypeHelper.GetFieldValue(descriptor, "customizeAnimationLayers");
            sb.AppendLine($"Custom Animation Layers: {customizeAnimLayers}");

            // Count PhysBones
            var physBoneType = VRChatTypeHelper.FindType("VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBone");
            if (physBoneType != null)
            {
                var physBones = go.GetComponentsInChildren(physBoneType, true);
                sb.AppendLine($"\nPhysBones: {physBones.Length}");
                foreach (var pb in physBones.Take(15))
                {
                    var rootTransform = VRChatTypeHelper.GetFieldValue(pb, "rootTransform") as Transform;
                    string rootName = rootTransform != null ? rootTransform.name : pb.gameObject.name;
                    sb.AppendLine($"  - {rootName} (on {pb.gameObject.name})");
                }
            }

            // Count Contacts
            var contactReceiverType = VRChatTypeHelper.FindType("VRC.SDK3.Dynamics.Contact.Components.VRCContactReceiver");
            var contactSenderType = VRChatTypeHelper.FindType("VRC.SDK3.Dynamics.Contact.Components.VRCContactSender");
            if (contactReceiverType != null)
            {
                var receivers = go.GetComponentsInChildren(contactReceiverType, true);
                sb.AppendLine($"Contact Receivers: {receivers.Length}");
            }
            if (contactSenderType != null)
            {
                var senders = go.GetComponentsInChildren(contactSenderType, true);
                sb.AppendLine($"Contact Senders: {senders.Length}");
            }

            // Performance overview
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            int totalPolys = 0;
            int materialSlots = 0;
            foreach (var r in renderers)
            {
                materialSlots += r.sharedMaterials.Length;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                    totalPolys += smr.sharedMesh.triangles.Length / 3;
                else if (r is MeshRenderer mr)
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                        totalPolys += mf.sharedMesh.triangles.Length / 3;
                }
            }
            sb.AppendLine($"\nPerformance Overview:");
            sb.AppendLine($"  Renderers: {renderers.Length}");
            sb.AppendLine($"  Material Slots: {materialSlots}");
            sb.AppendLine($"  Polygons: ~{totalPolys:N0}");
            sb.AppendLine($"  Bones: {go.GetComponentsInChildren<Transform>(true).Length}");

            var animators = go.GetComponentsInChildren<Animator>(true);
            sb.AppendLine($"  Animators: {animators.Length}");

            return sb.ToString();
        }

        // ─────────────────────────────────────────────
        // SETUP
        // ─────────────────────────────────────────────

        private string ExecuteSetup(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for setup action.";

            bool addDescriptor = GetBool(input, "add_descriptor", true);
            string viewPosStr = GetString(input, "view_position");
            string lipSyncMode = GetString(input, "lip_sync_mode");
            bool autoDetectVisemes = GetBool(input, "auto_detect_visemes", false);

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            var descriptorType = VRChatTypeHelper.FindType("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor");
            if (descriptorType == null)
                return "Error: VRChat Avatar SDK is not installed.";

            var descriptor = go.GetComponent(descriptorType);
            if (descriptor == null)
            {
                if (!addDescriptor)
                    return $"Error: '{goName}' does not have VRCAvatarDescriptor.";

                descriptor = Undo.AddComponent(go, descriptorType);
                if (descriptor == null)
                    return "Error: Failed to add VRCAvatarDescriptor.";
            }

            Undo.RecordObject(descriptor, "Setup VRChat Avatar");
            var changes = new List<string>();

            // View position
            if (!string.IsNullOrEmpty(viewPosStr))
            {
                var pos = GameObjectTool.ParseVector3(viewPosStr, Vector3.zero);
                VRChatTypeHelper.SetFieldValue(descriptor, "ViewPosition", pos);
                changes.Add($"view position={pos}");
            }

            // Lip sync mode
            if (!string.IsNullOrEmpty(lipSyncMode))
            {
                var lipSyncEnumType = VRChatTypeHelper.FindType("VRC.SDKBase.VRC_AvatarDescriptor+LipSyncStyle");
                if (lipSyncEnumType != null && Enum.TryParse(lipSyncEnumType, lipSyncMode, out object enumVal))
                {
                    VRChatTypeHelper.SetFieldValue(descriptor, "lipSync", enumVal);
                    changes.Add($"lip sync={lipSyncMode}");
                }
            }

            // Auto-detect visemes
            if (autoDetectVisemes)
            {
                var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                SkinnedMeshRenderer bodyMesh = null;

                foreach (var smr in smrs)
                {
                    if (smr.sharedMesh == null) continue;
                    for (int i = 0; i < smr.sharedMesh.blendShapeCount; i++)
                    {
                        string shapeName = smr.sharedMesh.GetBlendShapeName(i);
                        if (shapeName.StartsWith("vrc.v_") || shapeName.StartsWith("vrc.") || shapeName.Contains("viseme"))
                        {
                            bodyMesh = smr;
                            break;
                        }
                    }
                    if (bodyMesh != null) break;
                }

                if (bodyMesh != null)
                {
                    VRChatTypeHelper.SetFieldValue(descriptor, "VisemeSkinnedMesh", bodyMesh);
                    changes.Add($"viseme mesh={bodyMesh.name}");

                    // Standard viseme names
                    string[] visemeNames = {
                        "sil", "pp", "ff", "th", "dd", "kk", "ch", "ss", "nn",
                        "rr", "aa", "e", "ih", "oh", "ou"
                    };

                    var blendShapes = new List<string>();
                    foreach (var vName in visemeNames)
                    {
                        string found = null;
                        for (int i = 0; i < bodyMesh.sharedMesh.blendShapeCount; i++)
                        {
                            string shapeName = bodyMesh.sharedMesh.GetBlendShapeName(i);
                            if (shapeName.Equals($"vrc.v_{vName}", StringComparison.OrdinalIgnoreCase) ||
                                shapeName.Equals($"viseme_{vName}", StringComparison.OrdinalIgnoreCase) ||
                                shapeName.Equals(vName, StringComparison.OrdinalIgnoreCase))
                            {
                                found = shapeName;
                                break;
                            }
                        }
                        blendShapes.Add(found ?? "");
                    }

                    var visemeBlendShapesField = descriptorType.GetField("VisemeBlendShapes");
                    if (visemeBlendShapesField != null)
                        visemeBlendShapesField.SetValue(descriptor, blendShapes.ToArray());

                    changes.Add($"detected {blendShapes.Count(s => !string.IsNullOrEmpty(s))}/15 visemes");
                }
                else
                {
                    changes.Add("viseme detection: no viseme blend shapes found");
                }
            }

            EditorUtility.SetDirty(descriptor);
            return changes.Count > 0
                ? $"Set up avatar '{goName}': {string.Join(", ", changes)}"
                : $"Avatar '{goName}' - no changes made.";
        }

        // ─────────────────────────────────────────────
        // PHYSBONES
        // ─────────────────────────────────────────────

        private string ExecutePhysBones(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for physbones action.";

            string physboneAction = GetString(input, "physbone_action", "inspect");

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            var physBoneType = VRChatTypeHelper.FindType("VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBone");
            if (physBoneType == null)
                return "Error: VRChat SDK PhysBone component not found. Install the VRChat Avatars SDK.";

            switch (physboneAction)
            {
                case "add":
                    var newPB = Undo.AddComponent(go, physBoneType);
                    if (newPB == null) return "Error: Failed to add PhysBone.";

                    string rootName = GetString(input, "root_transform");
                    if (!string.IsNullOrEmpty(rootName))
                    {
                        var rootT = FindTransformRecursive(go.transform.root, rootName);
                        if (rootT != null)
                            VRChatTypeHelper.SetFieldValue(newPB, "rootTransform", rootT);
                    }

                    ConfigurePhysBone(newPB, input);
                    EditorUtility.SetDirty(newPB);
                    return $"Added PhysBone to '{goName}'.";

                case "inspect":
                    var physBones = go.GetComponents(physBoneType);
                    if (physBones.Length == 0)
                        return $"No PhysBones on '{goName}'.";

                    var sb = new StringBuilder();
                    sb.AppendLine($"PhysBones on '{goName}' ({physBones.Length}):");
                    foreach (var pb in physBones)
                    {
                        var root = VRChatTypeHelper.GetFieldValue(pb, "rootTransform") as Transform;
                        Transform chainRoot = root != null ? root : pb.transform;
                        sb.AppendLine($"\n  Root: {chainRoot.name}");
                        sb.AppendLine($"  Chain Length: {CountDescendants(chainRoot)}");
                        sb.AppendLine($"  Pull: {VRChatTypeHelper.GetFieldValue(pb, "pull")}");
                        sb.AppendLine($"  Spring: {VRChatTypeHelper.GetFieldValue(pb, "spring")}");
                        sb.AppendLine($"  Stiffness: {VRChatTypeHelper.GetFieldValue(pb, "stiffness")}");
                        sb.AppendLine($"  Gravity: {VRChatTypeHelper.GetFieldValue(pb, "gravity")}");
                        sb.AppendLine($"  Gravity Falloff: {VRChatTypeHelper.GetFieldValue(pb, "gravityFalloff")}");
                        sb.AppendLine($"  Immobile: {VRChatTypeHelper.GetFieldValue(pb, "immobileType")}");
                        sb.AppendLine($"  Max Stretch: {VRChatTypeHelper.GetFieldValue(pb, "maxStretch")}");
                        sb.AppendLine($"  Radius: {VRChatTypeHelper.GetFieldValue(pb, "radius")}");
                        sb.AppendLine($"  Allow Grabbing: {VRChatTypeHelper.GetFieldValue(pb, "allowGrabbing")}");
                        sb.AppendLine($"  Allow Posing: {VRChatTypeHelper.GetFieldValue(pb, "allowPosing")}");
                        sb.AppendLine($"  Is Animated: {VRChatTypeHelper.GetFieldValue(pb, "isAnimated")}");

                        // Limit type and values
                        var limitType = VRChatTypeHelper.GetFieldValue(pb, "limitType");
                        if (limitType != null)
                        {
                            sb.AppendLine($"  Limit Type: {limitType}");
                            var maxAngleX = VRChatTypeHelper.GetFieldValue(pb, "maxAngleX");
                            var maxAngleZ = VRChatTypeHelper.GetFieldValue(pb, "maxAngleZ");
                            if (maxAngleX != null) sb.AppendLine($"  Max Angle X: {maxAngleX}");
                            if (maxAngleZ != null) sb.AppendLine($"  Max Angle Z: {maxAngleZ}");
                            var maxSquish = VRChatTypeHelper.GetFieldValue(pb, "maxSquish");
                            if (maxSquish != null) sb.AppendLine($"  Max Squish: {maxSquish}");
                        }

                        // Collider references
                        var colliders = VRChatTypeHelper.GetFieldValue(pb, "colliders") as System.Collections.IList;
                        if (colliders != null && colliders.Count > 0)
                        {
                            sb.AppendLine($"  Colliders ({colliders.Count}):");
                            foreach (var c in colliders)
                            {
                                if (c is Component collComp && collComp != null)
                                    sb.AppendLine($"    - {collComp.gameObject.name}");
                            }
                        }
                    }
                    return sb.ToString();

                case "configure":
                    var existing = go.GetComponent(physBoneType);
                    if (existing == null) return $"Error: No PhysBone on '{goName}'. Use physbone_action 'add' first.";

                    Undo.RecordObject(existing, "Configure PhysBone");

                    string configRootName = GetString(input, "root_transform");
                    if (!string.IsNullOrEmpty(configRootName))
                    {
                        var rootT = FindTransformRecursive(go.transform.root, configRootName);
                        if (rootT != null)
                            VRChatTypeHelper.SetFieldValue(existing, "rootTransform", rootT);
                    }

                    ConfigurePhysBone(existing, input);
                    EditorUtility.SetDirty(existing);
                    return $"Configured PhysBone on '{goName}'.";

                default:
                    return $"Error: Unknown physbone_action '{physboneAction}'. Use one of: add, inspect, configure.";
            }
        }

        // ─────────────────────────────────────────────
        // CONTACTS
        // ─────────────────────────────────────────────

        private string ExecuteContacts(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for contacts action.";

            string contactAction = GetString(input, "contact_action", "inspect");

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            var senderType = VRChatTypeHelper.FindType("VRC.SDK3.Dynamics.Contact.Components.VRCContactSender");
            var receiverType = VRChatTypeHelper.FindType("VRC.SDK3.Dynamics.Contact.Components.VRCContactReceiver");

            if (senderType == null || receiverType == null)
                return "Error: VRChat Contact components not found. Install the VRChat Avatars SDK.";

            switch (contactAction)
            {
                case "add_sender":
                    var sender = Undo.AddComponent(go, senderType);
                    if (sender == null) return "Error: Failed to add Contact Sender.";
                    if (input.ContainsKey("radius")) VRChatTypeHelper.SetFieldValue(sender, "radius", GetFloat(input, "radius", 0.05f));
                    if (input.ContainsKey("height")) VRChatTypeHelper.SetFieldValue(sender, "height", GetFloat(input, "height", 0f));

                    string senderTags = GetString(input, "collision_tags");
                    if (!string.IsNullOrEmpty(senderTags))
                    {
                        var tags = senderTags.Split(',').Select(t => t.Trim()).ToList();
                        VRChatTypeHelper.SetFieldValue(sender, "collisionTags", tags);
                    }

                    EditorUtility.SetDirty(sender);
                    return $"Added Contact Sender to '{goName}'.";

                case "add_receiver":
                    var receiver = Undo.AddComponent(go, receiverType);
                    if (receiver == null) return "Error: Failed to add Contact Receiver.";
                    if (input.ContainsKey("radius")) VRChatTypeHelper.SetFieldValue(receiver, "radius", GetFloat(input, "radius", 0.05f));
                    if (input.ContainsKey("height")) VRChatTypeHelper.SetFieldValue(receiver, "height", GetFloat(input, "height", 0f));
                    if (input.ContainsKey("parameter")) VRChatTypeHelper.SetFieldValue(receiver, "parameter", GetString(input, "parameter"));

                    string receiverTags = GetString(input, "collision_tags");
                    if (!string.IsNullOrEmpty(receiverTags))
                    {
                        var tags = receiverTags.Split(',').Select(t => t.Trim()).ToList();
                        VRChatTypeHelper.SetFieldValue(receiver, "collisionTags", tags);
                    }

                    // Receiver type
                    string receiverTypeStr = GetString(input, "receiver_type");
                    if (!string.IsNullOrEmpty(receiverTypeStr))
                    {
                        var receiverTypeEnumType = VRChatTypeHelper.FindType("VRC.Dynamics.VRCContactReceiver+ReceiverType");
                        if (receiverTypeEnumType == null)
                            receiverTypeEnumType = VRChatTypeHelper.FindType("VRC.SDK3.Dynamics.Contact.Components.VRCContactReceiver+ReceiverType");
                        if (receiverTypeEnumType != null && Enum.TryParse(receiverTypeEnumType, receiverTypeStr, out object rtVal))
                            VRChatTypeHelper.SetFieldValue(receiver, "receiverType", rtVal);
                    }

                    EditorUtility.SetDirty(receiver);
                    return $"Added Contact Receiver to '{goName}'.";

                case "inspect":
                    var sb = new StringBuilder();
                    var senders = go.GetComponentsInChildren(senderType, true);
                    var receivers = go.GetComponentsInChildren(receiverType, true);

                    sb.AppendLine($"Contacts on '{goName}':");
                    sb.AppendLine($"  Senders: {senders.Length}");
                    foreach (var s in senders)
                    {
                        var tags = VRChatTypeHelper.GetFieldValue(s, "collisionTags");
                        var sShapeType = VRChatTypeHelper.GetFieldValue(s, "shapeType");
                        var sRadius = VRChatTypeHelper.GetFieldValue(s, "radius");
                        var sHeight = VRChatTypeHelper.GetFieldValue(s, "height");
                        var sPosition = VRChatTypeHelper.GetFieldValue(s, "position");
                        sb.AppendLine($"    - {s.gameObject.name} shape={sShapeType} radius={sRadius} height={sHeight} pos={sPosition} (tags: {tags})");
                    }
                    sb.AppendLine($"  Receivers: {receivers.Length}");
                    foreach (var r in receivers)
                    {
                        var param = VRChatTypeHelper.GetFieldValue(r, "parameter");
                        var tags = VRChatTypeHelper.GetFieldValue(r, "collisionTags");
                        var rShapeType = VRChatTypeHelper.GetFieldValue(r, "shapeType");
                        var rRadius = VRChatTypeHelper.GetFieldValue(r, "radius");
                        var rHeight = VRChatTypeHelper.GetFieldValue(r, "height");
                        var rPosition = VRChatTypeHelper.GetFieldValue(r, "position");
                        var rReceiverType = VRChatTypeHelper.GetFieldValue(r, "receiverType");
                        var rMinVelocity = VRChatTypeHelper.GetFieldValue(r, "minVelocity");
                        sb.AppendLine($"    - {r.gameObject.name} param={param} type={rReceiverType} shape={rShapeType} radius={rRadius} height={rHeight} pos={rPosition} minVel={rMinVelocity} (tags: {tags})");
                    }

                    return sb.ToString();

                default:
                    return $"Error: Unknown contact_action '{contactAction}'. Use one of: add_sender, add_receiver, inspect.";
            }
        }

        // ─────────────────────────────────────────────
        // EXPRESSIONS
        // ─────────────────────────────────────────────

        private string ExecuteExpressions(Dictionary<string, object> input)
        {
            string avatarName = GetString(input, "avatar_name");
            string assetPath = GetString(input, "asset_path");

            var sb = new StringBuilder();

            if (!string.IsNullOrEmpty(avatarName))
            {
                var go = GameObject.Find(avatarName);
                if (go == null) return $"Error: '{avatarName}' not found.";

                var descriptorType = VRChatTypeHelper.FindType("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor");
                if (descriptorType == null) return "Error: VRChat SDK not installed.";

                var descriptor = go.GetComponent(descriptorType);
                if (descriptor == null) return $"Error: '{avatarName}' has no VRCAvatarDescriptor.";

                // Parameters
                var paramsAsset = VRChatTypeHelper.GetFieldValue(descriptor, "expressionParameters") as UnityEngine.Object;
                if (paramsAsset != null)
                {
                    sb.AppendLine($"=== Expression Parameters: {paramsAsset.name} ===");
                    InspectParametersAsset(sb, paramsAsset);
                }
                else
                {
                    sb.AppendLine("Expression Parameters: Not assigned");
                }

                // Menu
                var menuAsset = VRChatTypeHelper.GetFieldValue(descriptor, "expressionsMenu") as UnityEngine.Object;
                if (menuAsset != null)
                {
                    sb.AppendLine($"\n=== Expressions Menu: {menuAsset.name} ===");
                    InspectMenuAsset(sb, menuAsset, 0);
                }
                else
                {
                    sb.AppendLine("Expressions Menu: Not assigned");
                }
            }
            else if (!string.IsNullOrEmpty(assetPath))
            {
                var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetPath);
                if (asset == null) return $"Error: No asset at '{assetPath}'.";

                var paramsType = VRChatTypeHelper.FindType("VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionParameters");
                var menuType = VRChatTypeHelper.FindType("VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu");

                if (paramsType != null && paramsType.IsInstanceOfType(asset))
                {
                    InspectParametersAsset(sb, asset);
                }
                else if (menuType != null && menuType.IsInstanceOfType(asset))
                {
                    InspectMenuAsset(sb, asset, 0);
                }
                else
                {
                    return "Error: Asset is not a VRC Expression Parameters or Menu.";
                }
            }
            else
            {
                return "Error: Provide either 'avatar_name' or 'asset_path' for expressions action.";
            }

            return sb.ToString();
        }

        // ─────────────────────────────────────────────
        // BLENDSHAPES
        // ─────────────────────────────────────────────

        private string ExecuteBlendshapes(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for blendshapes action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            string subAction = GetString(input, "blendshape_action", "list");

            switch (subAction)
            {
                case "list": return ExecuteBlendshapesList(go, input);
                case "set": return ExecuteBlendshapesSet(go, input);
                default: return $"Error: Unknown blendshape_action '{subAction}'. Use 'list' or 'set'.";
            }
        }

        private string ExecuteBlendshapesList(GameObject go, Dictionary<string, object> input)
        {
            bool includeChildren = GetBool(input, "include_children", false);

            SkinnedMeshRenderer[] smrs = includeChildren
                ? go.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                : go.GetComponents<SkinnedMeshRenderer>();

            if (smrs.Length == 0)
                return $"No SkinnedMeshRenderers found on '{go.name}'{(includeChildren ? " or children" : "")}. Try include_children=true.";

            var sb = new StringBuilder();
            sb.AppendLine($"=== Blendshapes on '{go.name}' ===");

            foreach (var smr in smrs)
            {
                if (smr.sharedMesh == null) continue;
                int count = smr.sharedMesh.blendShapeCount;
                sb.AppendLine($"\n  {smr.name} ({count} blendshapes):");

                for (int i = 0; i < count; i++)
                {
                    string shapeName = smr.sharedMesh.GetBlendShapeName(i);
                    float weight = smr.GetBlendShapeWeight(i);
                    sb.AppendLine($"    [{i}] {shapeName} = {weight:F1}");
                }
            }

            return sb.ToString();
        }

        private string ExecuteBlendshapesSet(GameObject go, Dictionary<string, object> input)
        {
            string blendshapeName = GetString(input, "blendshape_name");
            if (string.IsNullOrEmpty(blendshapeName))
                return "Error: 'blendshape_name' is required for blendshapes set action.";

            float value = GetFloat(input, "value", 100f);
            string rendererName = GetString(input, "renderer_name");

            SkinnedMeshRenderer[] smrs;
            if (!string.IsNullOrEmpty(rendererName))
            {
                var rendererGo = FindTransformRecursive(go.transform, rendererName);
                if (rendererGo == null)
                    return $"Error: Renderer '{rendererName}' not found on '{go.name}' or children.";
                var smr = rendererGo.GetComponent<SkinnedMeshRenderer>();
                if (smr == null)
                    return $"Error: '{rendererName}' has no SkinnedMeshRenderer.";
                smrs = new[] { smr };
            }
            else
            {
                smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            }

            if (smrs.Length == 0)
                return $"No SkinnedMeshRenderers found on '{go.name}' or children.";

            int setCount = 0;
            var sb = new StringBuilder();

            foreach (var smr in smrs)
            {
                if (smr.sharedMesh == null) continue;
                int idx = smr.sharedMesh.GetBlendShapeIndex(blendshapeName);
                if (idx < 0) continue;

                Undo.RecordObject(smr, "Set Blendshape Weight");
                smr.SetBlendShapeWeight(idx, value);
                EditorUtility.SetDirty(smr);
                sb.AppendLine($"  Set '{blendshapeName}' = {value:F1} on {smr.name}");
                setCount++;
            }

            if (setCount == 0)
                return $"Error: Blendshape '{blendshapeName}' not found on any renderer of '{go.name}'.";

            return $"Set blendshape '{blendshapeName}' to {value:F1} on {setCount} renderer(s):\n{sb}";
        }

        // ─────────────────────────────────────────────
        // EYE LOOK
        // ─────────────────────────────────────────────

        private string ExecuteEyeLook(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            bool enable = GetBool(input, "enable", true);
            string leftEyeName = GetString(input, "left_eye");
            string rightEyeName = GetString(input, "right_eye");
            string eyelidMeshName = GetString(input, "eyelid_mesh");
            string eyelidsBlendshapes = GetString(input, "eyelids_blendshapes");

            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for eye_look action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            var descriptorType = VRChatTypeHelper.FindType("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor");
            if (descriptorType == null)
                return "Error: VRChat Avatar SDK is not installed.";

            var descriptor = go.GetComponent(descriptorType);
            if (descriptor == null)
                return $"Error: '{goName}' has no VRCAvatarDescriptor.";

            Undo.RecordObject(descriptor, "Configure Eye Look");
            var changes = new List<string>();

            VRChatTypeHelper.SetFieldValue(descriptor, "enableEyeLook", enable);
            changes.Add($"enableEyeLook={enable}");

            // Access customEyeLookSettings (struct)
            var eyeLookSettings = VRChatTypeHelper.GetFieldValue(descriptor, "customEyeLookSettings");
            if (eyeLookSettings == null)
            {
                // Try to create default via reflection
                var settingsField = descriptorType.GetField("customEyeLookSettings",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (settingsField != null)
                    eyeLookSettings = settingsField.GetValue(descriptor);
            }

            if (eyeLookSettings != null)
            {
                bool modified = false;
                var settingsType = eyeLookSettings.GetType();

                // Set left eye
                if (!string.IsNullOrEmpty(leftEyeName))
                {
                    var leftEye = FindTransformRecursive(go.transform, leftEyeName);
                    if (leftEye != null)
                    {
                        var field = settingsType.GetField("leftEye", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (field != null) { field.SetValue(eyeLookSettings, leftEye); modified = true; }
                        changes.Add($"leftEye={leftEyeName}");
                    }
                    else changes.Add($"leftEye: '{leftEyeName}' not found");
                }

                // Set right eye
                if (!string.IsNullOrEmpty(rightEyeName))
                {
                    var rightEye = FindTransformRecursive(go.transform, rightEyeName);
                    if (rightEye != null)
                    {
                        var field = settingsType.GetField("rightEye", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (field != null) { field.SetValue(eyeLookSettings, rightEye); modified = true; }
                        changes.Add($"rightEye={rightEyeName}");
                    }
                    else changes.Add($"rightEye: '{rightEyeName}' not found");
                }

                // Configure eyelids
                if (!string.IsNullOrEmpty(eyelidMeshName) || !string.IsNullOrEmpty(eyelidsBlendshapes))
                {
                    // Set eyelid type to Blendshapes (enum value 2)
                    var eyelidTypeField = settingsType.GetField("eyelidType",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (eyelidTypeField != null)
                    {
                        var eyelidTypeEnum = eyelidTypeField.FieldType;
                        var blendshapesEnumVal = Enum.Parse(eyelidTypeEnum, "Blendshapes");
                        eyelidTypeField.SetValue(eyeLookSettings, blendshapesEnumVal);
                        modified = true;
                    }

                    // Set eyelid mesh
                    if (!string.IsNullOrEmpty(eyelidMeshName))
                    {
                        var eyelidGo = GameObject.Find(eyelidMeshName);
                        if (eyelidGo == null)
                        {
                            var t = FindTransformRecursive(go.transform, eyelidMeshName);
                            if (t != null) eyelidGo = t.gameObject;
                        }

                        if (eyelidGo != null)
                        {
                            var smr = eyelidGo.GetComponent<SkinnedMeshRenderer>();
                            if (smr != null)
                            {
                                // eyelids.upper/lower/eyelidsMesh stored in eyelids struct
                                var eyelidsField = settingsType.GetField("eyelidsSkinnedMesh",
                                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                                if (eyelidsField != null)
                                {
                                    eyelidsField.SetValue(eyeLookSettings, smr);
                                    modified = true;
                                    changes.Add($"eyelidMesh={eyelidMeshName}");
                                }
                            }
                        }
                    }

                    // Set eyelid blendshape indices
                    if (!string.IsNullOrEmpty(eyelidsBlendshapes))
                    {
                        var names = eyelidsBlendshapes.Split(',');
                        var blendshapeIndices = new int[names.Length];

                        // Find the eyelid mesh to resolve indices
                        var eyelidsMeshField = settingsType.GetField("eyelidsSkinnedMesh",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        var eyelidSmr = eyelidsMeshField?.GetValue(eyeLookSettings) as SkinnedMeshRenderer;

                        if (eyelidSmr != null && eyelidSmr.sharedMesh != null)
                        {
                            for (int i = 0; i < names.Length; i++)
                            {
                                string shapeName = names[i].Trim();
                                blendshapeIndices[i] = -1;
                                for (int j = 0; j < eyelidSmr.sharedMesh.blendShapeCount; j++)
                                {
                                    if (eyelidSmr.sharedMesh.GetBlendShapeName(j).Equals(shapeName, StringComparison.OrdinalIgnoreCase))
                                    {
                                        blendshapeIndices[i] = j;
                                        break;
                                    }
                                }
                            }
                        }

                        var eyelidsBlendshapesField = settingsType.GetField("eyelidsBlendshapes",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (eyelidsBlendshapesField != null)
                        {
                            eyelidsBlendshapesField.SetValue(eyeLookSettings, blendshapeIndices);
                            modified = true;
                            changes.Add($"eyelidShapes=[{eyelidsBlendshapes}]");
                        }
                    }
                }

                // Write struct back (structs are value types)
                if (modified)
                {
                    var settingsField = descriptorType.GetField("customEyeLookSettings",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    settingsField?.SetValue(descriptor, eyeLookSettings);
                }
            }

            EditorUtility.SetDirty(descriptor);
            return $"Configured eye look on '{goName}': {string.Join(", ", changes)}.";
        }

        // ─────────────────────────────────────────────
        // COLLIDERS
        // ─────────────────────────────────────────────

        private string ExecuteColliders(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string colliderAction = GetString(input, "collider_action", "inspect");

            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for colliders action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            var colliderType = VRChatTypeHelper.FindType("VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBoneCollider");
            if (colliderType == null)
                return "Error: VRChat PhysBoneCollider component not found. Install the VRChat Avatars SDK.";

            switch (colliderAction)
            {
                case "add":
                {
                    var collider = Undo.AddComponent(go, colliderType);
                    if (collider == null) return "Error: Failed to add PhysBoneCollider.";

                    string shapeTypeStr = GetString(input, "shape_type", "Sphere");
                    var shapeTypeEnumType = colliderType.GetField("shapeType",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (shapeTypeEnumType != null)
                    {
                        var enumType = shapeTypeEnumType.FieldType;
                        if (Enum.TryParse(enumType, shapeTypeStr, out object enumVal))
                            shapeTypeEnumType.SetValue(collider, enumVal);
                    }

                    if (input.ContainsKey("radius"))
                        VRChatTypeHelper.SetFieldValue(collider, "radius", GetFloat(input, "radius", 0.05f));
                    if (input.ContainsKey("height"))
                        VRChatTypeHelper.SetFieldValue(collider, "height", GetFloat(input, "height", 0f));

                    string posStr = GetString(input, "position");
                    if (!string.IsNullOrEmpty(posStr))
                        VRChatTypeHelper.SetFieldValue(collider, "position", GameObjectTool.ParseVector3(posStr, Vector3.zero));

                    string rotStr = GetString(input, "rotation");
                    if (!string.IsNullOrEmpty(rotStr))
                        VRChatTypeHelper.SetFieldValue(collider, "rotation", Quaternion.Euler(GameObjectTool.ParseVector3(rotStr, Vector3.zero)));

                    EditorUtility.SetDirty(collider);
                    return $"Added PhysBoneCollider ({shapeTypeStr}) to '{goName}'.";
                }

                case "inspect":
                {
                    var colliders = go.GetComponentsInChildren(colliderType, true);
                    if (colliders.Length == 0)
                        return $"No PhysBoneColliders on '{goName}' or children.";

                    var sb = new StringBuilder();
                    sb.AppendLine($"PhysBoneColliders on '{goName}' ({colliders.Length}):");
                    foreach (var c in colliders)
                    {
                        var shape = VRChatTypeHelper.GetFieldValue(c, "shapeType");
                        var r = VRChatTypeHelper.GetFieldValue(c, "radius");
                        var h = VRChatTypeHelper.GetFieldValue(c, "height");
                        var pos = VRChatTypeHelper.GetFieldValue(c, "position");
                        sb.AppendLine($"  - {c.gameObject.name}: shape={shape} radius={r} height={h} position={pos}");
                    }
                    return sb.ToString();
                }

                case "configure":
                {
                    var collider = go.GetComponent(colliderType);
                    if (collider == null)
                        return $"Error: No PhysBoneCollider on '{goName}'. Use collider_action 'add' first.";

                    Undo.RecordObject(collider, "Configure PhysBoneCollider");
                    var changes = new List<string>();

                    string shapeTypeStr = GetString(input, "shape_type");
                    if (!string.IsNullOrEmpty(shapeTypeStr))
                    {
                        var shapeTypeField = colliderType.GetField("shapeType",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (shapeTypeField != null)
                        {
                            if (Enum.TryParse(shapeTypeField.FieldType, shapeTypeStr, out object enumVal))
                            {
                                shapeTypeField.SetValue(collider, enumVal);
                                changes.Add($"shape={shapeTypeStr}");
                            }
                        }
                    }

                    if (input.ContainsKey("radius"))
                    {
                        VRChatTypeHelper.SetFieldValue(collider, "radius", GetFloat(input, "radius", 0.05f));
                        changes.Add($"radius={GetFloat(input, "radius", 0.05f)}");
                    }
                    if (input.ContainsKey("height"))
                    {
                        VRChatTypeHelper.SetFieldValue(collider, "height", GetFloat(input, "height", 0f));
                        changes.Add($"height={GetFloat(input, "height", 0f)}");
                    }

                    string posStr = GetString(input, "position");
                    if (!string.IsNullOrEmpty(posStr))
                    {
                        VRChatTypeHelper.SetFieldValue(collider, "position", GameObjectTool.ParseVector3(posStr, Vector3.zero));
                        changes.Add($"position={posStr}");
                    }

                    string rotStr = GetString(input, "rotation");
                    if (!string.IsNullOrEmpty(rotStr))
                    {
                        VRChatTypeHelper.SetFieldValue(collider, "rotation", Quaternion.Euler(GameObjectTool.ParseVector3(rotStr, Vector3.zero)));
                        changes.Add($"rotation={rotStr}");
                    }

                    EditorUtility.SetDirty(collider);
                    return changes.Count > 0
                        ? $"Configured PhysBoneCollider on '{goName}': {string.Join(", ", changes)}."
                        : $"No changes made to PhysBoneCollider on '{goName}'.";
                }

                default:
                    return $"Error: Unknown collider_action '{colliderAction}'. Use one of: add, inspect, configure.";
            }
        }

        // ─────────────────────────────────────────────
        // PLAYABLE LAYERS
        // ─────────────────────────────────────────────

        private string ExecutePlayableLayers(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for playable_layers action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            var descriptorType = VRChatTypeHelper.FindType("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor");
            if (descriptorType == null)
                return "Error: VRChat Avatar SDK is not installed.";

            var descriptor = go.GetComponent(descriptorType);
            if (descriptor == null)
                return $"Error: '{goName}' has no VRCAvatarDescriptor.";

            var sb = new StringBuilder();
            sb.AppendLine($"=== Playable Layers on '{goName}' ===");

            var customizeAnimLayers = VRChatTypeHelper.GetFieldValue(descriptor, "customizeAnimationLayers");
            sb.AppendLine($"Custom Animation Layers: {customizeAnimLayers}");

            // Base animation layers (Base, Additive, Gesture, Action, FX)
            var baseLayers = VRChatTypeHelper.GetFieldValue(descriptor, "baseAnimationLayers") as Array;
            if (baseLayers != null)
            {
                sb.AppendLine($"\nBase Layers ({baseLayers.Length}):");
                foreach (var layer in baseLayers)
                {
                    var layerType = VRChatTypeHelper.GetFieldValue(layer, "type");
                    var isDefault = VRChatTypeHelper.GetFieldValue(layer, "isDefault");
                    var animController = VRChatTypeHelper.GetFieldValue(layer, "animatorController") as RuntimeAnimatorController;
                    string controllerName = animController != null ? animController.name : "(default)";
                    sb.AppendLine($"  {layerType}: isDefault={isDefault}, controller={controllerName}");
                }
            }

            // Special animation layers (Sitting, TPose, IKPose)
            var specialLayers = VRChatTypeHelper.GetFieldValue(descriptor, "specialAnimationLayers") as Array;
            if (specialLayers != null)
            {
                sb.AppendLine($"\nSpecial Layers ({specialLayers.Length}):");
                foreach (var layer in specialLayers)
                {
                    var layerType = VRChatTypeHelper.GetFieldValue(layer, "type");
                    var isDefault = VRChatTypeHelper.GetFieldValue(layer, "isDefault");
                    var animController = VRChatTypeHelper.GetFieldValue(layer, "animatorController") as RuntimeAnimatorController;
                    string controllerName = animController != null ? animController.name : "(default)";
                    sb.AppendLine($"  {layerType}: isDefault={isDefault}, controller={controllerName}");
                }
            }

            return sb.ToString();
        }

        // ─────────────────────────────────────────────
        // Private helpers
        // ─────────────────────────────────────────────

        // Uses ToolBase.CountDescendants

        private void ConfigurePhysBone(Component pb, Dictionary<string, object> input)
        {
            if (input.ContainsKey("pull")) VRChatTypeHelper.SetFieldValue(pb, "pull", GetFloat(input, "pull", 0.2f));
            if (input.ContainsKey("spring")) VRChatTypeHelper.SetFieldValue(pb, "spring", GetFloat(input, "spring", 0.2f));
            if (input.ContainsKey("stiffness")) VRChatTypeHelper.SetFieldValue(pb, "stiffness", GetFloat(input, "stiffness", 0f));
            if (input.ContainsKey("gravity")) VRChatTypeHelper.SetFieldValue(pb, "gravity", GetFloat(input, "gravity", 0f));
            if (input.ContainsKey("gravity_falloff")) VRChatTypeHelper.SetFieldValue(pb, "gravityFalloff", GetFloat(input, "gravity_falloff", 0f));
            if (input.ContainsKey("immobile")) VRChatTypeHelper.SetFieldValue(pb, "immobile", GetFloat(input, "immobile", 0f));
            if (input.ContainsKey("max_stretch")) VRChatTypeHelper.SetFieldValue(pb, "maxStretch", GetFloat(input, "max_stretch", 0f));
            if (input.ContainsKey("radius")) VRChatTypeHelper.SetFieldValue(pb, "radius", GetFloat(input, "radius", 0f));
            if (input.ContainsKey("allow_grabbing")) VRChatTypeHelper.SetFieldValue(pb, "allowGrabbing", GetBool(input, "allow_grabbing", true));
            if (input.ContainsKey("allow_posing")) VRChatTypeHelper.SetFieldValue(pb, "allowPosing", GetBool(input, "allow_posing", true));
            if (input.ContainsKey("is_animated")) VRChatTypeHelper.SetFieldValue(pb, "isAnimated", GetBool(input, "is_animated", false));
            if (input.ContainsKey("limit_type"))
            {
                string limitStr = GetString(input, "limit_type", "None");
                var limitTypeField = pb.GetType().GetField("limitType",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (limitTypeField != null)
                {
                    try
                    {
                        var enumVal = Enum.Parse(limitTypeField.FieldType, limitStr, true);
                        limitTypeField.SetValue(pb, enumVal);
                    }
                    catch { }
                }
            }
            if (input.ContainsKey("max_angle_x"))
                VRChatTypeHelper.SetFieldValue(pb, "maxAngleX", GetFloat(input, "max_angle_x", 45f));
            if (input.ContainsKey("max_angle_z"))
                VRChatTypeHelper.SetFieldValue(pb, "maxAngleZ", GetFloat(input, "max_angle_z", 45f));

            if (input.ContainsKey("colliders"))
            {
                string collidersStr = GetString(input, "colliders", "");
                if (!string.IsNullOrEmpty(collidersStr))
                {
                    var colliderType = VRChatTypeHelper.FindType(
                        "VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBoneCollider");
                    if (colliderType != null)
                    {
                        var colliderField = pb.GetType().GetField("colliders",
                            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (colliderField != null)
                        {
                            var listType = typeof(List<>).MakeGenericType(colliderType);
                            var list = colliderField.GetValue(pb);
                            if (list == null)
                            {
                                list = Activator.CreateInstance(listType);
                                colliderField.SetValue(pb, list);
                            }

                            var addMethod = listType.GetMethod("Add");
                            var names = collidersStr.Split(',');

                            foreach (var name in names)
                            {
                                string trimmed = name.Trim();
                                if (string.IsNullOrEmpty(trimmed)) continue;

                                var t = FindTransformRecursive(pb.transform.root, trimmed);
                                if (t == null) continue;

                                var colliderComp = t.GetComponent(colliderType);
                                if (colliderComp != null)
                                    addMethod.Invoke(list, new object[] { colliderComp });
                            }
                        }
                    }
                }
            }
        }

        // Uses ToolBase.FindTransformRecursive

        private void InspectParametersAsset(StringBuilder sb, UnityEngine.Object asset)
        {
            var parameters = VRChatTypeHelper.GetFieldValue(asset, "parameters");
            if (parameters is Array paramArray)
            {
                sb.AppendLine($"Parameters ({paramArray.Length}):");
                int totalCost = 0;
                foreach (var param in paramArray)
                {
                    var paramName = VRChatTypeHelper.GetFieldValue(param, "name")?.ToString() ?? "?";
                    var paramType = VRChatTypeHelper.GetFieldValue(param, "valueType")?.ToString() ?? "?";
                    var defaultValue = VRChatTypeHelper.GetFieldValue(param, "defaultValue");
                    var saved = VRChatTypeHelper.GetFieldValue(param, "saved");
                    var synced = VRChatTypeHelper.GetFieldValue(param, "networkSynced");

                    int cost = paramType.Contains("Bool") ? 1 : paramType.Contains("Int") ? 8 : 8;
                    totalCost += cost;

                    sb.AppendLine($"  {paramName} ({paramType}) default={defaultValue} saved={saved} synced={synced} cost={cost}");
                }
                sb.AppendLine($"Total parameter cost: {totalCost}/256");
            }
        }

        private void InspectMenuAsset(StringBuilder sb, UnityEngine.Object asset, int depth)
        {
            if (depth > 5) return;

            string indent = new string(' ', depth * 2);
            var controls = VRChatTypeHelper.GetFieldValue(asset, "controls");
            if (controls is System.Collections.IList controlList)
            {
                foreach (var control in controlList)
                {
                    var controlName = VRChatTypeHelper.GetFieldValue(control, "name")?.ToString() ?? "?";
                    var controlType = VRChatTypeHelper.GetFieldValue(control, "type")?.ToString() ?? "?";
                    var parameter = VRChatTypeHelper.GetFieldValue(control, "parameter");
                    var paramName = parameter != null ? VRChatTypeHelper.GetFieldValue(parameter, "name")?.ToString() : "";

                    sb.AppendLine($"{indent}  [{controlType}] {controlName} (param: {paramName})");

                    // Recurse into submenus
                    var subMenu = VRChatTypeHelper.GetFieldValue(control, "subMenu") as UnityEngine.Object;
                    if (subMenu != null && depth < 5)
                    {
                        InspectMenuAsset(sb, subMenu, depth + 1);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Helper class for dynamically accessing VRChat SDK types via reflection.
    /// This allows the tools to work without compile-time VRChat SDK dependencies.
    /// </summary>
    internal static class VRChatTypeHelper
    {
        static readonly Dictionary<string, Type> s_TypeCache = new Dictionary<string, Type>();

        public static Type FindType(string fullName)
        {
            if (s_TypeCache.TryGetValue(fullName, out var cached))
                return cached;

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    var type = assembly.GetType(fullName);
                    if (type != null)
                    {
                        s_TypeCache[fullName] = type;
                        return type;
                    }
                }
                catch { }
            }

            s_TypeCache[fullName] = null;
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
    }
}
