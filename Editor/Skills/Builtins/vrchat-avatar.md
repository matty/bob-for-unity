---
name: vrchat-avatar
description: Use when user asks about VRChat avatar descriptors, view position, lip sync, visemes, PhysBones tuning, contacts, expression parameters, blendshapes, eye look, colliders, playable layers, or avatar performance.
---

# VRChat Avatar

## Core Concepts

Every VRChat avatar needs a **VRCAvatarDescriptor** component on its root GameObject. This is the entry point that defines how the avatar works in VRChat — view position, lip sync, eye tracking, and references to expressions menus/parameters.

The VRChat SDK uses several component systems:
- **Avatar Descriptor** — Core avatar settings (view position, lip sync, playable layers)
- **PhysBones** — Physics simulation for hair, tails, ears, clothing
- **PhysBone Colliders** — Collision shapes that interact with PhysBone chains
- **Contacts** — Interaction system (head pats, boops, proximity detection)
- **Expressions** — Menu system and synced parameters for toggles and controls

## Available Actions

| Action | Purpose |
|--------|---------|
| `get_info` | Full avatar overview (descriptor, PhysBones, contacts, performance) |
| `setup` | Add/configure avatar descriptor (view position, lip sync, visemes) |
| `physbones` | Add, inspect, or configure PhysBone components |
| `contacts` | Add senders/receivers, inspect contact setup |
| `expressions` | Inspect expression parameters and menus |
| `blendshapes` | List all blendshapes on SkinnedMeshRenderers with current weights |
| `eye_look` | Configure eye tracking (eye bones, eyelid blendshapes) |
| `colliders` | Add, inspect, or configure PhysBoneCollider components |
| `playable_layers` | Inspect avatar's custom playable layer configuration |

## Avatar Setup Workflow

### 1. Descriptor Setup
- Add VRCAvatarDescriptor to the avatar root if missing
- Set **view position** — this is where the camera sits in first person. Typically `(0, eye_height, 0.05)` in local space. Getting this wrong means the player sees from the wrong position.
- Configure **lip sync** — usually `VisemeBlendShape` mode. Auto-detect visemes to scan for standard `vrc.v_*` blendshape names on SkinnedMeshRenderers.

### 2. Eye Look
- Use `eye_look` to configure eye tracking on the avatar
- Set `left_eye` and `right_eye` to the eye bone Transform names
- Configure eyelid blendshapes with `eyelid_mesh` and `eyelids_blendshapes`
- The blendshapes parameter takes comma-separated names for blink, lookUp, lookDown

### 3. Blendshapes
- Use `blendshapes` to list all blendshapes on a mesh before configuring toggles or body shrink
- Set `include_children=true` to scan all child SkinnedMeshRenderers
- Shows shape names with current weight values — useful for identifying body shrink shapes

### 4. PhysBones
PhysBones simulate physics on bone chains. Common uses: hair, ears, tail, skirt, breast, belly.

**Placement**: Add VRCPhysBone to the GameObject at the root of the bone chain you want to animate. The component affects that bone and all its children.

**Tuning guide**:
- **Hair**: pull=0.2, spring=0.5–0.8, gravity=0.05–0.2. Want it bouncy but responsive.
- **Ears**: pull=0.3, spring=0.6, stiffness=0.1. Slightly stiffer than hair.
- **Tail**: pull=0.1, spring=0.4, gravity=0.1–0.3. More gravity for weight.
- **Skirt/Dress**: pull=0.15, spring=0.3, gravity=0.1, immobile=0.2. Trails slightly behind movement.
- **Breast/Belly**: pull=0.3, spring=0.5, gravity=0.2. Keep radius small.

**Parameters**:
| Param | Range | What it does |
|-------|-------|--------------|
| pull | 0–1 | Return-to-rest speed. Higher = snappier |
| spring | 0–1 | Bounciness. Higher = more springy |
| stiffness | 0–1 | Resistance to movement. Higher = rigid |
| gravity | -1–1 | Gravity pull. Positive = down |
| gravity_falloff | 0–1 | Reduces gravity at rest pose |
| immobile | 0–1 | Resistance to avatar movement. Higher = trails more |
| max_stretch | 0–1 | Maximum stretch distance |
| radius | float | Collision sphere size for grabbing |

**Grabbing/Posing**: `allow_grabbing` lets other players grab the bone chain. `allow_posing` lets them hold it in position after releasing. Disable for things that shouldn't be interactive.

**Inspect** now also shows: chain length, collider references, limit type/angles, max stretch, and gravity falloff.

### 5. PhysBone Colliders
Colliders define collision shapes that PhysBone chains interact with (e.g., head collider prevents hair from clipping through the head).

- **add**: Create a new collider with shape (Sphere/Capsule/Plane), radius, height, position/rotation offsets
- **inspect**: List all colliders on a GameObject and children
- **configure**: Modify an existing collider's properties

### 6. Contacts
Contacts enable avatar-to-avatar interaction.

- **Senders** emit collision signals (put on hands, feet, head)
- **Receivers** detect those signals and drive parameters (put on things you want to be touchable)
- **Collision tags** must match between sender and receiver for interaction to work (e.g., both use `Head`)

**Receiver types**:
- `Constant` — parameter is 1.0 while any sender is inside
- `OnEnter` — parameter pulses to 1.0 on contact, then returns to 0
- `Proximity` — parameter scales 0–1 based on distance

**Inspect** now also shows: shape type, radius, height, position offset, receiver type, parameter, and min velocity.

### 7. Expressions
VRChat has a radial menu system driven by **expression parameters** and **expression menus**.

- Parameters have a **cost** — Bool=1 bit, Int/Float=8 bits each. Total budget: **256 bits**.
- Menus can nest up to 5 levels deep, max 8 controls per page.
- Each control can be: Toggle, Button, Two-Axis Puppet, Four-Axis Puppet, or Radial Puppet.

When using VRCFury, you typically don't need to manually create expression menus — VRCFury generates them from toggle components.

### 8. Playable Layers
Use `playable_layers` to inspect which animation layers are configured:
- **Base layers**: Base, Additive, Gesture, Action, FX
- **Special layers**: Sitting, TPose, IKPose
- Shows whether each layer uses default or custom controllers

## Performance Considerations

VRChat ranks avatars by performance metrics:
- **Polygons**: Excellent < 32K, Good < 70K, Medium < 70K, Poor > 70K
- **Material slots**: Fewer is better, aim for < 8 on PC
- **PhysBones**: Each adds overhead. Keep chains short where possible.
- **Contacts**: Budget both senders and receivers
- **Bones**: Total transform count affects performance

Always inspect the avatar's performance overview before making changes to understand the current state.

## Things to Watch Out For

- **View position is critical** — test in Play mode. If the player's viewpoint is at the avatar's feet or floating above, the view position is wrong.
- **PhysBone chains overlap** — don't put a PhysBone on a parent bone when a child bone already has one. The chains shouldn't overlap.
- **Contact tag spelling** — tags are case-sensitive strings. `Head` and `head` are different tags.
- **Parameter budget** — 256 bits total is a hard limit. Check current usage before adding parameters.
- **Always inspect first** — run `get_info` on the avatar before making any changes to understand existing setup.
- **List blendshapes before configuring** — use the `blendshapes` action to see available shapes before setting up toggles or eye tracking.
