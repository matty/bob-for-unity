# Bob for Unity

An AI-powered Unity Editor plugin that integrates AI directly into Unity. Control your project using natural language -- ask questions, inspect assets, or let the agent autonomously create and modify GameObjects, components, materials, prefabs, and more.

Built with first-class support for VRChat avatar creation and VRCFury workflows.

## Features

- **Chat Mode** -- Ask questions about your project, inspect hierarchies, explore assets. Read-only.
- **Agent Mode** -- Describe a task and Bob plans and executes it autonomously using built-in tools.
- **Transaction System** -- All agent changes are recorded with file backups. Review per-tool-call or in batch, with full rollback support.
- **Conversation History** -- Conversations are saved and can be resumed across sessions.
- **Skills** -- Extend Bob with markdown-based skill files for domain-specific workflows.

## Tools

Bob has 12 built-in tools that it can call autonomously in Agent Mode:

| Tool | What it does |
|------|-------------|
| **file** | Read, write, modify, and delete project files |
| **gameobject** | Create, modify, delete, duplicate, find GameObjects |
| **component** | Add, remove, configure, and copy components |
| **asset** | Create materials, ScriptableObjects, assign to renderers |
| **prefab** | Create, save, load, unpack prefabs and variants |
| **scene** | Inspect hierarchy, open/save scenes, query selection |
| **search** | Search files by pattern, query AssetDatabase by type/name/label |
| **project** | Project info, packages, directory browsing |
| **editor** | Save/refresh assets, get/set editor preferences |
| **vrchat_avatar** | Full VRChat avatar setup: descriptors, PhysBones, contacts, expressions, eye tracking |
| **vrcfury** | Manage VRCFury components: toggles, armature links, blendshape syncing, and more |
| **skill** | Execute user-defined skills via slash commands |

## Requirements

- Unity 2022.3 or later
- An API key from one of the supported providers:
  - **Anthropic** (direct) -- console.anthropic.com
  - **OpenRouter** -- openrouter.ai
  - **Kilo Gateway** -- kilo.ai

## Installation

1. In Unity, open **Window > Package Manager**.
2. Click the **+** button and select **Add package from disk...** or **Add package from git URL...**.
3. Point it to this package's `package.json`.
4. Open **Edit > Project Settings > Bob for Unity**, select your provider, and enter your API key.

## Usage

Open the chat window from **Window > Bob for Unity** (or press `Ctrl+Shift+K`).

**Chat Mode**: Type a question and press Enter. Bob will respond using project context but won't make any changes.

**Agent Mode**: Toggle to Agent mode in the toolbar. Describe what you want done -- for example:

- "Add a PhysBone chain to the hair bones with gravity and collision"
- "Create a material with the UTS shader and assign it to the body mesh"
- "Set up expression toggles for all clothing items on this avatar"

Bob will plan and execute the steps, calling tools as needed. You can review and approve or reject changes before they are committed.

### Skills

Skills are markdown files that give Bob domain-specific instructions. Built-in skills include `vrcfury` and `vrchat-avatar`. You can add your own in `ProjectSettings/BobSkills/`.

Invoke a skill by typing its name as a slash command in the chat, e.g. `/vrcfury set up toggles for all clothing`.

## Configuration

Settings are available under **Edit > Project Settings > Bob for Unity**:

| Setting | Description | Default |
|---------|------------|---------|
| Provider | API provider (Anthropic, OpenRouter, Kilo Gateway) | Anthropic |
| API Key | Your provider API key | -- |
| Model | Model to use (dropdown for Anthropic, free-text for others) | claude-sonnet-4-20250514 |
| Max Tokens | Maximum output tokens per response | 4096 |
| Temperature | Response randomness (0-1) | 0.7 |
| Auto-Execute Tools | Run tools without confirmation prompts | true |
| Max Agent Iterations | Maximum tool-calling loops per task | 25 |
| Review Mode | PerToolCall or BatchAtEnd | BatchAtEnd |

## Project Structure

```
Editor/
  Agent/           -- Autonomous task execution loop
  Core/            -- API client, settings, conversation management, transactions
  Context/         -- Project scanning and context generation
  Prompts/         -- System prompt
  Skills/          -- Skill registry and built-in skills
  Tools/           -- Tool interface, registry, and 12 tool implementations
  UI/              -- Chat window, settings panel, conversation sidebar
```

