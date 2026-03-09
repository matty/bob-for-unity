---
name: vrcfury
description: Use when user mentions VRCFury, clothing toggles, outfit setup, armature linking, blendshape syncing, full controller import, gesture drivers, or non-destructive avatar modifications.
---

# VRCFury

VRCFury is a non-destructive toolset for VRChat avatars. All changes are applied at build time, keeping the original avatar scene untouched. Each VRCFury feature is a separate component added to a specific GameObject in the hierarchy.

## Core Concepts

- **Non-destructive**: Nothing modifies the avatar permanently. VRCFury applies changes during the VRChat build process. This means you can freely add, remove, and reconfigure VRCFury components without fear of breaking the avatar.
- **One component per feature**: Each VRCFury feature (toggle, armature link, etc.) is its own component on a GameObject. Don't stack multiple features into one component.
- **Placement matters**: Components go on the *relevant* GameObject, not the avatar root. A toggle goes on the object being toggled. An armature link goes on the outfit's armature.

## Available Actions

| Action | Purpose |
|--------|---------|
| `inspect` | View all VRCFury components on a GameObject |
| `add_toggle` | Add a menu toggle with optional object/blendshape state actions |
| `add_armature_link` | Link an outfit's armature to the avatar skeleton |
| `add_blendshape_link` | Sync blendshapes between meshes with include/exclude control |
| `add_full_controller` | Import animator controllers, menus, and parameters non-destructively |
| `add_feature` | **Generic**: Add ANY VRCFury feature type by name (covers all ~30 types) |
| `add_gesture` | Add a gesture entry to a GestureDriver (creates one if needed) |
| `remove` | Remove a VRCFury component by index or feature type |
| `list_features` | List all available VRCFury feature types |

## add_feature — Universal Feature Action

Use `add_feature` with `feature_type` to add any VRCFury feature. Most features need zero configuration — just provide the type name.

### Zero-config features (just provide feature_type + gameobject_name)

| Feature Type | Purpose |
|-------------|---------|
| `DeleteDuringUpload` | Remove object during upload |
| `ShowInFirstPerson` | Make object visible in first-person view |
| `SecurityRestricted` | Mark as security-restricted |
| `BlendshapeOptimizer` | Optimize blendshape processing |
| `DirectTreeOptimizer` | Optimize direct blend trees |
| `AnchorOverrideFix` | Fix anchor overrides |
| `BoundingBoxFix` | Fix bounding box issues |
| `CrossEyeFix` | Fix cross-eye rendering |
| `RemoveBlinking` | Remove default blinking |
| `RemoveHandGestures` | Remove default hand gestures |
| `MmdCompatibility` | Enable MMD compatibility |
| `Slot4Fix` | Fix gesture slot 4 issue |
| `HeadChopHead` | Head chop for first-person |
| `AvatarScale` | Enable avatar scaling |
| `UnlimitedParameters` | Enable unlimited parameters |
| `Gizmo` | Visual editor helper |
| `DescriptorDebug` | Debug avatar descriptor |

### Features with parameters

| Feature Type | Parameters | Notes |
|-------------|-----------|-------|
| `MoveMenuItem` | `from_path`, `to_path` | Move menu item to new path |
| `SecurityLock` | `pin_number` | Security PIN lock |
| `FixWriteDefaults` | `write_defaults_mode` (Auto/ForceOff/ForceOn/Disabled) | Fix write defaults |
| `SetIcon` | `to_path` (menu path) | Set menu icon (texture via Inspector) |
| `ReorderMenuItem` | `to_path`, `menu_item_position` | Reorder menu entries |
| `SpsOptions` | `to_path` (menuPath) | SPS configuration |
| `Puppet` | `menu_path` | Puppet controller (stops via Inspector) |
| `OverrideMenuSettings` | `to_path` (nextText) | Override menu text |
| `AdvancedCollider` | `radius`, `height` | Custom collider |
| `WorldConstraint` | `menu_path` (menuPath) | World-space constraint |

### Features with state actions

These features accept `objects_to_toggle` and `blendshapes` to populate their state:

| Feature Type | State field |
|-------------|------------|
| `ApplyDuringUpload` | action |
| `Talking` | state |
| `Blinking` | state |
| `Toes` | down/up/splay |
| `Visemes` | Multiple states (configure in Inspector) |

## add_gesture — Gesture Driver Entries

Use `add_gesture` to add gesture entries. Creates a GestureDriver if one doesn't exist, or appends to existing.

| Parameter | Purpose | Default |
|-----------|---------|---------|
| `gesture_hand` | EITHER, LEFT, RIGHT, COMBO | EITHER |
| `gesture_sign` | NEUTRAL, FIST, HANDOPEN, FINGERPOINT, VICTORY, ROCKNROLL, HANDGUN, THUMBSUP | FIST |
| `gesture_combo_sign` | Same values as gesture_sign (for COMBO hand) | — |
| `objects_to_toggle` | Objects to toggle on this gesture | — |
| `blendshapes` | Blendshapes to drive on this gesture | — |

## Outfit Setup Workflow

Setting up a new clothing item or outfit typically follows this pattern:

