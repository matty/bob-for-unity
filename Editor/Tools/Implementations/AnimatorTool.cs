using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace BobForUnity.Tools.Implementations
{
    public class AnimatorTool : ToolBase
    {
        public override string Name => "animator";
        public override string Description => "Create and modify Animator Controllers: manage layers, states, parameters, and transitions.";

        protected override Dictionary<string, object> GetInputSchema()
        {
            return MakeSchema(
                new Dictionary<string, object>
                {
                    { "action", EnumProperty("Action to perform",
                        new List<object> { "create", "get_info", "add_parameter", "remove_parameter",
                            "add_layer", "remove_layer", "add_state", "remove_state",
                            "set_default_state", "add_transition", "add_blend_tree" }) },
                    { "path", StringProperty("Asset path to .controller file (e.g. 'Assets/Animators/MyController.controller')") },
                    { "parameter_name", StringProperty("Parameter name") },
                    { "parameter_type", EnumProperty("Parameter type", new List<object> { "Float", "Int", "Bool", "Trigger" }) },
                    { "default_value", StringProperty("Default value for parameter (e.g. '0', '0.5', 'true')") },
                    { "layer_name", StringProperty("Layer name") },
                    { "layer_weight", NumberProperty("Layer weight (0-1, default: 1)") },
                    { "layer_blending", EnumProperty("Layer blending mode", new List<object> { "Override", "Additive" }) },
                    { "state_name", StringProperty("State name") },
                    { "motion_path", StringProperty("Asset path to an AnimationClip (.anim)") },
                    { "source_state", StringProperty("Source state name for transition") },
                    { "destination_state", StringProperty("Destination state name for transition") },
                    { "conditions", StringProperty("Transition conditions as 'param > 0.5; param2 equals true'. Operators: greater, less, equals, not_equal") },
                    { "has_exit_time", BoolProperty("Whether the transition uses exit time") },
                    { "exit_time", NumberProperty("Exit time (0-1, normalized)") },
                    { "transition_duration", NumberProperty("Transition duration in seconds") },
                    { "can_transition_to_self", BoolProperty("Allow AnyState transition to trigger on self (default: false)") },
                    { "blend_type", EnumProperty("Blend tree type", new List<object> { "1D", "2DSimpleDirectional", "2DFreeformDirectional", "2DFreeformCartesian", "Direct" }) },
                    { "parameter", StringProperty("Blend parameter name (for blend trees)") },
                    { "parameter_y", StringProperty("Second blend parameter (2D types only)") },
                    { "children", StringProperty("Semicolon-separated child specs: clipPath=threshold (1D), clipPath=x,y (2D), clipPath=paramName (Direct)") }
                },
                new List<object> { "action", "path" });
        }

        public override string Execute(Dictionary<string, object> input)
        {
            string action = GetString(input, "action", "");
            string path = GetString(input, "path", "");

            if (string.IsNullOrEmpty(action))
                return "Error: 'action' parameter is required.";
            if (string.IsNullOrEmpty(path))
                return "Error: 'path' parameter is required.";

            switch (action)
            {
                case "create": return ExecuteCreate(path);
                case "get_info": return ExecuteGetInfo(path);
                case "add_parameter": return ExecuteAddParameter(path, input);
                case "remove_parameter": return ExecuteRemoveParameter(path, input);
                case "add_layer": return ExecuteAddLayer(path, input);
                case "remove_layer": return ExecuteRemoveLayer(path, input);
                case "add_state": return ExecuteAddState(path, input);
                case "remove_state": return ExecuteRemoveState(path, input);
                case "set_default_state": return ExecuteSetDefaultState(path, input);
                case "add_transition": return ExecuteAddTransition(path, input);
                case "add_blend_tree": return ExecuteAddBlendTree(path, input);
                default: return $"Error: Unknown action '{action}'.";
            }
        }

        private AnimatorController LoadController(string path)
        {
            return AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        }

        // ─────────────────────────────────────────────
        // CREATE
        // ─────────────────────────────────────────────

        private string ExecuteCreate(string path)
        {
            if (!path.EndsWith(".controller"))
                path += ".controller";

            string dir = Path.GetDirectoryName(path);
            string fullDir = Path.Combine(Application.dataPath, "..", dir);
            if (!Directory.Exists(fullDir))
                Directory.CreateDirectory(fullDir);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            if (controller == null)
                return $"Error: Failed to create AnimatorController at '{path}'.";

            AssetDatabase.SaveAssets();
            return $"Created AnimatorController at '{path}'.";
        }

        // ─────────────────────────────────────────────
        // GET INFO
        // ─────────────────────────────────────────────

        private string ExecuteGetInfo(string path)
        {
            var controller = LoadController(path);
            if (controller == null)
                return $"Error: AnimatorController not found at '{path}'.";

            var sb = new StringBuilder();
            sb.AppendLine($"AnimatorController: {controller.name}");
            sb.AppendLine($"Path: {path}");

            // Parameters
            sb.AppendLine();
            sb.AppendLine($"Parameters ({controller.parameters.Length}):");
            foreach (var param in controller.parameters)
            {
                string defaultVal;
                switch (param.type)
                {
                    case AnimatorControllerParameterType.Float:
                        defaultVal = param.defaultFloat.ToString("F3");
                        break;
                    case AnimatorControllerParameterType.Int:
                        defaultVal = param.defaultInt.ToString();
                        break;
                    case AnimatorControllerParameterType.Bool:
                        defaultVal = param.defaultBool.ToString();
                        break;
                    default:
                        defaultVal = "-";
                        break;
                }
                sb.AppendLine($"  {param.name} ({param.type}) = {defaultVal}");
            }

            // Layers
            sb.AppendLine();
            sb.AppendLine($"Layers ({controller.layers.Length}):");
            foreach (var layer in controller.layers)
            {
                sb.AppendLine($"  Layer: {layer.name} (weight: {layer.defaultWeight:F2}, blending: {layer.blendingMode})");
                var sm = layer.stateMachine;
                if (sm == null) continue;

                var defaultState = sm.defaultState;
                foreach (var childState in sm.states)
                {
                    var state = childState.state;
                    bool isDefault = defaultState == state;
                    string motionName = state.motion != null ? AssetDatabase.GetAssetPath(state.motion) : "(none)";
                    sb.AppendLine($"    State: {state.name}{(isDefault ? " [DEFAULT]" : "")} motion={motionName}");

                    foreach (var transition in state.transitions)
                    {
                        string destName = transition.destinationState != null
                            ? transition.destinationState.name
                            : "(exit)";
                        sb.Append($"      -> {destName}");
                        if (transition.hasExitTime)
                            sb.Append($" exitTime={transition.exitTime:F2}");
                        sb.Append($" duration={transition.duration:F2}");

                        foreach (var cond in transition.conditions)
                        {
                            sb.Append($" [{cond.parameter} {cond.mode} {cond.threshold}]");
                        }
                        sb.AppendLine();
                    }
                }

                // AnyState transitions
                var anyTransitions = sm.anyStateTransitions;
                if (anyTransitions != null && anyTransitions.Length > 0)
                {
                    foreach (var t in anyTransitions)
                    {
                        string destName = t.destinationState != null ? t.destinationState.name : "(exit)";
                        sb.Append($"    AnyState -> {destName}");
                        if (t.hasExitTime)
                            sb.Append($" exitTime={t.exitTime:F2}");
                        sb.Append($" duration={t.duration:F2}");
                        sb.Append($" canTransitionToSelf={t.canTransitionToSelf}");
                        foreach (var cond in t.conditions)
                            sb.Append($" [{cond.parameter} {cond.mode} {cond.threshold}]");
                        sb.AppendLine();
                    }
                }
            }

            return sb.ToString();
        }

        // ─────────────────────────────────────────────
        // ADD PARAMETER
        // ─────────────────────────────────────────────

        private string ExecuteAddParameter(string path, Dictionary<string, object> input)
        {
            var controller = LoadController(path);
            if (controller == null)
                return $"Error: AnimatorController not found at '{path}'.";

            string paramName = GetString(input, "parameter_name", "");
            string paramTypeStr = GetString(input, "parameter_type", "Bool");
            string defaultValueStr = GetString(input, "default_value", "");

            if (string.IsNullOrEmpty(paramName))
                return "Error: 'parameter_name' is required.";

            // Check for duplicate
            foreach (var existing in controller.parameters)
            {
                if (existing.name == paramName)
                    return $"Error: Parameter '{paramName}' already exists.";
            }

            AnimatorControllerParameterType paramType;
            switch (paramTypeStr)
            {
                case "Float": paramType = AnimatorControllerParameterType.Float; break;
                case "Int": paramType = AnimatorControllerParameterType.Int; break;
                case "Bool": paramType = AnimatorControllerParameterType.Bool; break;
                case "Trigger": paramType = AnimatorControllerParameterType.Trigger; break;
                default: return $"Error: Unknown parameter type '{paramTypeStr}'. Use Float, Int, Bool, or Trigger.";
            }

            Undo.RegisterCompleteObjectUndo(controller, "Add Parameter");
            controller.AddParameter(paramName, paramType);

            // Set default value if provided
            if (!string.IsNullOrEmpty(defaultValueStr))
            {
                var parameters = controller.parameters;
                if (parameters.Length == 0)
                    return "Error: Failed to add parameter.";
                var param = parameters[parameters.Length - 1];
                switch (paramType)
                {
                    case AnimatorControllerParameterType.Float:
                        if (float.TryParse(defaultValueStr, out float fVal))
                            param.defaultFloat = fVal;
                        break;
                    case AnimatorControllerParameterType.Int:
                        if (int.TryParse(defaultValueStr, out int iVal))
                            param.defaultInt = iVal;
                        break;
                    case AnimatorControllerParameterType.Bool:
                        param.defaultBool = defaultValueStr.ToLowerInvariant() == "true";
                        break;
                }
                controller.parameters = parameters;
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return $"Added {paramType} parameter '{paramName}' to '{controller.name}'.";
        }

        // ─────────────────────────────────────────────
        // REMOVE PARAMETER
        // ─────────────────────────────────────────────

        private string ExecuteRemoveParameter(string path, Dictionary<string, object> input)
        {
            var controller = LoadController(path);
            if (controller == null)
                return $"Error: AnimatorController not found at '{path}'.";

            string paramName = GetString(input, "parameter_name", "");
            if (string.IsNullOrEmpty(paramName))
                return "Error: 'parameter_name' is required.";

            Undo.RegisterCompleteObjectUndo(controller, "Remove Parameter");

            for (int i = 0; i < controller.parameters.Length; i++)
            {
                if (controller.parameters[i].name == paramName)
                {
                    controller.RemoveParameter(i);
                    EditorUtility.SetDirty(controller);
                    AssetDatabase.SaveAssets();
                    return $"Removed parameter '{paramName}' from '{controller.name}'.";
                }
            }

            return $"Error: Parameter '{paramName}' not found.";
        }

        // ─────────────────────────────────────────────
        // ADD LAYER
        // ─────────────────────────────────────────────

        private string ExecuteAddLayer(string path, Dictionary<string, object> input)
        {
            var controller = LoadController(path);
            if (controller == null)
                return $"Error: AnimatorController not found at '{path}'.";

            string layerName = GetString(input, "layer_name", "");
            if (string.IsNullOrEmpty(layerName))
                return "Error: 'layer_name' is required.";

            float weight = GetFloat(input, "layer_weight", 1f);
            string blendingStr = GetString(input, "layer_blending", "Override");

            Undo.RegisterCompleteObjectUndo(controller, "Add Layer");
            controller.AddLayer(layerName);

            // Configure the newly added layer
            var layers = controller.layers;
            if (layers.Length == 0)
                return "Error: Failed to add layer.";
            var newLayer = layers[layers.Length - 1];
            newLayer.defaultWeight = weight;
            newLayer.blendingMode = blendingStr == "Additive"
                ? AnimatorLayerBlendingMode.Additive
                : AnimatorLayerBlendingMode.Override;
            controller.layers = layers;

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return $"Added layer '{layerName}' (weight: {weight:F2}, blending: {blendingStr}) to '{controller.name}'.";
        }

        // ─────────────────────────────────────────────
        // REMOVE LAYER
        // ─────────────────────────────────────────────

        private string ExecuteRemoveLayer(string path, Dictionary<string, object> input)
        {
            var controller = LoadController(path);
            if (controller == null)
                return $"Error: AnimatorController not found at '{path}'.";

            string layerName = GetString(input, "layer_name", "");
            if (string.IsNullOrEmpty(layerName))
                return "Error: 'layer_name' is required.";

            Undo.RegisterCompleteObjectUndo(controller, "Remove Layer");

            var layers = controller.layers;
            for (int i = 0; i < layers.Length; i++)
            {
                if (layers[i].name == layerName)
                {
                    controller.RemoveLayer(i);
                    EditorUtility.SetDirty(controller);
                    AssetDatabase.SaveAssets();
                    return $"Removed layer '{layerName}' from '{controller.name}'.";
                }
            }

            return $"Error: Layer '{layerName}' not found.";
        }

        // ─────────────────────────────────────────────
        // ADD STATE
        // ─────────────────────────────────────────────

        private string ExecuteAddState(string path, Dictionary<string, object> input)
        {
            var controller = LoadController(path);
            if (controller == null)
                return $"Error: AnimatorController not found at '{path}'.";

            string stateName = GetString(input, "state_name", "");
            string layerName = GetString(input, "layer_name", "");
            string motionPath = GetString(input, "motion_path", "");

            if (string.IsNullOrEmpty(stateName))
                return "Error: 'state_name' is required.";

            var stateMachine = FindStateMachine(controller, layerName);
            if (stateMachine == null)
                return string.IsNullOrEmpty(layerName)
                    ? "Error: Controller has no layers."
                    : $"Error: Layer '{layerName}' not found.";

            Undo.RegisterCompleteObjectUndo(controller, "Add State");
            var state = stateMachine.AddState(stateName);

            if (!string.IsNullOrEmpty(motionPath))
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(motionPath);
                if (clip != null)
                    state.motion = clip;
                else
                    return $"Added state '{stateName}' but motion at '{motionPath}' was not found.";
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();

            string layerInfo = string.IsNullOrEmpty(layerName) ? "default layer" : $"layer '{layerName}'";
            return $"Added state '{stateName}' to {layerInfo} in '{controller.name}'.";
        }

        // ─────────────────────────────────────────────
        // REMOVE STATE
        // ─────────────────────────────────────────────

        private string ExecuteRemoveState(string path, Dictionary<string, object> input)
        {
            var controller = LoadController(path);
            if (controller == null)
                return $"Error: AnimatorController not found at '{path}'.";

            string stateName = GetString(input, "state_name", "");
            string layerName = GetString(input, "layer_name", "");

            if (string.IsNullOrEmpty(stateName))
                return "Error: 'state_name' is required.";

            var stateMachine = FindStateMachine(controller, layerName);
            if (stateMachine == null)
                return string.IsNullOrEmpty(layerName)
                    ? "Error: Controller has no layers."
                    : $"Error: Layer '{layerName}' not found.";

            Undo.RegisterCompleteObjectUndo(controller, "Remove State");

            foreach (var childState in stateMachine.states)
            {
                if (childState.state.name == stateName)
                {
                    stateMachine.RemoveState(childState.state);
                    EditorUtility.SetDirty(controller);
                    AssetDatabase.SaveAssets();
                    return $"Removed state '{stateName}' from '{controller.name}'.";
                }
            }

            return $"Error: State '{stateName}' not found.";
        }

        // ─────────────────────────────────────────────
        // SET DEFAULT STATE
        // ─────────────────────────────────────────────

        private string ExecuteSetDefaultState(string path, Dictionary<string, object> input)
        {
            var controller = LoadController(path);
            if (controller == null)
                return $"Error: AnimatorController not found at '{path}'.";

            string stateName = GetString(input, "state_name", "");
            string layerName = GetString(input, "layer_name", "");

            if (string.IsNullOrEmpty(stateName))
                return "Error: 'state_name' is required.";

            var stateMachine = FindStateMachine(controller, layerName);
            if (stateMachine == null)
                return string.IsNullOrEmpty(layerName)
                    ? "Error: Controller has no layers."
                    : $"Error: Layer '{layerName}' not found.";

            Undo.RegisterCompleteObjectUndo(controller, "Set Default State");

            foreach (var childState in stateMachine.states)
            {
                if (childState.state.name == stateName)
                {
                    stateMachine.defaultState = childState.state;
                    EditorUtility.SetDirty(controller);
                    AssetDatabase.SaveAssets();
                    return $"Set '{stateName}' as default state.";
                }
            }

            return $"Error: State '{stateName}' not found.";
        }

        // ─────────────────────────────────────────────
        // ADD TRANSITION
        // ─────────────────────────────────────────────

        private string ExecuteAddTransition(string path, Dictionary<string, object> input)
        {
            var controller = LoadController(path);
            if (controller == null)
                return $"Error: AnimatorController not found at '{path}'.";

            string sourceStateName = GetString(input, "source_state", "");
            string destStateName = GetString(input, "destination_state", "");
            string layerName = GetString(input, "layer_name", "");
            string conditionsStr = GetString(input, "conditions", "");
            bool hasExitTime = GetBool(input, "has_exit_time", false);
            float exitTime = GetFloat(input, "exit_time", 0.9f);
            float transitionDuration = GetFloat(input, "transition_duration", 0.25f);
            bool canTransitionToSelf = GetBool(input, "can_transition_to_self", false);

            if (string.IsNullOrEmpty(sourceStateName))
                return "Error: 'source_state' is required.";
            if (string.IsNullOrEmpty(destStateName))
                return "Error: 'destination_state' is required.";

            var stateMachine = FindStateMachine(controller, layerName);
            if (stateMachine == null)
                return string.IsNullOrEmpty(layerName)
                    ? "Error: Controller has no layers."
                    : $"Error: Layer '{layerName}' not found.";

            // Find destination state
            AnimatorState destState = null;
            foreach (var childState in stateMachine.states)
            {
                if (childState.state.name == destStateName)
                    destState = childState.state;
            }
            if (destState == null)
                return $"Error: Destination state '{destStateName}' not found.";

            Undo.RegisterCompleteObjectUndo(controller, "Add Transition");

            AnimatorStateTransition transition;

            if (sourceStateName.Equals("AnyState", StringComparison.OrdinalIgnoreCase))
            {
                // AnyState transition
                transition = stateMachine.AddAnyStateTransition(destState);
                transition.canTransitionToSelf = canTransitionToSelf;
            }
            else
            {
                // Normal state-to-state transition
                AnimatorState sourceState = null;
                foreach (var childState in stateMachine.states)
                {
                    if (childState.state.name == sourceStateName)
                        sourceState = childState.state;
                }
                if (sourceState == null)
                    return $"Error: Source state '{sourceStateName}' not found.";

                transition = sourceState.AddTransition(destState);
            }

            transition.hasExitTime = hasExitTime;
            transition.exitTime = exitTime;
            transition.duration = transitionDuration;

            // Parse conditions
            if (!string.IsNullOrEmpty(conditionsStr))
            {
                string parseError = ParseAndAddConditions(transition, conditionsStr, controller);
                if (parseError != null)
                    return parseError;
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();

            string sourceLabel = sourceStateName.Equals("AnyState", StringComparison.OrdinalIgnoreCase)
                ? "AnyState" : $"'{sourceStateName}'";
            return $"Added transition from {sourceLabel} to '{destStateName}' in '{controller.name}'.";
        }

        // ─────────────────────────────────────────────
        // ADD BLEND TREE
        // ─────────────────────────────────────────────

        private string ExecuteAddBlendTree(string path, Dictionary<string, object> input)
        {
            var controller = LoadController(path);
            if (controller == null)
                return $"Error: AnimatorController not found at '{path}'.";

            string stateName = GetString(input, "state_name", "");
            string blendTypeStr = GetString(input, "blend_type", "1D");
            string parameter = GetString(input, "parameter", "");
            string parameterY = GetString(input, "parameter_y", "");
            string childrenStr = GetString(input, "children", "");
            string layerName = GetString(input, "layer_name", "");

            if (string.IsNullOrEmpty(stateName))
                return "Error: 'state_name' is required for add_blend_tree.";

            BlendTreeType blendType;
            switch (blendTypeStr)
            {
                case "1D": blendType = BlendTreeType.Simple1D; break;
                case "2DSimpleDirectional": blendType = BlendTreeType.SimpleDirectional2D; break;
                case "2DFreeformDirectional": blendType = BlendTreeType.FreeformDirectional2D; break;
                case "2DFreeformCartesian": blendType = BlendTreeType.FreeformCartesian2D; break;
                case "Direct": blendType = BlendTreeType.Direct; break;
                default: return $"Error: Unknown blend_type '{blendTypeStr}'.";
            }

            bool is2D = blendType == BlendTreeType.SimpleDirectional2D
                     || blendType == BlendTreeType.FreeformDirectional2D
                     || blendType == BlendTreeType.FreeformCartesian2D;
            bool isDirect = blendType == BlendTreeType.Direct;

            if (!isDirect && string.IsNullOrEmpty(parameter))
                return "Error: 'parameter' is required for non-Direct blend trees.";
            if (is2D && string.IsNullOrEmpty(parameterY))
                return "Error: 'parameter_y' is required for 2D blend trees.";

            var stateMachine = FindStateMachine(controller, layerName);
            if (stateMachine == null)
                return string.IsNullOrEmpty(layerName)
                    ? "Error: Controller has no layers."
                    : $"Error: Layer '{layerName}' not found.";

            Undo.RegisterCompleteObjectUndo(controller, "Add Blend Tree");

            // Create blend tree
            var blendTree = new BlendTree
            {
                name = stateName,
                blendType = blendType,
                useAutomaticThresholds = false
            };

            if (!isDirect)
                blendTree.blendParameter = parameter;
            if (is2D)
                blendTree.blendParameterY = parameterY;

            // Parse and add children
            if (!string.IsNullOrEmpty(childrenStr))
            {
                var entries = childrenStr.Split(';');
                foreach (var entry in entries)
                {
                    string trimmed = entry.Trim();
                    if (string.IsNullOrEmpty(trimmed)) continue;

                    int eqIdx = trimmed.IndexOf('=');
                    if (eqIdx <= 0)
                        return $"Error: Invalid child spec '{trimmed}'. Expected 'clipPath=value'.";

                    string clipPath = trimmed.Substring(0, eqIdx).Trim();
                    string valueStr = trimmed.Substring(eqIdx + 1).Trim();

                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                    // clip can be null — blend tree children can have empty motions

                    if (isDirect)
                    {
                        // Direct: value is the parameter name
                        blendTree.AddChild(clip);
                        var children = blendTree.children;
                        if (children.Length > 0)
                        {
                            children[children.Length - 1].directBlendParameter = valueStr;
                            blendTree.children = children;
                        }
                    }
                    else if (is2D)
                    {
                        // 2D: value is "x,y"
                        var parts = valueStr.Split(',');
                        if (parts.Length != 2)
                            return $"Error: 2D child spec '{trimmed}' must have format 'clipPath=x,y'.";
                        if (!float.TryParse(parts[0].Trim(), out float posX) ||
                            !float.TryParse(parts[1].Trim(), out float posY))
                            return $"Error: Cannot parse position in '{trimmed}'.";
                        blendTree.AddChild(clip, new Vector2(posX, posY));
                    }
                    else
                    {
                        // 1D: value is threshold
                        if (!float.TryParse(valueStr, out float threshold))
                            return $"Error: Cannot parse threshold in '{trimmed}'.";
                        blendTree.AddChild(clip, threshold);
                    }
                }
            }

            // Store blend tree as sub-asset of the controller
            AssetDatabase.AddObjectToAsset(blendTree, controller);

            // Create state with blend tree as motion
            var state = stateMachine.AddState(stateName);
            state.motion = blendTree;

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();

            int childCount = blendTree.children.Length;
            return $"Added blend tree state '{stateName}' ({blendTypeStr}, {childCount} children) to '{controller.name}'.";
        }

        // ─────────────────────────────────────────────
        // HELPERS
        // ─────────────────────────────────────────────

        private AnimatorStateMachine FindStateMachine(AnimatorController controller, string layerName)
        {
            if (controller.layers.Length == 0)
                return null;

            if (string.IsNullOrEmpty(layerName))
                return controller.layers[0].stateMachine;

            foreach (var layer in controller.layers)
            {
                if (layer.name == layerName)
                    return layer.stateMachine;
            }

            return null;
        }

        private string ParseAndAddConditions(AnimatorStateTransition transition, string conditionsStr, AnimatorController controller)
        {
            // Format: "paramName > 0.5; paramName2 equals true"
            var parts = conditionsStr.Split(';');
            foreach (var part in parts)
            {
                string trimmed = part.Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;

                // Split into tokens: paramName operator value
                var tokens = trimmed.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length < 3)
                    return $"Error: Invalid condition format '{trimmed}'. Expected 'paramName operator value'.";

                string paramName = tokens[0];
                string op = tokens[1].ToLowerInvariant();
                string value = tokens[2];

                // Verify parameter exists
                AnimatorControllerParameter foundParam = null;
                foreach (var p in controller.parameters)
                {
                    if (p.name == paramName)
                    {
                        foundParam = p;
                        break;
                    }
                }
                if (foundParam == null)
                    return $"Error: Parameter '{paramName}' not found in controller.";

                AnimatorConditionMode mode;
                float threshold = 0f;

                switch (op)
                {
                    case "greater":
                    case ">":
                        mode = AnimatorConditionMode.Greater;
                        float.TryParse(value, out threshold);
                        break;
                    case "less":
                    case "<":
                        mode = AnimatorConditionMode.Less;
                        float.TryParse(value, out threshold);
                        break;
                    case "equals":
                    case "==":
                        if (foundParam.type == AnimatorControllerParameterType.Bool)
                        {
                            mode = value.ToLowerInvariant() == "true"
                                ? AnimatorConditionMode.If
                                : AnimatorConditionMode.IfNot;
                        }
                        else
                        {
                            mode = AnimatorConditionMode.Equals;
                            float.TryParse(value, out threshold);
                        }
                        break;
                    case "not_equal":
                    case "!=":
                        if (foundParam.type == AnimatorControllerParameterType.Bool)
                        {
                            mode = value.ToLowerInvariant() == "true"
                                ? AnimatorConditionMode.IfNot
                                : AnimatorConditionMode.If;
                        }
                        else
                        {
                            mode = AnimatorConditionMode.NotEqual;
                            float.TryParse(value, out threshold);
                        }
                        break;
                    default:
                        return $"Error: Unknown operator '{op}'. Use greater/>, less/<, equals/==, not_equal/!=.";
                }

                transition.AddCondition(mode, threshold, paramName);
            }

            return null; // success
        }
    }
}