1. **Inspect first** — Look at the outfit's hierarchy. Identify the armature root and any SkinnedMeshRenderers.
2. **Armature Link** — If the outfit has its own bone hierarchy (an "Armature" child), add an Armature Link component on that armature GameObject. VRCFury will merge it with the avatar's skeleton at build time. This is what makes the clothing move with the avatar.
3. **Toggle** — Add a Toggle component on the outfit's root GameObject. Set the `menu_path` to something descriptive like `Clothing/Jacket`. This creates an expressions menu entry to show/hide the outfit.
4. **Blendshape Link** (optional) — If the outfit has body-shrink blendshapes (to hide body clipping), add a Blendshape Link to sync them from the avatar's body mesh.

## Common Patterns

### Simple Accessory (no armature)
Hat, glasses, earrings — objects parented directly to a bone:
- Just add a Toggle on the accessory GameObject
- No armature link needed since it's already attached to the right bone

### Full Outfit (with armature)
Jacket, dress, shoes — has its own Armature hierarchy:
- Armature Link on the outfit's `Armature` child
- Toggle on the outfit root
- Optionally Blendshape Link for body shrink shapes

### Toggle with State Actions
For toggles that need to control multiple objects or blendshapes:
- `objects_to_toggle` — comma-separated list of GameObjects to turn on when toggled
- `blendshapes` — comma-separated specs like `Body:shrink_chest=100` to drive blendshapes

### Radial Puppet / Slider
For things like adjustable blendshapes (breast size, muscle, etc.):
- Use a Toggle with `slider=true` — this creates a radial menu control instead of on/off

### Full Controller Import
For importing existing animator controllers (e.g., from prefabs or third-party assets):
- Use `add_full_controller` with `controller_path` pointing to the AnimatorController asset
- Optionally provide `menu_path` and `parameters_path` for associated VRC assets
- Set `layer_type` to target the correct animator layer (FX, Gesture, Action, etc.)

### Optimizer Setup
Apply common optimizations to the avatar root:
- `add_feature` with `BlendshapeOptimizer` — optimize blendshape processing
- `add_feature` with `DirectTreeOptimizer` — optimize direct blend trees
- `add_feature` with `AnchorOverrideFix` — fix anchor overrides
- `add_feature` with `BoundingBoxFix` — fix bounding box issues

### Menu Management
- `add_feature` with `MoveMenuItem` + `from_path`/`to_path` — reorganize menu items
- `add_feature` with `ReorderMenuItem` + `to_path`/`menu_item_position` — reorder entries
- `add_feature` with `SetIcon` + `to_path` — set icon path (assign texture in Inspector)

### Security & Access Control
- `add_feature` with `SecurityLock` + `pin_number` — add PIN lock
- `add_feature` with `SecurityRestricted` — mark feature as security-restricted

### Gesture-Driven Toggles
- `add_gesture` with `gesture_hand=LEFT`, `gesture_sign=FIST`, `objects_to_toggle=MyObject` — toggle object on left fist
- Multiple gestures can be added to the same GestureDriver by calling `add_gesture` multiple times on the same GameObject

### Removing Components
To clean up or replace VRCFury components:
- Use `remove` with `feature_type` to remove by type (e.g., "Toggle", "ArmatureLink")
- Use `remove` with `index` to remove by position in the component list

## Key Parameters

| Parameter | Purpose | Default |
|-----------|---------|---------|
| `menu_path` | Menu hierarchy, use `/` for subfolders (e.g., `Clothing/Hat`) | — |
| `default_on` | Whether the toggle starts enabled | true |
| `saved` | Persist state between sessions | true |
| `slider` | Radial slider instead of on/off | false |
| `objects_to_toggle` | Comma-separated GO names for toggle state | — |
| `blendshapes` | Comma-separated `renderer:shape=value` specs | — |
| `keep_bone_offsets` | Preserve original bone positions in armature link | false |
| `include_all` | Include all matching blendshapes in BlendShapeLink | true |
| `exact_match` | Require exact blendshape name match | false |
| `excludes` | Comma-separated blendshape names to exclude | — |
| `controller_path` | Asset path to AnimatorController | — |
| `layer_type` | Animator layer type (FX, Gesture, Action, etc.) | FX |
| `feature_type` | VRCFury feature type name (for add_feature) | — |
| `from_path` | Source menu path (MoveMenuItem) | — |
| `to_path` | Destination/target path | — |
| `pin_number` | Security PIN (SecurityLock) | — |
| `write_defaults_mode` | Auto/ForceOff/ForceOn/Disabled | — |
| `menu_item_position` | Menu item position (ReorderMenuItem) | — |
| `gesture_hand` | EITHER/LEFT/RIGHT/COMBO | EITHER |
| `gesture_sign` | Gesture type | FIST |
| `gesture_combo_sign` | Combo gesture type | — |
| `radius` | Collider radius (AdvancedCollider) | — |
| `height` | Collider height (AdvancedCollider) | — |

## Things to Watch Out For

- **Armature link target**: VRCFury auto-detects the avatar's armature in most cases. If it doesn't (rare), you can manually specify `link_to` with the avatar armature root name.
- **Menu path conflicts**: Two toggles with the same menu path will conflict. Always use unique paths.
- **Nested toggles**: You can nest toggles (toggle a parent that contains children with their own toggles). The parent toggle controls visibility of everything beneath it.
- **Build-time only**: VRCFury effects are not visible in the Unity editor scene view. You need to enter Play mode or build the avatar to see the final result.
- **Remove before re-adding**: If you need to change a feature's type, remove the old component first with `remove`, then add the new one.
- **add_feature vs dedicated actions**: Use dedicated actions (add_toggle, add_armature_link, etc.) when you need their specific parameters. Use add_feature for everything else.
